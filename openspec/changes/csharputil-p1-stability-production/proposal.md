# Proposal

## Why

Após as correções críticas de P0 (`csharputil-p0-critical-fixes`), a `CSharpUtil.dll` ainda apresenta fragilidades estruturais que degradam ou travam o ERP Fewwords em uso contínuo em produção: diálogos modais `MessageBox.Show` espalhados nos serviços (travando rotinas batch/headless), `LogService` sem `lock`, dependente de `Environment.CurrentDirectory` e sujeito a lançar exceção dentro de blocos `catch`, validações quebradas em `AssertConsern` (overload `object[]` sempre verdadeiro e checagem de caminho com índice `> 0`), vazamento severo de handles GDI+ (`Code128`, `CodeInter25`, `CodeQR`) e outros recursos (`ExcelPackage`, `SmtpClient`, `HttpResponseMessage`, `StringContent`, além de descarte defensivo de `MimeMessage`), esgotamento de sockets e downgrade global de TLS (reativando TLS 1.0/1.1) em `ViaCep`/`ReceitaWS`/`DeOlhonoImpostoWs`, cliente global `_client` do VivaMoto sem sincronização de threads, export stub `MtbConfigurarDebug` sem implementação/uso (enquanto `VivaMotoApiService` grava 100% dos payloads em disco) e `DosFiles.GetFiles` vulnerável a `UnauthorizedAccessException` e `$RECYCLE.BIN` case-sensitive.

Esta mudança representa a **Fase 2 (P1)** da decomposição ampliada de `csharputil-hardening`, focada em estabilidade, resiliência, concorrência e observabilidade em produção.

## What Changes

- **Operação headless, erros e logging (`CSharpUtil.cs`, `UiNotifier`, `Services/LogService.cs`, `Validation/AssertConsern.cs`):**
  - Exportar `ConfigurarModoSilencioso(int ativar)` e `ObterUltimoErro()` em nível global da DLL.
  - Criar `UiNotifier` centralizado e substituir chamadas diretas a `MessageBox.Show` nos serviços e em `AssertConsern`.
  - Tornar `LogService.Add` e `LogService.AddToSubfolder` *thread-safe* (`lock`), independentes de `Environment.CurrentDirectory`, tolerantes a falhas de I/O (sem propagar exceção), sem `File.CreateText().Close()` redundante e com retenção automática de logs antigos (30 dias).
  - Corrigir `AssertConsern.AssertArgumentIsNullorEmpty(object[], ...)`, adicionar validação numérica (`<= 0`) e corrigir `AssertArgumentValidateFileName` (`IndexOfAny >= 0`, `GetInvalidFileNameChars()`, sem barra duplicada e suporte a caminhos relativos).
- **Descarte de recursos e qualidade de documentos/códigos (`Services/Code128.cs`, `Services/CodeInter25.cs`, `Services/CodeQR.cs`, `Services/Excel.cs`, `Services/EmailKit.cs`, `Services/Pdf.cs`, `Motoboy/VivaMotoApiService.cs`):**
  - Checar o retorno `bool` de `AssertArgumentValidateFileName` e envolver todos os objetos GDI+/QRCoder em `using` em `Code128`, `CodeInter25` e `CodeQR`.
  - Alinhar extensão/formato em `CodeQR` (`.png` → `ImageFormat.Png`), validar conteúdo não vazio em `CodeQR`, selecionar `CodeSet` automaticamente em `Code128` e validar dígitos pares em `CodeInter25`.
  - Aplicar `using` em `ExcelPackage`, sanitizar nome da aba e abrir planilha com `UseShellExecute = true` em `Excel.cs`.
  - Aplicar `using` em `SmtpClient` e descarte defensivo de `MimeMessage` (`(message as IDisposable)?.Dispose()`, pois `MimeKit 2.0.4` não implementa `IDisposable`), definir `Timeout = 30000` ms e enviar `TextBody` + `HtmlBody` em `EmailKit.cs`.
  - Elevar criptografia de `Pdf.cs` para `PdfWriter.ENCRYPTION_AES_128`.
  - Envolver `StringContent` e `HttpResponseMessage` em `using` em `VivaMotoApiService.cs`.
- **Resiliência HTTP e TLS (`HttpClientFactory`, `Services/ViaCep.cs`, `Services/Receitaws.cs`, `Services/DeOlhonoImpostoWs.cs`):**
  - Criar `HttpClientFactory` interno com `static readonly HttpClient`, `Timeout = 15s`, `User-Agent` padrão e inicialização única de `ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | Tls13` (eliminando `Tls11 | Tls` nos serviços).
  - Usar `ConfigureAwait(false)`, desempacotar `AggregateException`/`TaskCanceledException`, tratar HTTP `400`, `401`, `403`, `404`, `429` e `5xx`, e aplicar retry curto (até 2 tentativas com backoff) apenas para falhas transitórias (`502/503/504`/timeout).
  - Validar dígitos verificadores (DV) do CNPJ em `ReceitaWS` e mínimo de 3 caracteres (`cidade`/`endereco`) + UF de 2 letras em `ViaCep`.
- **Concorrência, observabilidade e enumeração resiliente (`CSharpUtil.cs`, `Motoboy/VivaMotoApiService.cs`, `Services/DosFiles.cs`):**
  - Sincronizar acesso ao `_client` global em todas as funções `Mtb*` com `lock (_syncRoot)` e descartar instância anterior em `MtbInicializarAPI`.
  - Remover o export morto `MtbConfigurarDebug` de `CSharpUtil.cs` e adotar logging apenas em erros/avisos/exceções no `VivaMotoApiService` (eliminando gravação de payloads em disco nas chamadas bem-sucedidas), concatenar `obj["erros"]` no `_ultimoErro`, registrar `response.Headers` reais em `LogHttpDetails` e ampliar `RedigirDadosSensiveis` para request e response.
  - Tornar `DosFiles.GetFiles` seguro para `allSubDirectories`, resiliente a `UnauthorizedAccessException`/`PathTooLongException` e com filtro `$RECYCLE.BIN` *case-insensitive*; higienizar entradas `null`/vazias e documentar/padronizar `FileDelete`.

## Capabilities

### New Capabilities
- `p1-headless-error-and-logging`: Operação silenciosa configurável (`ConfigurarModoSilencioso` + `ObterUltimoErro` global), `LogService` concorrente/determinístico com rotação e correção integral de `AssertConsern`.
- `p1-resource-disposal-and-barcodes`: Verificação de validação e descarte determinístico de handles GDI+, `ExcelPackage`, `MimeMessage`/`SmtpClient` e streams HTTP, além de correções de formato/CodeSet em barcodes e QRCode, AES-128 no PDF e `TextBody`+`HtmlBody` no e-mail.
- `p1-http-resilience-and-tls`: `HttpClientFactory` compartilhado com timeout de 15s, fim do downgrade TLS 1.0/1.1, tratamento granular de status HTTP, retry transitório e validações prévias de CNPJ/CEP/endereço.
- `p1-vivamoto-concurrency-and-observability`: Thread-safety em `_client` (`lock`), remoção do export stub `MtbConfigurarDebug`, logging apenas em falhas no `VivaMotoApiService`, redação ampliada de segredos e headers no log HTTP, além de `DosFiles.GetFiles` resiliente.

### Modified Capabilities
<!-- Nenhuma spec pré-existente no diretório openspec/specs/. -->

## Impact

- **Dependência recomendada:** Executar após `csharputil-p0-critical-fixes`.
- **Arquivos de código-fonte afetados (apenas na etapa de aplicação):** `CSharpUtil/CSharpUtil.cs`, `CSharpUtil/CSharpUtil.csproj` (se adicionar novos arquivos como `UiNotifier.cs` / `HttpClientFactory.cs`), `CSharpUtil/Validation/AssertConsern.cs`, `CSharpUtil/Services/LogService.cs`, `CSharpUtil/Services/Code128.cs`, `CSharpUtil/Services/CodeInter25.cs`, `CSharpUtil/Services/CodeQR.cs`, `CSharpUtil/Services/Excel.cs`, `CSharpUtil/Services/EmailKit.cs`, `CSharpUtil/Services/Pdf.cs`, `CSharpUtil/Services/ViaCep.cs`, `CSharpUtil/Services/Receitaws.cs`, `CSharpUtil/Services/DeOlhonoImpostoWs.cs`, `CSharpUtil/Services/DosFiles.cs`, `CSharpUtil/Motoboy/VivaMotoApiService.cs`.
- **Compatibilidade Clarion:** Adiciona 2 novos exports opcionais (`ConfigurarModoSilencioso`, `ObterUltimoErro`) e remove o export stub não utilizado `MtbConfigurarDebug` (sem chamadores em `src/005/`), mantendo todas as demais assinaturas existentes inalteradas.
