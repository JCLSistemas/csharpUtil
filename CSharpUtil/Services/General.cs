using System;
using System.Reflection;
using System.Text;

namespace CSharpUtil.Services
{
    public static class General
    {
        private static readonly Encoding Windows1252 = Encoding.GetEncoding(1252);

        //NewGuid
        public static string NewGuid()
        {
            try
            {
                return Guid.NewGuid().ToString();
            }
            catch (Exception ex)
            {
                LogService.Add(ex.Message);
            }

            return "";
        }

        /// <summary>
        /// Interpreta bytes Windows-1252 como UTF-8.
        /// Direção preservada por compatibilidade com src/005/FEWLI037.clw (fUTF8ToText -> TextToUTF8).
        /// </summary>
        public static string TextToUtf8(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            try
            {
                var bytes = Windows1252.GetBytes(text);
                return Encoding.UTF8.GetString(bytes);
            }
            catch (Exception ex)
            {
                LogService.Add(ex.Message);
                return string.Empty;
            }
        }

        /// <summary>
        /// Codifica texto em UTF-8 e representa os bytes resultantes em Windows-1252.
        /// Direção preservada por compatibilidade com src/005/FEWLI038.clw (fTextToUTF8 -> UTF8ToText).
        /// </summary>
        public static string Utf8ToText(string text)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            try
            {
                var bytes = Encoding.UTF8.GetBytes(text);
                return Windows1252.GetString(bytes);
            }
            catch (Exception ex)
            {
                LogService.Add(ex.Message);
                return string.Empty;
            }
        }

        /// <summary>
        /// Retorna a versão atual da DLL.
        /// </summary>
        public static string ObterVersaoDLL()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var version = assembly.GetName().Version;
                return version.ToString();
            }
            catch (Exception ex)
            {
                LogService.Add(ex.Message);
                return "Versão: desconhecida";
            }
        }

        /// <summary>
        /// Retorna informações detalhadas da versão da DLL.
        /// </summary>
        public static string ObterInfoVersao()
        {
            try
            {
                var assembly = Assembly.GetExecutingAssembly();
                var version = assembly.GetName().Version;
                var arch = Environment.Is64BitProcess ? "x64" : "x86";

                // Calcula a data aproximada do build baseada no Build number (dias desde 01/01/2000)
                var buildDate = new DateTime(2000, 1, 1)
                    .AddDays(version.Build)
                    .AddSeconds(version.Revision * 2);

                return string.Format(
                    "Versão: {0} | Build: {1:dd/MM/yyyy HH:mm} | Arch: {2} | .NET: {3}",
                    version.ToString(),
                    buildDate,
                    arch,
                    Environment.Version
                );
            }
            catch (Exception ex)
            {
                LogService.Add(ex.Message);
                return "Versão: desconhecida";
            }
        }
    }
}
