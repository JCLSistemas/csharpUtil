using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;

namespace CSharpUtil.Services
{
    public static class LogService
    {
        private const int RetentionDays = 30;
        private static readonly object _logLock = new object();
        private static DateTime _ultimaLimpezaUtc = DateTime.MinValue;

        private static IEnumerable<string> GetCandidateBaseDirectories()
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string assemblyDir = null;
            try
            {
                string location = Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrWhiteSpace(location))
                {
                    assemblyDir = Path.GetDirectoryName(location);
                }
            }
            catch
            {
            }

            if (!string.IsNullOrWhiteSpace(assemblyDir) && seen.Add(assemblyDir))
                yield return assemblyDir;

            string baseDir = null;
            try
            {
                baseDir = AppDomain.CurrentDomain.BaseDirectory;
            }
            catch
            {
            }

            if (!string.IsNullOrWhiteSpace(baseDir) && seen.Add(baseDir))
                yield return baseDir;

            string localAppDataDir = null;
            try
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrWhiteSpace(localAppData))
                {
                    localAppDataDir = Path.Combine(localAppData, "Fewwords", "CSharpUtil");
                }
            }
            catch
            {
            }

            if (!string.IsNullOrWhiteSpace(localAppDataDir) && seen.Add(localAppDataDir))
                yield return localAppDataDir;
        }

        private static bool TryAppendLine(string directoryPath, string fileName, string line)
        {
            try
            {
                if (!Directory.Exists(directoryPath))
                {
                    Directory.CreateDirectory(directoryPath);
                }

                string fullPath = Path.Combine(directoryPath, fileName);
                using (var sw = new StreamWriter(fullPath, true, Encoding.UTF8))
                {
                    sw.WriteLine(line);
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static void CleanupOldLogsIfDue(string logPath)
        {
            DateTime nowUtc = DateTime.UtcNow;
            if (nowUtc - _ultimaLimpezaUtc < TimeSpan.FromHours(24))
                return;

            _ultimaLimpezaUtc = nowUtc;
            CleanupOldLogs(logPath, RetentionDays);
        }

        internal static void CleanupOldLogs(string logPath, int retentionDays = RetentionDays)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(logPath) || !Directory.Exists(logPath))
                    return;

                DateTime cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);
                foreach (string file in Directory.EnumerateFiles(logPath, "*.log", SearchOption.TopDirectoryOnly))
                {
                    try
                    {
                        if (File.GetLastWriteTimeUtc(file) < cutoffUtc)
                        {
                            File.Delete(file);
                        }
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        public static void Add(string _errorMessage)
        {
            try
            {
                string logEntry = string.Format("{0:yyyy-MM-dd HH:mm:ss.fff} {1}", DateTime.Now, _errorMessage ?? string.Empty);

                lock (_logLock)
                {
                    foreach (string baseDir in GetCandidateBaseDirectories())
                    {
                        if (TryAppendLine(baseDir, "CsharpDLL.log", logEntry))
                            break;
                    }
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Grava log em subpasta \Log na mesma pasta da DLL (com fallbacks seguros)
        /// </summary>
        /// <param name="message">Mensagem a ser gravada</param>
        /// <param name="prefix">Prefixo do arquivo (ex: VivaMoto, API, Debug)</param>
        public static void AddToSubfolder(string message, string prefix = "Log")
        {
            try
            {
                string safePrefix = string.IsNullOrWhiteSpace(prefix) ? "Log" : prefix.Trim();
                string nameFile = string.Format("{0:yyyy-MM-dd}_{1}.log", DateTime.Now, safePrefix);
                string logEntry = string.Format("[{0:yyyy-MM-dd HH:mm:ss.fff}] {1}", DateTime.Now, message ?? string.Empty);

                lock (_logLock)
                {
                    foreach (string baseDir in GetCandidateBaseDirectories())
                    {
                        string logPath = Path.Combine(baseDir, "Log");
                        if (TryAppendLine(logPath, nameFile, logEntry))
                        {
                            CleanupOldLogsIfDue(logPath);
                            break;
                        }
                    }
                }
            }
            catch
            {
            }
        }

        /// <summary>
        /// Grava log detalhado de requisição HTTP em subpasta \Log
        /// </summary>
        public static void LogHttpRequest(string method, string url, string requestHeaders, string requestBody, string responseStatus, string responseHeaders, string responseBody)
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("========== HTTP REQUEST ==========");
                sb.AppendLine(string.Format("{0} {1}", method, url));
                sb.AppendLine("--- Request Headers ---");
                sb.AppendLine(requestHeaders);
                sb.AppendLine("--- Request Body ---");
                sb.AppendLine(requestBody);
                sb.AppendLine("--- Response Status ---");
                sb.AppendLine(responseStatus);
                sb.AppendLine("--- Response Headers ---");
                sb.AppendLine(responseHeaders);
                sb.AppendLine("--- Response Body ---");
                sb.AppendLine(responseBody);
                sb.AppendLine("==================================");
                sb.AppendLine("");

                AddToSubfolder(sb.ToString(), "VivaMoto_HTTP");
            }
            catch
            {
            }
        }
    }
}
