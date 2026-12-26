using CSharpUtil.Validation;
using Newtonsoft.Json;
using System;

namespace CSharpUtil.Services
{
    public static class DeOlhonoImpostoWs
    {
        internal static string BuildProdutosUrl(string _token, string _cnpj, string _NCM, string _uf, string _ex,
                                                string _codigoInterno, string _descricaoItem, string _unidadeMedida, string _valor, string _gtin)
        {
            string token = Uri.EscapeDataString((_token ?? string.Empty).Trim());
            string cnpj = Uri.EscapeDataString((_cnpj ?? string.Empty).Trim());
            string ncm = Uri.EscapeDataString((_NCM ?? string.Empty).Trim());
            string uf = Uri.EscapeDataString((_uf ?? string.Empty).Trim());
            string ex = Uri.EscapeDataString((_ex ?? string.Empty).Trim());
            string codigoInterno = Uri.EscapeDataString((_codigoInterno ?? string.Empty).Trim());
            string descricao = Uri.EscapeDataString((_descricaoItem ?? string.Empty).Trim());
            string unidadeMedida = Uri.EscapeDataString((_unidadeMedida ?? string.Empty).Trim());
            string valor = Uri.EscapeDataString((_valor ?? string.Empty).Trim());
            string gtin = Uri.EscapeDataString((_gtin ?? string.Empty).Trim());

            return $"https://apidoni.ibpt.org.br/api/v1/produtos?token={token}&cnpj={cnpj}&codigo={ncm}" +
                   $"&uf={uf}&ex={ex}&codigoInterno={codigoInterno}&descricao={descricao}" +
                   $"&unidadeMedida={unidadeMedida}&valor={valor}&gtin={gtin}";
        }

        public static string ConsultarIBPTProdutos(string _token, string _cnpj, string _NCM, string _uf, string _ex,
                                                   string _codigoInterno, string _descricaoItem, string _unidadeMedida, string _valor, string _gtin)
        {
            try
            {
                string urlAPI = BuildProdutosUrl(_token, _cnpj, _NCM, _uf, _ex, _codigoInterno, _descricaoItem, _unidadeMedida, _valor, _gtin);
                if (!HttpClientFactory.GetStringWithRetry(urlAPI, "ConsultarIBPTProdutos", out string jsonoutput, out _, out _))
                {
                    return string.Empty;
                }

                if (string.IsNullOrWhiteSpace(jsonoutput))
                {
                    UiNotifier.RecordError("ConsultarIBPTProdutos: resposta vazia.");
                    return string.Empty;
                }

                var xmldoc = JsonConvert.DeserializeXmlNode(jsonoutput, "root");
                string xmlResult = xmldoc?.InnerXml ?? string.Empty;

                if (string.IsNullOrEmpty(xmlResult) || xmlResult.Contains("<root><Codigo /><UF />"))
                {
                    UiNotifier.RecordError("ConsultarIBPTProdutos: nenhum resultado para a consulta realizada.");
                    return string.Empty;
                }

                return xmlResult;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"ConsultarIBPTProdutos erro: {ex.Message}", ex);
                return string.Empty;
            }
        }
    }
}
