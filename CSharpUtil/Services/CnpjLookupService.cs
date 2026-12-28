using CSharpUtil.Validation;
using System;
using System.Linq;

namespace CSharpUtil.Services
{
    public static class CnpjLookupService
    {
        public static string ConsultarCNPJ(string rawCnpj)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(rawCnpj))
                {
                    UiNotifier.RecordError("ConsultaCNPJ: CNPJ nulo ou vazio.");
                    return string.Empty;
                }

                string cnpjDigits = new string(rawCnpj.Where(char.IsDigit).ToArray());
                if (!ReceitaWS.IsValidCnpj(cnpjDigits))
                {
                    UiNotifier.RecordError($"Número do CNPJ inválido: {cnpjDigits}");
                    return string.Empty;
                }

                if (CNPJaService.TryConsultarCNPJ(cnpjDigits, out string cnpjaXml, out string cnpjaError))
                {
                    UiNotifier.ClearError();
                    return cnpjaXml;
                }

                LogService.Add($"[CnpjLookupService] Falha no CNPJá para CNPJ {cnpjDigits} ({cnpjaError}). Acionando fallback ReceitaWS.");

                if (ReceitaWS.TryConsultarCNPJ(cnpjDigits, out string receitaXml, out string receitaError))
                {
                    UiNotifier.ClearError();
                    return receitaXml;
                }

                UiNotifier.RecordError($"Falha ao consultar CNPJ {cnpjDigits}. CNPJá: {cnpjaError} | ReceitaWS: {receitaError}");
                return string.Empty;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"CnpjLookupService.ConsultarCNPJ erro: {ex.Message}", ex);
                return string.Empty;
            }
        }
    }
}
