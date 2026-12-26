# Spec Delta

## Purpose

Elimina vazamentos de handles GDI+, streams, pacotes Excel e clientes SMTP em produção, garante checagem real de validação de caminho nos geradores de código de barras/QRCode e eleva a robustez de `Excel`, `EmailKit`, `Pdf` e `VivaMoto`.

## ADDED Requirements

### Requirement: Verificação de validação e descarte determinístico de handles GDI+ em `Code128`, `CodeInter25` e `CodeQR`
`Code128.Generate`, `CodeInter25.Generate` and `CodeQR.Generate` MUST check the `bool` return value of `AssertArgumentValidateFileName` (returning `""` when `false`) and MUST dispose every GDI+ and QRCoder object via `using` blocks.

#### Scenario: Caminho de saída inválido nos geradores de código de barras/QRCode
- **WHEN** `Code128`, `CodeInter25` ou `CodeQR` é chamado com `destinationPath` vazio ou inválido
- **THEN** `AssertArgumentValidateFileName` retorna `false` e o serviço interrompe a execução imediatamente retornando `""` sem criar imagem

#### Scenario: Geração em lote de centenas de códigos de barras/QRCode
- **WHEN** `Code128`, `CodeInter25` ou `CodeQR` é chamado repetidamente em loop (ex.: emissão de boletos ou etiquetas)
- **THEN** todos os objetos intermediários e finais (`Image`, `Bitmap`, `QRCodeGenerator`, `QRCodeData`, `QRCode`) são descartados imediatamente via `using`
- **AND** o número de handles GDI do processo permanece estável

### Requirement: Qualidade de formato e validação de conteúdo nos códigos de barras e QRCode
`CodeQR` MUST save using the image format matching the destination file extension and MUST validate non-empty content; `Code128` MUST select the appropriate code set automatically for non-numeric or odd-length inputs; `CodeInter25` MUST sanitize and validate even-length numeric input.

#### Scenario: Geração de QRCode com extensão padrão `.png`
- **WHEN** `CodeQR.Generate` grava em arquivo `.png` (ou `.bmp`/`.jpg`)
- **THEN** `.png` é salvo com `ImageFormat.Png` (eliminando gravação JPEG com extensão `.png`), `.bmp` com `ImageFormat.Bmp` e `.jpg`/`.jpeg` com `ImageFormat.Jpeg`

#### Scenario: Geração de QRCode com conteúdo nulo ou vazio
- **WHEN** `CodeQR.Generate` recebe `content` nulo, vazio ou apenas espaços
- **THEN** registra o erro e retorna `""` sem gerar imagem inválida

#### Scenario: Geração de `Code128` com texto alfanumérico ou numérico ímpar
- **WHEN** `Code128.Generate` recebe `"ABC-12345"` ou `"1234567"` (comprimento ímpar)
- **THEN** o serviço seleciona automaticamente o `CodeSet` adequado em vez de falhar com `Barcode128CodeSet.C` fixo

#### Scenario: Geração de `CodeInter25` com caracteres inválidos ou quantidade ímpar de dígitos
- **WHEN** `CodeInter25.Generate` recebe texto contendo letras ou quantidade ímpar de dígitos
- **THEN** após sanitização/validação, entradas inválidas são rejeitadas com erro registrado e retorno `""`

### Requirement: Descarte determinístico e robustez operacional em `Excel`, `EmailKit`, `Pdf` e `VivaMoto`
`Excel`, `EmailKit`, `Pdf` and `VivaMotoApiService` MUST deterministically dispose managed/unmanaged resources and apply hardened operational defaults.

#### Scenario: Geração e abertura de planilha no `Excel.cs`
- **WHEN** `Excel.Generate` cria a planilha com `_reportName` vazio, maior que 31 caracteres ou contendo `: \ / ? * [ ]`
- **THEN** `ExcelPackage` é envolvido em `using`
- **AND** `_reportName` é sanitizado (fallback `"Relatorio"`, truncado em 31 chars e caracteres proibidos removidos)
- **AND** quando `excelOpen == 1`, a abertura usa `ProcessStartInfo(_destinationPath) { UseShellExecute = true }` (suportando LibreOffice/WPS/Excel)

#### Scenario: Envio de e-mail com `EmailKit.cs`
- **WHEN** `EmailKit.Send` monta e envia a mensagem
- **THEN** `SmtpClient` é descartado via `using` e `MimeMessage` recebe descarte defensivo em `finally` (`(message as IDisposable)?.Dispose()`, compatível com `MimeKit 2.0.4`)
- **AND** `smtpClient.Timeout` é explicitamente definido como `30000` ms
- **AND** tanto `TextBody` quanto `HtmlBody` são preenchidos (detectando HTML ou convertendo quebras de linha `\r\n` para texto plano)

#### Scenario: Criptografia AES-128 no `Pdf.cs`
- **WHEN** `Pdf.Generate` aplica senha no PDF
- **THEN** a criptografia utiliza `PdfWriter.ENCRYPTION_AES_128` em vez de RC4 legado

#### Scenario: Descarte de objetos HTTP no `VivaMotoApiService.cs`
- **WHEN** `Login` ou `EnviarPost` executa requisição HTTP
- **THEN** `StringContent` e `HttpResponseMessage` são descartados imediatamente via `using`
