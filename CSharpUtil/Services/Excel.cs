using CSharpUtil.Validation;
using OfficeOpenXml;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace CSharpUtil.Services
{
    public class Excel
    {
        private static readonly char[] InvalidSheetNameChars = { ':', '\\', '/', '?', '*', '[', ']' };
        private string _destinationPath;
        private string _filePath;
        private string _reportName;

        internal static string SanitizeWorksheetName(string reportName)
        {
            if (string.IsNullOrWhiteSpace(reportName))
                return "Relatorio";

            var sb = new StringBuilder(reportName.Length);
            foreach (char c in reportName)
            {
                if (Array.IndexOf(InvalidSheetNameChars, c) < 0)
                {
                    sb.Append(c);
                }
            }

            string sanitized = sb.ToString().Trim();
            if (string.IsNullOrWhiteSpace(sanitized))
                return "Relatorio";

            if (sanitized.Length > 31)
                sanitized = sanitized.Substring(0, 31).Trim();

            return string.IsNullOrWhiteSpace(sanitized) ? "Relatorio" : sanitized;
        }

        public string Generate(string filePath, string destinationPath, string reportName, int excelOpen)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                {
                    UiNotifier.RecordError("Excel.Generate: filePath nulo ou vazio.");
                    return string.Empty;
                }

                if (filePath.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                {
                    UiNotifier.RecordError($"Excel.Generate: caracteres inválidos no path: {filePath}");
                    return string.Empty;
                }

                string fileName = Path.GetFileName(filePath);
                if (string.IsNullOrEmpty(fileName))
                {
                    UiNotifier.RecordError($"Excel.Generate: filePath sem nome de arquivo: {filePath}");
                    return string.Empty;
                }

                if (fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                {
                    UiNotifier.RecordError($"Excel.Generate: caracteres inválidos no nome do arquivo: {fileName}");
                    return string.Empty;
                }

                if (!File.Exists(filePath))
                {
                    UiNotifier.RecordError($"Excel.Generate: arquivo não encontrado: {filePath}");
                    return string.Empty;
                }

                if (string.IsNullOrWhiteSpace(destinationPath))
                {
                    UiNotifier.RecordError("Excel.Generate: destinationPath nulo ou vazio.");
                    return string.Empty;
                }

                if (destinationPath.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
                {
                    UiNotifier.RecordError($"Excel.Generate: caracteres inválidos no destinationPath: {destinationPath}");
                    return string.Empty;
                }

                if (Path.HasExtension(destinationPath))
                {
                    string destDir = Path.GetDirectoryName(destinationPath);
                    string destName = Path.GetFileNameWithoutExtension(destinationPath);
                    destinationPath = string.IsNullOrEmpty(destDir)
                        ? destName
                        : Path.Combine(destDir, destName);
                }

                string outputDir = Path.GetDirectoryName(destinationPath);
                if (!string.IsNullOrEmpty(outputDir) && !Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }

                _reportName = SanitizeWorksheetName(reportName);
                _filePath = filePath;
                _destinationPath = string.Concat(destinationPath, "_", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss"), ".xlsx");

                if (!ExcelGenerate())
                {
                    return string.Empty;
                }

                if (excelOpen == 1)
                {
                    var startInfo = new ProcessStartInfo(_destinationPath)
                    {
                        UseShellExecute = true
                    };
                    Process.Start(startInfo);
                }

                return _destinationPath;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"Excel.Generate erro: {ex.Message}", ex);
                return string.Empty;
            }
        }

        private bool ExcelGenerate()
        {
            try
            {
                using (var package = new ExcelPackage(new FileInfo(_destinationPath)))
                {
                    var sheet = package.Workbook.Worksheets.Add(_reportName);

                    var format = new ExcelTextFormat
                    {
                        Delimiter = '\t',
                        SkipLinesBeginning = 0,
                        SkipLinesEnd = 0,
                        Encoding = Encoding.GetEncoding(1252),
                        Culture = new CultureInfo("pt-BR") { NumberFormat = { NumberDecimalSeparator = "," } }
                    };

                    sheet.Cells["A1"].LoadFromText(new FileInfo(_filePath), format);

                    if (sheet.Dimension != null)
                    {
                        sheet.Cells[1, 1, 1, sheet.Dimension.End.Column].Style.Font.Bold = true;
                        sheet.Cells[sheet.Dimension.Address].AutoFilter = true;

                        long totalCells = (long)sheet.Dimension.Rows * sheet.Dimension.Columns;
                        if (totalCells <= 100000)
                        {
                            sheet.Cells[sheet.Dimension.Address].AutoFitColumns();
                        }
                    }

                    package.Save();
                }
                return true;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"Excel.ExcelGenerate erro: {ex.Message}", ex);
                return false;
            }
        }
    }
}
