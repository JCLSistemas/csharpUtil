using CSharpUtil.Validation;
using System;
using System.Linq;

namespace CSharpUtil.Services
{
    public static class ViaCep
    {
        private static bool IsTwoLetters(string value)
        {
            if (string.IsNullOrEmpty(value) || value.Length != 2)
                return false;

            return value.All(c => (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'));
        }

        public static string GetAddressbyCep(string cep)
        {
            try
            {
                string digits = new string((cep ?? string.Empty).Where(char.IsDigit).ToArray());
                if (digits.Length != 8)
                {
                    UiNotifier.RecordError($"ViaCep.GetAddressbyCep: CEP inválido '{cep}'.");
                    return string.Empty;
                }

                string url = $"https://viacep.com.br/ws/{digits}/xml/";
                if (!HttpClientFactory.GetStringWithRetry(url, $"ViaCep.GetAddressbyCep({digits})", out string body, out _, out _))
                {
                    return string.Empty;
                }

                return body ?? string.Empty;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"ViaCep.GetAddressbyCep erro: {ex.Message}", ex);
                return string.Empty;
            }
        }

        public static string GetCepByAddress(string uf, string cidade, string endereco)
        {
            try
            {
                string safeUf = (uf ?? string.Empty).Trim();
                string safeCidade = (cidade ?? string.Empty).Trim();
                string safeEndereco = (endereco ?? string.Empty).Trim();

                if (!IsTwoLetters(safeUf))
                {
                    UiNotifier.RecordError($"ViaCep.GetCepByAddress: UF inválida '{safeUf}'. Informe exatamente 2 letras.");
                    return string.Empty;
                }

                if (safeCidade.Length < 3 || safeEndereco.Length < 3)
                {
                    UiNotifier.RecordError("ViaCep.GetCepByAddress: cidade e endereço devem ter ao menos 3 caracteres.");
                    return string.Empty;
                }

                string url = $"https://viacep.com.br/ws/{Uri.EscapeDataString(safeUf.ToUpperInvariant())}/{Uri.EscapeDataString(safeCidade)}/{Uri.EscapeDataString(safeEndereco)}/xml/";
                if (!HttpClientFactory.GetStringWithRetry(url, $"ViaCep.GetCepByAddress({safeUf.ToUpperInvariant()}/{safeCidade})", out string body, out _, out _))
                {
                    return string.Empty;
                }

                return body ?? string.Empty;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"ViaCep.GetCepByAddress erro: {ex.Message}", ex);
                return string.Empty;
            }
        }
    }
}
