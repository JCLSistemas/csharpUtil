# Spec Delta

## Purpose

Disponibiliza a consulta cadastral de CNPJ usando a API v2 do CNPJá como provedor principal (em acesso público gratuito por padrão, com suporte opcional a API Key) e a ReceitaWS como fallback automático transparente, mantendo compatibilidade total com o contrato XML consumido pelo ERP Fewwords.

## ADDED Requirements

### Requirement: Validação prévia de CNPJ e orquestração CNPJá → ReceitaWS
The system SHALL validate the CNPJ locally (14 numeric digits, rejecting repeated-digit sequences and invalid check digits) before issuing any external HTTP request, and MUST query the CNPJá v2 API as the primary provider before falling back to ReceitaWS.

#### Scenario: CNPJ nulo, vazio, com tamanho incorreto ou dígito verificador inválido
- **WHEN** `ConsultarCNPJ` recebe valor nulo, vazio, com menos/mais de 14 dígitos numéricos, sequência de dígitos repetidos (ex.: `"11111111111111"`) ou dígito verificador inválido
- **THEN** a consulta é rejeitada localmente sem realizar nenhuma chamada HTTP ao CNPJá nem à ReceitaWS
- **AND** o erro é registrado em log e em `ObterUltimoErro()`
- **AND** o retorno é string vazia (`""`)

#### Scenario: Sucesso na consulta principal pelo CNPJá
- **WHEN** `ConsultarCNPJ` recebe um CNPJ válido e a API v2 do CNPJá responde `HTTP 200` com dados cadastrais válidos
- **THEN** o sistema retorna o XML `<root>...</root>` normalizado a partir do CNPJá
- **AND** a API da ReceitaWS NÃO é chamada
- **AND** `ObterUltimoErro()` permanece vazio

#### Scenario: Cadeia exclusiva CNPJá → ReceitaWS (sem BrasilAPI)
- **WHEN** `ConsultarCNPJ` é executado com falha no CNPJá
- **THEN** o único provedor de fallback acionado é a ReceitaWS (`https://www.receitaws.com.br/v1/cnpj/{cnpj}`)
- **AND** nenhuma chamada é realizada para BrasilAPI ou outros provedores

### Requirement: Integração com a API v2 do CNPJá em modo público e autenticado opcional
The system SHALL query `GET https://api.cnpja.com/v2/establishments/{cnpj}` using TLS 1.2/1.3, 15-second timeout, and retry on transient failures (`502`, `503`, `504` or timeout). In public mode it MUST omit both the `Authorization` header and query parameters. When an API Key is configured, it MUST send `Authorization: <chave>` (without a `Bearer` prefix) scoped strictly to that request and MUST never write the key to logs or error messages.

#### Scenario: Consulta em modo público gratuito (padrão)
- **WHEN** nenhuma API Key está configurada em memória, variável de ambiente ou arquivo de configuração
- **THEN** a requisição é enviada para `https://api.cnpja.com/v2/establishments/{cnpj}` sem *query parameters* e sem o cabeçalho `Authorization`

#### Scenario: Consulta autenticada com API Key configurada
- **WHEN** uma API Key não vazia está configurada para o CNPJá
- **THEN** a requisição inclui o cabeçalho `Authorization: <chave>` (sem prefixo `Bearer`) apenas na requisição enviada ao CNPJá
- **AND** requisições subsequentes a outros serviços (ex.: ReceitaWS, ViaCEP, IBPT) não recebem o cabeçalho `Authorization`
- **AND** o valor da API Key nunca aparece em logs nem em `ObterUltimoErro()`

### Requirement: Configuração opcional da API Key CNPJá com precedência determinística
The system SHALL resolve the optional CNPJá API Key using the following strict precedence order: (1) runtime value set via `ConfigurarApiKeyCNPJa`, (2) environment variable `CNPJA_API_KEY`, (3) `<appSettings><add key="CNPJaApiKey" value="..."/></appSettings>` in `CSharpUtil.dll.config` located beside the DLL, and (4) public unauthenticated mode. Passing an empty or whitespace string to `ConfigurarApiKeyCNPJa` MUST clear the in-memory override.

#### Scenario: Chave configurada em memória sobrescreve ambiente e arquivo
- **WHEN** `CNPJA_API_KEY` e `CNPJaApiKey` em `CSharpUtil.dll.config` estão definidos, e o chamador executa `ConfigurarApiKeyCNPJa("chave-runtime")`
- **THEN** as consultas subsequentes ao CNPJá utilizam `"chave-runtime"`

#### Scenario: Limpeza da chave em tempo de execução
- **WHEN** o chamador executa `ConfigurarApiKeyCNPJa("")` (ou somente espaços)
- **THEN** o valor em memória é limpo e a resolução retorna à próxima fonte válida (variável de ambiente, `CSharpUtil.dll.config` ou modo público gratuito)

#### Scenario: Leitura de `CSharpUtil.dll.config` independente do host Clarion
- **WHEN** a DLL é carregada por um executável host Clarion (sem `FEW000.exe.config`) e `CSharpUtil.dll.config` contém `<appSettings><add key="CNPJaApiKey" value="chave-config"/></appSettings>` na mesma pasta da DLL
- **THEN** a chave `"chave-config"` é lida corretamente sem depender do `.exe.config` do processo hospedeiro

### Requirement: Normalização do payload CNPJá v2 para o contrato XML legado do Clarion
The system SHALL normalize a successful CNPJá v2 JSON response into the `<root>...</root>` XML contract expected by `GlobalCNPJ:QReceitaWS` and existing Clarion callers, preserving exact field names and strict formatting rules while keeping XML escaping safe and staying compatible with the `CSTRING(50000)` buffer in `FEWLI058.clw`.

#### Scenario: Mapeamento completo dos 25 campos escalares de `GlobalCNPJ:QReceitaWS`
- **WHEN** a API v2 do CNPJá retorna um estabelecimento válido (`taxId`, `updatedAt`, `incorporationDate`, `tradeName`, `status`, `statusDate`, `statusReason`, `statusSpecial`, `statusSpecialDate`, `type`, `address`, `phones`, `emails`, `company`, `primaryActivity`, `secondaryActivities`)
- **THEN** o XML retornado contém o nó raiz `<root>` com os campos:
  - `status` = `"OK"`
  - `ultima_atualizacao` = `updatedAt`
  - `cnpj` formatado como `##.###.###/####-##` (ex.: `37.335.118/0001-80`)
  - `tipo` em caixa alta (`"MATRIZ"` para `HEAD`, `"FILIAL"` para `BRANCH`)
  - `porte` = `company.size.label`
  - `nome` = `company.legalName`
  - `fantasia` = `tradeName`
  - `abertura` = `incorporationDate` formatado como `dd/MM/yyyy`
  - `natureza_juridica` formatado como `###-# - Label` (quando código possuir 4 dígitos)
  - `logradouro` = `address.street`
  - `numero` = `address.number`
  - `complemento` = `address.details`
  - `cep` formatado como `##.###-###` (ex.: `01.452-922`)
  - `bairro` = `address.district`
  - `municipio` = `address.city`
  - `uf` = `address.state`
  - `email` = primeiro e-mail não vazio em `emails[].address`
  - `telefone` formatado como `(DD) NNNN-NNNN` ou `(DD) NNNNN-NNNN`, com múltiplos telefones separados por `" / "`
  - `efr` = `""` (ou valor se presente)
  - `situacao` = `status.label` em caixa alta (ex.: `"ATIVA"`)
  - `data_situacao` = `statusDate` formatado como `dd/MM/yyyy`
  - `motivo_situacao` = `statusReason.label` (ou `""`)
  - `situacao_especial` = `statusSpecial` (texto/label ou `""`)
  - `data_situacao_especial` = `statusSpecialDate` formatado como `dd/MM/yyyy` (ou `""`)
  - `capital_social` formatado com ponto decimal e 2 casas em `InvariantCulture` (ex.: `"1000.00"`)
- **AND** blocos opcionais `atividade_principal`, `atividades_secundarias` e `qsa` são incluídos de forma compatível com o layout da ReceitaWS
- **AND** caracteres especiais de XML (`&`, `<`, `>`, `"`, `'`) são escapados corretamente

#### Scenario: Normalização de telefones em formato E.164 (`+55...`) e compatibilidade `area`+`number`
- **WHEN** `phones[]` retorna números em E.164 (ex.: `"+5511971564144"` ou `"+551130001234"`) ou com `area` + `number` separados
- **THEN** o campo `telefone` é normalizado para `(11) 97156-4144` ou `(11) 3000-1234` (múltiplos separados por `" / "`), permitindo que `SGC00061`/`SGC00062`/`VEN00109` extraiam o DDD via `qReceitaWS:telefone[2:3]` e que `CAD00028` processe múltiplos números via `INSTRING('/')`

#### Scenario: Compatibilidade de campos ausentes ou nulos no retorno CNPJá
- **WHEN** campos opcionais como `tradeName`, `address.details`, `emails`, `phones`, `statusReason`, `statusSpecial`, `statusSpecialDate` ou `company.shareCapital` vêm `null` ou vazios
- **THEN** o normalizador não lança exceção e preenche esses campos com string vazia (`""`) (ou mantém ausência segura sem quebrar `iQXML:LoadQueue`)

### Requirement: Acionamento automático de fallback para ReceitaWS e gestão limpa de erros
The system SHALL automatically fall back to ReceitaWS whenever the CNPJá lookup fails for a syntactically valid CNPJ (including `HTTP 429`, `5xx`, `401`, `403`, `404`, `400`, timeout, network error, empty body, invalid JSON, or missing `company.legalName`). It MUST clear intermediate errors when the fallback succeeds and MUST record a consolidated error diagnostic when both providers fail.

#### Scenario: Fallback bem-sucedido após falha do CNPJá
- **WHEN** o CNPJá retorna `HTTP 429`, `5xx`, `401`, `403`, `404`, `400`, timeout, resposta vazia ou JSON inválido/incompleto, e a consulta de fallback na ReceitaWS responde `HTTP 200` com payload válido (`status != "ERROR"`)
- **THEN** o sistema registra em log a transição de fallback (motivo resumido do CNPJá, sem credenciais)
- **AND** limpa qualquer erro intermediário em `ObterUltimoErro()` (retornando string vazia)
- **AND** retorna o XML válido obtido da ReceitaWS

#### Scenario: Falha dupla (CNPJá e ReceitaWS falham)
- **WHEN** tanto o CNPJá quanto a ReceitaWS falham para um CNPJ válido
- **THEN** o sistema registra em log e em `ObterUltimoErro()` uma mensagem consolidada identificando o motivo da falha em ambos os provedores (sem expor API Key)
- **AND** retorna string vazia (`""`)
