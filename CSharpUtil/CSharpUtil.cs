using CSharpUtil.Motoboy;
using CSharpUtil.Motoboy.Helper;
using CSharpUtil.Services;
using CSharpUtil.Validation;
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace CSharpUtil
{
    public static class CSharpUtil
    {
        private static readonly Encoding Windows1252 = Encoding.GetEncoding(1252);
        private static int _assemblyResolverRegistered;
        [ThreadStatic]
        private static bool _isResolvingAssembly;

        static CSharpUtil()
        {
            EnsureAssemblyResolverRegistered();
        }

        internal static void EnsureAssemblyResolverRegistered()
        {
            if (Interlocked.Exchange(ref _assemblyResolverRegistered, 1) == 0)
            {
                AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
            }
        }

        private static Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            if (_isResolvingAssembly || string.IsNullOrWhiteSpace(args?.Name))
                return null;

            try
            {
                _isResolvingAssembly = true;

                var requestedName = new AssemblyName(args.Name);
                if (string.IsNullOrWhiteSpace(requestedName.Name) ||
                    requestedName.Name.EndsWith(".resources", StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                foreach (var loaded in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (string.Equals(loaded.GetName().Name, requestedName.Name, StringComparison.OrdinalIgnoreCase))
                    {
                        return loaded;
                    }
                }

                string location = typeof(CSharpUtil).Assembly.Location;
                if (string.IsNullOrWhiteSpace(location))
                    return null;

                string baseDir = Path.GetDirectoryName(location);
                if (string.IsNullOrWhiteSpace(baseDir))
                    return null;

                string candidatePath = Path.Combine(baseDir, requestedName.Name + ".dll");
                if (File.Exists(candidatePath))
                {
                    return Assembly.LoadFrom(candidatePath);
                }

                return null;
            }
            catch (Exception ex)
            {
                SafeLog(nameof(OnAssemblyResolve), ex);
                return null;
            }
            finally
            {
                _isResolvingAssembly = false;
            }
        }

        internal static int WriteToBuffer(string value, StringBuilder output, int maxLength)
        {
            if (output == null || maxLength <= 0)
            {
                UiNotifier.RecordError("WriteToBuffer: buffer de saída nulo ou maxLength inválido.");
                return -1;
            }

            string safeValue = value ?? string.Empty;
            int byteCount = Windows1252.GetByteCount(safeValue);
            int requiredSize = byteCount + 1;

            if (requiredSize > maxLength)
            {
                output.Clear();
                UiNotifier.RecordError($"Buffer insuficiente: necessário {requiredSize} bytes (disponível: {maxLength}).");
                return -1;
            }

            output.Clear();
            output.Append(safeValue);
            return byteCount;
        }

        private static int ExecuteSafeBuffer(string context, StringBuilder output, int maxLength, Func<string> action, bool clearErrorFirst = true)
        {
            try
            {
                if (clearErrorFirst)
                {
                    UiNotifier.ClearError();
                }

                string result = action() ?? string.Empty;
                return WriteToBuffer(result, output, maxLength);
            }
            catch (Exception ex)
            {
                try
                {
                    output?.Clear();
                }
                catch
                {
                }
                UiNotifier.RecordError($"[CSharpUtil.{context}] {ex.Message}", ex);
                return -1;
            }
        }
        private static string SafeString(string value)
        {
            return value ?? string.Empty;
        }

        private static string SafeTrim(string value)
        {
            return (value ?? string.Empty).Trim();
        }

        private static void SafeLog(string context, Exception ex)
        {
            try
            {
                LogService.Add($"[CSharpUtil.{context}] {ex}");
            }
            catch
            {
            }
        }

        private static void ExecuteSafe(string context, Action action)
        {
            try
            {
                UiNotifier.ClearError();
                action();
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"[CSharpUtil.{context}] {ex.Message}", ex);
            }
        }

        private static string ExecuteSafeString(string context, Func<string> action)
        {
            try
            {
                UiNotifier.ClearError();
                return action() ?? string.Empty;
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"[CSharpUtil.{context}] {ex.Message}", ex);
                return string.Empty;
            }
        }

        private static bool ExecuteSafeBool(string context, Func<bool> action)
        {
            try
            {
                UiNotifier.ClearError();
                return action();
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"[CSharpUtil.{context}] {ex.Message}", ex);
                return false;
            }
        }

        private static int ExecuteSafeInt(string context, Func<int> action)
        {
            try
            {
                UiNotifier.ClearError();
                return action();
            }
            catch (Exception ex)
            {
                UiNotifier.RecordError($"[CSharpUtil.{context}] {ex.Message}", ex);
                return 0;
            }
        }

        [DllExport("ConfigurarModoSilencioso", CallingConvention = CallingConvention.StdCall)]
        public static void ConfigurarModoSilencioso(int ativar)
        {
            try
            {
                UiNotifier.ModoSilencioso = (ativar != 0);
            }
            catch (Exception ex)
            {
                SafeLog(nameof(ConfigurarModoSilencioso), ex);
            }
        }

        [DllExport("ObterUltimoErro", CallingConvention = CallingConvention.StdCall)]
        public static string ObterUltimoErro()
        {
            try
            {
                return UiNotifier.UltimoErro ?? string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        [DllExport("ObterUltimoErroBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int ObterUltimoErroBuffer([MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(ObterUltimoErroBuffer), output, maxLength,
                () => UiNotifier.UltimoErro ?? string.Empty,
                clearErrorFirst: false);
        }

        [DllExport("ObterVersaoDLL", CallingConvention = CallingConvention.StdCall)]
        public static string ObterVersaoDLL()
        {
            return ExecuteSafeString(nameof(ObterVersaoDLL), () => General.ObterVersaoDLL());
        }

        [DllExport("ObterInfoVersao", CallingConvention = CallingConvention.StdCall)]
        public static string ObterInfoVersao()
        {
            return ExecuteSafeString(nameof(ObterInfoVersao), () => General.ObterInfoVersao());
        }

        [DllExport("ExportPdf", CallingConvention = CallingConvention.StdCall)]
        public static string ExportPdf(string imagesPath, string destinationPath, string password)
        {
            return ExecuteSafeString(nameof(ExportPdf), () =>
                Pdf.Generate(SafeTrim(imagesPath), SafeTrim(destinationPath), SafeTrim(password)));
        }

        [DllExport("ExportExcel", CallingConvention = CallingConvention.StdCall)]
        public static string ExportExcel(string fileTxtPath, string destinationPath, string reportName, int excelOpen)
        {
            return ExecuteSafeString(nameof(ExportExcel), () =>
                new Excel().Generate(SafeTrim(fileTxtPath), SafeTrim(destinationPath), SafeTrim(reportName), excelOpen));
        }

        [DllExport("SendEmail", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool SendEmail(string fromName, string from, string to, string cc, string bcc,
                                     string subject, string body, string attachments, string user, string password, string smtpHost,
                                     int port, int autentication, int enableSsl, int useDefaultCredentials)
        {
            return ExecuteSafeBool(nameof(SendEmail), () =>
                new EmailKit().Send(
                    SafeString(fromName),
                    SafeString(from),
                    SafeString(to),
                    SafeString(cc),
                    SafeString(bcc),
                    SafeString(subject),
                    SafeString(body),
                    SafeString(attachments),
                    SafeString(user),
                    SafeString(password),
                    SafeString(smtpHost),
                    port,
                    autentication,
                    enableSsl,
                    useDefaultCredentials));
        }

        [DllExport("SendEmailOAuth2", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool SendEmailOAuth2(string fromName, string from, string to, string cc, string bcc,
                                           string subject, string body, string attachments, string user, string accessToken, string smtpHost,
                                           int port, int enableSsl)
        {
            return ExecuteSafeBool(nameof(SendEmailOAuth2), () =>
                new EmailKit().SendOAuth2(
                    SafeString(fromName),
                    SafeString(from),
                    SafeString(to),
                    SafeString(cc),
                    SafeString(bcc),
                    SafeString(subject),
                    SafeString(body),
                    SafeString(attachments),
                    SafeString(user),
                    SafeString(accessToken),
                    SafeString(smtpHost),
                    port,
                    enableSsl));
        }

        [DllExport("NewGuid", CallingConvention = CallingConvention.StdCall)]
        public static string NewGuid()
        {
            return ExecuteSafeString(nameof(NewGuid), () => General.NewGuid());
        }

        [DllExport("TextToUtf8", CallingConvention = CallingConvention.StdCall)]
        public static string TextToUtf8(string text)
        {
            return ExecuteSafeString(nameof(TextToUtf8), () => General.TextToUtf8(SafeString(text)));
        }

        [DllExport("TextToUTF8", CallingConvention = CallingConvention.StdCall)]
        public static string TextToUTF8(string text)
        {
            return ExecuteSafeString(nameof(TextToUTF8), () => General.TextToUtf8(SafeString(text)));
        }

        [DllExport("Utf8ToText", CallingConvention = CallingConvention.StdCall)]
        public static string Utf8ToText(string text)
        {
            return ExecuteSafeString(nameof(Utf8ToText), () => General.Utf8ToText(SafeString(text)));
        }

        [DllExport("UTF8ToText", CallingConvention = CallingConvention.StdCall)]
        public static string UTF8ToText(string text)
        {
            return ExecuteSafeString(nameof(UTF8ToText), () => General.Utf8ToText(SafeString(text)));
        }

        [DllExport("Code128", CallingConvention = CallingConvention.StdCall)]
        public static string Code128(string text, string destinationPath)
        {
            return ExecuteSafeString(nameof(Code128), () =>
                new Code128().Generate(SafeString(text), SafeString(destinationPath)));
        }

        [DllExport("CodeInter25", CallingConvention = CallingConvention.StdCall)]
        public static string CodeInter25(string barcode, string destinationPath)
        {
            return ExecuteSafeString(nameof(CodeInter25), () =>
                new CodeInter25().Generate(SafeString(barcode), SafeString(destinationPath)));
        }

        [DllExport("QRCode", CallingConvention = CallingConvention.StdCall)]
        public static string CodeQR(string code, string destinationPath)
        {
            return ExecuteSafeString("QRCode", () =>
                new CodeQR().Generate(SafeString(code), SafeString(destinationPath)));
        }

        [DllExport("DirectoryExists", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool DirectoryExists(string directoryPath)
        {
            return ExecuteSafeBool(nameof(DirectoryExists), () =>
                DosFiles.DirectoryExists(SafeString(directoryPath)));
        }

        [DllExport("DirectoryCreate", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool DirectoryCreate(string directoryPath)
        {
            return ExecuteSafeBool(nameof(DirectoryCreate), () =>
                DosFiles.DirectoryCreate(SafeString(directoryPath)));
        }

        [DllExport("DirectoryDelete", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool DirectoryDelete(string directoryPath, int recursive)
        {
            return ExecuteSafeBool(nameof(DirectoryDelete), () =>
                DosFiles.DirectoryDelete(SafeString(directoryPath), recursive));
        }

        [DllExport("GetFiles", CallingConvention = CallingConvention.StdCall)]
        public static string GetFiles(string topDirectoryPath, string FileToSearch, int allSubDirectories)
        {
            return ExecuteSafeString(nameof(GetFiles), () =>
                DosFiles.GetFiles(SafeString(topDirectoryPath), SafeString(FileToSearch), allSubDirectories));
        }

        [DllExport("GetFilesBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int GetFilesBuffer(string topDirectoryPath, string FileToSearch, int allSubDirectories,
                                         [MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(GetFilesBuffer), output, maxLength, () =>
                DosFiles.GetFiles(SafeString(topDirectoryPath), SafeString(FileToSearch), allSubDirectories));
        }

        [DllExport("FileExists", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool FileExists(string filePath)
        {
            return ExecuteSafeBool(nameof(FileExists), () =>
                DosFiles.FileExists(SafeString(filePath)));
        }

        [DllExport("FileDelete", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool FileDelete(string filePath)
        {
            return ExecuteSafeBool(nameof(FileDelete), () =>
                DosFiles.FileDelete(SafeString(filePath)));
        }

        [DllExport("GetDirectory", CallingConvention = CallingConvention.StdCall)]
        public static string GetDirectory(string filePath)
        {
            return ExecuteSafeString(nameof(GetDirectory), () =>
                DosFiles.GetDirectory(SafeString(filePath)));
        }

        [DllExport("GetFileName", CallingConvention = CallingConvention.StdCall)]
        public static string GetFileName(string filePath)
        {
            return ExecuteSafeString(nameof(GetFileName), () =>
                DosFiles.GetFileName(SafeString(filePath)));
        }

        [DllExport("ViaCepGetAddressByCep", CallingConvention = CallingConvention.StdCall)]
        public static string ViaCepGetAddressByCep(string CEP)
        {
            return ExecuteSafeString(nameof(ViaCepGetAddressByCep), () =>
                ViaCep.GetAddressbyCep(SafeString(CEP)));
        }

        [DllExport("ViaCepGetAddressByCepBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int ViaCepGetAddressByCepBuffer(string CEP, [MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(ViaCepGetAddressByCepBuffer), output, maxLength, () =>
                ViaCep.GetAddressbyCep(SafeString(CEP)));
        }

        [DllExport("ViaCepGetCepByAddress", CallingConvention = CallingConvention.StdCall)]
        public static string ViaCepGetCepByAddress(string UF, string Cidade, string Endereco)
        {
            return ExecuteSafeString(nameof(ViaCepGetCepByAddress), () =>
                ViaCep.GetCepByAddress(SafeString(UF), SafeString(Cidade), SafeString(Endereco)));
        }

        [DllExport("ConsultarCNPJ", CallingConvention = CallingConvention.StdCall)]
        public static string ConsultarCNPJ(string cnpj)
        {
            return ExecuteSafeString(nameof(ConsultarCNPJ), () =>
                ReceitaWS.ConsultarCNPJ(SafeString(cnpj)));
        }

        [DllExport("ConsultarCNPJBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int ConsultarCNPJBuffer(string cnpj, [MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(ConsultarCNPJBuffer), output, maxLength, () =>
                ReceitaWS.ConsultarCNPJ(SafeString(cnpj)));
        }

        [DllExport("ConsultarIBPTProdutos", CallingConvention = CallingConvention.StdCall)]
        public static string ConsultarIBPTProdutos(string _token, string _cnpj, string _NCM, string _uf, string _ex, string _codigoInterno,
                                                    string _descricaoItem, string _unidadeMedida, string _valor, string _gtin)
        {
            return ExecuteSafeString(nameof(ConsultarIBPTProdutos), () =>
                DeOlhonoImpostoWs.ConsultarIBPTProdutos(
                    SafeString(_token),
                    SafeString(_cnpj),
                    SafeString(_NCM),
                    SafeString(_uf),
                    SafeString(_ex),
                    SafeString(_codigoInterno),
                    SafeString(_descricaoItem),
                    SafeString(_unidadeMedida),
                    SafeString(_valor),
                    SafeString(_gtin)));
        }

        [DllExport("ConsultarIBPTProdutosBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int ConsultarIBPTProdutosBuffer(string _token, string _cnpj, string _NCM, string _uf, string _ex, string _codigoInterno,
                                                      string _descricaoItem, string _unidadeMedida, string _valor, string _gtin,
                                                      [MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(ConsultarIBPTProdutosBuffer), output, maxLength, () =>
                DeOlhonoImpostoWs.ConsultarIBPTProdutos(
                    SafeString(_token),
                    SafeString(_cnpj),
                    SafeString(_NCM),
                    SafeString(_uf),
                    SafeString(_ex),
                    SafeString(_codigoInterno),
                    SafeString(_descricaoItem),
                    SafeString(_unidadeMedida),
                    SafeString(_valor),
                    SafeString(_gtin)));
        }

        // VivaMoto API Service export
        private static readonly object _syncRoot = new object();
        private static VivaMotoApiService _client;

        [DllExport("MtbInicializarAPI", CallingConvention = CallingConvention.StdCall)]
        public static void MtbInicializarAPI([MarshalAs(UnmanagedType.LPStr)] string urlBase, [MarshalAs(UnmanagedType.LPStr)] string chaveSync)
        {
            ExecuteSafe(nameof(MtbInicializarAPI), () =>
            {
                lock (_syncRoot)
                {
                    if (_client != null)
                    {
                        try
                        {
                            _client.Finalizar();
                        }
                        catch
                        {
                        }
                    }

                    _client = new VivaMotoApiService(SafeString(urlBase), SafeString(chaveSync));
                }
            });
        }

        [DllExport("MtbConfigurarChave", CallingConvention = CallingConvention.StdCall)]
        public static void MtbConfigurarChave([MarshalAs(UnmanagedType.LPStr)] string chaveSync)
        {
            ExecuteSafe(nameof(MtbConfigurarChave), () =>
            {
                lock (_syncRoot)
                {
                    if (_client != null)
                    {
                        _client.ConfigurarChave(SafeString(chaveSync));
                    }
                }
            });
        }

        [DllExport("MtbLogin", CallingConvention = CallingConvention.StdCall)]
        public static int MtbLogin(string chaveSync)
        {
            return ExecuteSafeInt(nameof(MtbLogin), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return 0;
                    return _client.Login(SafeString(chaveSync));
                }
            });
        }

        [DllExport("MtbEnviarOS", CallingConvention = CallingConvention.StdCall)]
        public static int MtbEnviarOS(string jsonOrdem)
        {
            return ExecuteSafeInt(nameof(MtbEnviarOS), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return 0;
                    return _client.EnviarOrdens(SafeTrim(jsonOrdem));
                }
            });
        }

        [DllExport("MtbEnviarOSLote", CallingConvention = CallingConvention.StdCall)]
        public static int MtbEnviarOSLote(string jsonOrdens)
        {
            return ExecuteSafeInt(nameof(MtbEnviarOSLote), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return 0;
                    return _client.EnviarOrdens(SafeTrim(jsonOrdens));
                }
            });
        }

        [DllExport("MtbAtualizarStatus", CallingConvention = CallingConvention.StdCall)]
        public static int MtbAtualizarStatus(string jsonStatus)
        {
            return ExecuteSafeInt(nameof(MtbAtualizarStatus), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return 0;
                    return _client.AtualizarStatus(SafeTrim(jsonStatus));
                }
            });
        }

        [DllExport("MtbEnviarEmpresa", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.I4)]
        public static int MtbEnviarEmpresa(string jsonEmpresa)
        {
            return ExecuteSafeInt(nameof(MtbEnviarEmpresa), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return 0;
                    return _client.EnviarEmpresas(SafeTrim(jsonEmpresa));
                }
            });
        }

        [DllExport("MtbEnviarUsuario", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.I4)]
        public static int MtbEnviarUsuario(string jsonUsuario)
        {
            return ExecuteSafeInt(nameof(MtbEnviarUsuario), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return 0;
                    return _client.EnviarUsuarios(SafeTrim(jsonUsuario));
                }
            });
        }

        [DllExport("MtbObterSenhaHash", CallingConvention = CallingConvention.StdCall)]
        public static string MtbObterSenhaHash(string password)
        {
            return ExecuteSafeString(nameof(MtbObterSenhaHash), () =>
                VivaMotoApiService.ComputePasswordHash(SafeString(password)));
        }

        [DllExport("MtbObterUltimoErro", CallingConvention = CallingConvention.StdCall)]
        public static string MtbObterUltimoErro()
        {
            try
            {
                lock (_syncRoot)
                {
                    if (_client == null) return "Cliente não inicializado";
                    return _client.ObterUltimoErro() ?? string.Empty;
                }
            }
            catch (Exception ex)
            {
                SafeLog(nameof(MtbObterUltimoErro), ex);
                return string.Empty;
            }
        }

        [DllExport("MtbObterUltimoErroBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int MtbObterUltimoErroBuffer([MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(MtbObterUltimoErroBuffer), output, maxLength, () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return "Cliente não inicializado";
                    return _client.ObterUltimoErro() ?? string.Empty;
                }
            }, clearErrorFirst: false);
        }

        [DllExport("MtbObterUltimaResposta", CallingConvention = CallingConvention.StdCall)]
        public static string MtbObterUltimaResposta()
        {
            return ExecuteSafeString(nameof(MtbObterUltimaResposta), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return string.Empty;
                    return _client.ObterUltimaResposta();
                }
            });
        }

        [DllExport("MtbObterUltimaRespostaBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int MtbObterUltimaRespostaBuffer([MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(MtbObterUltimaRespostaBuffer), output, maxLength, () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return string.Empty;
                    return _client.ObterUltimaResposta();
                }
            });
        }

        [DllExport("MtbObterToken", CallingConvention = CallingConvention.StdCall)]
        public static string MtbObterToken()
        {
            return ExecuteSafeString(nameof(MtbObterToken), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return string.Empty;
                    return _client.AuthToken;
                }
            });
        }

        [DllExport("MtbEstaConectado", CallingConvention = CallingConvention.StdCall)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static bool MtbEstaConectado()
        {
            return ExecuteSafeBool(nameof(MtbEstaConectado), () =>
            {
                lock (_syncRoot)
                {
                    if (_client == null) return false;
                    return _client.EstaConectado;
                }
            });
        }

        [DllExport("MtbFinalizar", CallingConvention = CallingConvention.StdCall)]
        public static void MtbFinalizar()
        {
            ExecuteSafe(nameof(MtbFinalizar), () =>
            {
                lock (_syncRoot)
                {
                    if (_client != null)
                    {
                        _client.Finalizar();
                        _client = null;
                    }
                }
            });
        }

        [DllExport("MtbJsonEscape", CallingConvention = CallingConvention.StdCall)]
        public static string MtbJsonEscape(string texto)
        {
            return ExecuteSafeString(nameof(MtbJsonEscape), () =>
                JsonFieldHelper.Escape(SafeString(texto)));
        }

        [DllExport("MtbJsonEscapeBuffer", CallingConvention = CallingConvention.StdCall)]
        public static int MtbJsonEscapeBuffer(string texto, [MarshalAs(UnmanagedType.LPStr)] StringBuilder output, int maxLength)
        {
            return ExecuteSafeBuffer(nameof(MtbJsonEscapeBuffer), output, maxLength, () =>
                JsonFieldHelper.Escape(SafeString(texto)));
        }
    }
}
