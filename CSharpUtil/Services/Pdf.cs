using CSharpUtil.Validation;
using iTextSharp.text;
using iTextSharp.text.pdf;
using System;
using System.IO;
using System.Linq;
using Image = iTextSharp.text.Image;

namespace CSharpUtil.Services
{
    public static class Pdf
    {
        public static string Generate(string imagesPath, string destinationPath, string password)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(imagesPath))
                {
                    UiNotifier.RecordError("Pdf.Generate: imagesPath nulo ou vazio.");
                    return string.Empty;
                }

                var validImages = imagesPath
                    .Split(';')
                    .Select(p => (p ?? string.Empty).Trim())
                    .Where(p => p.Length > 0 && File.Exists(p))
                    .ToList();

                if (validImages.Count == 0)
                {
                    UiNotifier.RecordError("Pdf.Generate: nenhuma imagem válida encontrada em imagesPath.");
                    return string.Empty;
                }

                if (string.IsNullOrWhiteSpace(destinationPath))
                {
                    UiNotifier.RecordError("Pdf.Generate: destinationPath nulo ou vazio.");
                    return string.Empty;
                }

                if (!AssertConsern.AssertArgumentValidateFileName(ref destinationPath, "PDF", ".PDF",
                    "O nome do arquívo é inválido! Modifique o nome do arquivo e tente novamente!", "Geração de PDF"))
                {
                    return string.Empty;
                }

                var firstImage = Image.GetInstance(validImages[0]);
                var firstPageSize = new Rectangle(firstImage.ScaledWidth, firstImage.ScaledHeight);

                using (var pdfFile = new FileStream(destinationPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var pdfDocument = new Document(firstPageSize, 0, 0, 0, 0))
                using (var writer = PdfWriter.GetInstance(pdfDocument, pdfFile))
                {
                    pdfDocument.Open();

                    firstImage.SetAbsolutePosition(0, 0);
                    pdfDocument.Add(firstImage);

                    for (int i = 1; i < validImages.Count; i++)
                    {
                        var image = Image.GetInstance(validImages[i]);
                        pdfDocument.SetPageSize(new Rectangle(image.ScaledWidth, image.ScaledHeight));
                        pdfDocument.NewPage();
                        image.SetAbsolutePosition(0, 0);
                        pdfDocument.Add(image);
                    }

                    pdfDocument.Close();
                }

                if (!string.IsNullOrWhiteSpace(password))
                {
                    string tempPath = destinationPath + ".tmp";
                    try
                    {
                        using (var reader = new PdfReader(destinationPath))
                        using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                        {
                            PdfEncryptor.Encrypt(reader, output, PdfWriter.ENCRYPTION_AES_128, password, password, PdfWriter.ALLOW_PRINTING);
                        }

                        File.Delete(destinationPath);
                        File.Move(tempPath, destinationPath);
                    }
                    catch
                    {
                        try
                        {
                            if (File.Exists(tempPath))
                                File.Delete(tempPath);
                        }
                        catch
                        {
                        }
                        throw;
                    }
                }

                return destinationPath;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"Pdf.Generate erro: {ex.Message}", ex);
                return string.Empty;
            }
        }
    }
}
