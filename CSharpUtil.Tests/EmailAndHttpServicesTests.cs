using CSharpUtil.Services;
using CSharpUtil.Validation;
using MailKit.Security;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MimeKit;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CSharpUtil.Tests
{
    [TestClass]
    public class EmailAndHttpServicesTests
    {
        [TestInitialize]
        public void Setup()
        {
            CSharpUtil.ConfigurarModoSilencioso(1);
            UiNotifier.ClearError();
        }

        [TestCleanup]
        public void Cleanup()
        {
            HttpClientFactory.ResetForTests();
        }

        [TestMethod]
        public void EmailKit_ParseAddresses_SocketOptions_AndBodyBuilder()
        {
            var addresses = EmailKit.ParseAddresses("a@test.com; b@test.com,  c@test.com ; ").ToList();
            CollectionAssert.AreEqual(new[] { "a@test.com", "b@test.com", "c@test.com" }, addresses);

            Assert.AreEqual(SecureSocketOptions.SslOnConnect, EmailKit.ResolveSocketOptions(465, 1));
            Assert.AreEqual(SecureSocketOptions.StartTls, EmailKit.ResolveSocketOptions(587, 1));
            Assert.AreEqual(SecureSocketOptions.StartTlsWhenAvailable, EmailKit.ResolveSocketOptions(587, 0));
            Assert.AreEqual(SslProtocols.Tls12, EmailKit.ResolveSslProtocols());

            var plainBuilder = new BodyBuilder();
            EmailKit.PopulateBody(plainBuilder, "Linha 1\r\nLinha 2 <ok>");
            Assert.AreEqual("Linha 1\r\nLinha 2 <ok>", plainBuilder.TextBody);
            StringAssert.Contains(plainBuilder.HtmlBody, "Linha 1<br/>Linha 2 &lt;ok&gt;");

            var htmlBuilder = new BodyBuilder();
            EmailKit.PopulateBody(htmlBuilder, "<p>Olá <b>Mundo</b></p><p>Fim</p>");
            StringAssert.Contains(htmlBuilder.HtmlBody, "<b>Mundo</b>");
            StringAssert.Contains(htmlBuilder.TextBody, "Olá Mundo");
        }

        [TestMethod]
        public void EmailKit_Validations_RejectMissingRequiredFields()
        {
            var kit = new EmailKit();
            Assert.IsFalse(kit.Send("Nome", "", "dst@test.com", "", "", "Assunto", "Corpo", "", "u", "p", "smtp.test", 587, 1, 1, 0));
            Assert.IsFalse(kit.Send("Nome", "src@test.com", "dst@test.com", "", "", "Assunto", "Corpo", "", "u", "p", "", 587, 1, 1, 0));
            Assert.IsFalse(kit.Send("Nome", "src@test.com", "dst@test.com", "", "", "Assunto", "Corpo", "", "u", "p", "smtp.test", 0, 1, 1, 0));
            Assert.IsFalse(kit.Send("Nome", "src@test.com", "", "", "", "Assunto", "Corpo", "", "u", "p", "smtp.test", 587, 1, 1, 0));
            Assert.IsFalse(kit.SendOAuth2("Nome", "src@test.com", "dst@test.com", "", "", "Assunto", "Corpo", "", "u", "", "smtp.test", 587, 1));
            StringAssert.Contains(UiNotifier.UltimoErro, "XOAUTH2");
        }

        [TestMethod]
        public void EmailKit_SendOAuth2_AuthenticatesWithXOAUTH2AgainstLocalMockSmtp()
        {
            using (var mock = new LocalMockSmtpServer())
            {
                bool sent = new EmailKit().SendOAuth2(
                    "Fewwords",
                    "erp@fewwords.test",
                    "destino@fewwords.test",
                    "copia@fewwords.test",
                    "",
                    "Teste OAuth2",
                    "<p>Mensagem <b>XOAUTH2</b></p>",
                    "",
                    "erp@fewwords.test",
                    "token-oauth2-abc",
                    "127.0.0.1",
                    mock.Port,
                    enableSsl: 0);

                Assert.IsTrue(sent, UiNotifier.UltimoErro);
                Assert.IsTrue(mock.ReceivedCommands.Any(c => c.StartsWith("AUTH XOAUTH2", StringComparison.OrdinalIgnoreCase)));
                Assert.IsTrue(mock.DataReceived);
            }
        }

        [TestMethod]
        public void EmailKit_ConnectionFailure_LogsSocketModeWithoutExposingSecret()
        {
            const string secretPassword = "super-secret-password-999";
            int unusedPort;
            var listener = new TcpListener(IPAddress.Loopback, 0);
            try
            {
                listener.Start();
                unusedPort = ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }

            bool sent = new EmailKit().Send(
                "Fewwords",
                "erp@fewwords.test",
                "destino@fewwords.test",
                "",
                "",
                "Teste Falha",
                "Corpo",
                "",
                "erp@fewwords.test",
                secretPassword,
                "127.0.0.1",
                unusedPort,
                autentication: 1,
                enableSsl: 0,
                useDefaultCredentials: 0);

            Assert.IsFalse(sent);
            StringAssert.Contains(UiNotifier.UltimoErro, "host=127.0.0.1");
            StringAssert.Contains(UiNotifier.UltimoErro, "socket=StartTlsWhenAvailable");
            Assert.IsFalse(UiNotifier.UltimoErro.Contains(secretPassword));
        }

        [TestMethod]
        public void EmailKit_ResolveSslProtocols_AndFormatExceptionMessage()
        {
            SslProtocols protocols = EmailKit.ResolveSslProtocols();
            Assert.AreEqual(SslProtocols.Tls12, protocols);
            Assert.AreNotEqual(SslProtocols.None, protocols);

            var inner = new ArgumentException("The specified value is not valid in the 'SslProtocolType' enumeration.", "sslProtocolType");
            var outer = new SslHandshakeException("An error occurred while attempting to establish an SSL or TLS connection.\r\n\r\nThis usually means that the SSL certificate...", inner);

            string formatted = EmailKit.FormatExceptionMessage(outer);
            Assert.IsFalse(formatted.Contains("\r"));
            Assert.IsFalse(formatted.Contains("\n"));
            StringAssert.Contains(formatted, "An error occurred while attempting to establish an SSL or TLS connection.");
            StringAssert.Contains(formatted, "SslProtocolType");
        }

        [TestMethod]
        public void DeOlhonoImpostoWs_BuildUrl_EscapesAndHandlesHttpResponses()
        {
            string url = DeOlhonoImpostoWs.BuildProdutosUrl("tok+1", "11.222.333/0001-81", "12345678", "SP", "0", "A&B", "Café Especial", "UN", "10,50", "SEM GTIN");
            StringAssert.Contains(url, "token=tok%2B1");
            StringAssert.Contains(url, "codigoInterno=A%26B");
            StringAssert.Contains(url, "descricao=Caf%C3%A9%20Especial");

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"Codigo\":\"12345678\",\"UF\":\"SP\",\"Nacional\":13.45}", Encoding.UTF8, "application/json")
                }));
            string xml = DeOlhonoImpostoWs.ConsultarIBPTProdutos("tok", "11222333000181", "12345678", "SP", "0", "1", "DESC", "UN", "10.00", "SEM GTIN");
            StringAssert.Contains(xml, "<Codigo>12345678</Codigo>");

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage((HttpStatusCode)429) { Content = new StringContent(string.Empty) }));
            Assert.AreEqual(string.Empty, DeOlhonoImpostoWs.ConsultarIBPTProdutos("tok", "11222333000181", "12345678", "SP", "0", "1", "DESC", "UN", "10.00", "SEM GTIN"));
            StringAssert.Contains(UiNotifier.UltimoErro, "429");
        }

        [TestMethod]
        public void ViaCep_ValidatesInputs_AndHandlesHttpErrorsAndTimeout()
        {
            Assert.AreEqual(string.Empty, ViaCep.GetAddressbyCep("123"));
            Assert.AreEqual(string.Empty, ViaCep.GetCepByAddress("S", "São Paulo", "Paulista"));
            Assert.AreEqual(string.Empty, ViaCep.GetCepByAddress("SP", "SP", "Paulista"));

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<xmlcep><logradouro>Praça da Sé</logradouro></xmlcep>", Encoding.UTF8, "application/xml")
                }));
            StringAssert.Contains(ViaCep.GetAddressbyCep("01001-000"), "Praça da Sé");

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.InternalServerError) { ReasonPhrase = "Boom", Content = new StringContent(string.Empty) }));
            Assert.AreEqual(string.Empty, ViaCep.GetCepByAddress("SP", "São Paulo", "Paulista"));
            StringAssert.Contains(UiNotifier.UltimoErro, "500");

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ => throw new TaskCanceledException("timeout")));
            Assert.AreEqual(string.Empty, ViaCep.GetAddressbyCep("01001000"));
            StringAssert.Contains(UiNotifier.UltimoErro, "Timeout");
        }

        [TestMethod]
        public void ReceitaWS_ValidatesCnpj_AndHandlesSuccessError429And500()
        {
            Assert.IsTrue(ReceitaWS.IsValidCnpj("11222333000181"));
            Assert.IsFalse(ReceitaWS.IsValidCnpj("11111111111111"));
            Assert.IsFalse(ReceitaWS.IsValidCnpj("11222333000182"));
            Assert.AreEqual(string.Empty, ReceitaWS.ConsultarCNPJ("11.111.111/1111-11"));

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"status\":\"OK\",\"nome\":\"FEWWORDS LTDA\",\"uf\":\"SP\"}", Encoding.UTF8, "application/json")
                }));
            string xml = ReceitaWS.ConsultarCNPJ("11.222.333/0001-81");
            StringAssert.Contains(xml, "<nome>FEWWORDS LTDA</nome>");

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"status\":\"ERROR\",\"message\":\"CNPJ não encontrado\"}", Encoding.UTF8, "application/json")
                }));
            Assert.AreEqual(string.Empty, ReceitaWS.ConsultarCNPJ("11222333000181"));
            StringAssert.Contains(UiNotifier.UltimoErro, "ERROR");

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage((HttpStatusCode)429) { Content = new StringContent(string.Empty) }));
            Assert.AreEqual(string.Empty, ReceitaWS.ConsultarCNPJ("11222333000181"));
            StringAssert.Contains(UiNotifier.UltimoErro, "429");

            HttpClientFactory.SetHandlerForTests(new DelegateHttpHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.InternalServerError) { Content = new StringContent(string.Empty) }));
            Assert.AreEqual(string.Empty, ReceitaWS.ConsultarCNPJ("11222333000181"));
            StringAssert.Contains(UiNotifier.UltimoErro, "500");
        }

        private sealed class DelegateHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

            public DelegateHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            {
                _handler = handler;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_handler(request));
            }
        }

        private sealed class LocalMockSmtpServer : IDisposable
        {
            private readonly TcpListener _listener;
            private readonly CancellationTokenSource _cts = new CancellationTokenSource();
            private readonly Task _loopTask;

            public int Port { get; }
            public List<string> ReceivedCommands { get; } = new List<string>();
            public bool DataReceived { get; private set; }

            public LocalMockSmtpServer()
            {
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
                _loopTask = Task.Run(() => AcceptAsync(_cts.Token));
            }

            private async Task AcceptAsync(CancellationToken ct)
            {
                try
                {
                    using (var client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false))
                    using (var stream = client.GetStream())
                    using (var reader = new StreamReader(stream, Encoding.ASCII, false, 1024, leaveOpen: true))
                    using (var writer = new StreamWriter(stream, Encoding.ASCII, 1024, leaveOpen: true) { NewLine = "\r\n", AutoFlush = true })
                    {
                        await writer.WriteLineAsync("220 localhost Mock SMTP").ConfigureAwait(false);
                        bool inData = false;

                        while (!ct.IsCancellationRequested)
                        {
                            string line = await reader.ReadLineAsync().ConfigureAwait(false);
                            if (line == null) break;

                            if (inData)
                            {
                                if (line == ".")
                                {
                                    inData = false;
                                    DataReceived = true;
                                    await writer.WriteLineAsync("250 OK queued").ConfigureAwait(false);
                                }
                                continue;
                            }

                            ReceivedCommands.Add(line);
                            if (line.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase))
                            {
                                await writer.WriteLineAsync("250-localhost").ConfigureAwait(false);
                                await writer.WriteLineAsync("250-AUTH PLAIN LOGIN XOAUTH2").ConfigureAwait(false);
                                await writer.WriteLineAsync("250 SIZE 10485760").ConfigureAwait(false);
                            }
                            else if (line.StartsWith("AUTH XOAUTH2", StringComparison.OrdinalIgnoreCase))
                            {
                                await writer.WriteLineAsync("235 2.7.0 Authentication successful").ConfigureAwait(false);
                            }
                            else if (line.StartsWith("MAIL FROM", StringComparison.OrdinalIgnoreCase) ||
                                     line.StartsWith("RCPT TO", StringComparison.OrdinalIgnoreCase) ||
                                     line.StartsWith("RSET", StringComparison.OrdinalIgnoreCase))
                            {
                                await writer.WriteLineAsync("250 OK").ConfigureAwait(false);
                            }
                            else if (line.Equals("DATA", StringComparison.OrdinalIgnoreCase))
                            {
                                inData = true;
                                await writer.WriteLineAsync("354 Start mail input").ConfigureAwait(false);
                            }
                            else if (line.Equals("QUIT", StringComparison.OrdinalIgnoreCase))
                            {
                                await writer.WriteLineAsync("221 Bye").ConfigureAwait(false);
                                break;
                            }
                            else
                            {
                                await writer.WriteLineAsync("250 OK").ConfigureAwait(false);
                            }
                        }
                    }
                }
                catch
                {
                }
            }

            public void Dispose()
            {
                _cts.Cancel();
                _listener.Stop();
                try { _loopTask.Wait(1000); } catch { }
                _cts.Dispose();
            }
        }
    }
}
