using CSharpUtil.Services;
using CSharpUtil.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CSharpUtil.Tests
{
    [TestClass]
    public class DllExportBoundaryTests
    {
        private string _tempDir;

        [TestInitialize]
        public void Setup()
        {
            CSharpUtil.ConfigurarModoSilencioso(1);
            CSharpUtil.MtbFinalizar();
            UiNotifier.ClearError();
            _tempDir = Path.Combine(Path.GetTempPath(), "CSharpUtilTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            HttpClientFactory.ResetForTests();
            CSharpUtil.MtbFinalizar();
            try
            {
                if (Directory.Exists(_tempDir))
                    Directory.Delete(_tempDir, true);
            }
            catch
            {
            }
        }

        [TestMethod]
        public void AllExports_HandleNullAndEmptyInputs_WithoutExceptionsOrNullReturns()
        {
            Assert.IsNotNull(CSharpUtil.ObterUltimoErro());
            Assert.IsNotNull(CSharpUtil.ObterVersaoDLL());
            Assert.IsNotNull(CSharpUtil.ObterInfoVersao());
            Assert.AreEqual(string.Empty, CSharpUtil.ExportPdf(null, null, null));
            Assert.AreEqual(string.Empty, CSharpUtil.ExportExcel(null, null, null, 0));
            Assert.IsFalse(CSharpUtil.SendEmail(null, null, null, null, null, null, null, null, null, null, null, 0, 0, 0, 0));
            Assert.IsFalse(CSharpUtil.SendEmailOAuth2(null, null, null, null, null, null, null, null, null, null, null, 0, 0));
            Assert.IsNotNull(CSharpUtil.NewGuid());
            Assert.AreEqual(string.Empty, CSharpUtil.TextToUTF8(null));
            Assert.AreEqual(string.Empty, CSharpUtil.TextToUTF8(string.Empty));
            Assert.AreEqual(string.Empty, CSharpUtil.UTF8ToText(null));
            Assert.AreEqual(string.Empty, CSharpUtil.UTF8ToText(string.Empty));
            Assert.AreEqual(string.Empty, CSharpUtil.Code128(null, null));
            Assert.AreEqual(string.Empty, CSharpUtil.CodeInter25(null, null));
            Assert.AreEqual(string.Empty, CSharpUtil.CodeQR(null, null));
            Assert.IsFalse(CSharpUtil.DirectoryExists(null));
            Assert.IsFalse(CSharpUtil.DirectoryCreate(null));
            Assert.IsFalse(CSharpUtil.DirectoryDelete(null, 0));
            Assert.AreEqual(string.Empty, CSharpUtil.GetFiles(null, null, 0));
            Assert.IsFalse(CSharpUtil.FileExists(null));
            Assert.IsFalse(CSharpUtil.FileDelete(null));
            Assert.AreEqual(string.Empty, CSharpUtil.GetDirectory(null));
            Assert.AreEqual(string.Empty, CSharpUtil.GetFileName(null));
            Assert.AreEqual(string.Empty, CSharpUtil.ViaCepGetAddressByCep(null));
            Assert.AreEqual(string.Empty, CSharpUtil.ViaCepGetCepByAddress(null, null, null));
            Assert.AreEqual(string.Empty, CSharpUtil.ConsultarCNPJ(null));
            CSharpUtil.ConfigurarApiKeyCNPJa(null);
            Assert.AreEqual(string.Empty, CSharpUtil.ConsultarIBPTProdutos(null, null, null, null, null, null, null, null, null, null));

            Assert.AreEqual(0, CSharpUtil.MtbLogin(null));
            Assert.AreEqual(0, CSharpUtil.MtbEnviarOS(null));
            Assert.AreEqual(0, CSharpUtil.MtbEnviarOSLote(null));
            Assert.AreEqual(0, CSharpUtil.MtbAtualizarStatus(null));
            Assert.AreEqual(0, CSharpUtil.MtbEnviarEmpresa(null));
            Assert.AreEqual(0, CSharpUtil.MtbEnviarUsuario(null));
            Assert.AreEqual(string.Empty, CSharpUtil.MtbObterSenhaHash(null));
            Assert.IsNotNull(CSharpUtil.MtbObterUltimoErro());
            Assert.AreEqual(string.Empty, CSharpUtil.MtbObterUltimaResposta());
            Assert.AreEqual(string.Empty, CSharpUtil.MtbObterToken());
            Assert.IsFalse(CSharpUtil.MtbEstaConectado());
            Assert.AreEqual(string.Empty, CSharpUtil.MtbJsonEscape(null));
            CSharpUtil.MtbInicializarAPI(null, null);
            CSharpUtil.MtbConfigurarChave(null);
            CSharpUtil.MtbFinalizar();
        }

        [TestMethod]
        public void ConfigurarModoSilencioso_TogglesFlag_AndRecordsError()
        {
            CSharpUtil.ConfigurarModoSilencioso(1);
            Assert.IsTrue(UiNotifier.ModoSilencioso);

            UiNotifier.NotifyError("Teste", "Falha silenciosa");
            Assert.AreEqual("Falha silenciosa", CSharpUtil.ObterUltimoErro());

            var sb = new StringBuilder(64);
            int len = CSharpUtil.ObterUltimoErroBuffer(sb, sb.Capacity);
            Assert.AreEqual(Encoding.GetEncoding(1252).GetByteCount("Falha silenciosa"), len);
            Assert.AreEqual("Falha silenciosa", sb.ToString());

            CSharpUtil.ConfigurarModoSilencioso(0);
            Assert.IsFalse(UiNotifier.ModoSilencioso);
            CSharpUtil.ConfigurarModoSilencioso(1);
        }

        [TestMethod]
        public void WriteToBuffer_HandlesExactFit_Overflow_AndInvalidArgs()
        {
            Assert.AreEqual(-1, CSharpUtil.WriteToBuffer("abc", null, 10));
            Assert.AreEqual(-1, CSharpUtil.WriteToBuffer("abc", new StringBuilder(10), 0));

            string accented = "açãoç";
            int byteLen = Encoding.GetEncoding(1252).GetByteCount(accented);
            var exactBuffer = new StringBuilder(byteLen + 1);
            int written = CSharpUtil.WriteToBuffer(accented, exactBuffer, byteLen + 1);
            Assert.AreEqual(byteLen, written);
            Assert.AreEqual(accented, exactBuffer.ToString());

            var smallBuffer = new StringBuilder(byteLen);
            smallBuffer.Append("anterior");
            int overflow = CSharpUtil.WriteToBuffer(accented, smallBuffer, byteLen);
            Assert.AreEqual(-1, overflow);
            Assert.AreEqual(string.Empty, smallBuffer.ToString());
            StringAssert.Contains(CSharpUtil.ObterUltimoErro(), $"{byteLen + 1} bytes");
        }

        [TestMethod]
        public void BufferExports_MtbJsonEscape_GetFiles_ObterErro_WorkAsExpected()
        {
            var sb = new StringBuilder(256);
            int escapedLen = CSharpUtil.MtbJsonEscapeBuffer("a\"b\nc", sb, sb.Capacity);
            Assert.IsTrue(escapedLen > 0);
            Assert.AreEqual("a\\\"b\\nc", sb.ToString());

            var tiny = new StringBuilder(4);
            Assert.AreEqual(-1, CSharpUtil.MtbJsonEscapeBuffer("a\"b\nc", tiny, 4));
            StringAssert.Contains(CSharpUtil.ObterUltimoErro(), "Buffer insuficiente");

            string sampleFile = Path.Combine(_tempDir, "sample.txt");
            File.WriteAllText(sampleFile, "ok");

            int filesLen = CSharpUtil.GetFilesBuffer(_tempDir, "*.txt", 0, sb, sb.Capacity);
            Assert.IsTrue(filesLen > 0);
            StringAssert.Contains(sb.ToString(), "sample.txt");
            Assert.AreEqual(-1, CSharpUtil.GetFilesBuffer(_tempDir, "*.txt", 0, tiny, 5));

            Assert.IsTrue(CSharpUtil.MtbObterUltimoErroBuffer(sb, sb.Capacity) > 0);
            Assert.AreEqual("Cliente não inicializado", sb.ToString());
            Assert.AreEqual(-1, CSharpUtil.MtbObterUltimoErroBuffer(tiny, 5));

            Assert.AreEqual(0, CSharpUtil.MtbObterUltimaRespostaBuffer(sb, sb.Capacity));
            Assert.AreEqual(string.Empty, sb.ToString());
        }

        [TestMethod]
        public void BufferExports_HttpServices_SufficientAndInsufficientBuffers()
        {
            HttpClientFactory.SetHandlerForTests(new StubHttpHandler((req, ct) =>
            {
                string url = req.RequestUri.ToString();
                if (url.Contains("viacep"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("<xmlcep><cep>01001-000</cep><uf>SP</uf></xmlcep>", Encoding.UTF8, "application/xml")
                    };
                }
                if (url.Contains("api.cnpja.com"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"taxId\":\"11222333000181\",\"company\":{\"legalName\":\"EMPRESA TESTE LTDA\"},\"status\":{\"label\":\"Ativa\"},\"type\":{\"code\":\"HEAD\",\"label\":\"Matriz\"}}", Encoding.UTF8, "application/json")
                    };
                }
                if (url.Contains("receitaws"))
                {
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("{\"status\":\"OK\",\"nome\":\"EMPRESA TESTE LTDA\"}", Encoding.UTF8, "application/json")
                    };
                }
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"Codigo\":\"12345678\",\"UF\":\"SP\",\"Nacional\":10.5}", Encoding.UTF8, "application/json")
                };
            }));

            var sb = new StringBuilder(1024);
            var tiny = new StringBuilder(10);

            Assert.IsTrue(CSharpUtil.ViaCepGetAddressByCepBuffer("01001-000", sb, sb.Capacity) > 0);
            StringAssert.Contains(sb.ToString(), "01001-000");
            Assert.AreEqual(-1, CSharpUtil.ViaCepGetAddressByCepBuffer("01001-000", tiny, 10));

            Assert.IsTrue(CSharpUtil.ConsultarCNPJBuffer("11222333000181", sb, sb.Capacity) > 0);
            StringAssert.Contains(sb.ToString(), "EMPRESA TESTE LTDA");
            Assert.AreEqual(-1, CSharpUtil.ConsultarCNPJBuffer("11222333000181", tiny, 10));

            Assert.IsTrue(CSharpUtil.ConsultarIBPTProdutosBuffer("tok", "11222333000181", "12345678", "SP", "0", "1", "PROD", "UN", "10.00", "SEM GTIN", sb, sb.Capacity) > 0);
            StringAssert.Contains(sb.ToString(), "12345678");
            Assert.AreEqual(-1, CSharpUtil.ConsultarIBPTProdutosBuffer("tok", "11222333000181", "12345678", "SP", "0", "1", "PROD", "UN", "10.00", "SEM GTIN", tiny, 10));
        }

        private sealed class StubHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> _responder;

            public StubHttpHandler(Func<HttpRequestMessage, CancellationToken, HttpResponseMessage> responder)
            {
                _responder = responder;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_responder(request, cancellationToken));
            }
        }
    }
}
