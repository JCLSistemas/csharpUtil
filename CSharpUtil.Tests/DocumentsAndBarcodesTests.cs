using CSharpUtil.Services;
using iTextSharp.text.pdf;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OfficeOpenXml;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CSharpUtil.Tests
{
    [TestClass]
    public class DocumentsAndBarcodesTests
    {
        private string _tempDir;

        [TestInitialize]
        public void Setup()
        {
            CSharpUtil.ConfigurarModoSilencioso(1);
            _tempDir = Path.Combine(Path.GetTempPath(), "CSharpUtilDocsTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TestCleanup]
        public void Cleanup()
        {
            try
            {
                if (Directory.Exists(_tempDir))
                    Directory.Delete(_tempDir, true);
            }
            catch
            {
            }
        }

        private string CreateTestPng(string fileName, int width, int height)
        {
            string path = Path.Combine(_tempDir, fileName);
            using (var bmp = new Bitmap(width, height))
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.DrawRectangle(Pens.Black, 1, 1, Math.Max(1, width - 3), Math.Max(1, height - 3));
                bmp.Save(path, ImageFormat.Png);
            }
            return path;
        }

        private static bool HasBmpMagicHeader(string path)
        {
            byte[] header = new byte[2];
            using (var fs = File.OpenRead(path))
            {
                if (fs.Read(header, 0, header.Length) != 2)
                    return false;
            }
            return header[0] == 0x42 && header[1] == 0x4D;
        }

        private static bool HasPngMagicHeader(string path)
        {
            byte[] header = new byte[8];
            using (var fs = File.OpenRead(path))
            {
                if (fs.Read(header, 0, header.Length) != 8)
                    return false;
            }
            return header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47
                && header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A;
        }

        [TestMethod]
        public void General_RoundTrip_Guid_AndVersionInfo()
        {
            string original = "Atenção: Promoção nº 10 — café!";
            string encoded = General.Utf8ToText(original);
            string decoded = General.TextToUtf8(encoded);
            Assert.AreEqual(original, decoded);

            Assert.AreEqual(encoded, CSharpUtil.UTF8ToText(original));
            Assert.AreEqual(original, CSharpUtil.TextToUTF8(encoded));

            Assert.IsTrue(Guid.TryParse(General.NewGuid(), out _));
            StringAssert.Contains(General.ObterInfoVersao(), "Versão:");
            StringAssert.Contains(General.ObterInfoVersao(), "Build:");
            StringAssert.Contains(General.ObterInfoVersao(), Environment.Is64BitProcess ? "x64" : "x86");
            StringAssert.Contains(General.ObterInfoVersao(), ".NET:");
            Assert.IsFalse(string.IsNullOrWhiteSpace(General.ObterVersaoDLL()));
        }

        [TestMethod]
        public void Pdf_SingleImage_MultiImageDistinctSizes_PasswordNoLock_AndInvalidInput()
        {
            string img1 = CreateTestPng("img1.png", 200, 100);
            string img2 = CreateTestPng("img2.png", 120, 300);

            string singlePdf = Path.Combine(_tempDir, "single.pdf");
            Assert.AreEqual(singlePdf, Pdf.Generate(img1, singlePdf, ""));
            Assert.IsTrue(File.Exists(singlePdf));
            using (var reader = new PdfReader(singlePdf))
            {
                Assert.AreEqual(1, reader.NumberOfPages);
            }

            string multiPdf = Path.Combine(_tempDir, "multi.pdf");
            Assert.AreEqual(multiPdf, Pdf.Generate(img1 + ";" + img2, multiPdf, ""));
            using (var reader = new PdfReader(multiPdf))
            {
                Assert.AreEqual(2, reader.NumberOfPages);
                var p1 = reader.GetPageSize(1);
                var p2 = reader.GetPageSize(2);
                Assert.AreNotEqual(p1.Width, p2.Width);
                Assert.AreNotEqual(p1.Height, p2.Height);
            }

            string protectedPdf = Path.Combine(_tempDir, "protected.pdf");
            Assert.AreEqual(protectedPdf, Pdf.Generate(img1, protectedPdf, "segredo123"));
            using (var reader = new PdfReader(protectedPdf, Encoding.UTF8.GetBytes("segredo123")))
            {
                Assert.AreEqual(1, reader.NumberOfPages);
                Assert.IsTrue(reader.IsEncrypted());
            }
            File.Delete(protectedPdf);
            Assert.IsFalse(File.Exists(protectedPdf));

            Assert.AreEqual(string.Empty, Pdf.Generate(Path.Combine(_tempDir, "nao-existe.png"), Path.Combine(_tempDir, "inv.pdf"), ""));
        }

        [TestMethod]
        public void Excel_Windows1252Accents_SanitizedSheet_Timestamp24h_BoldHeaderAndAutoFilter()
        {
            string tsvPath = Path.Combine(_tempDir, "dados.txt");
            string content = "Descrição\tPreço\r\nCafé Torrado\t12,50\r\nAção Especial\t99,90\r\n";
            File.WriteAllText(tsvPath, content, Encoding.GetEncoding(1252));

            string baseDest = Path.Combine(_tempDir, "RelatorioVenda");
            string xlsxPath = new Excel().Generate(tsvPath, baseDest, "Vendas:2026/01?*[Teste] Nome Muito Longo", 0);

            Assert.IsFalse(string.IsNullOrEmpty(xlsxPath));
            Assert.IsTrue(File.Exists(xlsxPath));
            string fileName = Path.GetFileName(xlsxPath);
            Assert.IsFalse(fileName.Contains(";"));
            Assert.IsTrue(Regex.IsMatch(fileName, @"^RelatorioVenda_\d{4}-\d{2}-\d{2}_\d{2}-\d{2}-\d{2}\.xlsx$"));

            using (var package = new ExcelPackage(new FileInfo(xlsxPath)))
            {
                var sheet = package.Workbook.Worksheets[1];
                Assert.IsTrue(sheet.Name.Length <= 31);
                Assert.IsFalse(Regex.IsMatch(sheet.Name, @"[:\\/?*\[\]]"));
                Assert.AreEqual("Descrição", sheet.Cells[1, 1].Text);
                Assert.AreEqual("Café Torrado", sheet.Cells[2, 1].Text);
                Assert.AreEqual("Ação Especial", sheet.Cells[3, 1].Text);
                Assert.IsTrue(sheet.Cells[1, 1].Style.Font.Bold);
                Assert.IsTrue(sheet.Cells[1, 2].Style.Font.Bold);
                Assert.IsFalse(string.IsNullOrEmpty(sheet.AutoFilterAddress?.Address));
            }
        }

        [TestMethod]
        public void Barcodes_Code128_CodeInter25_CodeQR_ProduceValidBmpByDefault_AndRespectExplicitPng()
        {
            string c128Path = new Code128().Generate("ABC-12345", Path.Combine(_tempDir, "code128"));
            Assert.IsTrue(File.Exists(c128Path));
            Assert.IsTrue(c128Path.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase));
            Assert.IsTrue(HasBmpMagicHeader(c128Path));
            string c128Png = new Code128().Generate("ABC-12345", Path.Combine(_tempDir, "code128_explicit.png"));
            Assert.IsTrue(File.Exists(c128Png));
            Assert.IsTrue(HasPngMagicHeader(c128Png));
            Assert.AreEqual(string.Empty, new Code128().Generate("", Path.Combine(_tempDir, "bad128.bmp")));

            string i25Path = new CodeInter25().Generate("123456789012", Path.Combine(_tempDir, "i25"));
            Assert.IsTrue(File.Exists(i25Path));
            Assert.IsTrue(i25Path.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase));
            Assert.IsTrue(HasBmpMagicHeader(i25Path));
            string i25Png = new CodeInter25().Generate("123456789012", Path.Combine(_tempDir, "i25_explicit.png"));
            Assert.IsTrue(File.Exists(i25Png));
            Assert.IsTrue(HasPngMagicHeader(i25Png));
            Assert.AreEqual(string.Empty, new CodeInter25().Generate("12345", Path.Combine(_tempDir, "bad_i25_odd.bmp")));
            Assert.AreEqual(string.Empty, new CodeInter25().Generate("12AB", Path.Combine(_tempDir, "bad_i25_alpha.bmp")));

            string qrPath = new CodeQR().Generate("https://example.com/pix/payload", Path.Combine(_tempDir, "qr"));
            Assert.IsTrue(File.Exists(qrPath));
            Assert.IsTrue(qrPath.EndsWith(".bmp", StringComparison.OrdinalIgnoreCase));
            Assert.IsTrue(HasBmpMagicHeader(qrPath));
            string qrPng = new CodeQR().Generate("https://example.com/pix/payload", Path.Combine(_tempDir, "qr_explicit.png"));
            Assert.IsTrue(File.Exists(qrPng));
            Assert.IsTrue(HasPngMagicHeader(qrPng));
            Assert.AreEqual(string.Empty, new CodeQR().Generate("   ", Path.Combine(_tempDir, "bad_qr.bmp")));
        }
    }
}
