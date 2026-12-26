using CSharpUtil.Services;
using System;
using System.Windows.Forms;

namespace CSharpUtil.Validation
{
    public static class UiNotifier
    {
        private static volatile bool _modoSilencioso = false;
        private static readonly object _errorLock = new object();
        private static string _ultimoErroGeral = string.Empty;

        public static bool ModoSilencioso
        {
            get => _modoSilencioso;
            set => _modoSilencioso = value;
        }

        public static string UltimoErro
        {
            get
            {
                lock (_errorLock)
                {
                    return _ultimoErroGeral ?? string.Empty;
                }
            }
        }

        public static void SetError(string message)
        {
            lock (_errorLock)
            {
                _ultimoErroGeral = message ?? string.Empty;
            }
        }

        public static void ClearError()
        {
            lock (_errorLock)
            {
                _ultimoErroGeral = string.Empty;
            }
        }

        public static void RecordError(string message, Exception ex = null)
        {
            string safeMessage = message ?? string.Empty;
            SetError(safeMessage);
            LogService.Add(ex != null ? $"{safeMessage} | {ex}" : safeMessage);
        }

        public static void NotifyError(string caption, string message, MessageBoxIcon icon = MessageBoxIcon.Information)
        {
            string safeMessage = message ?? string.Empty;
            string safeCaption = string.IsNullOrWhiteSpace(caption) ? "CSharpUtil" : caption;

            SetError(safeMessage);
            LogService.Add($"[{safeCaption}] {safeMessage}");

            if (!_modoSilencioso)
            {
                MessageBox.Show(safeMessage, safeCaption, MessageBoxButtons.OK, icon);
            }
        }
    }
}
