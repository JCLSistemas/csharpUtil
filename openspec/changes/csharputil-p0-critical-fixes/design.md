# Design

## Context

A `CSharpUtil.dll` é compilada para .NET Framework 4.8 (`x86`) usando `DllExport` 1.8.1 (`CallingConvention.StdCall`) e consumida pelo ERP Fewwords (Clarion 5.5, 32 bits) através de declarações `PASCAL, RAW, DLL(TRUE)` em `src/005/FEWLIB.clw` (e `SCELIB.clw` no projeto Motoboy). Este design cobre exclusivamente as correções **P0** (bugs ativos, crashes na fronteira nativa, segurança TLS, corrupção de encoding e alinhamento de build), decompondo de forma segura a antiga proposta `csharputil-hardening`.

Restrições obrigatórias:
- Preservar 100% de compatibilidade binária e de assinatura nos 39 exports existentes.
- Não exigir recompilação imediata dos módulos `.CLW` do ERP para corrigir crashes e bugs críticos.
- Manter compatibilidade com pacotes existentes (`iTextSharp` 5.5.4, `EPPlus` 4.1.0, `MailKit` 2.0.4, `MimeKit` 2.0.4, `Newtonsoft.Json` 13.0.4).

## Goals / Non-Goals

**Goals:**
- Eliminar 100% das exceções gerenciadas não tratadas e retornos `null` na fronteira `[DllExport]`.
- Corrigir o marshaling `bool` → `LONG` (`UnmanagedType.I4`) e a divergência *case-sensitive* de `TextToUTF8` / `UTF8ToText` com `FEWLIB.clw`.
- Corrigir os bugs críticos ativos em `Pdf.cs`, `Excel.cs`, `EmailKit.cs`, `General.cs`, `DeOlhonoImpostoWs.cs`, `ViaCep.cs`, `Receitaws.cs`, `VivaMotoApiService.cs` e `JsonFieldHelper.cs`.
- Alinhar `Debug|x86`, `Release|x64` e `src/005/CSharpUtil.dll.config` (`.NET 4.8`).

**Non-Goals:**
- Modo silencioso global (`ConfigurarModoSilencioso` / `ObterUltimoErro`), `HttpClient` compartilhado, `LogService` concorrente com rotação, `AssertConsern` completo, dispose amplo de GDI+ e `MtbConfigurarDebug` real (ficam em **P1**: `csharputil-p1-stability-production`).
- Exports `*Buffer` (v2), suíte `CSharpUtil.Tests`, atualização `MailKit 4.x`/`OAuth2`, fallback BrasilAPI e remoção de código morto (ficam em **P2**: `csharputil-p2-evolution-hygiene`).

## Decisions

1. **Wrappers `ExecuteSafe*` centralizados em `CSharpUtil.cs`:**
   - Criar helpers privados: `SafeTrim(string value) => (value ?? string.Empty).Trim()`, `ExecuteSafe(Action)`, `ExecuteSafeString(Func<string>)` (sempre retornando `result ?? string.Empty`), `ExecuteSafeBool(Func<bool>)` e `ExecuteSafeInt(Func<int>)`.
   - Em caso de exceção inesperada, gravar em `LogService.Add` dentro de `try/catch` interno (evitando falha secundária de log antes do `LogService` ser refatorado em P1).

2. **Aliases *case-sensitive* para `TextToUTF8` / `UTF8ToText`:**
   - Manter os métodos `[DllExport("TextToUtf8")]` e `[DllExport("Utf8ToText")]` e adicionar dois métodos wrapper `[DllExport("TextToUTF8")]` e `[DllExport("UTF8ToText")]` delegando para `General.TextToUtf8` / `General.Utf8ToText`.
   - *Alternativa considerada:* renomear os exports existentes — descartada para não quebrar eventuais consumidores que já referenciem `TextToUtf8` / `Utf8ToText`.

3. **Ordem segura de criptografia e substituição atômica em `Pdf.cs`:**
   - Pré-filtrar `imagesPath.Split(';').Select(p => (p ?? "").Trim()).Where(p => p.Length > 0 && File.Exists(p)).ToList()`.
   - Gerar o PDF base em `destinationPath` dentro de um escopo `using` fechado totalmente **antes** de entrar no bloco de criptografia.
   - Se `!string.IsNullOrWhiteSpace(password)`, gerar o PDF criptografado em `destinationPath + ".tmp"` (com `using` em `PdfReader` e `FileStream`), e ao final executar `File.Delete(destinationPath)` seguido de `File.Move(tempPath, destinationPath)`. Em exceção, apagar `tempPath` se existir.
   - Para páginas de tamanhos/orientações mistas: criar `Document` com o tamanho da primeira imagem e, antes de cada `pdfDocument.NewPage()`, executar `pdfDocument.SetPageSize(new Rectangle(image.ScaledWidth, image.ScaledHeight))` seguido de `image.SetAbsolutePosition(0, 0)`.

4. **Mapeamento explícito de `SecureSocketOptions` em `EmailKit.cs`:**

| `enableSsl` | `port` | `SecureSocketOptions` |
| :--- | :--- | :--- |
| `1` | `465` | `SecureSocketOptions.SslOnConnect` |
| `1` | `587` ou outra ≠ `465` | `SecureSocketOptions.StartTls` |
| `0` | qualquer | `SecureSocketOptions.StartTlsWhenAvailable` |

   - Remover o callback `ServerCertificateValidationCallback = (s, c, h, e) => true`.
   - Em `ToEmailAdd`/`CcEmailAdd`/`CoEmailAdd`, substituir o predicado errado por `email.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => !string.IsNullOrWhiteSpace(s))`.

5. **Encoding determinístico em `General.cs` (preservando cruzamento com `FEWLI037` / `FEWLI038`):**
   - Em produção (`src/005/fewlib.MAP` linhas 588–589), os wrappers Clarion já compensam o cruzamento histórico dos nomes:
     - `src/005/FEWLI037.clw` (`fUTF8ToText`) chama `TextToUTF8` → `General.TextToUtf8` (lê bytes Windows-1252 e decodifica como UTF-8).
     - `src/005/FEWLI038.clw` (`fTextToUTF8`) chama `UTF8ToText` → `General.Utf8ToText` (codifica texto como UTF-8 e representa os bytes em Windows-1252).
   - Para manter 100% de retrocompatibilidade sem exigir recompilação de `FEWLIB.DLL`, a direção efetiva de cada método é **preservada** em P0; substitui-se apenas `Encoding.Default` por `Encoding.GetEncoding(1252)` (determinístico em qualquer locale do Windows) e adiciona-se guarda explícita `if (string.IsNullOrEmpty(text)) return string.Empty;`.
   - *Alternativa considerada:* inverter os métodos em `General.cs` — descartada em P0 porque quebraria a acentuação dos XMLs de NFe/CTe e retornos da SEFAZ sem recompilação coordenada de `FEWLI037.clw` / `FEWLI038.clw` em `FEWLIB.PRJ`.

6. **Política de limpeza de `_syncKey` em `VivaMotoApiService.Login`:**
   - Somente respostas `HTTP 401` e `HTTP 403` invalidam a chave (`_syncKey = ""` e remoção de `X-Sync-Key`). Erros transitórios (`timeout`, `5xx`, queda de rede) retornam `0` com `_ultimoErro` preenchido, mantendo a chave configurada intacta para novas tentativas.
   - Em `EnviarPost`, remover o `return 1` silencioso no `catch (JsonException)`, retornando `0` com os primeiros 200 caracteres da resposta sanitizada em `_ultimoErro`.

7. **Estratégia de rollback:**
   - Cada grupo de correção (Interop/Build, PDF/Excel, EmailKit, Serviços HTTP/Encoding/VivaMoto) é isolado e não altera schema de banco nem assinaturas de DLL, permitindo rollback imediato por arquivo ou restauração do binário anterior.

## Risks / Trade-offs

- **[Risk] Remoção de `ServerCertificateValidationCallback => true` pode falhar em clientes com servidor SMTP interno autoassinado** → **Mitigation:** Registrar claramente a exceção TLS no `LogService.Add` para diagnóstico imediato; servidores corporativos devem usar certificado válido ou instalar a CA raiz no repositório confiável do Windows.
- **[Risk] Correção de `JsonException` em `EnviarPost` pode expor APIs/proxies que retornam HTTP 200 sem JSON** → **Mitigation:** O contrato oficial da API PHP (documentado em `docs/AJUSTES-SEGURANCA-API.md`) sempre retorna JSON estruturado (`sucesso`, `totalErros`, `mensagem`); incluir trecho da resposta no `_ultimoErro` facilita diagnóstico rápido.
- **[Risk] `Excel.Generate` passar a retornar `""` em vez de frase de erro em validações** → **Mitigation:** Evita que o Clarion tente abrir uma frase de erro como caminho de arquivo; o motivo é registrado no log (e será exposto via `ObterUltimoErro()` em P1).
- **[Risk] `src/005/CSharpUtil.dll.config` está no repositório pai (`fewwords-legacy`) e não dentro do submódulo `tools/CSharpUtil`** → **Mitigation:** Aplicar e versionar a alteração em ambos os repositórios de forma coordenada na etapa de implementação.
