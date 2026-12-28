using CSharpUtil.Services;
using CSharpUtil.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace CSharpUtil.Tests
{
    [TestClass]
    public class CNPJaLookupTests
    {
        private const string ValidCnpjFormatted = "37.335.118/0001-80";
        private const string ValidCnpjDigits = "37335118000180";

        private const string SampleCnpjaJson = @"{
  ""updatedAt"": ""2026-12-24T10:19:17.000Z"",
  ""taxId"": ""37335118000180"",
  ""incorporationDate"": ""2020-06-05"",
  ""registrationDate"": ""2020-06-05"",
  ""company"": {
    ""id"": ""37335118"",
    ""legalName"": ""CNPJA TECNOLOGIA & SISTEMAS LTDA"",
    ""shareCapital"": 1000.5,
    ""legalNature"": { ""code"": ""2062"", ""label"": ""Sociedade Empresária Limitada"" },
    ""size"": { ""code"": ""MICRO"", ""label"": ""Microempresa"" },
    ""partners"": [
      {
        ""person"": { ""legalName"": ""Camila Pedrosa Alves"" },
        ""role"": { ""code"": ""22"", ""label"": ""Sócio"" }
      },
      {
        ""person"": { ""legalName"": ""Etienne Rodrigues Bechara"" },
        ""role"": { ""code"": ""49"", ""label"": ""Sócio-Administrador"" }
      }
    ]
  },
  ""type"": { ""code"": ""HEAD"", ""label"": ""Matriz"" },
  ""tradeName"": ""Cnpja <Dev>"",
  ""statusDate"": ""2020-06-05"",
  ""status"": { ""code"": ""ACTIVE"", ""label"": ""Ativa"" },
  ""statusReason"": { ""code"": ""0"", ""label"": ""Sem motivo"" },
  ""statusSpecial"": ""Em recuperacao"",
  ""statusSpecialDate"": ""2025-01-15"",
  ""address"": {
    ""street"": ""Avenida Brig Faria Lima"",
    ""number"": ""2369"",
    ""details"": ""Conj 1102"",
    ""district"": ""Jardim Paulistano"",
    ""city"": ""São Paulo"",
    ""state"": ""sp"",
    ""postalCode"": ""01452922"",
    ""municipality"": ""3550308""
  },
  ""phones"": [
    { ""number"": ""+5511971564144"", ""type"": ""MOBILE"" },
    { ""area"": ""11"", ""number"": ""30001234"", ""type"": ""LANDLINE"" }
  ],
  ""emails"": [
    { ""address"": ""fazenda@cnpja.com"", ""type"": ""CORPORATE"" }
  ],
  ""primaryActivity"": {
    ""code"": ""6311900"",
    ""label"": ""Tratamento de dados""
  },
  ""secondaryActivities"": [
    { ""code"": ""6201501"", ""label"": ""Desenvolvimento sob encomenda"" }
  ]
}";

        private string _tempDir;
        private string _previousEnvKey;

        [TestInitialize]
        public void Setup()
        {
            CSharpUtil.ConfigurarModoSilencioso(1);
            UiNotifier.ClearError();
            CNPJaService.ResetConfigForTests();
            _previousEnvKey = Environment.GetEnvironmentVariable("CNPJA_API_KEY");
            Environment.SetEnvironmentVariable("CNPJA_API_KEY", null);
            _tempDir = Path.Combine(Path.GetTempPath(), "CNPJaTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            HttpClientFactory.ResetForTests();
            CNPJaService.ResetConfigForTests();
            Environment.SetEnvironmentVariable("CNPJA_API_KEY", _previousEnvKey);
            try
            {
                if (Directory.Exists(_tempDir))
                {
                    Directory.Delete(_tempDir, true);
                }
            }
            catch
            {
            }
        }

        [TestMethod]
        public void ApiKeyResolution_RespectsPrecedence_AndClearsOverride()
        {
            string configPath = Path.Combine(_tempDir, "CSharpUtil.dll.config");
            File.WriteAllText(configPath, @"<?xml version=""1.0"" encoding=""utf-8""?>
<configuration>
  <appSettings>
    <add key=""CNPJaApiKey"" value=""chave-config"" />
  </appSettings>
</configuration>", Encoding.UTF8);

            CNPJaService.SetConfigPathForTests(configPath);
            Assert.AreEqual("chave-config", CNPJaService.ResolveApiKey());

            Environment.SetEnvironmentVariable("CNPJA_API_KEY", "chave-env");
            Assert.AreEqual("chave-env", CNPJaService.ResolveApiKey());

            CSharpUtil.ConfigurarApiKeyCNPJa("chave-runtime");
            Assert.AreEqual("chave-runtime", CNPJaService.ResolveApiKey());

            // Limpar override volta para env var
            CSharpUtil.ConfigurarApiKeyCNPJa("   ");
            Assert.AreEqual("chave-env", CNPJaService.ResolveApiKey());

            // Limpar env var volta para arquivo config
            Environment.SetEnvironmentVariable("CNPJA_API_KEY", null);
            Assert.AreEqual("chave-config", CNPJaService.ResolveApiKey());

            // Sem arquivo config volta para modo público (null)
            CNPJaService.SetConfigPathForTests(Path.Combine(_tempDir, "inexistente.config"));
            Assert.IsNull(CNPJaService.ResolveApiKey());
        }

        [TestMethod]
        public void NormalizeToLegacyXml_MapsAll25ScalarFieldsAndArrays_WithStrictFormats()
        {
            string xml = CNPJaService.NormalizeToLegacyXml(SampleCnpjaJson);
            Assert.IsFalse(string.IsNullOrEmpty(xml));

            var doc = XDocument.Parse(xml);
            var root = doc.Root;

            Assert.AreEqual("OK", (string)root.Element("status"));
            Assert.AreEqual("2026-12-24T10:19:17.000Z", (string)root.Element("ultima_atualizacao"));
            Assert.AreEqual("37.335.118/0001-80", (string)root.Element("cnpj"));
            Assert.AreEqual("MATRIZ", (string)root.Element("tipo"));
            Assert.AreEqual("Microempresa", (string)root.Element("porte"));
            Assert.AreEqual("CNPJA TECNOLOGIA & SISTEMAS LTDA", (string)root.Element("nome"));
            Assert.AreEqual("Cnpja <Dev>", (string)root.Element("fantasia"));
            Assert.AreEqual("05/06/2020", (string)root.Element("abertura"));
            Assert.AreEqual("206-2 - Sociedade Empresária Limitada", (string)root.Element("natureza_juridica"));
            Assert.AreEqual("Avenida Brig Faria Lima", (string)root.Element("logradouro"));
            Assert.AreEqual("2369", (string)root.Element("numero"));
            Assert.AreEqual("Conj 1102", (string)root.Element("complemento"));
            Assert.AreEqual("01.452-922", (string)root.Element("cep"));
            Assert.AreEqual("Jardim Paulistano", (string)root.Element("bairro"));
            Assert.AreEqual("São Paulo", (string)root.Element("municipio"));
            Assert.AreEqual("SP", (string)root.Element("uf"));
            Assert.AreEqual("fazenda@cnpja.com", (string)root.Element("email"));
            Assert.AreEqual("(11) 97156-4144 / (11) 3000-1234", (string)root.Element("telefone"));
            Assert.AreEqual(string.Empty, (string)root.Element("efr"));
            Assert.AreEqual("ATIVA", (string)root.Element("situacao"));
            Assert.AreEqual("05/06/2020", (string)root.Element("data_situacao"));
            Assert.AreEqual("Sem motivo", (string)root.Element("motivo_situacao"));
            Assert.AreEqual("Em recuperacao", (string)root.Element("situacao_especial"));
            Assert.AreEqual("15/01/2025", (string)root.Element("data_situacao_especial"));
            Assert.AreEqual("1000.50", (string)root.Element("capital_social"));

            // XML escaping check
            StringAssert.Contains(xml, "&amp;");
            StringAssert.Contains(xml, "&lt;Dev&gt;");

            // Arrays
            Assert.AreEqual("63.11-9-00", (string)root.Element("atividade_principal")?.Element("code"));
            Assert.AreEqual("62.01-5-01", (string)root.Element("atividades_secundarias")?.Element("code"));
            Assert.AreEqual(2, root.Elements("qsa").Count());
            Assert.AreEqual("49-Sócio-Administrador", (string)root.Elements("qsa").ElementAt(1).Element("qual"));
        }

        [TestMethod]
        public void NormalizeToLegacyXml_HandlesNullOptionalFields_Branch_AndMissingLegalName()
        {
            string branchJson = @"{
  ""taxId"": ""37335118000260"",
  ""type"": { ""code"": ""BRANCH"", ""label"": ""Filial"" },
  ""company"": { ""legalName"": ""EMPRESA FILIAL LTDA"", ""shareCapital"": null },
  ""tradeName"": null,
  ""status"": { ""label"": ""Baixada"" },
  ""statusReason"": null,
  ""statusSpecial"": null,
  ""statusSpecialDate"": null,
  ""address"": { ""street"": ""Rua A"", ""details"": null, ""postalCode"": ""01001000"", ""city"": ""SP"", ""state"": ""SP"" },
  ""phones"": [],
  ""emails"": []
}";
            string xml = CNPJaService.NormalizeToLegacyXml(branchJson);
            var root = XDocument.Parse(xml).Root;

            Assert.AreEqual("FILIAL", (string)root.Element("tipo"));
            Assert.AreEqual("BAIXADA", (string)root.Element("situacao"));
            Assert.AreEqual("01.001-000", (string)root.Element("cep"));
            Assert.AreEqual(string.Empty, (string)root.Element("fantasia"));
            Assert.AreEqual(string.Empty, (string)root.Element("complemento"));
            Assert.AreEqual(string.Empty, (string)root.Element("telefone"));
            Assert.AreEqual(string.Empty, (string)root.Element("email"));
            Assert.AreEqual(string.Empty, (string)root.Element("capital_social"));

            Assert.AreEqual(string.Empty, CNPJaService.NormalizeToLegacyXml(@"{ ""company"": {} }"));
            Assert.AreEqual(string.Empty, CNPJaService.NormalizeToLegacyXml(string.Empty));
        }

        [TestMethod]
        public void ConsultarCNPJ_InvalidOrBadDv_RejectedLocallyWithoutHttp()
        {
            int calls = 0;
            HttpClientFactory.SetHandlerForTests(new RecordingHttpHandler(req =>
            {
                calls++;
                return new HttpResponseMessage(HttpStatusCode.OK);
            }));

            Assert.AreEqual(string.Empty, CSharpUtil.ConsultarCNPJ(null));
            Assert.AreEqual(string.Empty, CSharpUtil.ConsultarCNPJ(""));
            Assert.AreEqual(string.Empty, CSharpUtil.ConsultarCNPJ("123456"));
            Assert.AreEqual(string.Empty, CSharpUtil.ConsultarCNPJ("11111111111111"));
            Assert.AreEqual(string.Empty, CSharpUtil.ConsultarCNPJ("37335118000181"));

            Assert.AreEqual(0, calls);
            Assert.IsFalse(string.IsNullOrEmpty(CSharpUtil.ObterUltimoErro()));
        }

        [TestMethod]
        public void ConsultarCNPJ_PublicMode_Success_CallsOnlyCNPJaWithoutAuthOrQuery()
        {
            var requests = new List<RecordedRequest>();
            HttpClientFactory.SetHandlerForTests(new RecordingHttpHandler(req =>
            {
                requests.Add(Capture(req));
                return JsonResponse(HttpStatusCode.OK, SampleCnpjaJson);
            }));

            string xml = CSharpUtil.ConsultarCNPJ(ValidCnpjFormatted);

            Assert.AreEqual(1, requests.Count);
            Assert.AreEqual($"https://api.cnpja.com/v2/establishments/{ValidCnpjDigits}", requests[0].Url);
            Assert.IsNull(requests[0].AuthorizationHeader);
            Assert.AreEqual(string.Empty, CSharpUtil.ObterUltimoErro());
            StringAssert.Contains(xml, "<status>OK</status>");
            StringAssert.Contains(xml, "<cep>01.452-922</cep>");
            StringAssert.Contains(xml, "<telefone>(11) 97156-4144 / (11) 3000-1234</telefone>");
        }

        [TestMethod]
        public void ConsultarCNPJ_WithApiKey_SendsAuthorizationOnlyToCNPJa_NeverLeaksSecret()
        {
            const string secretKey = "cnpja-secret-key-xyz-987";
            CSharpUtil.ConfigurarApiKeyCNPJa(secretKey);

            var requests = new List<RecordedRequest>();
            HttpClientFactory.SetHandlerForTests(new RecordingHttpHandler(req =>
            {
                requests.Add(Capture(req));
                if (req.RequestUri.Host.Contains("api.cnpja.com"))
                {
                    return new HttpResponseMessage(HttpStatusCode.Unauthorized)
                    {
                        Content = new StringContent($"invalid key {secretKey}", Encoding.UTF8, "text/plain")
                    };
                }

                if (req.RequestUri.Host.Contains("receitaws.com.br"))
                {
                    return new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    {
                        Content = new StringContent(string.Empty)
                    };
                }

                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<xmlcep><uf>SP</uf></xmlcep>", Encoding.UTF8, "application/xml")
                };
            }));

            string xml = CSharpUtil.ConsultarCNPJ(ValidCnpjDigits);
            Assert.AreEqual(string.Empty, xml);
            Assert.AreEqual(2, requests.Count);
            Assert.AreEqual(secretKey, requests[0].AuthorizationHeader);
            Assert.IsNull(requests[1].AuthorizationHeader);
            Assert.IsFalse(requests[0].AuthorizationHeader.StartsWith("Bearer", StringComparison.OrdinalIgnoreCase));

            string err = CSharpUtil.ObterUltimoErro();
            StringAssert.Contains(err, "CNPJá");
            StringAssert.Contains(err, "ReceitaWS");
            Assert.IsFalse(err.Contains(secretKey));

            // Subsequent unrelated call MUST NOT inherit Authorization header
            ViaCep.GetAddressbyCep("01001000");
            Assert.AreEqual(3, requests.Count);
            Assert.IsNull(requests[2].AuthorizationHeader);
        }

        [TestMethod]
        public void ConsultarCNPJ_FallsBackToReceitaWS_OnHttpErrorsTimeoutAndInvalidPayload()
        {
            var scenarios = new List<Func<HttpResponseMessage>>
            {
                () => new HttpResponseMessage((HttpStatusCode)429) { Content = new StringContent("rate limit") },
                () => new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent("err") },
                () => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Content = new StringContent("down") },
                () => new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent("unauth") },
                () => new HttpResponseMessage(HttpStatusCode.Forbidden) { Content = new StringContent("forbidden") },
                () => new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent("not found") },
                () => new HttpResponseMessage(HttpStatusCode.BadRequest) { Content = new StringContent("bad") },
                () => throw new TaskCanceledException("timeout"),
                () => JsonResponse(HttpStatusCode.OK, "   "),
                () => JsonResponse(HttpStatusCode.OK, "{invalid json"),
                () => JsonResponse(HttpStatusCode.OK, "{\"company\":{}}")
            };

            foreach (var cnpjaBehavior in scenarios)
            {
                var hosts = new List<string>();
                HttpClientFactory.SetHandlerForTests(new RecordingHttpHandler(req =>
                {
                    hosts.Add(req.RequestUri.Host);
                    if (req.RequestUri.Host.Contains("api.cnpja.com"))
                    {
                        return cnpjaBehavior();
                    }

                    Assert.IsTrue(req.RequestUri.Host.Contains("receitaws.com.br"), $"Fallback inesperado: {req.RequestUri}");
                    return JsonResponse(HttpStatusCode.OK, "{\"status\":\"OK\",\"nome\":\"FALLBACK RECEITAWS LTDA\"}");
                }));

                string xml = CSharpUtil.ConsultarCNPJ(ValidCnpjDigits);
                StringAssert.Contains(xml, "FALLBACK RECEITAWS LTDA");
                Assert.AreEqual(string.Empty, CSharpUtil.ObterUltimoErro());
                Assert.IsTrue(hosts.Any(h => h.Contains("api.cnpja.com")));
                Assert.IsTrue(hosts.Any(h => h.Contains("receitaws.com.br")));
                Assert.IsFalse(hosts.Any(h => h.Contains("brasilapi")));
            }
        }

        [TestMethod]
        public void HttpClientFactory_RecordErrorOnFailureFalse_DoesNotPolluteUiNotifier()
        {
            UiNotifier.ClearError();
            HttpClientFactory.SetHandlerForTests(new RecordingHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.NotFound) { Content = new StringContent(string.Empty) }));

            bool ok = HttpClientFactory.GetStringWithRetry(
                "https://api.cnpja.com/v2/establishments/37335118000180",
                "TestContext",
                new Dictionary<string, string> { { "Authorization", "tok-temp" } },
                false,
                out _,
                out int statusCode,
                out string error);

            Assert.IsFalse(ok);
            Assert.AreEqual(404, statusCode);
            StringAssert.Contains(error, "404");
            Assert.AreEqual(string.Empty, UiNotifier.UltimoErro);
        }

        private static HttpResponseMessage JsonResponse(HttpStatusCode status, string body)
        {
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            };
        }

        private static RecordedRequest Capture(HttpRequestMessage req)
        {
            string auth = req.Headers.TryGetValues("Authorization", out var values)
                ? values.FirstOrDefault()
                : null;
            return new RecordedRequest
            {
                Url = req.RequestUri.ToString(),
                AuthorizationHeader = auth
            };
        }

        private sealed class RecordedRequest
        {
            public string Url { get; set; }
            public string AuthorizationHeader { get; set; }
        }

        private sealed class RecordingHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

            public RecordingHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            {
                _handler = handler;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_handler(request));
            }
        }
    }
}
