# Spec Delta

## Purpose

Garante operação estável sem travamentos por janelas modais em rotinas batch/headless, logging seguro sob concorrência e independente do diretório corrente, e validações corretas em `Validation/AssertConsern.cs`.

## ADDED Requirements

### Requirement: Modo silencioso configurável e `ObterUltimoErro()` global
The library MUST export `ConfigurarModoSilencioso(int ativar)` and `ObterUltimoErro()` in `CSharpUtil.cs` and MUST route all error notifications in services and `AssertConsern` through a centralized `UiNotifier` helper instead of calling `MessageBox.Show` directly.

#### Scenario: Erro ocorrido com modo silencioso ativado (`ConfigurarModoSilencioso(1)`)
- **WHEN** o Clarion ativa o modo silencioso via `ConfigurarModoSilencioso(1)` e ocorre erro de validação, rede, arquivo ou documento
- **THEN** nenhum `MessageBox.Show` é exibido
- **AND** a mensagem é registrada em `LogService.Add` e armazenada para leitura imediata via `ObterUltimoErro()`

#### Scenario: Limpeza do último erro em chamada bem-sucedida
- **WHEN** uma função exportada subsequente executa com sucesso após uma falha anterior
- **THEN** o erro global armazenado é limpo (`""`), evitando leitura de erro obsoleto em `ObterUltimoErro()`

### Requirement: Logging concorrente, determinístico e com retenção (`LogService`)
`LogService.Add` and `LogService.AddToSubfolder` MUST serialize file writes with a static `lock`, MUST resolve the base log directory from the assembly location (with fallback to `AppDomain.CurrentDomain.BaseDirectory` or `%LOCALAPPDATA%` instead of `Environment.CurrentDirectory`), MUST swallow internal I/O exceptions in `Add()`, MUST remove redundant `File.CreateText().Close()`, and MUST enforce retention cleanup of old log files.

#### Scenario: Escritas simultâneas de múltiplas threads
- **WHEN** múltiplas threads chamam `LogService.Add` e `LogService.AddToSubfolder` concorrentemente
- **THEN** nenhuma exceção de compartilhamento de arquivo (`IOException`) é propagada ao chamador
- **AND** as linhas gravadas permanecem íntegras sem interleaving ou perda silenciosa por contenção

#### Scenario: Mudança de diretório corrente ou pasta somente leitura
- **WHEN** o Clarion altera `Environment.CurrentDirectory` (ex.: após `FileDialog`) ou a pasta da DLL é somente leitura
- **THEN** o log é gravado no diretório resolvido a partir da DLL ou no fallback em `%LOCALAPPDATA%`
- **AND** caso ambos falhem, `LogService.Add` não lança exceção dentro do bloco `catch` do chamador

#### Scenario: Retenção automática de arquivos de log antigos
- **WHEN** existem arquivos de log gerados há mais de 30 dias na subpasta `\Log`
- **THEN** a rotina de limpeza (executada de forma leve/periódica sem travar cada escrita) remove os arquivos expirados mantendo o uso de disco controlado

### Requirement: Correção de todas as validações em `AssertConsern`
`AssertConsern` MUST fix the broken `object[]` overload, MUST reject non-positive numeric values when validating ports, and MUST fix `AssertArgumentValidateFileName` path/file validation bugs.

#### Scenario: Validação de múltiplos campos opcionais (`to`, `cc`, `bcc`) via `object[]`
- **WHEN** `AssertArgumentIsNullorEmpty(new object[] { "", "   ", null }, ...)` é chamado
- **THEN** o método retorna `false` (em vez de avaliar `"System.Object[]"` como não vazio)
- **AND** quando pelo menos um elemento possui texto não vazio, retorna `true`

#### Scenario: Validação de porta numérica zero ou negativa
- **WHEN** a validação numérica recebe `0` ou valor negativo (ex.: porta SMTP `0`)
- **THEN** a validação falha retornando `false` e registra a mensagem de erro

#### Scenario: Caractere inválido na posição 0 ou no nome do arquivo
- **WHEN** `AssertArgumentValidateFileName` recebe um caminho com caractere inválido na posição `0` (`IndexOfAny(...) == 0`) ou um nome contendo caractere de `Path.GetInvalidFileNameChars()`
- **THEN** o método retorna `false` sem tentar criar diretórios

#### Scenario: Caminho já terminado em `\` ou nome de arquivo relativo
- **WHEN** `AssertArgumentValidateFileName` recebe `C:\temp\` (com barra final) ou apenas `"relatorio.pdf"` (sem diretório pai)
- **THEN** não gera barra duplicada (`C:\temp\\`) nem tenta criar diretório `"\"`
