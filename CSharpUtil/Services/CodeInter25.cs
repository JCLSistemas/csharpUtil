using CSharpUtil.Validation;
using iTextSharp.text.pdf;
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Image = System.Drawing.Image;

namespace CSharpUtil.Services
{
    public class CodeInter25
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

        public string Generate(string barcode, string destinationPath)
        {
            try
            {
                if (!AssertConsern.AssertArgumentValidateFileName(ref destinationPath, "CodeI25", ".bmp",
                    "Nome do Codigo de barras invalido!", "Geração do Codigo de Barras CodeInter25"))
                {
                    return string.Empty;
                }

                string safeBarcode = (barcode ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(safeBarcode) || !safeBarcode.All(char.IsDigit) || safeBarcode.Length % 2 != 0)
                {
                    UiNotifier.NotifyError("Code Inter 2&5", "Código de barras Interleaved 2 of 5 inválido: informe apenas dígitos em quantidade par.");
                    return string.Empty;
                }

                string pathImage = destinationPath.Trim();
                BarcodeInter25 codeI25 = new BarcodeInter25
                {
                    X = 0.9f,
                    N = 3,
                    Size = 10,
                    Baseline = 10,
                    BarHeight = 10,
                    GenerateChecksum = false,
                    ChecksumText = false,
                    Code = safeBarcode
                };

                using (Image rawImg = codeI25.CreateDrawingImage(Color.Black, Color.White))
                using (Bitmap resized = new Bitmap(800, 65))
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
                UiNotifier.NotifyError("Code Inter 2&5", ex.Message);
                return string.Empty;
            }
        }
    }
}
