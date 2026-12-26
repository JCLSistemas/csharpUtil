# Proposal

## Why

Concluídas as correções críticas (P0) e de estabilidade em produção (P1), a `CSharpUtil.dll` ainda carrega dívidas técnicas e limitações de evolução que aumentam custo de manutenção e impedem modernizações essenciais: todo export retornando `string` aloca memória nativa via `CoTaskMemAlloc` que o Clarion nunca libera (vazamento acumulado em loops como `MtbJsonEscape` e `GetFiles`), o projeto não possui nenhum teste unitário automatizado (apenas o `dotNetUtilitiesTester` manual), os pacotes `MailKit`/`MimeKit 2.0.4` e `BouncyCastle 1.8.2` datam de 2018 e não suportam adequadamente `OAuth2` (`XOAUTH2`) exigido por Gmail e Microsoft 365, e o repositório contém classes vazias, duplicatas legadas, projeto órfão (`GoogleDirections`) e scripts de build com encoding misto.

Esta mudança representa a **Fase 3 (P2)** da decomposição ampliada de `csharputil-hardening`, focada em evolução arquitetural, prevenção definitiva de vazamento de memória interop, automação de testes, modernização de provedores e higiene completa do código-fonte.

## What Changes

- **Variantes `v2` com buffer pré-alocado pelo Clarion (`CSharpUtil.cs`, `README.md`):**
  - Adicionar exports `*Buffer` recebendo `StringBuilder output, int maxLength` (`*CSTRING, LONG` no Clarion) e retornando `int` (bytes/caracteres gravados ou `-1` se buffer insuficiente): `MtbJsonEscapeBuffer`, `GetFilesBuffer`, `ObterUltimoErroBuffer`, `ViaCepGetAddressByCepBuffer`, `ConsultarCNPJBuffer`, `ConsultarIBPTProdutosBuffer`, `MtbObterUltimoErroBuffer` e `MtbObterUltimaRespostaBuffer`, mantendo 100% de compatibilidade com os exports `v1`.
  - Documentar no `README.md` os protótipos `MODULE('CSharpUtil.DLL')` para Clarion 5.5 e o alerta sobre o limite de `_Content CSTRING(256)` em `src/005/FEWLI075.clw` (insuficiente para QR Codes extensos de Pix/NFC-e/MDFe).
- **Suíte automatizada de testes (`CSharpUtil.Tests` na `CSharpUtil.sln`):**
  - Criar projeto `CSharpUtil.Tests` (.NET Framework 4.8) cobrindo todos os exports `[DllExport]`, buffers `v2`, `General`, `Pdf`, `Excel`, `Code128`/`CodeInter25`/`CodeQR`, `EmailKit`, `DeOlhonoImpostoWs`/`ViaCep`/`ReceitaWS` (via `HttpMessageHandler` mockado), `VivaMotoApiService`, `DosFiles` e `LogService`.
- **Modernização de e-mail e aprimoramentos de qualidade (`CSharpUtil.cs`, `Services/EmailKit.cs`, `Services/Excel.cs`, `Services/Code128.cs`, `Services/CodeInter25.cs`, `Services/General.cs`):**
  - Atualizar `MailKit` e `MimeKit` para linha 4.x (.NET 4.8, substituindo `BouncyCastle 1.8.2` por `BouncyCastle.Cryptography`) e expor `SendEmailOAuth2` com `SaslMechanismOAuth2` (`XOAUTH2`).
  - Registrar handler estático idempotente `AppDomain.CurrentDomain.AssemblyResolve` em `CSharpUtil.cs` resolvendo dependências transitórias da pasta da própria DLL por nome simples (evitando `FileLoadException` em hosts nativos Clarion como `fewwords.exe`, `few000.exe` e `fewserver.exe`, que ignoram `CSharpUtil.dll.config`).
  - Validar a integridade da tabela de exports PE32 (`x86`), executar smoke test nativo `x86` sem `*.exe.config` e cumprir gate obrigatório de homologação no ERP Fewwords (VM Clarion).
  - Aprimorar `Excel.cs` com cabeçalho em negrito, autofiltro e `AutoFitColumns` com limite seguro.
  - Aprimorar `Code128` e `CodeInter25` com renderização nítida (`InterpolationMode.NearestNeighbor`), opção/padrão PNG sem perda e remoção do overload morto `NotImplementedException` em `CodeInter25`.
  - Aprimorar `General.ObterInfoVersao` para incluir arquitetura (`x86`/`x64`) e versão do runtime .NET, removendo a variável não utilizada `fileVersion`.
- **Higiene do repositório e build (`CSharpUtil.csproj`, `Services/*`, `dotNetUtilitiesTester/frmEmailSender.cs`, `GoogleDirections/`, `UpdateVersion.ps1`, `Directory.Build.props`):**
  - Remover os 6 arquivos obsoletos `Services/*.bak`, classes vazias (`Services/Certificado.cs`, `Services/MD5.cs`) e duplicatas mortas (`Services/VivaMotoApiService.cs`, `Services/Email.cs`), migrando `dotNetUtilitiesTester/frmEmailSender.cs` (linha 70, `new Email().Send(...)`) para `EmailKit` antes da remoção de `Services/Email.cs`.
  - Avaliar e remover/arquivar `GoogleDirections/` (órfão, fora da `.sln`, API XML descontinuada) e `Services/WebService.cs` (ou corrigir `SecurityElement.Escape`, `using` no `WebResponse` e timeout se mantido para o `dotNetUtilitiesTester`).
  - Centralizar `MtbObterSenhaHash` em um único ponto (eliminando duplicação entre `CSharpUtil.cs` e `VivaMotoApiService.cs`).
  - Corrigir encoding UTF-8 em `UpdateVersion.ps1` e `Directory.Build.props`, e implementar ou remover o parâmetro `-Build` não utilizado em `UpdateVersion.ps1`.

## Capabilities

### New Capabilities
- `p2-buffer-apis-v2`: Variantes `v2` (`*Buffer`) com buffer gerenciado pelo chamador para eliminar vazamento `CoTaskMemAlloc` e documentação de integração Clarion (incluindo alerta sobre limite `CSTRING(256)` em `FEWLI075.clw`).
- `p2-automated-test-suite`: Projeto `CSharpUtil.Tests` (.NET 4.8) cobrindo exports `[DllExport]`, serviços de documento, código de barras, rede/HTTP mockado, e-mail, VivaMoto, arquivos e logging.
- `p2-email-modernization-and-providers`: Atualização `MailKit`/`MimeKit 4.x` com `SendEmailOAuth2` (`XOAUTH2`), resolução de dependências compatível com host nativo Clarion (`AssemblyResolve`), validação de exports PE32/`x86` e melhorias de qualidade em `Excel`, `Code128`, `CodeInter25` e `General.ObterInfoVersao`.
- `p2-codebase-hygiene`: Remoção de arquivos `.bak` e código morto/duplicado, migração de `frmEmailSender.cs` para `EmailKit`, saneamento de `GoogleDirections` e `WebService`, deduplicação de `MtbObterSenhaHash` e correção de encoding em scripts de build.

### Modified Capabilities
<!-- Nenhuma spec pré-existente no diretório openspec/specs/. -->

## Impact

- **Dependência recomendada:** Executar após `csharputil-p0-critical-fixes` e `csharputil-p1-stability-production`.
- **Arquivos/projetos afetados (apenas na etapa de aplicação):** `CSharpUtil/CSharpUtil.cs`, `CSharpUtil/CSharpUtil.csproj`, `CSharpUtil/packages.config`, `CSharpUtil.sln`, novo projeto `CSharpUtil.Tests/`, `CSharpUtil/Services/*.cs`, `CSharpUtil/Services/*.bak`, `dotNetUtilitiesTester/frmEmailSender.cs`, `CSharpUtil/Motoboy/VivaMotoApiService.cs`, `CSharpUtil/UpdateVersion.ps1`, `CSharpUtil/Directory.Build.props`, `README.md` e `GoogleDirections/`.
- **Compatibilidade Clarion:** 100% retrocompatível com todos os exports `v1` existentes; os exports `*Buffer` e `SendEmailOAuth2` são aditivos e podem ser adotados gradualmente no ERP.
