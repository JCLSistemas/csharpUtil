# Spec Delta

## Purpose

Corrige bugs ativos de corrupção de caracteres em `General.cs`, URL quebrada do IBPT em `DeOlhonoImpostoWs.cs`, contratos inválidos de erro/encoding em `ViaCep.cs` e `Receitaws.cs`, e falhas críticas de falso positivo e gestão de chave no `VivaMotoApiService` / `JsonFieldHelper`.

## ADDED Requirements

### Requirement: Transcodificação determinística Windows-1252 ↔ UTF-8 em `General.cs` (compatível com `FEWLI037`/`FEWLI038`)
`General.TextToUtf8` and `General.Utf8ToText` MUST replace `Encoding.Default` with explicit `Encoding.GetEncoding(1252)` and guard against `null`/empty inputs, while preserving the effective conversion direction already compensated by `src/005/FEWLI037.clw` (`fUTF8ToText` → `TextToUTF8`) and `src/005/FEWLI038.clw` (`fTextToUTF8` → `UTF8ToText`) so accented Portuguese strings round-trip without requiring `FEWLIB.DLL` recompilation.

#### Scenario: Ida e volta (`round-trip`) de texto acentuado no contrato de produção
- **WHEN** um texto com acentos (`"Ação çãéóú — Nota nº 123"`) é convertido com `Utf8ToText` (fluxo `fTextToUTF8` / `FEWLI038.clw`) e em seguida revertido com `TextToUtf8` (fluxo `fUTF8ToText` / `FEWLI037.clw`)
- **THEN** `Encoding.GetEncoding(1252).GetBytes(Utf8ToText(texto))` equivale exatamente a `Encoding.UTF8.GetBytes(texto)`
- **AND** a saída de `TextToUtf8` não contém caracteres de substituição `` (`\uFFFD`) e corresponde exatamente ao texto original recebido

#### Scenario: Entrada nula ou vazia
- **WHEN** `TextToUtf8` ou `Utf8ToText` recebe `null` ou `""`
- **THEN** retorna `""` sem lançar exceção

### Requirement: Interpolação e URL-encoding completos em `DeOlhonoImpostoWs.ConsultarIBPTProdutos`
`DeOlhonoImpostoWs.ConsultarIBPTProdutos` MUST interpolate all 10 query string parameters (fixing missing `$` prefixes on lines 18–19), sanitize `null` values, apply `Uri.EscapeDataString` to every parameter value, and return `""` (never `null`) on failure.

#### Scenario: Consulta IBPT com descrição contendo espaços, acentos e `&`
- **WHEN** `ConsultarIBPTProdutos` é chamado com `_descricaoItem = "CAFÉ & AÇÚCAR 500G"` e demais parâmetros preenchidos
- **THEN** a URL enviada não contém chaves literais (`{_uf.Trim()}`, `{_ex.Trim()}`, etc.)
- **AND** todos os valores (incluindo `_descricaoItem`, `_codigoInterno`, `_token` e `_unidadeMedida`) são codificados com `Uri.EscapeDataString`

#### Scenario: Erro HTTP ou exceção na API do IBPT
- **WHEN** a API do IBPT responde com HTTP `400`, `401`, `403`, `404`, `429`, `500` ou ocorre exceção de rede
- **THEN** o erro é registrado em log e o método retorna `""` (nunca `null`)

### Requirement: Contrato seguro e URL-encoding em `ViaCep` e `ReceitaWS`
`ViaCep` MUST sanitize and validate CEP format, URL-encode address components, and return `""` on error (never returning `ex.Message` as XML); `ReceitaWS.ConsultarCNPJ` MUST guard against `null` inside `try/catch`, verify `IsSuccessStatusCode` before JSON-to-XML conversion, and handle `"status": "ERROR"` payloads.

#### Scenario: Erro de rede ou exceção no `ViaCep`
- **WHEN** `ViaCep.GetAddressbyCep` ou `ViaCep.GetCepByAddress` sofre erro de rede ou HTTP não-sucesso
- **THEN** a exceção é registrada em `LogService.Add` e o método retorna `""` em vez de `ex.Message`, impedindo que `src/005/FEWLI050.clw` tente parsear texto de erro como XML

#### Scenario: CEP com máscara ou endereço com acentos/espaços no `ViaCep`
- **WHEN** `GetAddressbyCep("01001-000")` ou `GetCepByAddress("SP", "São Paulo", "Praça da Sé")` é chamado
- **THEN** o CEP tem não-dígitos removidos e é validado como 8 dígitos antes da chamada
- **AND** `uf`, `cidade` e `endereco` são escapados com `Uri.EscapeDataString`

#### Scenario: Resposta HTTP 429/504 ou `"status": "ERROR"` no `ReceitaWS`
- **WHEN** `ReceitaWS.ConsultarCNPJ` recebe `null`, HTTP `429 Too Many Requests` (corpo texto puro), HTTP `504` (HTML) ou JSON com `"status": "ERROR"`
- **THEN** `null` é tratado dentro de `try/catch` sem lançar exceção
- **AND** o método não chama `JsonConvert.DeserializeXmlNode` em resposta HTTP de erro nem aceita status `"ERROR"` como sucesso, registrando o erro e retornando `""`

### Requirement: Eliminação de falso positivo JSON e correções de autenticação no `VivaMotoApiService` e `JsonFieldHelper`
`VivaMotoApiService.EnviarPost` MUST return `0` on `JsonException`, `Login` MUST clear `_syncKey` and the `X-Sync-Key` header only on HTTP `401` or `403`, `ConfigurarChave("")` MUST remove the previous `X-Sync-Key` header, and `JsonFieldHelper.Escape` MUST NOT trim the escaped output.

#### Scenario: API VivaMoto retorna HTTP 200 com corpo HTML ou JSON inválido
- **WHEN** `EnviarPost` recebe `HTTP 200 OK` cujo corpo falha em `JObject.Parse` (`JsonException`)
- **THEN** `_ultimoErro` é preenchido indicando resposta inválida com trecho sanitizado do corpo
- **AND** `EnviarPost` retorna `0` (falha), nunca `1` (falso positivo de sucesso)

#### Scenario: Probe de `Login` falha por erro transitório (timeout ou HTTP 503)
- **WHEN** `Login` recebe HTTP `500`, `502`, `503`, `504` ou timeout de rede
- **THEN** `Login` retorna `0` com mensagem em `_ultimoErro`, mas preserva `_syncKey` e o header `X-Sync-Key` previamente configurados

#### Scenario: Probe de `Login` falha por HTTP 401 ou 403
- **WHEN** `Login` recebe HTTP `401 Unauthorized` ou `403 Forbidden`
- **THEN** `_syncKey` é zerado, o header `X-Sync-Key` é removido do `HttpClient`, `_ultimoErro` explica a rejeição e `Login` retorna `0`

#### Scenario: Limpeza explícita da chave via `ConfigurarChave("")`
- **WHEN** o chamador invoca `ConfigurarChave("")` ou `ConfigurarChave(null)`
- **THEN** `_syncKey` é definido como `""` e o header `X-Sync-Key` anterior é removido de `_httpClient.DefaultRequestHeaders`

#### Scenario: Escapamento JSON preservando espaços significativos
- **WHEN** `JsonFieldHelper.Escape("  abc  ")` é chamado
- **THEN** o resultado retornado é `"  abc  "` (sem `.Trim()` pós-escape), preservando espaços intencionais após a serialização JSON
