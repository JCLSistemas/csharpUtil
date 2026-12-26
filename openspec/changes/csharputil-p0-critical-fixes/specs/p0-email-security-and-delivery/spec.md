# Spec Delta

## Purpose

Elimina a vulnerabilidade crítica de segurança TLS (MITM) e os bugs funcionais de conexão STARTTLS, parsing de destinatários, validação de entrada e logging no envio de e-mails via `Services/EmailKit.cs` (serviço ativo do export `SendEmail`).

## ADDED Requirements

### Requirement: Validação rigorosa de certificado TLS no `EmailKit`
`EmailKit.Send` MUST remove the unconditional `ServerCertificateValidationCallback = (s, c, h, e) => true` bypass and MUST rely on the operating system's standard certificate validation.

#### Scenario: Servidor SMTP com certificado inválido ou autoassinado não confiável
- **WHEN** `EmailKit.Send` conecta via TLS/STARTTLS a um servidor SMTP apresentando certificado expirado, com hostname divergente ou cadeia não confiável
- **THEN** a conexão é rejeitada pelo MailKit com exceção de autenticação TLS, registrada em `LogService.Add`, e `SendEmail` retorna `false` (`0`)

### Requirement: Negociação correta de `SecureSocketOptions` para portas 465 e 587
`EmailKit.Send` MUST replace `Connect(host, port, enableSsl == 1)` with explicit `SecureSocketOptions` mapping appropriate for implicit SSL (port 465) and STARTTLS (port 587).

#### Scenario: Conexão SMTP na porta 465 com SSL ativo
- **WHEN** `port == 465` e `enableSsl == 1`
- **THEN** `smtpClient.Connect` é chamado com `SecureSocketOptions.SslOnConnect`

#### Scenario: Conexão SMTP na porta 587 (ou outra porta não-465) com SSL/TLS ativo
- **WHEN** `port == 587` (ou qualquer porta diferente de `465`) e `enableSsl == 1`
- **THEN** `smtpClient.Connect` é chamado com `SecureSocketOptions.StartTls` (evitando erro de handshake SSL implícito em servidor STARTTLS)

#### Scenario: Conexão SMTP com `enableSsl == 0`
- **WHEN** `enableSsl == 0`
- **THEN** `smtpClient.Connect` é chamado com `SecureSocketOptions.StartTlsWhenAvailable` (ou `None` se explicitamente exigido por servidor legado sem suporte a TLS)

### Requirement: Parsing seguro de destinatários e anexos no `EmailKit`
`ToEmailAdd`, `CcEmailAdd` and `CoEmailAdd` MUST filter out empty or whitespace-only entries individually after splitting on `;` and `,`, and attachment iteration MUST guard against `null` or empty `attachments`.

#### Scenario: Destinatários com separador sobrando ou espaços extras
- **WHEN** o chamador informa `to = "cliente@empresa.com; ;financeiro@empresa.com,"`
- **THEN** apenas `"cliente@empresa.com"` e `"financeiro@empresa.com"` são adicionados à mensagem
- **AND** nenhuma `ParseException` é lançada por entrada vazia

#### Scenario: Lista de anexos nula ou vazia
- **WHEN** `attachments` é `null`, `""` ou contém separadores vazios (`";;"`)
- **THEN** o loop de anexos ignora entradas nulas/vazias sem lançar `NullReferenceException`

### Requirement: Validação de parâmetros obrigatórios e log de falhas no `EmailKit`
`EmailKit.Send` MUST validate required SMTP parameters before opening a network connection and MUST log all failures via `LogService.Add` without exposing plaintext passwords.

#### Scenario: Parâmetro obrigatório ausente ou porta inválida
- **WHEN** `from`, `smtpHost` estão vazios, `port <= 0`, nenhum destinatário foi informado em `to`/`cc`/`co`, ou `autentication == 1` com `user` ou `password` vazios
- **THEN** `EmailKit.Send` não tenta abrir conexão SMTP, registra o motivo em `LogService.Add` e retorna `false` (`0`)

#### Scenario: Exceção durante envio SMTP
- **WHEN** ocorre exceção de rede, autenticação ou SMTP durante o envio
- **THEN** a mensagem de erro é gravada em `LogService.Add` (sem incluir `password`) e o método retorna `false` (`0`)
