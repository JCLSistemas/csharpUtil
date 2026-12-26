# Design

## Context

Com P0 (`csharputil-p0-critical-fixes`) e P1 (`csharputil-p1-stability-production`) concluídos, a `CSharpUtil.dll` já opera de forma segura, silenciosa e resiliente em produção. A fase **P2** consolida evolução de longo prazo: eliminação definitiva do vazamento de memória `CoTaskMemAlloc` via exports `*Buffer`, automação de testes em `CSharpUtil.Tests`, modernização de e-mail para `MailKit`/`MimeKit 4.x` com `OAuth2`, melhoria de nitidez/formatação em barcodes e Excel, e limpeza de código morto/órfão.

## Goals / Non-Goals

**Goals:**
- Permitir chamadas sem vazamento `CoTaskMemAlloc` em loops/retornos grandes no Clarion 5.5 via APIs `v2` (`*Buffer`).
- Cobrir 100% dos módulos críticos com testes unitários automatizados executáveis sem internet e sem UI.
- Habilitar autenticação moderna `XOAUTH2` (`MailKit 4.x`).
- Remover todo código morto, duplicatas e arquivos com encoding corrompido.

**Non-Goals:**
- Migração para .NET 8/NativeAOT (mantém-se .NET Framework 4.8 + `DllExport` 1.8.1).
- Alteração obrigatória dos módulos `.CLW` existentes no ERP Fewwords (adoção de `*Buffer`, `SendEmailOAuth2` e ampliação de `FEWLI075.clw` permanecem documentadas como evolução opcional).
- Atualização de `iTextSharp 5.5.4` ou `EPPlus 4.1.0` (mantidos por questões de licença comercial).
- Fallback/alteração de provedores na consulta de CNPJ (fallback via BrasilAPI excluído; tratado em mudança dedicada `cnpja-cnpj-lookup-with-receitaws-fallback` usando CNPJá v2 com fallback para ReceitaWS).

## Decisions

1. **Convenção das APIs `v2` com buffer pré-alocado:**
   - Assinatura C#: `public static int <Nome>Buffer(..., StringBuilder output, int maxLength)` com `[MarshalAs(UnmanagedType.LPStr)] StringBuilder output`.
   - Assinatura Clarion 5.5: `<Nome>Buffer(..., *CSTRING, LONG),SIGNED,PASCAL,RAW,NAME('<Nome>Buffer'),DLL(TRUE)`.
   - Helper interno `WriteToBuffer(string value, StringBuilder output, int maxLength)`:
     - Se `output == null || maxLength <= 0`, grava erro em `UiNotifier` e retorna `-1`.
     - Converte `string` em comprimento de bytes ANSI (Windows-1252) para evitar overflow em caracteres acentuados (ex.: `ç`, `ã`), comparando com `maxLength - 1` (reservando 1 byte para o `\0`).
     - Se exceder a capacidade, escreve `""` (ou trunca de forma segura com `\0` conforme contrato), registra `"Buffer insuficiente: necessário X bytes"` em `ObterUltimoErro()` e retorna `-1`.
     - Se couber, escreve no `StringBuilder` e retorna o número de bytes/caracteres gravados (`>= 0`).

2. **Escolha de framework e mock HTTP em `CSharpUtil.Tests`:**
   - Projeto `CSharpUtil.Tests` em .NET Framework 4.8 (MSTest v2 ou xUnit + runner VSTest), referenciando `CSharpUtil`.
   - Adicionar sobrecarga/hook `internal` em `HttpClientFactory` para permitir injeção de `HttpMessageHandler` fake durante testes unitários (sem alterar a API pública nem exigir chamadas de rede reais).

3. **Atualização `MailKit`/`MimeKit 4.x` e resolução de dependências no host nativo Clarion:**
   - `MailKit 4.x` e `MimeKit 4.x` suportam `.NET Framework 4.8` e substituem `BouncyCastle 1.8.2` por `BouncyCastle.Cryptography`, trazendo dependências transitórias (`System.Formats.Asn1`, `System.Memory`, `System.Buffers`, `System.Numerics.Vectors`, `System.Runtime.CompilerServices.Unsafe`, `System.Threading.Tasks.Extensions`) com divergências internas de versão.
   - **Motivo técnico:** o CLR do .NET Framework 4.8 **ignora `CSharpUtil.dll.config`** para `<bindingRedirect>` quando hospedado por executáveis nativos Clarion (`fewwords.exe`, `few000.exe`, `fewserver.exe`), que não possuem `*.exe.config`. Isso causa `FileLoadException` no ERP mesmo quando os testes em `dotNetUtilitiesTester` e `CSharpUtil.Tests` passam.
   - **Solução arquitetural:** registrar um handler estático idempotente `AppDomain.CurrentDomain.AssemblyResolve` no construtor estático `static CSharpUtil()` (com guarda `[ThreadStatic]` contra recursão infinita e ignorando assemblies satélite `.resources`), resolvendo `new AssemblyName(args.Name).Name + ".dll"` na pasta `Path.GetDirectoryName(typeof(CSharpUtil).Assembly.Location)` via `Assembly.LoadFrom`.
   - Manter `packages.config`, `CSharpUtil.csproj`, `app.config` e `src/005/CSharpUtil.dll.config` atualizados para hosts gerenciados (`dotNetUtilitiesTester` e `CSharpUtil.Tests`), mas sem depender de `*.exe.config` no Clarion.
   - **Verificação obrigatória:** após atualizar pacotes NuGet, inspecionar a tabela de exports PE32 (`x86`) de `bin\x86\Release\CSharpUtil.dll` (pois o modelo híbrido `packages.config` + `<PackageReference Include="DllExport">` pode deixar de injetar exports se o pós-build do `DllExport` falhar silenciosamente), executar smoke test nativo `x86` sem `*.exe.config` e homologar na VM Clarion (`src/005/` e `FEWWO001.clw`).

4. **Critério de decisão para `Services/WebService.cs` e `GoogleDirections/`:**
   - `dotNetUtilitiesTester` possui `frmWebService.cs`; validar na execução de P2 se `frmWebService` instancia `CSharpUtil.Services.WebService`. Se não for usado, remover ambos; se for usado, endurecer `WebService.cs` (`SecurityElement.Escape`, `using` em `WebResponse`, `Timeout = 15000`).
   - `GoogleDirections/` está fora da `CSharpUtil.sln` e usa API XML legada descontinuada; remover ou mover para arquivo morto após confirmação do mantenedor.

5. **Política de `AutoFitColumns` em `Excel.cs`:**
   - Aplicar `AutoFitColumns()` somente quando `sheet.Dimension != null && sheet.Dimension.Rows * sheet.Dimension.Columns <= 100000` (evitando consumo excessivo de CPU/memória em planilhas massivas).

## Risks / Trade-offs

- **[Risk] Atualização para `MailKit`/`MimeKit 4.x` quebrar chamadas no ERP Clarion por `FileLoadException` (ausência de `*.exe.config` nos executáveis nativos), perda silenciosa de exports `DllExport` ou falta de DLLs transitórias (`System.Memory`, `System.Buffers`, `System.Formats.Asn1`, `System.Numerics.Vectors`, `System.Runtime.CompilerServices.Unsafe`, `System.Threading.Tasks.Extensions`, `BouncyCastle.Cryptography`) no deploy** → **Mitigation:** Registrar `AppDomain.CurrentDomain.AssemblyResolve` em `static CSharpUtil()`, validar a tabela de exports PE32 (`x86`) e executar smoke test nativo `x86` sem `*.exe.config`, inventariar todas as DLLs de `bin\x86\Release\` no deploy (`src/005/`, `CSharpUtil.rar`, `FEWWO001.clw`) e cumprir o gate obrigatório de homologação na VM Clarion.
- **[Risk] Remoção de `GoogleDirections/` ou `Services/Email.cs` afetar algum consumidor externo desconhecido** → **Mitigation:** `dotNetUtilitiesTester/frmEmailSender.cs` (linha 70) já foi identificado como chamador de `new Email().Send(...)` e deve ser migrado para `EmailKit` antes da exclusão de `Services/Email.cs`. Para `GoogleDirections/`, confirmar via busca no repositório pai (`fewwords-legacy`) antes de excluir; usar `[Obsolete]`/commit isolado caso haja dúvida.
