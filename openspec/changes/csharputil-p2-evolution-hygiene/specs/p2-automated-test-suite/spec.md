# Spec Delta

## Purpose

Estabelece uma rede de segurança automatizada via projeto de testes unitários `CSharpUtil.Tests` integrado à `CSharpUtil.sln`, substituindo a dependência exclusiva do aplicativo manual `dotNetUtilitiesTester`.

## ADDED Requirements

### Requirement: Cobertura unitária automatizada de todas as funcionalidades da DLL
The solution `CSharpUtil.sln` MUST include a `CSharpUtil.Tests` test project targeting .NET Framework 4.8 that exercises all exported entry points and core service modules deterministically without requiring live external APIs or interactive UI.

#### Scenario: Testes da fronteira `[DllExport]` e APIs `v2`
- **WHEN** a suíte `CSharpUtil.Tests` é executada
- **THEN** valida todos os exports com entradas `null` e vazias (zero exceções, zero retorno `null`), alternância de `ConfigurarModoSilencioso`/`ObterUltimoErro` e variantes `*Buffer` com buffer suficiente e insuficiente (`-1`)

#### Scenario: Testes de `General`, `Pdf`, `Excel` e geradores de código
- **WHEN** a suíte executa os testes de documentos e texto
- **THEN** verifica round-trip `TextToUtf8`/`Utf8ToText` (e aliases `TextToUTF8`/`UTF8ToText`), `NewGuid`, `ObterInfoVersao`, PDF com 1 imagem / múltiplas imagens com tamanhos distintos / senha sem lock / entrada inválida, Excel com acentos Windows-1252 / sanitização de aba / timestamp 24h sem `;`, e `Code128`/`CodeInter25`/`CodeQR` (formato PNG coerente, alfanumérico, entradas inválidas)

#### Scenario: Testes de `EmailKit` e clientes HTTP mockados
- **WHEN** a suíte executa os testes de rede e e-mail
- **THEN** valida parsing de destinatários com `;` e `,`, validação obrigatória de parâmetros, geração de `TextBody`+`HtmlBody`, montagem/escaping da URL do IBPT, validação de DV de CNPJ, CEP/endereço do ViaCEP e tratamento de HTTP `429`/`500`/timeout via `HttpMessageHandler` mockado

#### Scenario: Testes de `VivaMotoApiService`, `DosFiles` e `LogService`
- **WHEN** a suíte executa os testes de integração, arquivos e logging
- **THEN** verifica envelopamento de lotes, `JsonException` retornando `0`, `Login` em `401` vs `503`, ausência de logs verbosos em chamadas bem-sucedidas, redação de segredos, concorrência multi-thread em `_client`, `DosFiles.GetFiles` resiliente, `GetDirectory("C:\")` e escrita concorrente em `LogService`
