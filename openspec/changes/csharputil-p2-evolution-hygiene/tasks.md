# Tasks

## 1. APIs `v2` com Buffer Pré-Alocado e Documentação Clarion

- [x] 1.1 Criar helper interno `WriteToBuffer(string value, StringBuilder output, int maxLength)` em `CSharpUtil/CSharpUtil.cs` calculando tamanho em bytes Windows-1252, evitando overflow e preenchendo `ObterUltimoErro()` quando insuficiente (`return -1`).
- [x] 1.2 Exportar em `CSharpUtil/CSharpUtil.cs` as variantes aditivas `MtbJsonEscapeBuffer`, `GetFilesBuffer`, `ObterUltimoErroBuffer`, `ViaCepGetAddressByCepBuffer`, `ConsultarCNPJBuffer`, `ConsultarIBPTProdutosBuffer`, `MtbObterUltimoErroBuffer` e `MtbObterUltimaRespostaBuffer`, mantendo 100% dos exports `v1`.
- [x] 1.3 Atualizar `README.md` com os protótipos `MODULE('CSharpUtil.DLL')` para Clarion 5.5 dos novos exports (`ConfigurarModoSilencioso`, `ObterUltimoErro`, `*Buffer`, `SendEmailOAuth2`) e o alerta sobre o limite `_Content CSTRING(256)` em `src/005/FEWLI075.clw`.

## 2. Suíte Automatizada de Testes (`CSharpUtil.Tests`)

- [x] 2.1 Adicionar projeto `CSharpUtil.Tests` (.NET Framework 4.8) à solução `CSharpUtil.sln` referenciando `CSharpUtil`, e adicionar hook `internal` em `HttpClientFactory` para injeção de `HttpMessageHandler` mockado.
- [x] 2.2 Implementar testes unitários para todos os `[DllExport]` (entradas `null`/vazias, zero retorno `null`, `ConfigurarModoSilencioso`/`ObterUltimoErro` e variantes `*Buffer` com buffer suficiente e insuficiente).
- [x] 2.3 Implementar testes unitários para `General`, `Pdf` (1 imagem, múltiplas dimensões, senha sem lock, entrada inválida), `Excel` (acentos Windows-1252, sanitização de aba, timestamp 24h sem `;`, cabeçalho/autofiltro) e `Code128`/`CodeInter25`/`CodeQR` (PNG coerente, alfanumérico, entradas inválidas).
- [x] 2.4 Implementar testes unitários para `EmailKit` (destinatários com `;`/`,`, validação, `TextBody`+`HtmlBody`), `DeOlhonoImpostoWs`/`ViaCep`/`ReceitaWS` (URL/escaping, DV CNPJ, `429`/`500`/timeout mockados), `VivaMotoApiService` (envelopamento, `JsonException`, `401` vs `503`, ausência de logs verbosos em sucesso, redação, concorrência), `DosFiles` e `LogService`.

## 3. Modernização de E-mail e Aprimoramentos de Qualidade

- [x] 3.1 Atualizar `MailKit` e `MimeKit` para linha 4.x (.NET 4.8, substituindo `BouncyCastle 1.8.2` por `BouncyCastle.Cryptography`), sincronizando `packages.config`, `CSharpUtil.csproj`, `app.config` e `src/005/CSharpUtil.dll.config` (incluindo `bindingRedirect` necessários), e registrar handler estático idempotente `AppDomain.CurrentDomain.AssemblyResolve` em `CSharpUtil/CSharpUtil.cs` (com guarda `[ThreadStatic]` contra recursão infinita, ignorando `.resources` e carregando dependências da pasta da DLL por nome simples).
- [x] 3.2 Adicionar método `SendOAuth2` em `Services/EmailKit.cs` (usando `SaslMechanismOAuth2`), exportar `SendEmailOAuth2` em `CSharpUtil/CSharpUtil.cs` e inventariar explicitamente todas as DLLs transitórias geradas em `bin\x86\Release\` para o deploy em `src/005/`, `CSharpUtil.rar` e validação de cópia em `FEWWO001.clw`.
- [x] 3.3 Aprimorar `Services/Excel.cs` (cabeçalho em negrito, autofiltro na linha 1 e `AutoFitColumns()` limitado a `<= 100000` células), `Services/Code128.cs`/`Services/CodeInter25.cs` (`InterpolationMode.NearestNeighbor`, `PixelOffsetMode.Half`, PNG sem perda e remoção do overload morto `NotImplementedException`) e `Services/General.cs` (`ObterInfoVersao` com arquitetura `x86`/`x64` e versão do runtime .NET, removendo `fileVersion` ocioso).

## 4. Higiene do Repositório e Scripts de Build

- [x] 4.1 Remover os 6 arquivos obsoletos `Services/*.bak` (`Code128.cs.bak`, `CodeInter25.cs.bak`, `DosFiles.cs.bak`, `Email.cs.bak`, `Excel.cs.bak`, `Pdf.cs.bak`), bem como `Services/Certificado.cs`, `Services/MD5.cs`, `Services/VivaMotoApiService.cs` e `Services/Email.cs` do repositório e do `CSharpUtil.csproj`. Migrar `dotNetUtilitiesTester/frmEmailSender.cs` (linha 70, que atualmente instancia `new Email().Send(...)`) para `EmailKit` antes de remover `Services/Email.cs`, garantindo que `CSharpUtil.sln` compile sem erros.
- [x] 4.2 Avaliar e remover/arquivar o projeto órfão `GoogleDirections/` e decidir entre remoção ou endurecimento (`SecurityElement.Escape`, `using` em `WebResponse`, `Timeout`) de `Services/WebService.cs`.
- [x] 4.3 Centralizar `MtbObterSenhaHash` em um único local compartilhado por `CSharpUtil.cs` e `Motoboy/VivaMotoApiService.cs`.
- [x] 4.4 Corrigir encoding UTF-8 em `CSharpUtil/UpdateVersion.ps1` e `CSharpUtil/Directory.Build.props`, e implementar ou remover o parâmetro `-Build` não utilizado em `UpdateVersion.ps1`.

## 5. Verificação Final

- [x] 5.1 Compilar `CSharpUtil.sln` em `Debug|x86` e `Release|x86` garantindo 100% de aprovação em `CSharpUtil.Tests`.
- [x] 5.2 Inspecionar o cabeçalho e a tabela de exports PE32 (`x86`) de `bin\x86\Release\CSharpUtil.dll` (confirmando arquitetura 32-bit e presença de todos os símbolos `[DllExport]`, incluindo `SendEmail`, `SendEmailOAuth2` e `*Buffer`) e executar smoke test nativo `x86` via `LoadLibrary`/`GetProcAddress` em processo **sem `*.exe.config`** (simulando o host Clarion), validando resolução de dependências de `SendEmail`/`SendEmailOAuth2` e `ObterVersaoDLL`.
- [ ] 5.3 **Gate de homologação no ERP Fewwords (VM Clarion):** copiar `CSharpUtil.dll` (`Release|x86`) e todas as DLLs transitórias para `src/005/`, validar envio real via `SendEmail` (fluxo atual), `SendEmailOAuth2` (novo) e smoke test dos demais exports críticos (`ObterVersaoDLL`, `ExportPdf`, `ExportExcel`, `QRCode`, `ConsultarCNPJ`, `ViaCepGetAddressByCep`, `GetFiles`), confirmando zero erro de carga de assembly ou regressão no Clarion.
