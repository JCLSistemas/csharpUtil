using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Xml;
using System.Xml.Linq;

namespace CSharpUtil.Services
{
    public static class CNPJaService
    {
        private const string BaseUrl = "https://api.cnpja.com/v2/establishments/";
        private const string EnvVarName = "CNPJA_API_KEY";
        private const string AppSettingKey = "CNPJaApiKey";
        private const string ConfigFileName = "CSharpUtil.dll.config";

        private static readonly object _configLock = new object();
        private static string _apiKeyOverride;
        private static string _configPathOverride;
        private static string _cachedConfigPath;
        private static DateTime _cachedConfigWriteUtc = DateTime.MinValue;
        private static string _cachedConfigApiKey;

        public static void ConfigurarApiKey(string apiKey)
        {
            lock (_configLock)
            {
                _apiKeyOverride = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey.Trim();
            }
        }

        internal static void ResetConfigForTests()
        {
            lock (_configLock)
            {
                _apiKeyOverride = null;
                _configPathOverride = null;
                _cachedConfigPath = null;
                _cachedConfigWriteUtc = DateTime.MinValue;
                _cachedConfigApiKey = null;
            }
        }

        internal static void SetConfigPathForTests(string configPath)
        {
            lock (_configLock)
            {
                _configPathOverride = string.IsNullOrWhiteSpace(configPath) ? null : configPath;
                _cachedConfigPath = null;
                _cachedConfigWriteUtc = DateTime.MinValue;
                _cachedConfigApiKey = null;
            }
        }

        internal static string ResolveApiKey()
        {
            lock (_configLock)
            {
                if (!string.IsNullOrEmpty(_apiKeyOverride))
                {
                    return _apiKeyOverride;
                }
            }

            string envKey = null;
            try
            {
                envKey = Environment.GetEnvironmentVariable(EnvVarName);
            }
            catch
            {
                envKey = null;
            }

            if (!string.IsNullOrWhiteSpace(envKey))
            {
                return envKey.Trim();
            }

            return ReadApiKeyFromDllConfig();
        }

        private static string ResolveConfigFilePath()
        {
            lock (_configLock)
            {
                if (!string.IsNullOrEmpty(_configPathOverride))
                {
                    return _configPathOverride;
                }
            }

            try
            {
                string dllDir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
                if (!string.IsNullOrEmpty(dllDir))
                {
                    return Path.Combine(dllDir, ConfigFileName);
                }
            }
            catch
            {
            }

            return null;
        }

        private static string ReadApiKeyFromDllConfig()
        {
            string configPath = ResolveConfigFilePath();
            if (string.IsNullOrEmpty(configPath))
            {
                return null;
            }

            try
            {
                if (!File.Exists(configPath))
                {
                    return null;
                }

                DateTime writeUtc = File.GetLastWriteTimeUtc(configPath);
                lock (_configLock)
                {
                    if (string.Equals(_cachedConfigPath, configPath, StringComparison.OrdinalIgnoreCase) &&
                        _cachedConfigWriteUtc == writeUtc)
                    {
                        return _cachedConfigApiKey;
                    }
                }

                var doc = XDocument.Load(configPath);
                string value = doc.Root?
                    .Element("appSettings")?
                    .Elements("add")
                    .FirstOrDefault(e => string.Equals((string)e.Attribute("key"), AppSettingKey, StringComparison.OrdinalIgnoreCase))?
                    .Attribute("value")?
                    .Value;

                string normalized = string.IsNullOrWhiteSpace(value) ? null : value.Trim();

                lock (_configLock)
                {
                    _cachedConfigPath = configPath;
                    _cachedConfigWriteUtc = writeUtc;
                    _cachedConfigApiKey = normalized;
                }

                return normalized;
            }
            catch
            {
                return null;
            }
        }

        internal static bool TryConsultarCNPJ(string cnpjDigits, out string xml, out string error)
        {
            xml = string.Empty;
            error = string.Empty;

            if (string.IsNullOrEmpty(cnpjDigits))
            {
                error = "CNPJ vazio.";
                return false;
            }

            string apiKey = ResolveApiKey();
            try
            {
                string url = $"{BaseUrl}{cnpjDigits}";
                IDictionary<string, string> headers = null;
                if (!string.IsNullOrEmpty(apiKey))
                {
                    headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        { "Authorization", apiKey }
                    };
                }

                if (!HttpClientFactory.GetStringWithRetry(
                    url,
                    $"CNPJaService.TryConsultarCNPJ({cnpjDigits})",
                    headers,
                    false,
                    out string json,
                    out _,
                    out string httpError))
                {
                    error = SanitizeSecret(httpError, apiKey);
                    return false;
                }

                if (string.IsNullOrWhiteSpace(json))
                {
                    error = "Resposta vazia retornada pelo CNPJá.";
                    return false;
                }

                string normalizedXml = NormalizeToLegacyXml(json);
                if (string.IsNullOrEmpty(normalizedXml))
                {
                    error = "Resposta JSON inválida ou incompleta (company.legalName ausente).";
                    return false;
                }

                xml = normalizedXml;
                return true;
            }
            catch (Exception ex)
            {
                error = SanitizeSecret($"Erro ao processar resposta do CNPJá: {ex.Message}", apiKey);
                return false;
            }
        }

        internal static string NormalizeToLegacyXml(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return string.Empty;
            }

            JObject root;
            using (var sr = new StringReader(json))
            using (var jr = new JsonTextReader(sr) { DateParseHandling = DateParseHandling.None })
            {
                root = JObject.Load(jr);
            }
            var company = root["company"] as JObject;
            string legalName = GetString(company, "legalName");
            if (string.IsNullOrWhiteSpace(legalName))
            {
                return string.Empty;
            }

            var address = root["address"] as JObject;
            var typeObj = root["type"] as JObject;
            var statusObj = root["status"] as JObject;
            var statusReasonObj = root["statusReason"];
            var statusSpecialObj = root["statusSpecial"];
            var legalNatureObj = company?["legalNature"] as JObject;
            var sizeObj = company?["size"] as JObject;

            var normalized = new JObject
            {
                ["status"] = "OK",
                ["ultima_atualizacao"] = GetString(root, "updatedAt"),
                ["cnpj"] = FormatCnpj(GetString(root, "taxId")),
                ["tipo"] = FormatTipo(typeObj),
                ["porte"] = GetString(sizeObj, "label"),
                ["nome"] = legalName,
                ["fantasia"] = GetString(root, "tradeName"),
                ["abertura"] = FormatDateBr(GetString(root, "incorporationDate")),
                ["natureza_juridica"] = FormatNaturezaJuridica(legalNatureObj),
                ["logradouro"] = GetString(address, "street"),
                ["numero"] = GetString(address, "number"),
                ["complemento"] = GetString(address, "details"),
                ["cep"] = FormatCep(GetString(address, "postalCode")),
                ["bairro"] = GetString(address, "district"),
                ["municipio"] = GetString(address, "city"),
                ["uf"] = GetString(address, "state").ToUpperInvariant(),
                ["email"] = ExtractFirstEmail(root["emails"] as JArray),
                ["telefone"] = FormatPhones(root["phones"] as JArray),
                ["efr"] = GetString(root, "efr"),
                ["situacao"] = GetString(statusObj, "label").ToUpperInvariant(),
                ["data_situacao"] = FormatDateBr(GetString(root, "statusDate")),
                ["motivo_situacao"] = ExtractLabelOrText(statusReasonObj),
                ["situacao_especial"] = ExtractLabelOrText(statusSpecialObj),
                ["data_situacao_especial"] = FormatDateBr(GetString(root, "statusSpecialDate")),
                ["capital_social"] = FormatCapitalSocial(company?["shareCapital"])
            };

            var primaryActivity = root["primaryActivity"] as JObject;
            if (primaryActivity != null)
            {
                string code = FormatCnae(GetString(primaryActivity, "code"));
                string text = GetString(primaryActivity, "label");
                if (!string.IsNullOrEmpty(code) || !string.IsNullOrEmpty(text))
                {
                    normalized["atividade_principal"] = new JArray
                    {
                        new JObject
                        {
                            ["code"] = code,
                            ["text"] = text
                        }
                    };
                }
            }

            var secondaryActivities = root["secondaryActivities"] as JArray;
            if (secondaryActivities != null && secondaryActivities.Count > 0)
            {
                var mappedSecondary = new JArray();
                foreach (var item in secondaryActivities.OfType<JObject>())
                {
                    string code = FormatCnae(GetString(item, "code"));
                    string text = GetString(item, "label");
                    if (!string.IsNullOrEmpty(code) || !string.IsNullOrEmpty(text))
                    {
                        mappedSecondary.Add(new JObject
                        {
                            ["code"] = code,
                            ["text"] = text
                        });
                    }
                }

                if (mappedSecondary.Count > 0)
                {
                    normalized["atividades_secundarias"] = mappedSecondary;
                }
            }

            var partners = company?["partners"] as JArray;
            if (partners != null && partners.Count > 0)
            {
                var mappedQsa = new JArray();
                foreach (var partner in partners.OfType<JObject>())
                {
                    var person = partner["person"] as JObject;
                    var role = partner["role"] as JObject;
                    string partnerName = GetString(person, "legalName");
                    string qual = FormatPartnerQual(role);
                    if (!string.IsNullOrEmpty(partnerName) || !string.IsNullOrEmpty(qual))
                    {
                        mappedQsa.Add(new JObject
                        {
                            ["nome"] = partnerName,
                            ["qual"] = qual
                        });
                    }
                }

                if (mappedQsa.Count > 0)
                {
                    normalized["qsa"] = mappedQsa;
                }
            }

            var xmlDoc = JsonConvert.DeserializeObject<XmlDocument>(
                normalized.ToString(Newtonsoft.Json.Formatting.None),
                new JsonSerializerSettings
                {
                    Converters = { new XmlNodeConverter { DeserializeRootElementName = "root" } },
                    DateParseHandling = DateParseHandling.None
                });
            return xmlDoc?.InnerXml ?? string.Empty;
        }

        private static string GetString(JObject obj, string propertyName)
        {
            if (obj == null)
            {
                return string.Empty;
            }

            JToken token = obj[propertyName];
            if (token == null || token.Type == JTokenType.Null)
            {
                return string.Empty;
            }

            return token.ToString().Trim();
        }

        private static string ExtractLabelOrText(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
            {
                return string.Empty;
            }

            if (token is JObject obj)
            {
                return GetString(obj, "label");
            }

            return token.ToString().Trim();
        }

        private static string FormatTipo(JObject typeObj)
        {
            string code = GetString(typeObj, "code").ToUpperInvariant();
            if (code == "HEAD")
            {
                return "MATRIZ";
            }

            if (code == "BRANCH")
            {
                return "FILIAL";
            }

            return GetString(typeObj, "label").ToUpperInvariant();
        }

        private static string FormatCnpj(string raw)
        {
            string digits = ExtractDigits(raw);
            if (digits.Length != 14)
            {
                return raw ?? string.Empty;
            }

            return $"{digits.Substring(0, 2)}.{digits.Substring(2, 3)}.{digits.Substring(5, 3)}/{digits.Substring(8, 4)}-{digits.Substring(12, 2)}";
        }

        private static string FormatCep(string raw)
        {
            string digits = ExtractDigits(raw);
            if (digits.Length != 8)
            {
                return raw ?? string.Empty;
            }

            return $"{digits.Substring(0, 2)}.{digits.Substring(2, 3)}-{digits.Substring(5, 3)}";
        }

        private static string FormatDateBr(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            if (DateTime.TryParseExact(raw, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime exact))
            {
                return exact.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            if (DateTime.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime parsed))
            {
                return parsed.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            }

            return raw;
        }

        private static string FormatNaturezaJuridica(JObject legalNatureObj)
        {
            string code = GetString(legalNatureObj, "code");
            string label = GetString(legalNatureObj, "label");
            if (string.IsNullOrEmpty(code) && string.IsNullOrEmpty(label))
            {
                return string.Empty;
            }

            string codeDigits = ExtractDigits(code);
            string formattedCode = codeDigits.Length == 4
                ? $"{codeDigits.Substring(0, 3)}-{codeDigits.Substring(3, 1)}"
                : code;

            if (string.IsNullOrEmpty(formattedCode))
            {
                return label;
            }

            if (string.IsNullOrEmpty(label))
            {
                return formattedCode;
            }

            return $"{formattedCode} - {label}";
        }

        private static string FormatCnae(string rawCode)
        {
            string digits = ExtractDigits(rawCode);
            if (digits.Length != 7)
            {
                return rawCode ?? string.Empty;
            }

            return $"{digits.Substring(0, 2)}.{digits.Substring(2, 2)}-{digits.Substring(4, 1)}-{digits.Substring(5, 2)}";
        }

        private static string FormatPartnerQual(JObject roleObj)
        {
            string code = GetString(roleObj, "code");
            string label = GetString(roleObj, "label");
            if (string.IsNullOrEmpty(code))
            {
                return label;
            }

            if (string.IsNullOrEmpty(label))
            {
                return code;
            }

            return $"{code}-{label}";
        }

        private static string ExtractFirstEmail(JArray emails)
        {
            if (emails == null)
            {
                return string.Empty;
            }

            foreach (var item in emails.OfType<JObject>())
            {
                string addr = GetString(item, "address");
                if (!string.IsNullOrEmpty(addr))
                {
                    return addr;
                }
            }

            return string.Empty;
        }

        private static string FormatPhones(JArray phones)
        {
            if (phones == null || phones.Count == 0)
            {
                return string.Empty;
            }

            var formatted = new List<string>();
            foreach (var item in phones.OfType<JObject>())
            {
                string area = ExtractDigits(GetString(item, "area"));
                string number = ExtractDigits(GetString(item, "number"));

                string nationalDigits;
                if (!string.IsNullOrEmpty(area))
                {
                    nationalDigits = area + number;
                }
                else
                {
                    nationalDigits = number;
                    if ((nationalDigits.Length == 12 || nationalDigits.Length == 13) &&
                        nationalDigits.StartsWith("55", StringComparison.Ordinal))
                    {
                        nationalDigits = nationalDigits.Substring(2);
                    }
                }

                string display = FormatBrazilianPhone(nationalDigits);
                if (!string.IsNullOrEmpty(display))
                {
                    formatted.Add(display);
                }
            }

            return string.Join(" / ", formatted);
        }

        private static string FormatBrazilianPhone(string digits)
        {
            if (string.IsNullOrEmpty(digits))
            {
                return string.Empty;
            }

            if (digits.Length == 10)
            {
                return $"({digits.Substring(0, 2)}) {digits.Substring(2, 4)}-{digits.Substring(6, 4)}";
            }

            if (digits.Length == 11)
            {
                return $"({digits.Substring(0, 2)}) {digits.Substring(2, 5)}-{digits.Substring(7, 4)}";
            }

            return digits;
        }

        private static string FormatCapitalSocial(JToken token)
        {
            if (token == null || token.Type == JTokenType.Null)
            {
                return string.Empty;
            }

            if (token.Type == JTokenType.Integer || token.Type == JTokenType.Float)
            {
                decimal value = token.Value<decimal>();
                return value.ToString("0.00", CultureInfo.InvariantCulture);
            }

            string raw = token.ToString().Trim();
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }

            if (decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsed))
            {
                return parsed.ToString("0.00", CultureInfo.InvariantCulture);
            }

            return string.Empty;
        }

        private static string ExtractDigits(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            return new string(value.Where(char.IsDigit).ToArray());
        }

        private static string SanitizeSecret(string message, string secret)
        {
            if (string.IsNullOrEmpty(message))
            {
                return string.Empty;
            }

            if (string.IsNullOrEmpty(secret))
            {
                return message;
            }

            return message.Replace(secret, "***");
        }
    }
}
