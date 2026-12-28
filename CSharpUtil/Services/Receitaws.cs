using CSharpUtil.Validation;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Linq;

namespace CSharpUtil.Services
{
    public static class ReceitaWS
    {
        internal static bool IsValidCnpj(string cnpjDigits)
        {
            if (string.IsNullOrEmpty(cnpjDigits) || cnpjDigits.Length != 14)
                return false;

            if (!cnpjDigits.All(char.IsDigit))
                return false;

            // Rejeita sequências com todos os dígitos iguais (ex.: 11111111111111)
            if (cnpjDigits.Distinct().Count() == 1)
                return false;

            int[] weights1 = { 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
            int sum1 = 0;
            for (int i = 0; i < 12; i++)
            {
                sum1 += (cnpjDigits[i] - '0') * weights1[i];
            }
            int remainder1 = sum1 % 11;
            int digit1 = remainder1 < 2 ? 0 : 11 - remainder1;
            if ((cnpjDigits[12] - '0') != digit1)
                return false;

            int[] weights2 = { 6, 5, 4, 3, 2, 9, 8, 7, 6, 5, 4, 3, 2 };
            int sum2 = 0;
            for (int i = 0; i < 13; i++)
            {
                sum2 += (cnpjDigits[i] - '0') * weights2[i];
            }
            int remainder2 = sum2 % 11;
            int digit2 = remainder2 < 2 ? 0 : 11 - remainder2;
            return (cnpjDigits[13] - '0') == digit2;
        }

        internal static bool TryConsultarCNPJ(string cnpjDigits, out string xml, out string error)
        {
            xml = string.Empty;
            error = string.Empty;

            try
            {
                string urlAPI = $"https://www.receitaws.com.br/v1/cnpj/{cnpjDigits}";
                if (!HttpClientFactory.GetStringWithRetry(
                    urlAPI,
                    $"ReceitaWS.ConsultarCNPJ({cnpjDigits})",
                    null,
                    false,
                    out string jsonoutput,
                    out _,
                    out string httpError))
                {
                    error = httpError;
                    return false;
                }

                if (string.IsNullOrWhiteSpace(jsonoutput))
                {
                    error = $"Resposta vazia para CNPJ {cnpjDigits}.";
                    return false;
                }

                var parsed = JObject.Parse(jsonoutput);
                var status = parsed["status"]?.ToString();
                if (string.Equals(status, "ERROR", StringComparison.OrdinalIgnoreCase))
                {
                    var errMsg = parsed["message"]?.ToString() ?? "Erro retornado pela ReceitaWS.";
                    error = $"status ERROR para CNPJ {cnpjDigits}: {errMsg}";
                    return false;
                }

                var xmldoc = JsonConvert.DeserializeXmlNode(jsonoutput, "root");
                xml = xmldoc?.InnerXml ?? string.Empty;
                if (string.IsNullOrEmpty(xml))
                {
                    error = $"Falha ao converter resposta JSON para XML para CNPJ {cnpjDigits}.";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static string ConsultarCNPJ(string _CNPJ)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(_CNPJ))
                {
                    UiNotifier.RecordError("ReceitaWS.ConsultarCNPJ: CNPJ nulo ou vazio.");
                    return string.Empty;
                }

                string CNPJ = new string(_CNPJ.Where(char.IsDigit).ToArray());
                if (!IsValidCnpj(CNPJ))
                {
                    UiNotifier.RecordError($"Número do CNPJ inválido: {CNPJ}");
                    return string.Empty;
                }

                if (!TryConsultarCNPJ(CNPJ, out string xml, out string error))
                {
                    UiNotifier.RecordError($"ReceitaWS.ConsultarCNPJ {error}");
                    return string.Empty;
                }

                return xml;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"ReceitaWS.ConsultarCNPJ erro: {ex.Message}", ex);
                return string.Empty;
            }
        }
    }
}
