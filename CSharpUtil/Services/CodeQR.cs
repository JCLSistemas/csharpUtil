using CSharpUtil.Validation;
using QRCoder;
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace CSharpUtil.Services
{
    public class CodeQR
    {
        private static ImageFormat ResolveImageFormat(string filePath)
        {
            string ext = (Path.GetExtension(filePath) ?? string.Empty).ToLowerInvariant();
            switch (ext)
            {
                case ".bmp":
                    return ImageFormat.Bmp;
                case ".jpg":
                case ".jpeg":
                    return ImageFormat.Jpeg;
                case ".gif":
                    return ImageFormat.Gif;
                case ".png":
                    return ImageFormat.Png;
                default:
                    return ImageFormat.Bmp;
            }
        }

        public string Generate(string content, string destinationPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(content))
                {
                    UiNotifier.NotifyError("CodeQR", "Conteúdo do QRCode não informado.");
                    return string.Empty;
                }

                if (!AssertConsern.AssertArgumentValidateFileName(ref destinationPath, "QRCOde", ".bmp",
                    "Nome do QRCode inválido!", "Geração do Código QRCode"))
                {
                    return string.Empty;
                }

                string pathImage = destinationPath.Trim();
                ImageFormat format = ResolveImageFormat(pathImage);

                using (var qrcodeGenerator = new QRCodeGenerator())
                using (var qrcodeData = qrcodeGenerator.CreateQrCode(content, QRCodeGenerator.ECCLevel.Q))
                using (var qrcode = new QRCode(qrcodeData))
                using (var qrcodeImg = qrcode.GetGraphic(4))
                {
                    qrcodeImg.Save(pathImage, format);
                }

                return pathImage;
            }
            catch (Exception ex)
            {
                UiNotifier.NotifyError("CodeQR", ex.Message);
                return string.Empty;
            }
        }
    }
}
