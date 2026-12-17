using System;
using System.Buffers;
using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace MedTotemGames
{
    /// <summary>
    /// Webview para Windows sem dependências externas: usa o Microsoft Edge do sistema em modo invisível,
    /// controlado pelo protocolo DevTools, e entrega a imagem da página em uma textura.
    /// Cada instância usa um perfil temporário próprio, apagado no Dispose, para que a sessão
    /// de um aluno nunca fique disponível para o próximo.
    /// Requer o scripting backend Mono: o IL2CPP não suporta Process.Start.
    /// </summary>
    public sealed class EdgeWebView : IDisposable
    {
        private const int CommandTimeoutMs = 30000;
        private const int StartupTimeoutMs = 20000;
        private const int CloseTimeoutMs = 3000;

        private static readonly byte[] FramePrefix =
            Encoding.ASCII.GetBytes("{\"method\":\"Page.screencastFrame\",\"params\":{\"data\":\"");
        private static bool hasCleanedProfiles;

        #region Mensagens do protocolo
        [Serializable]
        private class Message
        {
            public int id;
            public string method;
            public EventParams @params;
            public CommandResult result;
        }

        [Serializable]
        private class EventParams
        {
            public int sessionId;
        }

        [Serializable]
        private class CommandResult
        {
            public TargetInfo[] targetInfos;
            public string sessionId;
            public string errorText;
            public RemoteObject result;
        }

        [Serializable]
        private class TargetInfo
        {
            public string targetId;
            public string type;
        }

        [Serializable]
        private class RemoteObject
        {
            public string value;
        }
        #endregion

        private readonly CancellationTokenSource lifetime = new CancellationTokenSource();
        private readonly SemaphoreSlim sendLock = new SemaphoreSlim(1, 1);
        private readonly ConcurrentDictionary<int, TaskCompletionSource<CommandResult>> pending =
            new ConcurrentDictionary<int, TaskCompletionSource<CommandResult>>();

        private Process process;
        private ProcessJob job;
        private ClientWebSocket socket;
        private string profilePath;
        private string pageSession;
        private int lastCommandId;
        private readonly object frameLock = new object();
        private byte[] decodingPixels;
        private byte[] readyPixels;
        private Vector2Int readySize;
        private bool hasNewFrame;
        private volatile bool closed;
        private bool isDisposed;

        public Texture2D Texture { get; private set; }
        public bool IsAlive => !closed && socket != null && socket.State == WebSocketState.Open;

        private static string ProfilesRoot => Path.Combine(Path.GetTempPath(), "MedGamesTotemWebView");

        /// <param name="cssSize">Tamanho da página em pixels CSS.</param>
        /// <param name="pixelRatio">Pixels reais por pixel CSS; mantém o texto nítido e em tamanho de totem.</param>
        /// <param name="pageScript">Script executado no início de cada página.</param>
        /// <param name="extraArguments">Argumentos adicionais para o Edge.</param>
        public async Task StartAsync(Vector2Int cssSize, float pixelRatio, string pageScript, string extraArguments = "")
        {
            string edgePath = FindEdge();
            if (edgePath == null)
            {
                throw new FileNotFoundException("Microsoft Edge não encontrado neste computador.");
            }

            Texture = new Texture2D(2, 2, TextureFormat.BGRA32, false);

            // Restos de uma execução que terminou à força podem conter a sessão de um aluno.
            // Só na primeira vez: depois disso pode haver outra webview em uso ou terminando de fechar.
            if (!hasCleanedProfiles)
            {
                hasCleanedProfiles = true;
                DeleteFolder(ProfilesRoot);
            }

            profilePath = Path.Combine(ProfilesRoot, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(profilePath);
            await Task.Run(() => WebViewCache.CopyTo(profilePath));
            if (isDisposed)
            {
                DeleteFolder(profilePath);
                throw new OperationCanceledException();
            }

            // --disable-gpu: com a GPU, trazer cada quadro de volta para a memória limita a captura a cerca de
            // 5 quadros por segundo. Compondo pela CPU ela chega a 60.
            process = Process.Start(new ProcessStartInfo
            {
                FileName = edgePath,
                Arguments = "--headless=new --disable-gpu --remote-debugging-port=0 --no-first-run --no-default-browser-check " +
                            "--disable-extensions --disable-sync --hide-scrollbars --mute-audio --lang=pt-BR " +
                            $"--force-device-scale-factor={pixelRatio.ToString("0.###", CultureInfo.InvariantCulture)} " +
                            $"--user-data-dir=\"{profilePath}\" {extraArguments} about:blank",
                UseShellExecute = false,
                CreateNoWindow = true
            });
            job = new ProcessJob(process);

            socket = new ClientWebSocket();
            string endpoint = await WaitForEndpointAsync();
            await socket.ConnectAsync(new Uri(endpoint), lifetime.Token);
            _ = Task.Run(ReceiveLoopAsync);

            CommandResult targets = await SendAsync("Target.getTargets");
            TargetInfo page = Array.Find(targets.targetInfos, target => target.type == "page");
            CommandResult attached = await SendAsync("Target.attachToTarget",
                $"{{\"targetId\":{Quote(page.targetId)},\"flatten\":true}}");
            pageSession = attached.sessionId;

            await SendAsync("Page.enable");
            await SendAsync("Page.addScriptToEvaluateOnNewDocument", $"{{\"source\":{Quote(pageScript)}}}");
            await SendAsync("Emulation.setTouchEmulationEnabled", "{\"enabled\":true}");

            // As animações contínuas do site ocupam a CPU e derrubam a fluidez pela metade.
            await SendAsync("Emulation.setEmulatedMedia",
                "{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"reduce\"}]}");
            await ResizeAsync(cssSize);
            await SendAsync("Page.startScreencast", "{\"format\":\"jpeg\",\"quality\":85}");
        }

        /// <returns>Null em caso de sucesso, ou a descrição do erro de rede.</returns>
        public async Task<string> NavigateAsync(string url)
        {
            CommandResult result = await SendAsync("Page.navigate", $"{{\"url\":{Quote(url)}}}");
            return string.IsNullOrEmpty(result.errorText) ? null : result.errorText;
        }

        /// <summary>Avalia uma expressão JavaScript que retorna string.</summary>
        public async Task<string> EvaluateAsync(string expression)
        {
            CommandResult result = await SendAsync("Runtime.evaluate",
                $"{{\"expression\":{Quote(expression)},\"returnByValue\":true}}");
            return result?.result?.value;
        }

        public Task ResizeAsync(Vector2Int cssSize)
        {
            return SendAsync("Emulation.setDeviceMetricsOverride",
                $"{{\"width\":{cssSize.x},\"height\":{cssSize.y},\"deviceScaleFactor\":0,\"mobile\":true}}");
        }

        public void SendTouch(string type, Vector2 cssPosition)
        {
            string points = type == "touchEnd" ? string.Empty : $"{{{Position(cssPosition)}}}";
            Post("Input.dispatchTouchEvent", $"{{\"type\":\"{type}\",\"touchPoints\":[{points}]}}");
        }

        public void SendScroll(Vector2 cssPosition, float deltaY)
        {
            Post("Input.dispatchMouseEvent",
                $"{{\"type\":\"mouseWheel\",{Position(cssPosition)},\"deltaX\":0,\"deltaY\":{Number(deltaY)}}}");
        }

        public void SendText(string text)
        {
            string key = Quote(text);
            Post("Input.dispatchKeyEvent", $"{{\"type\":\"keyDown\",\"text\":{key},\"key\":{key}}}");
            Post("Input.dispatchKeyEvent", $"{{\"type\":\"keyUp\",\"key\":{key}}}");
        }

        public void SendBackspace()
        {
            SendSpecialKey("Backspace", 8, null);
        }

        public void SendEnter()
        {
            SendSpecialKey("Enter", 13, "\r");
        }

        public void SendTab()
        {
            SendSpecialKey("Tab", 9, null);
        }

        /// <param name="key">Nome da tecla no padrão da web, como ArrowLeft ou Delete.</param>
        public void SendNavigationKey(string key, int keyCode)
        {
            SendSpecialKey(key, keyCode, null);
        }

        /// <summary>Copia o quadro mais recente para a textura. Chamar na thread principal.</summary>
        public bool UpdateTexture()
        {
            lock (frameLock)
            {
                if (!hasNewFrame || Texture == null)
                {
                    return false;
                }

                hasNewFrame = false;
                if (Texture.width != readySize.x || Texture.height != readySize.y)
                {
                    Texture.Reinitialize(readySize.x, readySize.y);
                }

                Texture.LoadRawTextureData(readyPixels);
                Texture.Apply(false);
                return true;
            }
        }

        public void Dispose()
        {
            _ = ShutdownAsync(false);
        }

        /// <summary>
        /// Encerra a webview e guarda os arquivos do site para as próximas abrirem mais rápido.
        /// Nunca usar em uma sessão de aluno: o cache pode conter respostas com dados pessoais.
        /// </summary>
        public Task SaveCacheAndDisposeAsync()
        {
            return ShutdownAsync(true);
        }

        private Task ShutdownAsync(bool saveCache)
        {
            if (isDisposed)
            {
                return Task.CompletedTask;
            }

            isDisposed = true;
            bool canCloseNormally = IsAlive;
            Close();

            if (!canCloseNormally)
            {
                lifetime.Cancel();
            }

            if (Texture != null)
            {
                UnityEngine.Object.Destroy(Texture);
            }

            return Task.Run(async () =>
            {
                if (canCloseNormally)
                {
                    await RequestBrowserCloseAsync();
                    process.WaitForExit(CloseTimeoutMs);
                }

                // Se o Edge não fechou sozinho, descartar o job encerra o processo e os filhos.
                lifetime.Cancel();
                socket?.Dispose();
                job?.Dispose();
                process?.WaitForExit(CloseTimeoutMs);
                process?.Dispose();

                if (saveCache)
                {
                    WebViewCache.SaveFrom(profilePath);
                }

                for (int attempt = 0; attempt < 10 && !DeleteFolder(profilePath); attempt++)
                {
                    await Task.Delay(300);
                }
            });
        }

        private async Task RequestBrowserCloseAsync()
        {
            byte[] payload = Encoding.ASCII.GetBytes($"{{\"id\":{int.MaxValue},\"method\":\"Browser.close\"}}");
            using (var timeout = new CancellationTokenSource(CloseTimeoutMs))
            {
                try
                {
                    await sendLock.WaitAsync(timeout.Token);
                    try
                    {
                        await socket.SendAsync(
                            new ArraySegment<byte>(payload), WebSocketMessageType.Text, true, timeout.Token);
                    }
                    finally
                    {
                        sendLock.Release();
                    }
                }
                catch (Exception)
                {
                    // Sem resposta do Edge: o encerramento forçado cuida do processo.
                }
            }
        }

        private void SendSpecialKey(string key, int keyCode, string text)
        {
            string identity = $"\"key\":\"{key}\",\"code\":\"{key}\",\"windowsVirtualKeyCode\":{keyCode}";
            string textField = text == null ? string.Empty : $",\"text\":{Quote(text)}";
            string type = text == null ? "rawKeyDown" : "keyDown";
            Post("Input.dispatchKeyEvent", $"{{\"type\":\"{type}\",{identity}{textField}}}");
            Post("Input.dispatchKeyEvent", $"{{\"type\":\"keyUp\",{identity}}}");
        }

        private static string FindEdge()
        {
            Environment.SpecialFolder[] roots =
            {
                Environment.SpecialFolder.ProgramFilesX86,
                Environment.SpecialFolder.ProgramFiles,
                Environment.SpecialFolder.LocalApplicationData
            };

            foreach (Environment.SpecialFolder root in roots)
            {
                string path = Path.Combine(Environment.GetFolderPath(root), "Microsoft", "Edge", "Application", "msedge.exe");
                if (File.Exists(path))
                {
                    return path;
                }
            }

            return null;
        }

        private async Task<string> WaitForEndpointAsync()
        {
            string portFile = Path.Combine(profilePath, "DevToolsActivePort");
            Stopwatch elapsed = Stopwatch.StartNew();

            while (elapsed.ElapsedMilliseconds < StartupTimeoutMs)
            {
                await Task.Delay(50, lifetime.Token);
                try
                {
                    string[] lines = File.Exists(portFile) ? File.ReadAllLines(portFile) : Array.Empty<string>();
                    if (lines.Length >= 2)
                    {
                        return $"ws://127.0.0.1:{lines[0].Trim()}{lines[1].Trim()}";
                    }
                }
                catch (IOException)
                {
                    // O Edge ainda está gravando o arquivo.
                }
            }

            throw new TimeoutException("O Microsoft Edge não iniciou a tempo.");
        }

        private async Task ReceiveLoopAsync()
        {
            var buffer = new byte[64 * 1024];
            using (var stream = new MemoryStream())
            {
                try
                {
                    while (!lifetime.IsCancellationRequested)
                    {
                        stream.SetLength(0);
                        WebSocketReceiveResult received;
                        do
                        {
                            received = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), lifetime.Token);
                            stream.Write(buffer, 0, received.Count);
                        }
                        while (!received.EndOfMessage);

                        if (received.MessageType == WebSocketMessageType.Close)
                        {
                            break;
                        }

                        byte[] message = stream.GetBuffer();
                        int length = (int)stream.Length;
                        if (!HandleFrame(message, length))
                        {
                            HandleResponse(Encoding.UTF8.GetString(message, 0, length));
                        }
                    }
                }
                catch (Exception)
                {
                    // Conexão encerrada: IsAlive passa a ser falso e quem usa a webview decide o que fazer.
                }
            }

            Close();
        }

        private void HandleResponse(string json)
        {
            Message message = JsonUtility.FromJson<Message>(json);
            if (message.id != 0 && pending.TryRemove(message.id, out TaskCompletionSource<CommandResult> completion))
            {
                completion.TrySetResult(message.result);
            }
        }

        /// <summary>
        /// Lê o quadro direto do buffer recebido. Passar por string e JSON criaria quase 1 MB de lixo por quadro.
        /// </summary>
        private bool HandleFrame(byte[] message, int length)
        {
            if (length <= FramePrefix.Length || !message.AsSpan(0, FramePrefix.Length).SequenceEqual(FramePrefix))
            {
                return false;
            }

            int start = FramePrefix.Length;
            int end = Array.IndexOf(message, (byte)'"', start, length - start);
            if (end < 0)
            {
                return false;
            }

            // Depois da imagem restam só os metadados; o prefixo recompõe um JSON válido com eles.
            string details = "{\"params\":{\"data\":\"" + Encoding.UTF8.GetString(message, end, length - end);
            int frameSession = JsonUtility.FromJson<Message>(details).@params.sessionId;

            if (!closed &&
                Base64.DecodeFromUtf8InPlace(message.AsSpan(start, end - start), out int size) == OperationStatus.Done)
            {
                DecodeFrame(message, start, size);
            }

            // Confirmar só depois de decodificar evita acumular quadros em computadores mais lentos.
            Post("Page.screencastFrameAck", $"{{\"sessionId\":{frameSession}}}");
            return true;
        }

        private void DecodeFrame(byte[] jpeg, int offset, int count)
        {
            JpegDecoder.Decode(jpeg, offset, count, ref decodingPixels, out int width, out int height);

            lock (frameLock)
            {
                (readyPixels, decodingPixels) = (decodingPixels, readyPixels);
                readySize = new Vector2Int(width, height);
                hasNewFrame = true;
            }
        }

        private void Close()
        {
            closed = true;
            foreach (int id in pending.Keys)
            {
                if (pending.TryRemove(id, out TaskCompletionSource<CommandResult> completion))
                {
                    completion.TrySetCanceled();
                }
            }
        }

        private void Post(string method, string parameters)
        {
            // Entrada e confirmações não dependem de resposta; uma falha aqui já é refletida em IsAlive.
            SendAsync(method, parameters).ContinueWith(
                task => _ = task.Exception, TaskContinuationOptions.OnlyOnFaulted);
        }

        private async Task<CommandResult> SendAsync(string method, string parameters = "{}")
        {
            if (!IsAlive)
            {
                throw new InvalidOperationException("A webview não está ativa.");
            }

            int id = Interlocked.Increment(ref lastCommandId);
            var completion = new TaskCompletionSource<CommandResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            pending[id] = completion;

            string session = pageSession == null ? string.Empty : $",\"sessionId\":{Quote(pageSession)}";
            byte[] payload = Encoding.UTF8.GetBytes(
                $"{{\"id\":{id},\"method\":\"{method}\",\"params\":{parameters}{session}}}");

            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token))
            {
                timeout.CancelAfter(CommandTimeoutMs);
                try
                {
                    await sendLock.WaitAsync(timeout.Token);
                    try
                    {
                        await socket.SendAsync(
                            new ArraySegment<byte>(payload), WebSocketMessageType.Text, true, lifetime.Token);
                    }
                    finally
                    {
                        sendLock.Release();
                    }

                    using (timeout.Token.Register(() => completion.TrySetCanceled()))
                    {
                        return await completion.Task;
                    }
                }
                finally
                {
                    pending.TryRemove(id, out _);
                }
            }
        }

        private static bool DeleteFolder(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                {
                    Directory.Delete(path, true);
                }

                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static string Position(Vector2 position)
        {
            return $"\"x\":{Number(position.x)},\"y\":{Number(position.y)}";
        }

        private static string Number(float value)
        {
            return value.ToString("0.##", CultureInfo.InvariantCulture);
        }

        private static string Quote(string text)
        {
            var builder = new StringBuilder(text.Length + 2).Append('"');
            foreach (char character in text)
            {
                if (character == '"' || character == '\\')
                {
                    builder.Append('\\').Append(character);
                }
                else if (character < ' ')
                {
                    builder.Append("\\u").Append(((int)character).ToString("x4"));
                }
                else
                {
                    builder.Append(character);
                }
            }

            return builder.Append('"').ToString();
        }
    }
}
