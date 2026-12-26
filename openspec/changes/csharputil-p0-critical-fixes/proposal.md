# Proposal

## Why

A `CSharpUtil.dll` integra o ERP Fewwords (Clarion 5.5, 32 bits) a recursos modernos do .NET Framework 4.8 (PDF, Excel, e-mail, códigos de barras, consultas fiscais/cadastrais e integração VivaMoto). A auditoria técnica linha a linha identificou falhas críticas ativas em produção: exceções gerenciadas e retornos `null` atravessando a fronteira `[DllExport]`, marshaling incorreto de `bool` vs `LONG`, incompatibilidade *case-sensitive* de `TextToUTF8`/`UTF8ToText` com `FEWLIB.clw`, crash garantido por lock de arquivo na criptografia de PDF, `MessageBox.Show` de debug e corrupção de acentos (`ASCII`) no Excel, bypass incondicional de certificado TLS e bug STARTTLS/587 no `EmailKit`, transcodificação não determinística (`Encoding.Default`) e sem guarda de `null` em `General.cs`, interpolação de string ausente na URL do IBPT (`DeOlhonoImpostoWs.cs`), falso positivo de sucesso em `JsonException` no `VivaMotoApiService` e desalinhamento de arquitetura `Debug|x86` / `CSharpUtil.dll.config`.

Esta mudança representa a **Fase 1 (P0)** da decomposição ampliada da change monolítica `csharputil-hardening`, isolando apenas as correções críticas de bugs ativos, crashes, segurança e compatibilidade binária, preservando 100% de compatibilidade com os consumidores Clarion existentes.

## What Changes

- **Fronteira nativa `[DllExport]` e build (`CSharpUtil.cs`, `CSharpUtil.csproj`, `CSharpUtil.sln`, `src/005/CSharpUtil.dll.config`):**
  - Envolver todos os **39** pontos de entrada `[DllExport]` em wrappers `ExecuteSafe*` (`try/catch` de último nível) com higienização prévia de parâmetros `string` contra `null`.
  - Proibir retorno `null` em todas as funções exportadas que retornam `string` (retornando `string.Empty`).
  - Adicionar `[return: MarshalAs(UnmanagedType.I4)]` em `SendEmail`, `DirectoryExists`, `DirectoryCreate`, `DirectoryDelete`, `FileExists` e `FileDelete`.
  - Manter `TextToUtf8` / `Utf8ToText` e adicionar aliases *case-sensitive* exatos `[DllExport("TextToUTF8")]` e `[DllExport("UTF8ToText")]` compatíveis com `src/005/FEWLIB.clw`.
  - Corrigir `<PlatformTarget>x86</PlatformTarget>` em `Debug|x86` no `CSharpUtil.csproj`, corrigir o mapeamento de `Release|x64` na `CSharpUtil.sln` e sincronizar `src/005/CSharpUtil.dll.config` para `.NETFramework,Version=v4.8`.
- **Geração de PDF e Excel (`Services/Pdf.cs`, `Services/Excel.cs`):**
  - `Pdf.Generate`: validar e higienizar imagens antes de abrir `Document`, ajustar `SetPageSize` por imagem para suportar orientações/tamanhos mistos, fechar/descartar `Document`/`PdfWriter`/`FileStream` antes de criptografar, envolver stream de saída em `using` e preservar o `destinationPath` solicitado via substituição atômica.
  - `Excel.Generate`: remover incondicionalmente `MessageBox.Show(_destinationPath)`, trocar encoding de `Encoding.ASCII` para `Encoding.GetEncoding(1252)`, corrigir timestamp para 24h sem `;` (`yyyy-MM-dd_HH-mm-ss`), remover extensão apenas do sufixo via `Path.Combine` + `Path.GetFileNameWithoutExtension`, validar `filePath` nulo/vazio/inexistente e retornar `""` em qualquer erro.
- **Segurança e entrega de e-mail (`Services/EmailKit.cs`):**
  - Remover o bypass incondicional `ServerCertificateValidationCallback = (s, c, h, e) => true`.
  - Substituir `Connect(host, port, enableSsl == 1)` por mapeamento explícito de `SecureSocketOptions` para portas `465` (`SslOnConnect`) e `587` (`StartTls`).
  - Corrigir filtro de destinatários em `ToEmailAdd`, `CcEmailAdd` e `CoEmailAdd` (testar o item individual em vez da string completa) e proteger `attachments` contra `null`.
  - Validar parâmetros obrigatórios (`from`, `smtpHost`, `port > 0`, destinatários e credenciais quando `autentication == 1`) e registrar exceções em `LogService.Add` sem expor senha.
- **Encoding, consultas externas e VivaMoto (`Services/General.cs`, `Services/DeOlhonoImpostoWs.cs`, `Services/ViaCep.cs`, `Services/Receitaws.cs`, `Motoboy/VivaMotoApiService.cs`, `Motoboy/Helper/JsonFieldHelper.cs`):**
  - Tornar determinística a transcodificação em `General.TextToUtf8` e `General.Utf8ToText` com `Encoding.GetEncoding(1252)` e proteção contra `null`/vazio, preservando a direção efetiva já compensada por `src/005/FEWLI037.clw` (`fUTF8ToText` → `TextToUTF8`) e `src/005/FEWLI038.clw` (`fTextToUTF8` → `UTF8ToText`) sem exigir recompilação de `FEWLIB.DLL`.
  - Corrigir interpolação ausente nas linhas 18–19 de `DeOlhonoImpostoWs.ConsultarIBPTProdutos`, higienizar os 10 parâmetros contra `null`, aplicar `Uri.EscapeDataString` em cada valor e retornar `""` em erro (nunca `null`).
  - Corrigir `ViaCep` para retornar `""` em erro (nunca `ex.Message` como XML), validar 8 dígitos em `GetAddressbyCep` e aplicar `Uri.EscapeDataString` em `GetCepByAddress`.
  - Corrigir `ReceitaWS.ConsultarCNPJ` para validar `null` dentro do `try/catch`, checar `IsSuccessStatusCode` antes de `DeserializeXmlNode` e tratar `"status": "ERROR"` no JSON.
  - Corrigir `VivaMotoApiService.EnviarPost` para retornar `0` em `JsonException`, `Login` para limpar `_syncKey`/header apenas em `HTTP 401`/`403`, `ConfigurarChave("")` para remover o header `X-Sync-Key` anterior e `JsonFieldHelper.Escape` para não chamar `.Trim()` no valor escapado.

## Capabilities

### New Capabilities
- `p0-clarion-interop-and-build`: Blindagem de exceções/nulos em todos os 39 exports `[DllExport]`, proibição de retorno `null`, marshaling `I4`, aliases *case-sensitive* para `FEWLIB.clw` e alinhamento de build `x86` / `.NET 4.8`.
- `p0-pdf-and-excel-fixes`: Correções críticas de lock/criptografia/dimensão de página no `ExportPdf` e remoção de `MessageBox`, encoding Windows-1252, timestamp 24h e contrato de retorno no `ExportExcel`.
- `p0-email-security-and-delivery`: Remoção de bypass TLS, correção de STARTTLS/587 vs SSL/465, filtro individual de destinatários, validação obrigatória e logging seguro no `EmailKit`.
- `p0-encoding-ibpt-and-vivamoto-fixes`: Correção de transcodificação ANSI↔UTF-8, interpolação/escaping da URL IBPT, contratos seguros em `ViaCep`/`ReceitaWS` e eliminação de falso positivo JSON e perda de chave no `VivaMotoApiService`.

### Modified Capabilities
<!-- Nenhuma spec pré-existente no diretório openspec/specs/. -->

## Impact

- **Arquivos de código-fonte afetados (apenas na etapa de aplicação):** `CSharpUtil/CSharpUtil.cs`, `CSharpUtil/CSharpUtil.csproj`, `CSharpUtil.sln`, `CSharpUtil/Services/Pdf.cs`, `CSharpUtil/Services/Excel.cs`, `CSharpUtil/Services/EmailKit.cs`, `CSharpUtil/Services/General.cs`, `CSharpUtil/Services/DeOlhonoImpostoWs.cs`, `CSharpUtil/Services/ViaCep.cs`, `CSharpUtil/Services/Receitaws.cs`, `CSharpUtil/Motoboy/VivaMotoApiService.cs`, `CSharpUtil/Motoboy/Helper/JsonFieldHelper.cs` e `src/005/CSharpUtil.dll.config` (no repositório pai Fewwords).
- **Compatibilidade Clarion:** 100% retrocompatível com as assinaturas existentes em `src/005/FEWLIB.clw` e `SCELIB.clw`; os exports `TextToUTF8` e `UTF8ToText` resolvem a divergência *case-sensitive* sem exigir recompilação dos `.CLW`.
- **Relação com outras changes:** Primeira etapa da sequência P0 → P1 (`csharputil-p1-stability-production`) → P2 (`csharputil-p2-evolution-hygiene`), substituindo de forma granular a proposta `csharputil-hardening` (removida após a decomposição nas três fases).
