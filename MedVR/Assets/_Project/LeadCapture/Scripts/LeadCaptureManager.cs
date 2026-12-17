using System;
using System.Collections;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Networking;
using UnityEngine.UI;

namespace MedTotemGames
{
    /// <summary>
    /// Painel de captura de leads: primeiro pergunta onde o aluno quer se cadastrar. Aqui, verifica a internet,
    /// abre o cadastro do site do aluno, espera a conclusão, agradece ao aluno pelo nome e volta para a tela
    /// de onde foi aberto. Pelo celular, mostra o QR code do mesmo link do cadastro.
    /// Cada abertura começa um cadastro em branco.
    /// </summary>
    public class LeadCaptureManager : MonoBehaviour
    {
        [Serializable]
        private class PageState
        {
            public bool ready;
            public bool completed;
            public string name;
            public bool editing;
        }

        [Header("Site")]
        [SerializeField] private string siteUrl = "https://aluno.medgrupo.com.br/cadastro";
        [Tooltip("Domínio liberado ao preparar o cache. Os demais, como os de métricas, ficam bloqueados.")]
        [SerializeField] private string siteDomain = "medgrupo.com.br";
        [SerializeField] private TextAsset pageScript;
        [SerializeField] private int connectionTimeout = 8;
        [SerializeField] private float pageLoadTimeout = 25f;
        [SerializeField] private float pollInterval = 0.3f;
        [Tooltip("Intervalo entre as verificações da internet enquanto o aluno preenche o cadastro.")]
        [SerializeField] private float connectionCheckInterval = 5f;
        [Tooltip("Tempo de espera pelo nome depois do cadastro. Sem o nome, a mensagem é genérica.")]
        [SerializeField] private float nameTimeout = 10f;

        // Uma falha isolada pode ser só uma oscilação da rede.
        private const int FailuresToLoseConnection = 2;

        private const string StateQuery = "window.__totem ? window.__totem.state() : ''";
        private const string ThanksMessage = "Sua jornada médica está prestes a começar.";

        [Header("Abrir e fechar")]
        [SerializeField] private PopTween panel;
        [Tooltip("Pode ser um botão da própria scene, no lugar do que vem no prefab.")]
        [SerializeField] private Button openButton;
        [SerializeField] private Button closeButton;

        [Header("Webview")]
        [SerializeField] private WebViewSurface surface;
        [SerializeField] private WebViewKeyboard keyboard;
        [Tooltip("Desligado: o totem já tem teclado próprio, virtual e físico.")]
        [SerializeField] private bool useVirtualKeyboard;
        [SerializeField] private Button restartButton;

        [Header("Escolha")]
        [SerializeField] private GameObject choicePanel;
        [SerializeField] private Button hereButton;
        [SerializeField] private Button phoneButton;

        [Header("QR code")]
        [SerializeField] private GameObject qrPanel;
        [SerializeField] private RawImage qrImage;
        [SerializeField] private Button qrHereButton;
        [SerializeField] private Button qrBackButton;

        [Header("Carregando")]
        [SerializeField] private GameObject loadingPanel;

        [Header("Erro")]
        [SerializeField] private GameObject errorPanel;
        [SerializeField] private TextMeshProUGUI errorTitle;
        [SerializeField] private TextMeshProUGUI errorMessage;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button errorCloseButton;

        [Header("Agradecimento")]
        [SerializeField] private GameObject thanksPanel;
        [SerializeField] private TextMeshProUGUI thanksText;
        [SerializeField] private Button thanksButton;
        [SerializeField] private float thanksDuration = 5f;

#if UNITY_EDITOR
        /// <summary>Erro escolhido no menu Tools/Simular erro no cadastro, só para testes no Editor.</summary>
        public const string SimulatedErrorKey = "LeadCapture.SimulatedError";
#endif

        private static bool isCacheReady;

        private EdgeWebView webView;
        private Task webViewStart;
        private EdgeWebView cacheWebView;
        private Coroutine preparation;
        private Coroutine flow;
        private Coroutine connectionMonitor;
        private LeadCaptureError connectionError;
        private string connectionDetail;
        private LeadCaptureError currentError;
        private bool isConnectionLost;
        private Texture2D qrTexture;

        private void Awake()
        {
            openButton.onClick.AddListener(Open);
            closeButton.onClick.AddListener(Close);
            errorCloseButton.onClick.AddListener(Close);
            thanksButton.onClick.AddListener(Close);
            retryButton.onClick.AddListener(Retry);
            restartButton.onClick.AddListener(Restart);
            hereButton.onClick.AddListener(SignUpHere);
            phoneButton.onClick.AddListener(ShowQrCode);
            qrHereButton.onClick.AddListener(SignUpHere);
            qrBackButton.onClick.AddListener(ShowChoice);
            keyboard.TextPressed += OnKeyboardText;
            keyboard.BackspacePressed += OnKeyboardBackspace;
            keyboard.DonePressed += OnKeyboardDone;
            panel.gameObject.SetActive(false);
        }

        private void Start()
        {
            preparation = StartCoroutine(Prepare());
        }

        private void Update()
        {
            if (webView == null || !CanType || Keyboard.current == null)
            {
                return;
            }

            // Estas teclas não geram texto e por isso não chegam por onTextInput.
            SendIfPressed(Key.LeftArrow, "ArrowLeft", 37);
            SendIfPressed(Key.UpArrow, "ArrowUp", 38);
            SendIfPressed(Key.RightArrow, "ArrowRight", 39);
            SendIfPressed(Key.DownArrow, "ArrowDown", 40);
            SendIfPressed(Key.Home, "Home", 36);
            SendIfPressed(Key.End, "End", 35);
            SendIfPressed(Key.Delete, "Delete", 46);
        }

        private void OnEnable()
        {
            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput += OnPhysicalKey;
            }
        }

        private void OnDisable()
        {
            if (Keyboard.current != null)
            {
                Keyboard.current.onTextInput -= OnPhysicalKey;
            }
        }

        private void OnDestroy()
        {
            keyboard.TextPressed -= OnKeyboardText;
            keyboard.BackspacePressed -= OnKeyboardBackspace;
            keyboard.DonePressed -= OnKeyboardDone;
            StopPreparation();
            CloseWebView();
            if (qrTexture != null)
            {
                Destroy(qrTexture);
            }
        }

        public void Open()
        {
            // O painel ainda está na animação de fechar.
            if (panel.gameObject.activeSelf)
            {
                return;
            }

            StopPreparation();
            LeadSession.Clear();
            PlacePivotOnOpenButton();
            panel.gameObject.SetActive(true);
            ShowChoice();
        }

        private void ShowChoice()
        {
            StopFlowCoroutines();
            SetKeyboard(false);
            ShowOnly(choicePanel);
        }

        private void SignUpHere()
        {
            StopFlowCoroutines();
            flow = StartCoroutine(Run());
        }

        /// <summary>O celular abre o mesmo link do cadastro, e o totem fica livre para o próximo aluno.</summary>
        private void ShowQrCode()
        {
            qrTexture = QrCodeTexture.Create(siteUrl, qrTexture);
            qrImage.texture = qrTexture;
            ShowOnly(qrPanel);
        }

        public void Close()
        {
            StopFlowCoroutines();
            panel.Hide(() =>
            {
                CloseWebView();
                preparation = StartCoroutine(Prepare());
            });
        }

        /// <summary>O painel cresce a partir do botão e encolhe de volta para ele.</summary>
        private void PlacePivotOnOpenButton()
        {
            var button = (RectTransform)openButton.transform;
            var parent = (RectTransform)panel.transform.parent;
            Vector2 center = parent.InverseTransformPoint(button.TransformPoint(button.rect.center));
            ((RectTransform)panel.transform).pivot = Rect.PointToNormalized(parent.rect, center);
        }

        /// <summary>
        /// Deixa pronto, com a tela parada, o que faria o aluno esperar: os arquivos do site em cache e o Edge aberto.
        /// </summary>
        private IEnumerator Prepare()
        {
            // Espera o Canvas calcular o tamanho da área da webview.
            yield return null;

            if (!isCacheReady)
            {
                yield return WarmCache();
            }

            StartWebView();
        }

        private IEnumerator WarmCache()
        {
            cacheWebView = new EdgeWebView();

            // Só o domínio do site responde, para este acesso não contar como visita nas métricas do cliente.
            string onlySite = $"--host-resolver-rules=\"MAP * ~NOTFOUND , EXCLUDE *.{siteDomain}\"";
            Task start = cacheWebView.StartAsync(surface.CssSize, surface.PixelRatio, pageScript.text, onlySite);
            yield return new WaitUntil(() => start.IsCompleted);

            bool isLoaded = false;
            if (start.Status == TaskStatus.RanToCompletion)
            {
                Task<string> navigation = cacheWebView.NavigateAsync(siteUrl);
                yield return new WaitUntil(() => navigation.IsCompleted);

                float deadline = Time.realtimeSinceStartup + pageLoadTimeout;
                var wait = new WaitForSecondsRealtime(pollInterval);
                while (!isLoaded && cacheWebView.IsAlive && Time.realtimeSinceStartup < deadline)
                {
                    Task<string> query = cacheWebView.EvaluateAsync(StateQuery);
                    yield return new WaitUntil(() => query.IsCompleted);
                    isLoaded = ParseState(query).ready;
                    yield return wait;
                }
            }

            EdgeWebView finished = cacheWebView;
            cacheWebView = null;
            if (isLoaded)
            {
                Task save = finished.SaveCacheAndDisposeAsync();
                yield return new WaitUntil(() => save.IsCompleted);
                isCacheReady = true;
            }
            else
            {
                // Sem internet, por exemplo. O cadastro funciona sem o cache; tenta de novo na próxima vez.
                finished.Dispose();
            }
        }

        private void StopPreparation()
        {
            if (preparation != null)
            {
                StopCoroutine(preparation);
                preparation = null;
            }

            cacheWebView?.Dispose();
            cacheWebView = null;
        }

        private void StartWebView()
        {
            webView = new EdgeWebView();
            webViewStart = webView.StartAsync(surface.CssSize, surface.PixelRatio, pageScript.text);
        }

        private void Restart()
        {
            StopFlow();
            flow = StartCoroutine(Run());
        }

        private void Retry()
        {
            // Se só a internet caiu, a página continua aberta com o que o aluno já preencheu.
            if (currentError == LeadCaptureError.ConnectionLost && webView != null && webView.IsAlive)
            {
                flow = StartCoroutine(Resume());
                return;
            }

            Restart();
        }

        private void StopFlow()
        {
            StopFlowCoroutines();
            CloseWebView();
        }

        private void StopFlowCoroutines()
        {
            StopConnectionMonitor();
            currentError = LeadCaptureError.None;

            if (flow != null)
            {
                StopCoroutine(flow);
                flow = null;
            }
        }

        private IEnumerator Run()
        {
            ShowOnly(loadingPanel);
            SetKeyboard(false);

            // Espera o Canvas calcular o tamanho da área da webview.
            yield return null;

            // Normalmente o Edge já está aberto. Se não estiver, inicia enquanto a conexão é verificada.
            if (webView != null && webViewStart.IsCompleted && !webView.IsAlive)
            {
                CloseWebView();
            }

            if (webView == null)
            {
                StartWebView();
            }

            Task start = webViewStart;

            yield return CheckConnection(false);
            if (connectionError != LeadCaptureError.None)
            {
                ShowError(connectionError, connectionDetail);
                yield break;
            }

            yield return new WaitUntil(() => start.IsCompleted);
            if (start.Status != TaskStatus.RanToCompletion || IsSimulated(LeadCaptureError.WebViewFailed))
            {
                ShowError(LeadCaptureError.WebViewFailed, DescribeFailure(start));
                yield break;
            }

            surface.Attach(webView);

            Task<string> navigation = webView.NavigateAsync(siteUrl);
            yield return new WaitUntil(() => navigation.IsCompleted);
            if (navigation.Status != TaskStatus.RanToCompletion)
            {
                ShowError(LeadCaptureError.WebViewFailed, DescribeFailure(navigation));
                yield break;
            }

            if (navigation.Result != null)
            {
                bool timedOut = navigation.Result.Contains("TIMED_OUT");
                ShowError(timedOut ? LeadCaptureError.Timeout : LeadCaptureError.NoInternet, navigation.Result);
                yield break;
            }

            yield return WatchPage();
        }

        private IEnumerator Resume()
        {
            ShowOnly(loadingPanel);
            yield return CheckConnection(true);

            if (connectionError == LeadCaptureError.NoInternet || connectionError == LeadCaptureError.Timeout)
            {
                ShowError(LeadCaptureError.ConnectionLost, connectionDetail);
                yield break;
            }

            yield return WatchPage();
        }

        /// <summary>Verifica se o site responde e guarda o resultado em connectionError.</summary>
        private IEnumerator CheckConnection(bool isPageOpen)
        {
            using (UnityWebRequest request = UnityWebRequest.Head(siteUrl))
            {
                request.timeout = connectionTimeout;
                yield return request.SendWebRequest();
                connectionDetail = request.error;

                if (IsSimulated(LeadCaptureError.NoInternet) ||
                    (isPageOpen && IsSimulated(LeadCaptureError.ConnectionLost)))
                {
                    connectionError = LeadCaptureError.NoInternet;
                }
                else if (IsSimulated(LeadCaptureError.SiteUnavailable))
                {
                    connectionError = LeadCaptureError.SiteUnavailable;
                }
                else if (request.result == UnityWebRequest.Result.Success)
                {
                    connectionError = LeadCaptureError.None;
                }
                else if (request.result == UnityWebRequest.Result.ProtocolError)
                {
                    connectionError = LeadCaptureError.SiteUnavailable;
                }
                else
                {
                    bool timedOut = request.error != null && request.error.Contains("timeout");
                    connectionError = timedOut ? LeadCaptureError.Timeout : LeadCaptureError.NoInternet;
                }
            }
        }

        private IEnumerator MonitorConnection()
        {
            int failures = 0;
            while (failures < FailuresToLoseConnection)
            {
                yield return new WaitForSecondsRealtime(connectionCheckInterval);
                yield return CheckConnection(true);

                // Se o site respondeu, mesmo com erro, a internet está funcionando.
                bool failed = connectionError == LeadCaptureError.NoInternet || connectionError == LeadCaptureError.Timeout;
                failures = failed ? failures + 1 : 0;
            }

            isConnectionLost = true;
        }

        private void StopConnectionMonitor()
        {
            if (connectionMonitor != null)
            {
                StopCoroutine(connectionMonitor);
                connectionMonitor = null;
            }

            isConnectionLost = false;
        }

        private IEnumerator WatchPage()
        {
            bool isPageVisible = false;
            float loadDeadline = Time.realtimeSinceStartup + pageLoadTimeout;
            float nameDeadline = 0f;
            var wait = new WaitForSecondsRealtime(pollInterval);

            StopConnectionMonitor();
            connectionMonitor = StartCoroutine(MonitorConnection());

            while (true)
            {
                Task<string> query = webView.EvaluateAsync(StateQuery);
                yield return new WaitUntil(() => query.IsCompleted);

                if (!webView.IsAlive)
                {
                    ShowError(LeadCaptureError.WebViewFailed, "a webview foi encerrada.");
                    yield break;
                }

                // Durante a troca de página a consulta pode falhar; a próxima tentativa resolve.
                PageState state = ParseState(query);

                if (IsSimulated(LeadCaptureError.Timeout) && !isPageVisible)
                {
                    ShowError(LeadCaptureError.Timeout);
                    yield break;
                }

                if (!isPageVisible && state.ready && !state.completed)
                {
                    isPageVisible = true;
                    ShowOnly(null);
                }

                if (!isPageVisible && !state.completed && Time.realtimeSinceStartup > loadDeadline)
                {
                    ShowError(LeadCaptureError.Timeout);
                    yield break;
                }

                // Com o cadastro concluído, a queda da internet não importa mais: segue para o agradecimento.
                if (isConnectionLost && !state.completed)
                {
                    ShowError(isPageVisible ? LeadCaptureError.ConnectionLost : LeadCaptureError.NoInternet, connectionDetail);
                    yield break;
                }

                if (!state.completed)
                {
                    nameDeadline = 0f;
                }
                else if (nameDeadline <= 0f)
                {
                    nameDeadline = Time.realtimeSinceStartup + nameTimeout;

                    // Cobre a webview enquanto espera o nome: a área do aluno não deve aparecer.
                    isPageVisible = false;
                    ShowOnly(loadingPanel);
                }

                if (state.completed && (!string.IsNullOrEmpty(state.name) || Time.realtimeSinceStartup > nameDeadline))
                {
                    yield return ShowThanks(state.name);
                    yield break;
                }

                if (useVirtualKeyboard && isPageVisible && state.ready &&
                    state.editing != keyboard.gameObject.activeSelf)
                {
                    SetKeyboard(state.editing);
                    yield return ResizeWebView();
                }

                yield return wait;
            }
        }

        private static PageState ParseState(Task<string> query)
        {
            bool hasState = query.Status == TaskStatus.RanToCompletion && !string.IsNullOrEmpty(query.Result);
            return hasState ? JsonUtility.FromJson<PageState>(query.Result) : new PageState();
        }

        private IEnumerator ShowThanks(string studentName)
        {
            StopConnectionMonitor();
            LeadSession.SetStudent(studentName);
            SetKeyboard(false);

            // O nome vem do site: noparse impede que seja interpretado como marcação do TextMesh Pro.
            thanksText.text = LeadSession.HasStudent
                ? $"Parabéns, <color=#D9EA19><noparse>{LeadSession.StudentName}</noparse></color>!\n{ThanksMessage}"
                : $"Parabéns!\n{ThanksMessage}";
            ShowOnly(thanksPanel);

            // Encerra aqui para que a conta do aluno não continue aberta atrás do pop-up.
            CloseWebView();

            yield return new WaitForSecondsRealtime(thanksDuration);
            Close();
        }

        private IEnumerator ResizeWebView()
        {
            Canvas.ForceUpdateCanvases();
            Task resize = webView.ResizeAsync(surface.CssSize);
            yield return new WaitUntil(() => resize.IsCompleted);

            Task reveal = webView.EvaluateAsync("window.__totem && window.__totem.reveal()");
            yield return new WaitUntil(() => reveal.IsCompleted);
        }

        private void SetKeyboard(bool visible)
        {
            if (visible)
            {
                keyboard.Show();
            }
            else
            {
                keyboard.Hide();
            }

            var area = (RectTransform)surface.transform;
            float bottom = visible ? ((RectTransform)keyboard.transform).rect.height : 0f;
            area.offsetMin = new Vector2(area.offsetMin.x, bottom);
        }

        private void ShowOnly(GameObject overlay)
        {
            choicePanel.SetActive(overlay == choicePanel);
            qrPanel.SetActive(overlay == qrPanel);
            loadingPanel.SetActive(overlay == loadingPanel);
            errorPanel.SetActive(overlay == errorPanel);
            thanksPanel.SetActive(overlay == thanksPanel);
            restartButton.gameObject.SetActive(overlay == null);
            closeButton.gameObject.SetActive(overlay == null || overlay == loadingPanel ||
                                             overlay == choicePanel || overlay == qrPanel);
        }

        private void ShowError(LeadCaptureError error, string detail = null)
        {
            Debug.LogWarning($"[LeadCapture] {error} {detail}");
            StopConnectionMonitor();
            currentError = error;

            // Na queda da internet a página e o teclado ficam como estavam, para o aluno continuar depois.
            if (error != LeadCaptureError.ConnectionLost)
            {
                CloseWebView();
                SetKeyboard(false);
            }

            (errorTitle.text, errorMessage.text) = DescribeError(error);
            ShowOnly(errorPanel);
        }

        private static (string title, string message) DescribeError(LeadCaptureError error)
        {
            switch (error)
            {
                case LeadCaptureError.NoInternet:
                    return ("Sem internet", "Não foi possível conectar à internet.\nVerifique a conexão e tente novamente.");
                case LeadCaptureError.ConnectionLost:
                    return ("Conexão perdida", "A internet caiu durante o cadastro.\nTente novamente para continuar.");
                case LeadCaptureError.SiteUnavailable:
                    return ("Site indisponível", "O site de cadastro está fora do ar.\nTente novamente em alguns instantes.");
                case LeadCaptureError.Timeout:
                    return ("Conexão lenta", "O site demorou demais para responder.\nTente novamente.");
                default:
                    return ("Algo deu errado", "Não foi possível abrir o cadastro.\nTente novamente.");
            }
        }

        private static bool IsSimulated(LeadCaptureError error)
        {
#if UNITY_EDITOR
            return UnityEditor.SessionState.GetInt(SimulatedErrorKey, 0) == (int)error;
#else
            return false;
#endif
        }

        private static string DescribeFailure(Task task)
        {
            return task.Exception != null ? task.Exception.GetBaseException().Message : "operação cancelada.";
        }

        private void CloseWebView()
        {
            if (webView == null)
            {
                return;
            }

            if (surface != null)
            {
                surface.Attach(null);
            }

            webView.Dispose();
            webView = null;
            webViewStart = null;
        }

        // A página pode continuar aberta atrás do pop-up de erro.
        private bool CanType => panel.gameObject.activeSelf && !errorPanel.activeSelf &&
                                !choicePanel.activeSelf && !qrPanel.activeSelf;

        private void SendIfPressed(Key key, string webKey, int keyCode)
        {
            if (Keyboard.current[key].wasPressedThisFrame)
            {
                webView.SendNavigationKey(webKey, keyCode);
            }
        }

        private void OnKeyboardText(string text)
        {
            foreach (char character in text)
            {
                webView?.SendText(character.ToString());
            }
        }

        private void OnKeyboardBackspace()
        {
            webView?.SendBackspace();
        }

        private void OnKeyboardDone()
        {
            webView?.EvaluateAsync("window.__totem && window.__totem.blur()");
        }

        private void OnPhysicalKey(char character)
        {
            if (!CanType)
            {
                return;
            }

            switch (character)
            {
                case '\b':
                    webView?.SendBackspace();
                    break;
                case '\r':
                case '\n':
                    webView?.SendEnter();
                    break;
                case '\t':
                    webView?.SendTab();
                    break;
                default:
                    if (!char.IsControl(character))
                    {
                        webView?.SendText(character.ToString());
                    }
                    break;
            }
        }
    }
}
