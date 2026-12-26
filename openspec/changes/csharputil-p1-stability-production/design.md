# Design

## Context

Com as falhas críticas P0 sanadas em `csharputil-p0-critical-fixes`, esta fase **P1** endereça estabilidade operacional em produção: operação sem bloqueio de UI, logging seguro sob concorrência, descarte determinístico de recursos GDI+/HTTP/SMTP/EPPlus, resiliência de rede sem downgrade TLS, thread-safety do cliente VivaMoto e travessia resiliente de arquivos.

## Goals / Non-Goals

**Goals:**
- Garantir execução segura em rotinas batch/serviço via `ConfigurarModoSilencioso` + `ObterUltimoErro()` + `UiNotifier`.
- Eliminar vazamentos de handles GDI+, conexões TCP/sockets, streams de arquivo e instâncias `ExcelPackage` / `SmtpClient`.
- Proteger o estado global `_client` do VivaMoto contra concorrência multi-thread e eliminar logs massivos por padrão em produção.
- Padronizar `HttpClient` compartilhado com TLS 1.2/1.3, timeout de 15s e retry transitório curto.

**Non-Goals:**
- Exports `*Buffer` (v2) para eliminar `CoTaskMemAlloc` — tratados em **P2** (`csharputil-p2-evolution-hygiene`).
- Criação da suíte automatizada `CSharpUtil.Tests`, atualização `MailKit 4.x`/`OAuth2`, fallback BrasilAPI e limpeza de código morto — tratados em **P2**.

## Decisions

1. **Arquitetura de notificação (`UiNotifier`):**
   - Criar `Validation/UiNotifier.cs` (ou `Services/UiNotifier.cs`) mantendo `_modoSilencioso` (default `false` para preservar comportamento visível quando não configurado, com ativação via `ConfigurarModoSilencioso(1)` ou `true` caso o ERP passe a adotá-lo globalmente no startup) e `_ultimoErroGeral` protegido por `lock` ou `[ThreadStatic]` + fallback global.
   - Todo erro notificado via `UiNotifier.NotifyError(titulo, mensagem)` **sempre** grava em `LogService.Add` e preenche `_ultimoErroGeral`; `MessageBox.Show` só é exibido quando `_modoSilencioso == false`.
   - `ExecuteSafe*` em `CSharpUtil.cs` limpa `_ultimoErroGeral` no início de cada chamada bem-sucedida (exceto `ObterUltimoErro` e `ConfigurarModoSilencioso`).

2. **Resolução de diretório e retenção em `LogService`:**
   - Ordem de tentativa para diretório base:
     1. `Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)`
     2. `AppDomain.CurrentDomain.BaseDirectory`
     3. `Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Fewwords", "CSharpUtil")`
   - Usar `private static readonly object _logLock = new object();`.
   - Executar limpeza de arquivos `*.log` com `LastWriteTimeUtc < DateTime.UtcNow.AddDays(-30)` no máximo uma vez por dia/processo (controlado por `DateTime _ultimaLimpeza`).

3. **`HttpClientFactory` interno:**
   - Classe `internal static class HttpClientFactory` com construtor estático configurando `ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12 | (SecurityProtocolType)12288` (TLS 1.3) sem remover protocolos mais novos e **sem** habilitar `Tls` ou `Tls11`.
   - `HttpClient` compartilhado com `Timeout = TimeSpan.FromSeconds(15)` e header `User-Agent: CSharpUtil/1.0`.
   - Helper `GetStringWithRetry(string url, out int statusCode, out string error)` com até 2 retries (backoff `300ms`, `800ms`) apenas para `502`, `503`, `504` e `TaskCanceledException` (timeout).

4. **Seleção automática de `CodeSet` em `Code128`:**
   - Se a entrada contiver apenas dígitos (`^\d+$`) e tiver comprimento par → `Barcode128CodeSet.C` (mais compacto).
   - Caso contrário → `Barcode128CodeSet.AUTO` (ou `CodeSet.B` com fallback suportado pelo `iTextSharp 5.5.4`), garantindo suporte a códigos alfanuméricos e numéricos ímpares sem falha.

5. **Escopo do `lock (_syncRoot)` em `CSharpUtil.cs`:**
   - Serializar leitura/substituição/descarte de `_client` em todas as chamadas `Mtb*`.
   - *Trade-off:* uma chamada HTTP demorada dentro de `lock (_syncRoot)` bloquearia outra thread `Mtb*` — mitigar mantendo a referência local dentro do `lock` para operações simples ou serializando totalmente apenas se o cliente HTTP não for reentrante; para `MtbInicializarAPI` / `MtbFinalizar` e chamadas de estado, o `lock` garante ausência de `ObjectDisposedException`.

6. **Travessia recursiva iterativa em `DosFiles.GetFiles`:**
   - Usar pilha (`Stack<string>`) em vez de `Directory.EnumerateFiles(..., SearchOption.AllDirectories)` para capturar `UnauthorizedAccessException` e `PathTooLongException` **por diretório**, ignorando pastas cuja seção de segmento seja `$RECYCLE.BIN` (`StringComparison.OrdinalIgnoreCase`).

## Risks / Trade-offs

- **[Risk] Logging no `VivaMotoApiService` restrito a erros/avisos/exceções após remoção de `MtbConfigurarDebug` reduz visibilidade de payloads bem-sucedidos** → **Mitigation:** Erros, avisos de lote (`totalErros > 0`) e exceções continuam sendo sempre logados em `VivaMoto_Error` e `VivaMoto_HTTP` (com `response.Headers` reais e redação de segredos em request e response).
- **[Risk] Alteração de `FileDelete` para retornar `false` quando o arquivo não existe** → **Mitigation:** Garante consistência com `DirectoryDelete`; verificar durante revisão se algum chamador no `FEWLIB` espera `true` ao deletar arquivo já ausente.
- **[Risk] Retry transitório em HTTP pode aumentar latência percebida no pior caso** → **Mitigation:** Limitar a 2 retries curtos (backoff 300ms/800ms) e apenas em `502`/`503`/`504`/timeout (não em `400`/`401`/`403`/`404`/`429`).
- **[Risk] `lock (_syncRoot)` segurando requisições longas do VivaMoto** → **Mitigation:** Garantir que o timeout do `HttpClient` no VivaMoto seja razoável e avaliar snapshot/contagem de referência caso múltiplas threads passem a enviar lotes em paralelo.
