using CSharpUtil.Validation;
using iTextSharp.text.pdf;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace CSharpUtil.Services
{
    public class Code128
    {
        private static ImageFormat ResolveImageFormat(string filePath, ImageFormat defaultFormat)
        {
            string ext = (Path.GetExtension(filePath) ?? string.Empty).ToLowerInvariant();
            switch (ext)
            {
                case ".png":
                    return ImageFormat.Png;
                case ".bmp":
                    return ImageFormat.Bmp;
                case ".gif":
                    return ImageFormat.Gif;
                case ".jpg":
                case ".jpeg":
                    return ImageFormat.Jpeg;
                default:
                    return defaultFormat;
            }
        }

        public string Generate(string code, string destinationPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(code))
                {
                    UiNotifier.NotifyError("Code128", "Código de barras não informado.");
                    return string.Empty;
                }

                if (!AssertConsern.AssertArgumentValidateFileName(ref destinationPath, "Code128", ".bmp",
                         "Nome do Codigo de barras invalido!", "Geração do Codigo de Barras Code128"))
                {
                    return string.Empty;
                }

                string safeCode = code.Trim();
                string pathImage = destinationPath.Trim();
                bool isEvenNumeric = safeCode.Length > 0 && safeCode.Length % 2 == 0 && safeCode.All(char.IsDigit);
                var codeSet = isEvenNumeric
                    ? Barcode128.Barcode128CodeSet.C
                    : Barcode128.Barcode128CodeSet.B;

                Barcode128 code128 = new Barcode128
                {
                    Extended = true,
                    CodeType = Barcode.CODE128_RAW,
                    ChecksumText = true,
                    StartStopText = false,
                    GenerateChecksum = true,
                    BarHeight = 100,
                    Size = 200,
                    Baseline = 20,
                    Code = Barcode128.GetRawText(safeCode, true, codeSet)
                };

                using (Image rawImg = code128.CreateDrawingImage(Color.Black, Color.White))
                using (Bitmap resized = new Bitmap(800, 150))
                using (Graphics graphics = Graphics.FromImage(resized))
                {
                    graphics.Clear(Color.White);
                    graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                    graphics.PixelOffsetMode = PixelOffsetMode.Half;
                    graphics.DrawImage(rawImg, new Rectangle(0, 0, resized.Width, resized.Height));
                    resized.Save(pathImage, ResolveImageFormat(pathImage, ImageFormat.Bmp));
                }

                return pathImage;
            }
            catch (Exception ex)
            {
                UiNotifier.NotifyError("Code128", ex.Message);
                return string.Empty;
            }
        }
    }
}
