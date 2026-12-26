# Tasks

## 1. Modo Silencioso, `ObterUltimoErro` Global, `LogService` e `AssertConsern`

- [x] 1.1 Criar `UiNotifier` (com `ModoSilencioso`, `UltimoErro`, `SetError`, `ClearError`, `NotifyError`), registrá-lo no `CSharpUtil.csproj` e exportar `ConfigurarModoSilencioso(int ativar)` e `ObterUltimoErro()` em `CSharpUtil/CSharpUtil.cs`, integrando a limpeza do erro nos wrappers `ExecuteSafe*`.
- [x] 1.2 Substituir chamadas diretas a `MessageBox.Show` em `Validation/AssertConsern.cs`, `Services/Pdf.cs`, `Services/Excel.cs`, `Services/Code128.cs`, `Services/CodeInter25.cs`, `Services/CodeQR.cs`, `Services/DosFiles.cs`, `Services/Receitaws.cs` e `Services/DeOlhonoImpostoWs.cs` por `UiNotifier.NotifyError`.
- [x] 1.3 Refatorar `Services/LogService.cs` com `lock` estático, resolução de diretório base pela pasta da DLL (fallback `BaseDirectory` / `%LOCALAPPDATA%`), `try/catch` em `Add()`, remoção de `File.CreateText().Close()` redundante e rotina leve de retenção/limpeza de logs com mais de 30 dias.
- [x] 1.4 Corrigir `Validation/AssertConsern.cs`: overload `object[]` (validar se todos os itens são nulos/vazios), validação numérica (`<= 0` rejeitado para portas) e `AssertArgumentValidateFileName` (`IndexOfAny >= 0`, `GetInvalidFileNameChars()`, sem barra duplicada e suporte seguro a caminhos relativos).

## 2. Descarte de Recursos, Barcodes/QRCode, Excel, EmailKit e PDF

- [x] 2.1 Atualizar `Services/Code128.cs`, `Services/CodeInter25.cs` e `Services/CodeQR.cs` para checar o retorno `bool` de `AssertArgumentValidateFileName` e envolver todos os objetos `Image`, `Bitmap`, `QRCodeGenerator`, `QRCodeData` e `QRCode` em blocos `using`.
- [x] 2.2 Corrigir formato e validação nos geradores: `CodeQR.cs` gravar formato coerente com extensão (`.png` → `ImageFormat.Png`) e validar `content`; `Code128.cs` selecionar `CodeSet` automaticamente para texto alfanumérico ou numérico ímpar; `CodeInter25.cs` sanitizar/validar dígitos em quantidade par.
- [x] 2.3 Atualizar `Services/Excel.cs`: `using` em `ExcelPackage`, sanitização de `_reportName` (fallback `"Relatorio"`, limite 31 chars, remoção de `: \ / ? * [ ]`) e abertura com `ProcessStartInfo(_destinationPath) { UseShellExecute = true }`.
- [x] 2.4 Atualizar `Services/EmailKit.cs`: `using` em `SmtpClient` e descarte defensivo de `MimeMessage` (`(message as IDisposable)?.Dispose()`, compatível com `MimeKit 2.0.4`), `Timeout = 30000` ms e preenchimento de `TextBody` + `HtmlBody`.
- [x] 2.5 Atualizar `Services/Pdf.cs` para criptografia `PdfWriter.ENCRYPTION_AES_128` e atualizar `Motoboy/VivaMotoApiService.cs` para envolver `StringContent` e `HttpResponseMessage` em `using`.

## 3. Resiliência HTTP e TLS (`HttpClientFactory`)

- [x] 3.1 Criar `Services/HttpClientFactory.cs` (registrado no `CSharpUtil.csproj`) com `static readonly HttpClient`, `Timeout = 15s`, `User-Agent` padrão, configuração única de `SecurityProtocol |= Tls12 | Tls13` e helper `GetStringWithRetry` (até 2 retries em `502`/`503`/`504`/timeout com `ConfigureAwait(false)` e desempacotamento de `AggregateException`).
- [x] 3.2 Migrar `Services/ViaCep.cs`, `Services/Receitaws.cs` e `Services/DeOlhonoImpostoWs.cs` para `HttpClientFactory`, removendo `new HttpClient()` e `ServicePointManager.SecurityProtocol = Tls12 | Tls11 | Tls`.
- [x] 3.3 Adicionar tratamento granular de status HTTP (`400`, `401`, `403`, `404`, `429`, `5xx`) e validações prévias de domínio: validação dos 2 DVs do CNPJ em `ReceitaWS.ConsultarCNPJ` e UF (2 letras) + mínimo 3 caracteres em `cidade`/`endereco` em `ViaCep.GetCepByAddress`.

## 4. Concorrência, Observabilidade VivaMoto e `DosFiles`

- [x] 4.1 Proteger `_client` em todas as funções `Mtb*` de `CSharpUtil/CSharpUtil.cs` com `lock (_syncRoot)` e garantir descarte (`Finalizar()`/`Dispose()`) da instância anterior ao reinicializar em `MtbInicializarAPI`.
- [x] 4.2 Remover `[DllExport("MtbConfigurarDebug")]` e o método `MtbConfigurarDebug(int ativar)` de `CSharpUtil/CSharpUtil.cs`; atualizar `Motoboy/VivaMotoApiService.cs` para não gravar logs verbosos em chamadas bem-sucedidas (logando `VivaMoto_Error` e `VivaMoto_HTTP` apenas em erros/avisos/exceções), concatenar `obj["erros"]` no `_ultimoErro`, registrar `response.Headers` reais em `LogHttpDetails` e ampliar `RedigirDadosSensiveis` para mascarar `X-Sync-Key`, `senha`, `password`, `senhaHash`, `token` e `authorization` em request e response.
- [x] 4.3 Refatorar `Services/DosFiles.cs`: `allSubDirectories != 0`, enumeração iterativa resiliente ignorando `UnauthorizedAccessException`/`PathTooLongException` e `$RECYCLE.BIN` *case-insensitive*, higienização `null`/vazio em todos os métodos e padronização de `FileDelete` retornando `false` para arquivo inexistente.

## 5. Verificação de Build e Estabilidade P1

- [x] 5.1 Compilar `CSharpUtil.sln` em `Debug|x86` e `Release|x86` confirmando 0 erros, presença dos novos exports (`ConfigurarModoSilencioso`, `ObterUltimoErro`) e ausência de `MtbConfigurarDebug`.
- [x] 5.2 Validar os cenários de estabilidade: modo silencioso sem `MessageBox`, escrita concorrente no `LogService`, geração em lote de barcodes sem aumento de handles GDI, erro HTTP 429/timeout controlado e `DosFiles.GetFiles` em pasta com subdiretório protegido.
