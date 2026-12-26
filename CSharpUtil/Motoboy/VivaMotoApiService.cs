using CSharpUtil.Services;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace CSharpUtil.Motoboy
{
    public class VivaMotoApiService : IDisposable
    {
        private static readonly HashSet<string> SensitiveHeaderNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "X-Sync-Key",
            "Authorization",
            "Set-Cookie",
            "Cookie",
            "Token"
        };

        private static readonly Regex SensitiveHeaderLineRegex = new Regex(
            @"((?:X-Sync-Key|Authorization)\s*:\s*)([^\r\n]+)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static readonly Regex SensitiveJsonFieldRegex = new Regex(
            @"(""(?:X-Sync-Key|senha|password|senhaHash|token|authorization)""\s*:\s*"")[^""]*("")",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private readonly HttpMessageHandler _customHandler;
        private HttpClient _httpClient = null;
        private string _baseUrl = "";
        private string _syncKey = "";
        private string _ultimoErro = "";
        private string _ultimaResposta = "";
        private bool _inicializado = false;

        public string UltimoErro => _ultimoErro;
        public string UltimaResposta => _ultimaResposta;
        public string AuthToken => _syncKey;
        public bool EstaConectado => _inicializado && !string.IsNullOrEmpty(_syncKey);

        /// <summary>
        /// Inicializa o serviço com a URL base da API e opcionalmente a chave de sincronização.
        /// Configura TLS moderno (TLS 1.2 / 1.3), timeout e headers padrão.
        /// </summary>
        public VivaMotoApiService(string baseUrl, string syncKey = "")
            : this(baseUrl, syncKey, null)
        {
        }

        internal VivaMotoApiService(string baseUrl, string syncKey, HttpMessageHandler messageHandler)
        {
            _customHandler = messageHandler;
            Inicializar(baseUrl, syncKey);
        }

        public void Inicializar(string baseUrl, string syncKey = "")
        {
            try
            {
                // Configuração segura de TLS sem remover protocolos mais novos e sem reativar TLS 1.0/1.1
                const SecurityProtocolType Tls13 = (SecurityProtocolType)12288;
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | Tls13;
                }
                catch (NotSupportedException)
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                }

                ServicePointManager.SecurityProtocol &= ~(SecurityProtocolType.Ssl3 | SecurityProtocolType.Tls | SecurityProtocolType.Tls11);

                _baseUrl = (baseUrl ?? "").Trim().TrimEnd('/') + "/";
                _syncKey = (syncKey ?? "").Trim();

                _httpClient?.Dispose();
                _httpClient = _customHandler != null
                    ? new HttpClient(_customHandler, disposeHandler: false)
                    : new HttpClient();
                _httpClient.BaseAddress = new Uri(_baseUrl);
                _httpClient.Timeout = TimeSpan.FromSeconds(60);

                _httpClient.DefaultRequestHeaders.Accept.Clear();
                _httpClient.DefaultRequestHeaders.Accept.Add(
                    new MediaTypeWithQualityHeaderValue("application/json"));

                if (!string.IsNullOrEmpty(_syncKey))
                {
                    _httpClient.DefaultRequestHeaders.Remove("X-Sync-Key");
                    _httpClient.DefaultRequestHeaders.Add("X-Sync-Key", _syncKey);
                }

                _inicializado = true;
                _ultimoErro = "";
            }
            catch (Exception ex)
            {
                _inicializado = false;
                _ultimoErro = $"Erro ao inicializar: {ex.Message}";
                LogError("ERRO ao inicializar: " + ex);
            }
        }

        /// <summary>
        /// Define ou atualiza a chave de integração X-Sync-Key.
        /// </summary>
        public void ConfigurarChave(string syncKey)
        {
            _syncKey = (syncKey ?? "").Trim();
            if (_httpClient != null)
            {
                _httpClient.DefaultRequestHeaders.Remove("X-Sync-Key");
                if (!string.IsNullOrEmpty(_syncKey))
                {
                    _httpClient.DefaultRequestHeaders.Add("X-Sync-Key", _syncKey);
                }
            }
        }

        /// <summary>
        /// Realiza o login configurando e validando a chave de integração (X-Sync-Key) na API.
        /// Envia uma sonda de teste para comprovar conectividade e autorização na API.
        /// </summary>
        /// <param name="chaveSync">Chave de integração secreta (X-Sync-Key) configurada no portal.</param>
        /// <returns>1 se a chave for válida e a API responder com sucesso; 0 em caso de erro.</returns>
        public int Login(string chaveSync)
        {
            if (!_inicializado || _httpClient == null)
            {
                _ultimoErro = "Cliente não inicializado. Chame MtbInicializarAPI primeiro.";
                LogError("ERRO Login: " + _ultimoErro);
                return 0;
            }

            string chave = !string.IsNullOrWhiteSpace(chaveSync) ? chaveSync.Trim() : _syncKey;

            if (string.IsNullOrEmpty(chave))
            {
                _ultimoErro = "Chave de integração (X-Sync-Key) não informada.";
                LogError("ERRO Login: " + _ultimoErro);
                return 0;
            }

            _syncKey = chave;
            _httpClient.DefaultRequestHeaders.Remove("X-Sync-Key");
            _httpClient.DefaultRequestHeaders.Add("X-Sync-Key", _syncKey);

            try
            {
                const string probePayload = "{\"empresas\":[]}";
                using (var content = new StringContent(probePayload, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response = Task.Run(async () =>
                    await _httpClient.PostAsync("api/sync/empresas", content).ConfigureAwait(false)
                ).GetAwaiter().GetResult())
                {
                    string responseString = Task.Run(async () =>
                        await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                    ).GetAwaiter().GetResult();

                    _ultimaResposta = responseString;

                    if (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden)
                    {
                        _syncKey = "";
                        _httpClient.DefaultRequestHeaders.Remove("X-Sync-Key");
                        _ultimoErro = $"Chave de integração rejeitada (HTTP {(int)response.StatusCode} {response.StatusCode}). Verifique a chave configurada.";
                        LogError("ERRO Login: " + _ultimoErro);
                        LogHttpDetails("POST", "api/sync/empresas", probePayload, response, responseString);
                        return 0;
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        _ultimoErro = $"Erro ao validar conexão com a API (HTTP {(int)response.StatusCode}): {responseString}";
                        LogError("ERRO Login: " + _ultimoErro);
                        LogHttpDetails("POST", "api/sync/empresas", probePayload, response, responseString);
                        return 0;
                    }

                    _ultimoErro = "";
                    return 1;
                }
            }
            catch (Exception ex)
            {
                _ultimoErro = $"Exceção ao conectar à API: {ex.Message}";
                LogError("EXCEÇÃO Login: " + ex);
                return 0;
            }
        }

        /// <summary>
        /// Envia uma requisição POST com validação de resposta estruturada.
        /// </summary>
        public int EnviarPost(string endpoint, string jsonPayload)
        {
            _ultimaResposta = "";

            if (!_inicializado || _httpClient == null)
            {
                _ultimoErro = "Cliente não inicializado.";
                LogError("ERRO EnviarPost: " + _ultimoErro);
                return 0;
            }

            if (string.IsNullOrEmpty(_syncKey))
            {
                _ultimoErro = "Não autenticado. Chame MtbLogin informando a chave de integração (X-Sync-Key).";
                LogError("ERRO EnviarPost: " + _ultimoErro);
                return 0;
            }

            try
            {
                string relativePath = (endpoint ?? string.Empty).TrimStart('/');
                string payloadToSend = jsonPayload ?? "{}";

                using (var content = new StringContent(payloadToSend, Encoding.UTF8, "application/json"))
                using (HttpResponseMessage response = Task.Run(async () =>
                    await _httpClient.PostAsync(relativePath, content).ConfigureAwait(false)
                ).GetAwaiter().GetResult())
                {
                    string responseString = Task.Run(async () =>
                        await response.Content.ReadAsStringAsync().ConfigureAwait(false)
                    ).GetAwaiter().GetResult();

                    _ultimaResposta = responseString;

                    if (response.StatusCode == HttpStatusCode.Unauthorized)
                    {
                        _ultimoErro = "HTTP 401: Chave de integração inválida ou ausente (X-Sync-Key).";
                        LogError($"ERRO POST {relativePath}: {_ultimoErro}");
                        LogHttpDetails("POST", relativePath, payloadToSend, response, responseString);
                        return 0;
                    }

                    if ((int)response.StatusCode == 413)
                    {
                        _ultimoErro = "HTTP 413: Lote ou tamanho de payload excedeu os limites suportados pela API.";
                        LogError($"ERRO POST {relativePath}: {_ultimoErro}");
                        LogHttpDetails("POST", relativePath, payloadToSend, response, responseString);
                        return 0;
                    }

                    if (!response.IsSuccessStatusCode)
                    {
                        _ultimoErro = $"HTTP {(int)response.StatusCode}: {responseString}";
                        LogError($"ERRO POST {relativePath}: {_ultimoErro}");
                        LogHttpDetails("POST", relativePath, payloadToSend, response, responseString);
                        return 0;
                    }

                    // Analisa o retorno estruturado da API PHP para verificar se houve erros em itens
                    try
                    {
                        var obj = JObject.Parse(responseString);
                        bool sucesso = obj["sucesso"] != null && (bool)obj["sucesso"];
                        int totalErros = obj["totalErros"] != null ? (int)obj["totalErros"] : 0;

                        if (!sucesso || totalErros > 0)
                        {
                            string msg = obj["mensagem"]?.ToString() ?? "Erros no processamento do lote.";
                            string detalhesErros = ExtrairDetalhesErros(obj["erros"]);
                            _ultimoErro = string.IsNullOrEmpty(detalhesErros)
                                ? $"Aviso ({totalErros} erros): {msg}"
                                : $"Aviso ({totalErros} erros): {msg} | Detalhes: {detalhesErros}";

                            LogError($"AVISO POST {relativePath}: {_ultimoErro}");
                            LogHttpDetails("POST", relativePath, payloadToSend, response, responseString);
                            return 0;
                        }

                        _ultimoErro = "";
                        return 1;
                    }
                    catch (JsonException ex)
                    {
                        string corpoSanitizado = RedigirDadosSensiveis(responseString ?? string.Empty)
                            .Replace("\r", " ")
                            .Replace("\n", " ")
                            .Trim();
                        string trecho = corpoSanitizado.Length > 200
                            ? corpoSanitizado.Substring(0, 200)
                            : corpoSanitizado;
                        _ultimoErro = $"Resposta inválida (não-JSON) da API: {trecho}";
                        LogError($"ERRO JsonException POST {relativePath}: {ex.Message} | Trecho: {trecho}");
                        LogHttpDetails("POST", relativePath, payloadToSend, response, responseString);
                        return 0;
                    }
                }
            }
            catch (Exception ex)
            {
                _ultimoErro = $"Exceção ao enviar POST: {ex.Message}";
                LogError("EXCEÇÃO EnviarPost: " + ex);
                return 0;
            }
        }

        internal static string ExtrairDetalhesErros(JToken errosToken)
        {
            if (errosToken == null)
                return string.Empty;

            if (errosToken is JArray arr && arr.Count > 0)
            {
                var itens = arr
                    .Select(item => item.Type == JTokenType.String ? item.ToString() : item.ToString(Formatting.None))
                    .Where(s => !string.IsNullOrWhiteSpace(s));
                return string.Join("; ", itens);
            }

            if (errosToken.Type == JTokenType.String)
                return errosToken.ToString().Trim();

            return string.Empty;
        }

        private string EnveloparSeNecessario(string json, string containerKey)
        {
            if (string.IsNullOrWhiteSpace(json)) return "{\"" + containerKey + "\":[]}";
            string trimmed = json.Trim();

            if (trimmed.StartsWith("["))
            {
                return "{\"" + containerKey + "\":" + trimmed + "}";
            }

            if (trimmed.StartsWith("{"))
            {
                string pattern = containerKey.Equals("updates", StringComparison.OrdinalIgnoreCase)
                    ? @"^(\s*\{\s*)""(?:updates|atualizacoes)""(\s*:)"
                    : @"^(\s*\{\s*)""" + Regex.Escape(containerKey) + @"""(\s*:)";

                if (Regex.IsMatch(trimmed, pattern, RegexOptions.IgnoreCase))
                {
                    return Regex.Replace(trimmed, pattern, "$1\"" + containerKey + "\"$2", RegexOptions.IgnoreCase);
                }

                try
                {
                    var token = JToken.Parse(trimmed);
                    if (token is JObject obj)
                    {
                        var prop = obj.Properties().FirstOrDefault(p =>
                            string.Equals(p.Name, containerKey, StringComparison.OrdinalIgnoreCase) ||
                            (containerKey == "updates" && string.Equals(p.Name, "atualizacoes", StringComparison.OrdinalIgnoreCase)));

                        if (prop != null)
                        {
                            if (prop.Name != containerKey)
                            {
                                var val = prop.Value;
                                prop.Remove();
                                obj.Add(containerKey, val);
                                return obj.ToString(Formatting.None);
                            }
                            return trimmed;
                        }

                        return "{\"" + containerKey + "\":[" + trimmed + "]}";
                    }
                }
                catch
                {
                    // Em caso de falha de parsing, preserva o payload original
                }
            }

            return trimmed;
        }

        public int EnviarOrdens(string jsonOrdens)
        {
            string payload = EnveloparSeNecessario(jsonOrdens, "ordens");
            return EnviarPost("api/sync/ordens", payload);
        }

        public int EnviarEmpresas(string jsonEmpresas)
        {
            string payload = EnveloparSeNecessario(jsonEmpresas, "empresas");
            return EnviarPost("api/sync/empresas", payload);
        }

        public int EnviarUsuarios(string jsonUsuarios)
        {
            string payload = EnveloparSeNecessario(jsonUsuarios, "usuarios");
            return EnviarPost("api/sync/usuarios", payload);
        }

        public int AtualizarStatus(string jsonStatus)
        {
            string payload = EnveloparSeNecessario(jsonStatus, "updates");
            return EnviarPost("api/sync/status", payload);
        }

        public static string ComputePasswordHash(string password)
        {
            if (string.IsNullOrEmpty(password))
                return string.Empty;

            using (var sha256 = SHA256.Create())
            {
                var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
                return Convert.ToBase64String(hashedBytes);
            }
        }

        public string ObterSenhaHash(string password)
        {
            return ComputePasswordHash(password);
        }

        public string ObterUltimoErro() => _ultimoErro;
        public string ObterUltimaResposta() => _ultimaResposta;

        private void LogError(string mensagem)
        {
            LogService.AddToSubfolder(mensagem, "VivaMoto_Error");
        }

        internal static string RedigirDadosSensiveis(string texto)
        {
            if (string.IsNullOrEmpty(texto)) return "";

            var sanitizado = SensitiveHeaderLineRegex.Replace(texto, "$1[REDACTED]");
            sanitizado = SensitiveJsonFieldRegex.Replace(sanitizado, "$1[REDACTED]$2");
            return sanitizado;
        }

        private static string FormatHeaders(HttpHeaders headers)
        {
            if (headers == null)
                return string.Empty;

            var sb = new StringBuilder();
            foreach (var header in headers)
            {
                string valor = SensitiveHeaderNames.Contains(header.Key)
                    ? "[REDACTED]"
                    : string.Join(", ", header.Value);
                sb.AppendLine($"{header.Key}: {valor}");
            }
            return sb.ToString();
        }

        private void LogHttpDetails(string method, string endpoint, string requestBody, HttpResponseMessage response, string responseBody)
        {
            try
            {
                string requestHeaders = FormatHeaders(_httpClient?.DefaultRequestHeaders);

                var responseHeadersBuilder = new StringBuilder();
                if (response?.Headers != null)
                {
                    responseHeadersBuilder.Append(FormatHeaders(response.Headers));
                }
                if (response?.Content?.Headers != null)
                {
                    responseHeadersBuilder.Append(FormatHeaders(response.Content.Headers));
                }

                string responseStatus = response != null
                    ? $"{(int)response.StatusCode} ({response.ReasonPhrase})"
                    : "N/A";

                string safeRequestBody = RedigirDadosSensiveis(requestBody);
                string safeResponseBody = RedigirDadosSensiveis(responseBody);

                LogService.LogHttpRequest(
                    method,
                    _baseUrl + endpoint,
                    requestHeaders,
                    safeRequestBody,
                    responseStatus,
                    responseHeadersBuilder.ToString(),
                    safeResponseBody
                );
            }
            catch (Exception ex)
            {
                LogError("Erro ao gravar log HTTP: " + ex.Message);
            }
        }

        public void Finalizar()
        {
            _httpClient?.Dispose();
            _httpClient = null;
            _syncKey = "";
            _ultimoErro = "";
            _ultimaResposta = "";
            _inicializado = false;
        }

        public void Dispose()
        {
            Finalizar();
        }
    }
}
