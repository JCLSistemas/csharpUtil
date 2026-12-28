using CSharpUtil.Validation;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace CSharpUtil.Services
{
    internal static class HttpClientFactory
    {
        private static readonly int[] DefaultRetryDelaysMs = { 300, 800 };
        private static readonly object _clientLock = new object();
        private static int[] _retryDelaysMs = DefaultRetryDelaysMs;
        private static HttpClient _client;

        static HttpClientFactory()
        {
            ConfigureTls();
            _client = CreateClient(null);
        }

        internal static void ConfigureTls()
        {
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
        }

        private static HttpClient CreateClient(HttpMessageHandler handler)
        {
            var client = handler != null
                ? new HttpClient(handler, disposeHandler: false)
                : new HttpClient();
            client.Timeout = TimeSpan.FromSeconds(15);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("CSharpUtil/1.0");
            return client;
        }

        internal static HttpClient Client
        {
            get
            {
                lock (_clientLock)
                {
                    return _client;
                }
            }
        }

        internal static void SetHandlerForTests(HttpMessageHandler handler, int[] retryDelaysMs = null)
        {
            lock (_clientLock)
            {
                _client?.Dispose();
                _client = CreateClient(handler);
                _retryDelaysMs = retryDelaysMs ?? new int[0];
            }
        }

        internal static void ResetForTests()
        {
            lock (_clientLock)
            {
                _client?.Dispose();
                _client = CreateClient(null);
                _retryDelaysMs = DefaultRetryDelaysMs;
            }
        }

        private static bool IsTransientStatus(int statusCode)
        {
            return statusCode == 502 || statusCode == 503 || statusCode == 504;
        }

        private static string DescribeHttpError(int statusCode, string reasonPhrase)
        {
            switch (statusCode)
            {
                case 400:
                    return "HTTP 400: Requisição inválida enviada ao serviço remoto.";
                case 401:
                    return "HTTP 401: Não autorizado. Verifique credenciais/token de acesso.";
                case 403:
                    return "HTTP 403: Acesso negado pelo serviço remoto.";
                case 404:
                    return "HTTP 404: Registro ou recurso não encontrado.";
                case 429:
                    return "HTTP 429: Limite de requisições excedido. Aguarde antes de tentar novamente.";
                default:
                    if (statusCode >= 500)
                        return $"HTTP {statusCode}: Erro interno ou indisponibilidade no serviço remoto ({reasonPhrase}).";
                    return $"HTTP {statusCode}: Falha ao consultar serviço remoto ({reasonPhrase}).";
            }
        }

        private static Exception UnwrapException(Exception ex)
        {
            if (ex is AggregateException agg)
            {
                var flattened = agg.Flatten();
                return flattened.InnerExceptions.FirstOrDefault() ?? agg;
            }
            return ex;
        }

        private static async Task<Tuple<bool, int, string, string>> FetchOnceAsync(string url, IDictionary<string, string> headers)
        {
            HttpClient client = Client;
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                if (headers != null)
                {
                    foreach (var kvp in headers)
                    {
                        if (!string.IsNullOrWhiteSpace(kvp.Key) && kvp.Value != null)
                        {
                            request.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value);
                        }
                    }
                }

                using (var response = await client.SendAsync(request).ConfigureAwait(false))
                {
                    int code = (int)response.StatusCode;
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (response.IsSuccessStatusCode)
                    {
                        return Tuple.Create(true, code, body ?? string.Empty, string.Empty);
                    }

                    return Tuple.Create(false, code, string.Empty, DescribeHttpError(code, response.ReasonPhrase));
                }
            }
        }

        internal static bool GetStringWithRetry(string url, string context, out string content, out int statusCode, out string error)
        {
            return GetStringWithRetry(url, context, null, true, out content, out statusCode, out error);
        }

        internal static bool GetStringWithRetry(
            string url,
            string context,
            IDictionary<string, string> headers,
            bool recordErrorOnFailure,
            out string content,
            out int statusCode,
            out string error)
        {
            content = string.Empty;
            statusCode = 0;
            error = string.Empty;

            int[] retryDelays;
            lock (_clientLock)
            {
                retryDelays = _retryDelaysMs;
            }

            int maxAttempts = retryDelays.Length + 1;

            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                bool shouldRetry = false;
                try
                {
                    var result = Task.Run(async () => await FetchOnceAsync(url, headers).ConfigureAwait(false))
                        .GetAwaiter()
                        .GetResult();

                    statusCode = result.Item2;
                    if (result.Item1)
                    {
                        content = result.Item3;
                        error = string.Empty;
                        return true;
                    }

                    error = result.Item4;
                    shouldRetry = IsTransientStatus(statusCode) && attempt < retryDelays.Length;
                }
                catch (Exception ex)
                {
                    Exception inner = UnwrapException(ex);
                    if (inner is TaskCanceledException)
                    {
                        error = "Timeout após 15s ao consultar o serviço remoto.";
                        shouldRetry = attempt < retryDelays.Length;
                    }
                    else
                    {
                        error = $"Erro de comunicação HTTP: {inner.Message}";
                        shouldRetry = false;
                    }
                }

                if (shouldRetry)
                {
                    if (retryDelays[attempt] > 0)
                    {
                        Thread.Sleep(retryDelays[attempt]);
                    }
                    continue;
                }

                break;
            }

            if (recordErrorOnFailure)
            {
                UiNotifier.RecordError($"[{context}] {error}");
            }
            return false;
        }
    }
}
