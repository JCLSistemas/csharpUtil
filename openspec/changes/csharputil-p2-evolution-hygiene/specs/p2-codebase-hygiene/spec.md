# Spec Delta

## Purpose

Remove código morto, arquivos `.bak` obsoletos, classes vazias, duplicatas legadas e projetos órfãos do repositório `tools/CSharpUtil`, deduplica utilitários e corrige encoding de scripts de build.

## ADDED Requirements

### Requirement: Remoção de classes vazias, duplicatas e projetos órfãos
Dead and duplicate source files (`Services/*.bak`: `Code128.cs.bak`, `CodeInter25.cs.bak`, `DosFiles.cs.bak`, `Email.cs.bak`, `Excel.cs.bak`, `Pdf.cs.bak`; `Services/Certificado.cs`, `Services/MD5.cs`, `Services/VivaMotoApiService.cs`, and unused `Services/Email.cs`) MUST be removed from the repository and `CSharpUtil.csproj`; `dotNetUtilitiesTester/frmEmailSender.cs` MUST be migrated to `EmailKit` before removing `Services/Email.cs`; `GoogleDirections/` MUST be removed or archived; and `Services/WebService.cs` MUST either be removed (along with unused references) or hardened (`SecurityElement.Escape`, `using` on `WebResponse`, explicit timeout) if retained for `dotNetUtilitiesTester`.

#### Scenario: Compilação após remoção de arquivos `.bak`, classes vazias e duplicatas
- **WHEN** `dotNetUtilitiesTester/frmEmailSender.cs` (linha 70, `new Email().Send(...)`) é migrado para `EmailKit` e os arquivos `Services/*.bak`, `Services/Certificado.cs`, `Services/MD5.cs`, `Services/VivaMotoApiService.cs` e `Services/Email.cs` são removidos do disco e do `CSharpUtil.csproj`
- **THEN** a solução `CSharpUtil.sln` compila sem erros e sem alterar nenhum export ativo da DLL

#### Scenario: Saneamento de `GoogleDirections/` e `Services/WebService.cs`
- **WHEN** o projeto órfão `GoogleDirections/` (fora da `.sln`, API XML descontinuada) e `Services/WebService.cs` são avaliados na execução de P2
- **THEN** `GoogleDirections/` é removido ou movido para pasta de arquivo fora do build ativo
- **AND** `Services/WebService.cs` é removido ou, se mantido para uso em `dotNetUtilitiesTester`, corrigido para usar `SecurityElement.Escape`, `using` em `WebResponse` e `Timeout` explícito

### Requirement: Deduplicação de helpers e saneamento de scripts de build
`MtbObterSenhaHash` MUST be centralized in a single implementation shared by `CSharpUtil.cs` and `VivaMotoApiService.cs`; `UpdateVersion.ps1` and `Directory.Build.props` MUST be saved in valid UTF-8 without garbled characters; and the unused `-Build` parameter in `UpdateVersion.ps1` MUST be either implemented or removed.

#### Scenario: Uso único da lógica de hash SHA-256
- **WHEN** `MtbObterSenhaHash` é invocado pelo export `[DllExport]` ou por `VivaMotoApiService`
- **THEN** ambos reutilizam a mesma implementação centralizada, sem duplicação de código

#### Scenario: Leitura e execução de `UpdateVersion.ps1` e `Directory.Build.props`
- **WHEN** os arquivos `UpdateVersion.ps1` e `Directory.Build.props` são lidos como UTF-8 ou executados via PowerShell
- **THEN** não existem bytes inválidos/mojibake e o parâmetro `-Build` está implementado corretamente ou removido da assinatura
