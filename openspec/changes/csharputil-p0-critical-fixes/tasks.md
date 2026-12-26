# Tasks

## 1. Fronteira Nativa `[DllExport]` e Build (`x86` / `.NET 4.8`)

- [x] 1.1 Criar helpers `SafeTrim`, `ExecuteSafe`, `ExecuteSafeString`, `ExecuteSafeBool` e `ExecuteSafeInt` em `CSharpUtil/CSharpUtil.cs` e envolver todos os 39 métodos `[DllExport]`, garantindo higienização de `string` contra `null` e retorno nunca nulo (`""`).
- [x] 1.2 Adicionar `[return: MarshalAs(UnmanagedType.I4)]` em `SendEmail`, `DirectoryExists`, `DirectoryCreate`, `DirectoryDelete`, `FileExists` e `FileDelete` em `CSharpUtil/CSharpUtil.cs`.
- [x] 1.3 Adicionar exports *case-sensitive* `[DllExport("TextToUTF8")]` e `[DllExport("UTF8ToText")]` em `CSharpUtil/CSharpUtil.cs` preservando os exports `TextToUtf8` e `Utf8ToText` existentes, compatíveis com `src/005/FEWLIB.clw`.
- [x] 1.4 Corrigir `<PlatformTarget>x86</PlatformTarget>` na configuração `Debug|x86` de `CSharpUtil/CSharpUtil.csproj`, corrigir o mapeamento de `Release|x64` em `CSharpUtil.sln` (para não redirecionar para `Release|x86`) e atualizar `src/005/CSharpUtil.dll.config` (no repo pai Fewwords) para `sku=".NETFramework,Version=v4.8"`.

## 2. Correções Críticas de PDF e Excel

- [x] 2.1 Refatorar `Services/Pdf.cs` para higienizar (`.Trim()`) e filtrar `imagesPath` por `File.Exists` antes de abrir `Document`, retornar `""` quando não houver imagem válida e ajustar `pdfDocument.SetPageSize(...)` antes de cada `NewPage()`.
- [x] 2.2 Refatorar o bloco de criptografia em `Services/Pdf.cs` para fechar/descartar `Document`, `PdfWriter` e `FileStream` base antes de `PdfReader`/`PdfEncryptor`, envolver o stream de saída em `using`, usar arquivo temporário com substituição atômica preservando `destinationPath` e ignorar criptografia quando `string.IsNullOrWhiteSpace(password)`.
- [x] 2.3 Corrigir `Services/Excel.cs`: remover `MessageBox.Show(_destinationPath)`, alterar `ExcelTextFormat.Encoding` para `Encoding.GetEncoding(1252)`, corrigir timestamp para `yyyy-MM-dd_HH-mm-ss` (24h, sem `;`), substituir `.Replace(extension, "")` por `Path.Combine` + `Path.GetFileNameWithoutExtension`, validar `filePath` nulo/vazio/inexistente e retornar `""` em qualquer erro.

## 3. Segurança e Entrega de E-mail (`EmailKit`)

- [x] 3.1 Remover o bypass incondicional `ServerCertificateValidationCallback = (s, c, h, e) => true` em `Services/EmailKit.cs`.
- [x] 3.2 Substituir `smtpClient.Connect(smtpHost.Trim(), port, enableSsl == 1)` em `Services/EmailKit.cs` pelo mapeamento explícito de `SecureSocketOptions` (`465` + SSL → `SslOnConnect`; `587`/outra + SSL → `StartTls`; `enableSsl == 0` → `StartTlsWhenAvailable`).
- [x] 3.3 Corrigir `ToEmailAdd`, `CcEmailAdd` e `CoEmailAdd` em `Services/EmailKit.cs` para filtrar entradas vazias individualmente (`StringSplitOptions.RemoveEmptyEntries` + `!string.IsNullOrWhiteSpace`) e proteger o loop de `attachments` contra `null`/vazio.
- [x] 3.4 Adicionar validação de parâmetros obrigatórios (`from`, `smtpHost`, `port > 0`, ao menos um destinatário em `to`/`cc`/`co` e `user`/`password` quando `autentication == 1`) e logging via `LogService.Add` (sem expor senha) em `Services/EmailKit.cs`.

## 4. Encoding, Consultas Externas e VivaMoto

- [x] 4.1 Atualizar `General.TextToUtf8` e `General.Utf8ToText` em `Services/General.cs` para usar `Encoding.GetEncoding(1252)` determinístico e proteção `null`/vazio, preservando a direção efetiva compatível com `FEWLI037.clw` (`fUTF8ToText` → `TextToUTF8`) e `FEWLI038.clw` (`fTextToUTF8` → `UTF8ToText`) e validando o round-trip com strings acentuadas.
- [x] 4.2 Corrigir interpolação (`$`) nas linhas 18–19 de `Services/DeOlhonoImpostoWs.cs`, higienizar os 10 parâmetros contra `null`, aplicar `Uri.EscapeDataString` em cada valor e retornar `""` (nunca `null`) em qualquer erro HTTP ou exceção.
- [x] 4.3 Corrigir `Services/ViaCep.cs`: sanitizar e validar 8 dígitos em `GetAddressbyCep`, aplicar `Uri.EscapeDataString` em `GetCepByAddress`, validar `IsSuccessStatusCode` e retornar `""` em erro (nunca `ex.Message`).
- [x] 4.4 Corrigir `Services/Receitaws.cs`: mover tratamento de `_CNPJ` para dentro do `try/catch` com proteção contra `null`, validar `IsSuccessStatusCode` antes de `JsonConvert.DeserializeXmlNode` e tratar `"status": "ERROR"` no payload JSON retornando `""`.
- [x] 4.5 Corrigir `Motoboy/VivaMotoApiService.cs` e `Motoboy/Helper/JsonFieldHelper.cs`: retornar `0` com `_ultimoErro` em `JsonException` dentro de `EnviarPost`; limpar `_syncKey` e header `X-Sync-Key` no `Login` apenas em `401`/`403`; remover header `X-Sync-Key` em `ConfigurarChave("")`; remover `.Trim()` do retorno de `JsonFieldHelper.Escape`.

## 5. Verificação de Build e Exports P0

- [x] 5.1 Compilar `CSharpUtil.sln` em `Debug|x86` e `Release|x86` confirmando saída PE32 (`x86`), 0 erros e presença de todos os exports (incluindo `TextToUTF8` e `UTF8ToText`) compatíveis com `src/005/FEWLIB.clw`.
- [x] 5.2 Executar verificação manual/direcionada (via `dotNetUtilitiesTester` ou harness rápido) dos fluxos críticos: PDF com senha e páginas mistas, Excel com acentos sem `MessageBox`, URL gerada pelo IBPT com `&`/espaços, round-trip UTF-8/1252 e `EmailKit` com `;` sobrando e porta 587.
