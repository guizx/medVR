using System;
using System.IO;

namespace MedTotemGames
{
    /// <summary>
    /// Arquivos do site já baixados, usados como modelo. Cada webview recebe uma cópia descartável,
    /// de modo que nada do que um aluno acessa volta para o modelo.
    /// </summary>
    public static class WebViewCache
    {
        private static readonly string[] Folders = { "Cache", "Code Cache" };
        private static readonly object Gate = new object();

        private static string Root => Path.Combine(Path.GetTempPath(), "MedGamesTotemWebViewCache");

        public static void CopyTo(string profilePath)
        {
            lock (Gate)
            {
                TryCopy(Root, Path.Combine(profilePath, "Default"));
            }
        }

        public static void SaveFrom(string profilePath)
        {
            lock (Gate)
            {
                string incoming = Root + ".new";
                try
                {
                    Delete(incoming);
                    if (TryCopy(Path.Combine(profilePath, "Default"), incoming))
                    {
                        Delete(Root);
                        Directory.Move(incoming, Root);
                    }
                }
                catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
                {
                    // Mantém o modelo anterior, ou nenhum: o site só demora mais para abrir.
                }
            }
        }

        private static bool TryCopy(string source, string destination)
        {
            try
            {
                foreach (string folder in Folders)
                {
                    string from = Path.Combine(source, folder);
                    if (Directory.Exists(from))
                    {
                        CopyFolder(from, Path.Combine(destination, folder));
                    }
                }

                return Directory.Exists(destination);
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static void CopyFolder(string source, string destination)
        {
            Directory.CreateDirectory(destination);
            foreach (string file in Directory.GetFiles(source))
            {
                File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            }

            foreach (string folder in Directory.GetDirectories(source))
            {
                CopyFolder(folder, Path.Combine(destination, Path.GetFileName(folder)));
            }
        }

        private static void Delete(string folder)
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }
}
