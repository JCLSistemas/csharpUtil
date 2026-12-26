# Spec Delta

## Purpose

Elimina esgotamento de sockets, timeouts indefinidos e downgrade global de TLS nas consultas HTTP externas (`ViaCep`, `ReceitaWS`, `DeOlhonoImpostoWs`), adicionando tratamento granular de status HTTP, retry transitório e validações prévias de domínio.

## ADDED Requirements

### Requirement: `HttpClient` compartilhado, timeout explícito e fim do downgrade de TLS
`ViaCep`, `ReceitaWS` and `DeOlhonoImpostoWs` MUST reuse a shared internal `HttpClientFactory` instance with a 15-second timeout, a default `User-Agent`, and one-time TLS 1.2/1.3 initialization using bitwise OR (`|=`) without re-enabling TLS 1.0 or TLS 1.1.

#### Scenario: Coexistência de consultas ViaCEP/ReceitaWS/IBPT com `VivaMotoApiService`
- **WHEN** o ERP executa `ViaCepGetAddressByCep`, `ConsultarCNPJ` ou `ConsultarIBPTProdutos` no mesmo processo após inicializar o `VivaMotoApiService`
- **THEN** nenhum serviço sobrescreve `ServicePointManager.SecurityProtocol` para reativar `Tls` (1.0) ou `Tls11` (1.1)
- **AND** todas as requisições reutilizam o `HttpClient` compartilhado com `Timeout = 15s` e `User-Agent` definido

### Requirement: Tratamento granular de HTTP status, `AggregateException` e retry transitório
HTTP query services MUST use `ConfigureAwait(false)`, MUST unwrap `AggregateException` and `TaskCanceledException` into clear error messages, MUST distinguish HTTP `400`, `401`, `403`, `404`, `429` and `5xx`, and MUST retry transient errors (`502`, `503`, `504` or timeout) up to 2 times with short backoff.

#### Scenario: Timeout ou erro transitório HTTP 503
- **WHEN** uma API externa responde `HTTP 503` na primeira tentativa e `HTTP 200` na segunda
- **THEN** o serviço executa retry com backoff curto e retorna o conteúdo da segunda tentativa sem falhar

#### Scenario: Timeout persistente após retries
- **WHEN** a requisição estoura o timeout em todas as tentativas
- **THEN** a exceção desempacotada registra mensagem clara de timeout (nunca apenas `"One or more errors occurred."`) e o método retorna `""`

#### Scenario: Limite de requisições (`HTTP 429`) ou erro de autenticação (`401`/`403`)
- **WHEN** a API retorna `429`, `401`, `403`, `400` ou `404`
- **THEN** não realiza retry desnecessário, registra o código HTTP e motivo claro em `LogService.Add` / `ObterUltimoErro()` e retorna `""`

### Requirement: Validações prévias de domínio em `ReceitaWS` e `ViaCep`
`ReceitaWS.ConsultarCNPJ` MUST validate the two CNPJ check digits (DV) before making an HTTP call, and `ViaCep.GetCepByAddress` MUST validate a 2-letter UF and minimum 3-character city and street values.

#### Scenario: CNPJ com 14 dígitos mas dígito verificador inválido
- **WHEN** `ReceitaWS.ConsultarCNPJ` recebe `"11111111111111"` ou CNPJ com DV incorreto
- **THEN** a consulta é rejeitada localmente sem consumir cota HTTP da ReceitaWS, registrando o motivo e retornando `""`

#### Scenario: Busca de CEP por endereço com termos curtos ou UF inválida
- **WHEN** `ViaCep.GetCepByAddress` recebe `uf` diferente de 2 letras ou `cidade`/`endereco` com menos de 3 caracteres
- **THEN** a consulta é rejeitada localmente sem disparar requisição HTTP, registrando o motivo e retornando `""`
