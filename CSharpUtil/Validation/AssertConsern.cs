using System;
using System.IO;
using System.Linq;

namespace CSharpUtil.Validation
{
    public class AssertConsern
    {
        private static readonly string _prefixCaption = "Utilities - ";

        public static bool AssertArgumentIsNullorEmpty(int value, string message, string caption)
        {
            if (value <= 0)
            {
                UiNotifier.NotifyError(string.Concat(_prefixCaption, caption), message);
                return false;
            }
            return true;
        }

        public static bool AssertArgumentIsNullorEmpty(object object1, string message, string caption)
        {
            if (object1 == null)
            {
                UiNotifier.NotifyError(string.Concat(_prefixCaption, caption), message);
                return false;
            }

            if (object1 is int i && i <= 0)
            {
                UiNotifier.NotifyError(string.Concat(_prefixCaption, caption), message);
                return false;
            }

            if (object1 is long l && l <= 0)
            {
                UiNotifier.NotifyError(string.Concat(_prefixCaption, caption), message);
                return false;
            }

            if (object1 is short s && s <= 0)
            {
                UiNotifier.NotifyError(string.Concat(_prefixCaption, caption), message);
                return false;
            }

            if (string.IsNullOrWhiteSpace(object1.ToString()))
            {
                UiNotifier.NotifyError(string.Concat(_prefixCaption, caption), message);
                return false;
            }

            return true;
        }

        public static bool AssertArgumentIsNullorEmpty(object[] object1, string message, string caption)
        {
            if (object1 == null ||
                object1.Length == 0 ||
                !object1.Any(item => item != null && !string.IsNullOrWhiteSpace(item.ToString())))
            {
                UiNotifier.NotifyError(string.Concat(_prefixCaption, caption), message);
                return false;
            }

            return true;
        }

        public static bool AssertArgumentValidateFileName(ref string fileName, string prefix, string extension, string message,
            string caption)
        {
            string fullCaption = string.Concat(_prefixCaption, caption);

            if (string.IsNullOrWhiteSpace(fileName))
            {
                UiNotifier.NotifyError(fullCaption, message);
                return false;
            }

            string trimmed = fileName.Trim();
            if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
            {
                UiNotifier.NotifyError(fullCaption, message);
                return false;
            }

            try
            {
                bool endsWithSeparator = trimmed.EndsWith("\\", StringComparison.Ordinal) ||
                                         trimmed.EndsWith("/", StringComparison.Ordinal);

                if (endsWithSeparator || !Path.HasExtension(trimmed))
                {
                    string safePrefix = string.IsNullOrWhiteSpace(prefix) ? "Arquivo" : prefix.Trim();
                    string safeExt = extension ?? string.Empty;
                    string generatedName = string.Concat(safePrefix, "-", DateTime.Now.ToString("yyyyMMdd-HHmmss-fff"), safeExt);

                    if (generatedName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    {
                        UiNotifier.NotifyError(fullCaption, message);
                        return false;
                    }

                    string normalizedDir = trimmed;
                    if (!(normalizedDir.Length == 3 && normalizedDir[1] == ':' && (normalizedDir[2] == '\\' || normalizedDir[2] == '/')) &&
                        !(normalizedDir.Length == 1 && (normalizedDir[0] == '\\' || normalizedDir[0] == '/')))
                    {
                        normalizedDir = normalizedDir.TrimEnd('\\', '/');
                    }

                    trimmed = string.IsNullOrEmpty(normalizedDir)
                        ? generatedName
                        : Path.Combine(normalizedDir, generatedName);
                }

                string finalFileName = Path.GetFileName(trimmed);
                if (string.IsNullOrWhiteSpace(finalFileName) ||
                    finalFileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    UiNotifier.NotifyError(fullCaption, message);
                    return false;
                }

                string directoryName = Path.GetDirectoryName(trimmed);
                if (!string.IsNullOrWhiteSpace(directoryName) && !Directory.Exists(directoryName))
                {
                    Directory.CreateDirectory(directoryName);
                }

                fileName = trimmed;
                return true;
            }
            catch (Exception ex)
            {
                UiNotifier.NotifyError(fullCaption, string.IsNullOrWhiteSpace(message) ? ex.Message : $"{message} ({ex.Message})");
                return false;
            }
        }
    }
}
