using CSharpUtil.Motoboy;
using CSharpUtil.Services;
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

namespace CSharpUtil.Tests
{
    [TestClass]
    public class VivaMotoFilesAndLogTests
    {
        private string _tempDir;

        [TestInitialize]
        public void Setup()
        {
            CSharpUtil.ConfigurarModoSilencioso(1);
            CSharpUtil.MtbFinalizar();
            _tempDir = Path.Combine(Path.GetTempPath(), "CSharpUtilMiscTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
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
        public void VivaMoto_Envelope_NonJson_401Vs503_NoVerboseLogOnSuccess_AndRedaction()
        {
            var capturedBodies = new List<string>();
            Func<HttpRequestMessage, HttpResponseMessage> responder = req =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("{\"sucesso\":true,\"totalErros\":0}", Encoding.UTF8, "application/json")
                };

            var handler = new RecordingHttpHandler(req =>
            {
                string body = req.Content != null ? req.Content.ReadAsStringAsync().Result : string.Empty;
                capturedBodies.Add(body);
                return responder(req);
            });

            string logDir = Path.Combine(Path.GetDirectoryName(typeof(LogService).Assembly.Location), "Log");
            string httpLogFile = Path.Combine(logDir, $"{DateTime.Now:yyyy-MM-dd}_VivaMoto_HTTP.log");
            long beforeLen = File.Exists(httpLogFile) ? new FileInfo(httpLogFile).Length : 0;

            using (var svc = new VivaMotoApiService("https://mock.vivamoto.test", "secret-key-123", handler))
            {
                Assert.AreEqual(1, svc.EnviarOrdens("{\"id\":1}"));
                Assert.AreEqual(1, svc.AtualizarStatus("{\"atualizacoes\":[{\"idOs\":\"1\"}]}"));
                Assert.AreEqual("{\"ordens\":[{\"id\":1}]}", capturedBodies[0]);
                StringAssert.Contains(capturedBodies[1], "\"updates\":");

                long afterSuccessLen = File.Exists(httpLogFile) ? new FileInfo(httpLogFile).Length : 0;
                Assert.AreEqual(beforeLen, afterSuccessLen);

                responder = _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent("<html>erro não json</html>", Encoding.UTF8, "text/html")
                };
                Assert.AreEqual(0, svc.EnviarOrdens("[{\"id\":2}]"));
                StringAssert.Contains(svc.ObterUltimoErro(), "não-JSON");

                responder = _ => new HttpResponseMessage(HttpStatusCode.Unauthorized) { Content = new StringContent(string.Empty) };
                Assert.AreEqual(0, svc.Login("chave-invalida"));
                Assert.AreEqual(string.Empty, svc.AuthToken);
                StringAssert.Contains(svc.ObterUltimoErro(), "401");

                responder = _ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { ReasonPhrase = "Maintenance", Content = new StringContent(string.Empty) };
                Assert.AreEqual(0, svc.Login("chave-ok"));
                Assert.AreEqual("chave-ok", svc.AuthToken);
                StringAssert.Contains(svc.ObterUltimoErro(), "503");

                string redacted = VivaMotoApiService.RedigirDadosSensiveis("X-Sync-Key: abc123\r\n{\"senha\":\"1234\",\"token\":\"xyz\"}");
                Assert.IsFalse(redacted.Contains("abc123"));
                Assert.IsFalse(redacted.Contains("1234"));
                Assert.IsFalse(redacted.Contains("xyz"));
                StringAssert.Contains(redacted, "[REDACTED]");

                Assert.AreEqual(VivaMotoApiService.ComputePasswordHash("abc"), svc.ObterSenhaHash("abc"));
                Assert.AreEqual(VivaMotoApiService.ComputePasswordHash("abc"), CSharpUtil.MtbObterSenhaHash("abc"));
            }
        }

        [TestMethod]
        public void VivaMoto_MultiThreadedAccess_DoesNotThrow()
        {
            CSharpUtil.MtbInicializarAPI("https://mock.vivamoto.test", "k1");
            Parallel.For(0, 20, i =>
            {
                CSharpUtil.MtbConfigurarChave("key-" + i);
                Assert.IsNotNull(CSharpUtil.MtbObterToken());
                Assert.IsNotNull(CSharpUtil.MtbObterUltimoErro());
                Assert.IsNotNull(CSharpUtil.MtbObterUltimaResposta());
                _ = CSharpUtil.MtbEstaConectado();
            });
            CSharpUtil.MtbFinalizar();
        }

        [TestMethod]
        public void DosFiles_Operations_GetFiles_AndRootDirectory()
        {
            string sub = Path.Combine(_tempDir, "sub");
            Assert.IsTrue(DosFiles.DirectoryCreate(sub));
            Assert.IsTrue(DosFiles.DirectoryExists(sub));

            string f1 = Path.Combine(_tempDir, "a.txt");
            string f2 = Path.Combine(sub, "b.txt");
            File.WriteAllText(f1, "a");
            File.WriteAllText(f2, "b");

            Assert.IsTrue(DosFiles.FileExists(f1));
            string listed = DosFiles.GetFiles(_tempDir, "*.txt", 1);
            StringAssert.Contains(listed, "a.txt");
            StringAssert.Contains(listed, "b.txt");

            Assert.AreEqual(string.Empty, DosFiles.GetDirectory(@"C:\"));
            Assert.AreEqual("b.txt", DosFiles.GetFileName(f2));
            Assert.IsTrue(DosFiles.FileDelete(f1));
            Assert.IsFalse(DosFiles.FileExists(f1));
            Assert.IsTrue(DosFiles.DirectoryDelete(sub, 1));
            Assert.IsFalse(DosFiles.DirectoryExists(sub));

            CSharpUtil.ConfigurarModoSilencioso(0);
            try
            {
                string missing = Path.Combine(_tempDir, "nao_existe");
                Assert.AreEqual(string.Empty, DosFiles.GetFiles(missing, "*.xml", 1));
                StringAssert.Contains(CSharpUtil.ObterUltimoErro(), "não encontrado");
            }
            finally
            {
                CSharpUtil.ConfigurarModoSilencioso(1);
            }
        }

        [TestMethod]
        public void LogService_ConcurrentWrites_AndCleanupOldLogs()
        {
            string oldLog = Path.Combine(_tempDir, "old.log");
            string freshLog = Path.Combine(_tempDir, "fresh.log");
            File.WriteAllText(oldLog, "old");
            File.WriteAllText(freshLog, "fresh");
            File.SetLastWriteTimeUtc(oldLog, DateTime.UtcNow.AddDays(-45));

            LogService.CleanupOldLogs(_tempDir, 30);
            Assert.IsFalse(File.Exists(oldLog));
            Assert.IsTrue(File.Exists(freshLog));

            Parallel.For(0, 10, i =>
            {
                LogService.Add($"Teste concorrente {i}");
                LogService.AddToSubfolder($"Sub teste {i}", "UnitTest");
            });
        }

        private sealed class RecordingHttpHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

            public RecordingHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
            {
                _responder = responder;
            }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                return Task.FromResult(_responder(request));
            }
        }
    }
}
