# Spec Delta

## Purpose

Garante segurança binária na fronteira nativa `[DllExport]` entre a `CSharpUtil.dll` e o ERP Fewwords (Clarion 5.5, 32 bits), eliminando crashes por exceções não tratadas ou ponteiros nulos, marshaling ambíguo, divergências *case-sensitive* de nomes exportados e inconsistências de arquitetura/runtime no build e deploy.

## ADDED Requirements

### Requirement: Proteção total contra exceções e parâmetros nulos em todos os exports
All 39 `[DllExport]` entry points in `CSharpUtil.cs` MUST be wrapped in last-resort exception handlers (`ExecuteSafe*`) and MUST sanitize every `string` parameter against `null` before calling instance methods such as `.Trim()`.

#### Scenario: Chamada com parâmetro string nulo em funções de arquivo, documento ou VivaMoto
- **WHEN** o Clarion invoca `ExportPdf`, `ExportExcel`, `MtbEnviarOS`, `MtbEnviarOSLote`, `MtbAtualizarStatus`, `MtbEnviarEmpresa`, `MtbEnviarUsuario`, `MtbJsonEscape` ou qualquer outro dos 39 exports passando `null` em um parâmetro `string`
- **THEN** a DLL trata o parâmetro como `string.Empty` antes de chamar `.Trim()` ou repassá-lo ao serviço
- **AND** nenhuma `NullReferenceException` escapa para o processo Clarion

#### Scenario: Exceção inesperada dentro de qualquer serviço chamado por export
- **WHEN** um serviço lança qualquer exceção gerenciada não prevista durante a execução de um `[DllExport]`
- **THEN** o wrapper `ExecuteSafe*` captura a exceção, registra a ocorrência em log e retorna um valor seguro (`""` para `string`, `false`/`0` para `bool`/`int`, ou retorno silencioso para `void`)

### Requirement: Proibição de retorno `null` em funções `CSTRING`
Every exported function returning `string` MUST return `string.Empty` (`""`) on error or missing result and MUST NOT return `null` to the Clarion caller.

#### Scenario: Falha em `ExportPdf` ou `ConsultarIBPTProdutos`
- **WHEN** `ExportPdf` ou `ConsultarIBPTProdutos` encontra validação inválida, erro HTTP ou exceção interna
- **THEN** o export retorna `""` em vez de `null`, evitando GPF ao atribuir para `CSTRING` no Clarion

#### Scenario: Diretório raiz em `GetDirectory` ou valor inválido em `GetFileName`
- **WHEN** o Clarion invoca `GetDirectory("C:\")` (onde `Path.GetDirectoryName` retorna `null`) ou `GetFileName(null)`
- **THEN** o export retorna `""` em vez de `null`

### Requirement: Marshaling explícito `UnmanagedType.I4` em todos os retornos booleanos
All exported functions returning `bool` that are declared as `LONG` in Clarion MUST explicitly declare `[return: MarshalAs(UnmanagedType.I4)]`.

#### Scenario: Chamada de funções booleanas legadas pelo `FEWLIB.clw`
- **WHEN** o Clarion invoca `SendEmail`, `DirectoryExists`, `DirectoryCreate`, `DirectoryDelete`, `FileExists` ou `FileDelete` esperando retorno `LONG` (4 bytes), conforme declarado em `src/005/FEWLIB.clw`
- **THEN** o marshaling retorna exatamente 4 bytes (`1` para `true`, `0` para `false`), no mesmo padrão já aplicado em `MtbEstaConectado`

### Requirement: Compatibilidade case-sensitive de `TextToUTF8` e `UTF8ToText` com `FEWLIB.clw`
`CSharpUtil.cs` MUST preserve the existing `TextToUtf8` and `Utf8ToText` exports and MUST additionally expose exact case-sensitive aliases `[DllExport("TextToUTF8")]` and `[DllExport("UTF8ToText")]` matching `src/005/FEWLIB.clw`.

#### Scenario: Resolução de símbolos pelo carregador Win32 a partir do `FEWLIB.clw`
- **WHEN** o ERP Fewwords resolve `NAME('TextToUTF8')` e `NAME('UTF8ToText')` declarados em `src/005/FEWLIB.clw` (linhas 682–683)
- **THEN** ambos os símbolos existem exatamente com essa capitalização na tabela de exports PE da `CSharpUtil.dll`
- **AND** eventuais consumidores legados usando `TextToUtf8` e `Utf8ToText` continuam resolvendo normalmente

### Requirement: Alinhamento de arquitetura x86 e runtime .NET 4.8 no build e deploy
The build configuration MUST compile `Debug|x86` as 32-bit `x86`, the solution MUST map `Release|x64` without redirecting to `Release|x86`, and the deployed `src/005/CSharpUtil.dll.config` MUST target `.NETFramework,Version=v4.8`.

#### Scenario: Compilação `Debug|x86` e `Release|x86` da `CSharpUtil.csproj`
- **WHEN** `CSharpUtil.csproj` é compilado em `Debug|x86` ou `Release|x86`
- **THEN** `<PlatformTarget>` é `x86` em ambas as configurações e a DLL resultante é um binário PE32 de 32 bits compatível com Clarion 5.5

#### Scenario: Mapeamento de plataformas na `CSharpUtil.sln`
- **WHEN** a solução é inspecionada ou compilada em `Release|x64`
- **THEN** `CSharpUtil` e `dotNetUtilitiesTester` apontam para a configuração `Release|x64` (e não `Release|x86`)

#### Scenario: Configuração de runtime no deploy do ERP
- **WHEN** o ERP carrega a `CSharpUtil.dll` junto ao `src/005/CSharpUtil.dll.config`
- **THEN** a tag `<supportedRuntime>` do arquivo de deploy declara `sku=".NETFramework,Version=v4.8"`, alinhada ao `CSharpUtil/app.config`
