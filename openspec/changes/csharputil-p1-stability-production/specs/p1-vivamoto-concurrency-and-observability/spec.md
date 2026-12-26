# Spec Delta

## Purpose

Garante segurança multi-thread e controle real de logs na integração VivaMoto (`CSharpUtil.cs` / `Motoboy/VivaMotoApiService.cs`), além de enumeração de arquivos resiliente e tratamento consistente de entradas em `Services/DosFiles.cs`.

## ADDED Requirements

### Requirement: Thread-safety e descarte limpo do cliente global `VivaMotoApiService`
All `Mtb*` exported functions in `CSharpUtil.cs` MUST synchronize access to the static `_client` field using `lock (_syncRoot)`, and `MtbInicializarAPI` MUST dispose/finalize any previous instance before replacing it.

#### Scenario: Chamadas concorrentes entre `MtbInicializarAPI`, `MtbEnviarOS` e `MtbFinalizar`
- **WHEN** múltiplas threads do Clarion acessam simultaneamente as funções `Mtb*`
- **THEN** o acesso à instância `_client` é serializado sem lançar `NullReferenceException` ou `ObjectDisposedException`

#### Scenario: Reinicialização da API via `MtbInicializarAPI`
- **WHEN** `MtbInicializarAPI` é invocado com uma instância `_client` já existente
- **THEN** a instância anterior tem `Finalizar()`/`Dispose()` executado antes da criação do novo `VivaMotoApiService`

### Requirement: Remoção de `MtbConfigurarDebug` e observabilidade segura no `VivaMotoApiService`
The unused stub export `MtbConfigurarDebug` MUST be removed from `CSharpUtil.cs`; `VivaMotoApiService` MUST suppress verbose debug and HTTP logs on successful calls and record concise error logs plus redacted HTTP details only on failures, batch warnings (`!sucesso || totalErros > 0`), or exceptions; `EnviarPost` MUST include `obj["erros"]` items in `_ultimoErro`; `LogHttpDetails` MUST record actual `response.Headers`; and `RedigirDadosSensiveis` MUST redact sensitive keys in both request and response payloads.

#### Scenario: Envio bem-sucedido sem gravação de logs verbosos
- **WHEN** um envio ou login no `VivaMotoApiService` é concluído com sucesso
- **THEN** logs verbosos `VivaMoto_Debug` e `VivaMoto_HTTP` não são gravados em disco
- **AND** o export stub `MtbConfigurarDebug` não existe mais na tabela de exports da DLL

#### Scenario: Erro HTTP, aviso de lote ou exceção
- **WHEN** ocorre falha HTTP (`!response.IsSuccessStatusCode`), aviso de lote (`!sucesso || totalErros > 0`), `JsonException` ou exceção de rede
- **THEN** uma entrada concisa de erro é gravada em `VivaMoto_Error`
- **AND** quando há resposta HTTP, `LogHttpDetails` grava os `response.Headers` reais e os corpos de request e response redigidos

#### Scenario: Retorno de lote com `totalErros > 0` e array `erros`
- **WHEN** a API responde HTTP `200` com `sucesso: false` ou `totalErros > 0` contendo `erros: [...]`
- **THEN** `_ultimoErro` concatena `mensagem` e os detalhes do array `erros` para exibição/auditoria no Clarion

#### Scenario: Redação ampliada de segredos em request e response
- **WHEN** payloads ou headers contêm `X-Sync-Key`, `senha`, `password`, `senhaHash`, `token` ou `authorization`
- **THEN** todos esses valores são substituídos por `[REDACTED]` tanto nos logs de request quanto de response
- **AND** `LogHttpDetails` registra os `response.Headers` reais (ex.: `Content-Type`, `X-Request-Id`, `Retry-After`)

### Requirement: Enumeração resiliente e consistência em `DosFiles`
`DosFiles.GetFiles` MUST convert `allSubDirectories` safely (`allSubDirectories != 0`), traverse subdirectories resiliently ignoring `UnauthorizedAccessException` and `PathTooLongException` per folder without aborting the search, and filter `$RECYCLE.BIN` case-insensitively; all `DosFiles` methods MUST handle `null`/empty inputs cleanly and `FileDelete` semantics MUST be explicitly standardized.

#### Scenario: Varredura recursiva contendo pasta protegida e `$RECYCLE.BIN`
- **WHEN** `DosFiles.GetFiles` percorre recursivamente um diretório contendo `System Volume Information` (acesso negado) e `$RECYCLE.BIN`
- **THEN** as pastas protegidas e `$RECYCLE.BIN` (em qualquer capitalização) são ignoradas sem abortar a listagem dos demais arquivos válidos
- **AND** arquivos legítimos cujo nome contenha `"recycle"` fora da lixeira não são descartados indevidamente

#### Scenario: Valor inteiro arbitrário em `allSubDirectories`
- **WHEN** o Clarion passa um valor diferente de `0` e `1` (ex.: `2` ou `-1`) em `allSubDirectories`
- **THEN** `DosFiles.GetFiles` interpreta `!= 0` como `AllDirectories` e `0` como `TopDirectoryOnly` sem lançar exceção de cast

#### Scenario: Exclusão de arquivo inexistente em `FileDelete`
- **WHEN** `DosFiles.FileDelete` recebe um caminho que não existe em disco
- **THEN** o comportamento padronizado retorna `false` (consistente com `DirectoryDelete`), evitando falso positivo de exclusão realizada
