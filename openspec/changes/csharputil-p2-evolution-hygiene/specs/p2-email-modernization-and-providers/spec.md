# Spec Delta

## Purpose

Moderniza a pilha de e-mail para suportar autenticação OAuth2 em provedores atuais (Gmail/Microsoft 365) e eleva a qualidade visual e diagnóstica de Excel, códigos de barras 1D e informações de versão.

## ADDED Requirements

### Requirement: Atualização de `MailKit`/`MimeKit` e suporte a `SendEmailOAuth2`
The project MUST upgrade `MailKit` and `MimeKit` to the 4.x line compatible with .NET Framework 4.8 (replacing `BouncyCastle 1.8.2` with `BouncyCastle.Cryptography`) and MUST expose a `SendEmailOAuth2` export authenticating via `SaslMechanismOAuth2` (`XOAUTH2`).

#### Scenario: Envio de e-mail usando token OAuth2
- **WHEN** o chamador invoca `SendEmailOAuth2` informando usuário SMTP e access token OAuth2 válido
- **THEN** `EmailKit` autentica usando `SaslMechanismOAuth2` (sem exigir senha básica) e envia a mensagem utilizando as mesmas regras de TLS, `using`, timeout e validação de destinatários de `SendEmail`

#### Scenario: Compatibilidade de pacotes e `bindingRedirect`
- **WHEN** o projeto é compilado após atualização de `MailKit`/`MimeKit` para 4.x
- **THEN** `packages.config`, `CSharpUtil.csproj`, `app.config` e `src/005/CSharpUtil.dll.config` não apresentam conflitos de versão de assembly nem dependência legada de `BouncyCastle 1.8.2`

### Requirement: Resolução de dependências compatível com host nativo Clarion (`x86`)
`CSharpUtil` MUST register an idempotent `AppDomain.CurrentDomain.AssemblyResolve` handler during static initialization to resolve transitive managed assemblies by simple name from `CSharpUtil.dll`'s directory, and the `Release|x86` build MUST preserve all `[DllExport]` PE32 exports and run under an unmanaged 32-bit host without requiring `.exe.config` binding redirects.

#### Scenario: Carga de dependências em host nativo `x86` sem `*.exe.config`
- **WHEN** um processo nativo 32-bit (como `fewwords.exe`, `few000.exe` ou `fewserver.exe`, sem arquivo `*.exe.config`) carrega `CSharpUtil.dll` e invoca `SendEmail` ou `SendEmailOAuth2`
- **THEN** o handler `AssemblyResolve` resolve `BouncyCastle.Cryptography`, `System.Formats.Asn1`, `System.Memory`, `System.Buffers`, `System.Numerics.Vectors`, `System.Runtime.CompilerServices.Unsafe` e `System.Threading.Tasks.Extensions` na pasta de `CSharpUtil.dll`
- **AND** a chamada executa sem `FileLoadException` nem `FileNotFoundException` (ignorando divergências de versão de assembly e ignorando assemblies satélite `.resources`)

#### Scenario: Integridade dos exports PE32 (`x86` / `StdCall`) e homologação no ERP Fewwords
- **WHEN** `CSharpUtil.dll` é compilada em `Release|x86` após atualização dos pacotes NuGet
- **THEN** o binário mantém arquitetura PE32 (`x86`) e expõe todos os símbolos `[DllExport]` (incluindo `SendEmail`, `SendEmailOAuth2` e `*Buffer`)
- **AND** o pacote de deploy lista todas as DLLs transitórias geradas no diretório de saída para validação no ERP Fewwords (VM Clarion)

### Requirement: Aprimoramentos de qualidade em Excel, Barcodes 1D e metadados de versão
`Excel.cs` MUST apply basic header formatting (bold, auto-filter) and safe `AutoFitColumns`; `Code128` and `CodeInter25` MUST render crisp barcodes using `InterpolationMode.NearestNeighbor` with lossless PNG output support and MUST remove the dead `NotImplementedException` overload from `CodeInter25`; and `General.ObterInfoVersao` MUST include process architecture (`x86`/`x64`) and .NET runtime version while removing the unused `fileVersion` variable.

#### Scenario: Formatação básica na planilha gerada por `Excel.Generate`
- **WHEN** o arquivo TSV de entrada contém linha de cabeçalho e dados
- **THEN** a linha 1 recebe fonte em negrito e autofiltro, e `AutoFitColumns()` é aplicado apenas quando o total de células está dentro de um limite seguro (evitando travamento em planilhas muito grandes)

#### Scenario: Nitidez óptica em `Code128` e `CodeInter25`
- **WHEN** `Code128.Generate` ou `CodeInter25.Generate` redimensiona a imagem do código de barras
- **THEN** o redimensionamento utiliza `Graphics` com `InterpolationMode.NearestNeighbor` e `PixelOffsetMode.Half`, salvando em formato coerente com a extensão (priorizando PNG sem perda)
- **AND** o método morto `CodeInter25.Generate(string, string, double, double, int)` é removido

#### Scenario: Diagnóstico completo em `General.ObterInfoVersao`
- **WHEN** o suporte solicita `ObterInfoVersao()`
- **THEN** o texto retornado contém versão do assembly, data/hora de build, arquitetura do processo (`x86`/`x64`) e versão do runtime .NET, sem variável `fileVersion` ociosa
