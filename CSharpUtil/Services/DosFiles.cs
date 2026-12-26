using CSharpUtil.Validation;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CSharpUtil.Services
{
    public static class DosFiles
    {
        private static bool IsRecycleBinDirectory(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            string[] segments = path.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar }, StringSplitOptions.RemoveEmptyEntries);
            return segments.Any(s => string.Equals(s, "$RECYCLE.BIN", StringComparison.OrdinalIgnoreCase));
        }

        public static bool DirectoryExists(string directoryPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directoryPath))
                    return false;

                return Directory.Exists(directoryPath.Trim());
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError(ex.Message, ex);
                return false;
            }
        }

        public static bool DirectoryCreate(string directoryPath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directoryPath))
                    return false;

                string trimmed = directoryPath.Trim();
                Directory.CreateDirectory(trimmed);
                return Directory.Exists(trimmed);
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError(ex.Message, ex);
                return false;
            }
        }

        public static bool DirectoryDelete(string directoryPath, int recursive)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(directoryPath))
                    return false;

                string trimmed = directoryPath.Trim();
                if (!Directory.Exists(trimmed))
                    return false;

                bool filesAndSubDirectories = (recursive != 0);
                Directory.Delete(trimmed, filesAndSubDirectories);
                return !Directory.Exists(trimmed);
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError(ex.Message, ex);
                return false;
            }
        }

        public static string GetFiles(string topDirectoryPath, string FileToSearch, int allSubDirectories)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(topDirectoryPath))
                {
                    UiNotifier.RecordError("DosFiles.GetFiles: diretório base não informado.");
                    return string.Empty;
                }

                string rootDir = topDirectoryPath.Trim();
                if (!Directory.Exists(rootDir))
                {
                    UiNotifier.RecordError($"DosFiles.GetFiles: diretório não encontrado: {rootDir}");
                    return string.Empty;
                }

                string searchPattern = string.IsNullOrWhiteSpace(FileToSearch) ? "*" : FileToSearch.Trim();
                bool recursive = (allSubDirectories != 0);

                var searchedFiles = new StringBuilder();
                var stack = new Stack<string>();
                stack.Push(rootDir);

                while (stack.Count > 0)
                {
                    string currentDir = stack.Pop();
                    if (IsRecycleBinDirectory(currentDir))
                        continue;

                    try
                    {
                        foreach (string file in Directory.EnumerateFiles(currentDir, searchPattern, SearchOption.TopDirectoryOnly))
                        {
                            searchedFiles.Append(file.Trim());
                            searchedFiles.Append(';');
                        }
                    }
                    catch (UnauthorizedAccessException)
                    {
                        continue;
                    }
                    catch (PathTooLongException)
                    {
                        continue;
                    }
                    catch (DirectoryNotFoundException)
                    {
                        continue;
                    }

                    if (!recursive)
                        continue;

                    try
                    {
                        foreach (string subDir in Directory.EnumerateDirectories(currentDir, "*", SearchOption.TopDirectoryOnly))
                        {
                            if (!IsRecycleBinDirectory(subDir))
                            {
                                stack.Push(subDir);
                            }
                        }
                    }
                    catch (UnauthorizedAccessException)
                    {
                    }
                    catch (PathTooLongException)
                    {
                    }
                    catch (DirectoryNotFoundException)
                    {
                    }
                }

                return searchedFiles.ToString();
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"DosFiles.GetFiles erro: {ex.Message}", ex);
                return string.Empty;
            }
        }

        public static bool FileExists(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                    return false;

                return File.Exists(filePath.Trim());
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError(ex.Message, ex);
                return false;
            }
        }

        public static bool FileDelete(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                    return false;

                string trimmed = filePath.Trim();
                if (!File.Exists(trimmed))
                    return false;

                File.Delete(trimmed);
                return !File.Exists(trimmed);
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError(ex.Message, ex);
                return false;
            }
        }

        public static string GetDirectory(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                    return string.Empty;

                return Path.GetDirectoryName(filePath.Trim()) ?? string.Empty;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError(ex.Message, ex);
                return string.Empty;
            }
        }

        public static string GetFileName(string filePath)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(filePath))
                    return string.Empty;

                return Path.GetFileName(filePath.Trim()) ?? string.Empty;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError(ex.Message, ex);
                return string.Empty;
            }
        }
    }
}
