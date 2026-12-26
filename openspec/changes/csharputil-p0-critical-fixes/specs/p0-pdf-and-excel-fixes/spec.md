# Spec Delta

## Purpose

Corrige os bugs críticos ativos na geração de documentos PDF (`Services/Pdf.cs`) e planilhas Excel (`Services/Excel.cs`), eliminando travamentos de arquivo durante criptografia, perda de acentuação ANSI, `MessageBox` de debug em produção e contratos de retorno inconsistentes.

## ADDED Requirements

### Requirement: Validação prévia de imagens e ajuste de página por imagem no `ExportPdf`
`Pdf.Generate` MUST trim and filter input image paths by file existence before opening the PDF document, MUST return `""` when no valid image exists, and MUST adjust page size per image to prevent cropping mixed sizes or orientations.

#### Scenario: Lista de imagens com espaços extras ou primeira imagem inexistente
- **WHEN** `imagesPath` contém entradas com espaços ao redor ou um primeiro caminho que não existe em disco, seguido de imagens válidas
- **THEN** `Pdf.Generate` higieniza cada entrada com `.Trim()`, ignora arquivos inexistentes e inicia o PDF a partir da primeira imagem válida encontrada (também aplicando `.Trim()` dentro do loop de adição)

#### Scenario: Nenhuma imagem válida fornecida
- **WHEN** `imagesPath` é nulo, vazio ou nenhum dos caminhos informados existe em disco
- **THEN** nenhum arquivo PDF vazio é deixado em disco, o erro é registrado em log e `Pdf.Generate` retorna `""`

#### Scenario: Imagens com tamanhos ou orientações diferentes no mesmo PDF
- **WHEN** o chamador informa uma imagem retrato seguida de uma imagem paisagem (ou dimensões distintas)
- **THEN** `Pdf.Generate` chama `pdfDocument.SetPageSize(...)` com as dimensões da imagem corrente antes de `pdfDocument.NewPage()`
- **AND** nenhuma imagem é cortada nas bordas da página

### Requirement: Criptografia de PDF sem conflito de lock e preservando o destino solicitado
`Pdf.Generate` MUST close and dispose the base `Document`, `PdfWriter`, and `FileStream` before encrypting the file, MUST dispose the encrypted output stream deterministically, MUST treat `null` or whitespace-only passwords as unencrypted, and MUST deliver the final encrypted PDF at the requested `destinationPath`.

#### Scenario: Geração de PDF com senha informada
- **WHEN** `password` contém valor não vazio e não composto apenas por espaços
- **THEN** o PDF base é fechado e seu `FileStream` é totalmente encerrado antes da abertura por `PdfReader`
- **AND** `PdfEncryptor.Encrypt` grava em um arquivo temporário cujo `FileStream` está protegido por `using`
- **AND** após o fechamento da criptografia, o arquivo temporário substitui atomicamente o `destinationPath` solicitado e a função retorna `destinationPath`

#### Scenario: Senha nula ou composta apenas por espaços
- **WHEN** `password` é `null`, `""` ou `"   "`
- **THEN** o PDF é gerado sem criptografia e sem tentar abrir `PdfReader` ou `File.Delete`

#### Scenario: Falha durante a criptografia
- **WHEN** ocorre exceção durante `PdfEncryptor.Encrypt`
- **THEN** o arquivo temporário parcial é removido se existir, o erro é registrado em log e `Pdf.Generate` retorna `""`

### Requirement: Remoção de `MessageBox` de debug e preservação de acentos ANSI no `ExportExcel`
`Excel.Generate` MUST unconditionally remove the debug `MessageBox.Show(_destinationPath)` call and MUST read input text files using Windows-1252 encoding (`Encoding.GetEncoding(1252)`) instead of `Encoding.ASCII`.

#### Scenario: Exportação de planilha com `excelOpen = 1`
- **WHEN** o chamador solicita geração e abertura automática da planilha (`excelOpen = 1`)
- **THEN** nenhum `MessageBox.Show` exibindo `_destinationPath` é mostrado ao usuário antes de abrir o aplicativo de planilha

#### Scenario: Exportação de texto contendo acentos gerados pelo Clarion ANSI
- **WHEN** o arquivo TSV de entrada contém caracteres acentuados (`ç`, `ã`, `é`, `ó`, `Á`, `É`) em Windows-1252
- **THEN** a planilha `.xlsx` gerada preserva integralmente os caracteres acentuados sem substituí-los por `?`

### Requirement: Correção de nome de arquivo, extensão, validação e contrato de retorno no `ExportExcel`
`Excel.Generate` MUST build the timestamped output name using 24-hour format without semicolons (`yyyy-MM-dd_HH-mm-ss`), MUST strip only the file extension via `Path.Combine` and `Path.GetFileNameWithoutExtension`, MUST validate missing/empty/non-existent `filePath`, and MUST return `""` on any error.

#### Scenario: Diretório pai contendo o mesmo texto da extensão
- **WHEN** `destinationPath` é `C:\dados.txt\relatorio.txt`
- **THEN** apenas a extensão final `.txt` é removida, mantendo o diretório `C:\dados.txt\` intacto
- **AND** o arquivo gerado segue o padrão `relatorio_yyyy-MM-dd_HH-mm-ss.xlsx` em formato 24h (sem caractere `;`)

#### Scenario: Arquivo TSV de entrada nulo, vazio ou inexistente
- **WHEN** `filePath` é `null`, `""`, termina com `\` ou aponta para arquivo inexistente
- **THEN** `Excel.Generate` registra o erro em log e retorna `""` (nunca retornando uma frase de erro no lugar do caminho do arquivo)
