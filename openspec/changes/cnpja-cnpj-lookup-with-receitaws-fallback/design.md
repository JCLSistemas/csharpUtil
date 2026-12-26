# Design

## Context

Veja `proposal.md` para motivação e escopo. O estado atual pós-P0/P1 na `CSharpUtil.dll` (.NET Framework 4.8, `DllExport 1.8.1`, `Newtonsoft.Json 13.0.4`, `System.Xml.Linq` já referenciado, sem `System.Configuration`) é:

- `CSharpUtil/CSharpUtil.cs`: exporta `[DllExport("ConsultarCNPJ", CallingConvention = CallingConvention.StdCall)]`, que hoje delega diretamente para `ReceitaWS.ConsultarCNPJ(SafeString(cnpj))` dentro de `ExecuteSafeString` (o qual limpa `UiNotifier.ClearError()` no início da chamada).
- `CSharpUtil/Services/Receitaws.cs`: contém `internal static bool IsValidCnpj(string cnpjDigits)` (14 dígitos, rejeição de dígitos iguais e cálculo dos 2 DVs) e `ConsultarCNPJ(string _CNPJ)` usando `HttpClientFactory.GetStringWithRetry(...)`, `JObject.Parse(...)` e `JsonConvert.DeserializeXmlNode(jsonoutput, "root")?.InnerXml`.
- `CSharpUtil/Services/HttpClientFactory.cs`: mantém `HttpClient` compartilhado (`Timeout = 15s`, `User-Agent: CSharpUtil/1.0`, TLS 1.2/1.3), retry transitório (2 retries com backoff `300ms`/`800ms` para `502`/`503`/`504` e `TaskCanceledException`). O método atual `GetStringWithRetry(string url, string context, out string content, out int statusCode, out string error)` não suporta headers por requisição e sempre chama `UiNotifier.RecordError(...)` ao falhar.
- **Lado Clarion (`src/005/`, sem alterações obrigatórias):**
  - `FEWLIB.clw:695` declara `ConsultarCNPJ (*CSTRING),CSTRING,NAME('ConsultarCNPJ'),PASCAL,RAW,DLL(TRUE)`.
  - `FEWLI058.clw` (`fConsultaCNPJ`) envia 14 dígitos, recebe `ResultXML CSTRING(50000)`, carrega via `iQXML` (`XML:LoadFromString`, `xml:FindNextNode('root')`, `XML:LoadQueue(GlobalCNPJ:qReceitaWS)`) e valida `qReceitaWS:status = 'OK'`.
  - `GLO000.clw:2127-2153` define os 25 campos de `GlobalCNPJ:QReceitaWS`.
  - 5 telas (`CAD00028.clw`, `CAD00175.clw`, `SGC00061.clw`, `SGC00062.clw`, `VEN00109.clw`) fazem parsing posicional/deformatação rígida em `cep`, `telefone`, `abertura`, `capital_social` e `situacao`.

## Goals / Non-Goals

**Goals:**
- Desacoplar orquestração de consulta de CNPJ (`CnpjLookupService`), provedor principal (`CNPJaService`) e fallback (`ReceitaWS`).
- Preservar 100% de compatibilidade binária e semântica com `FEWLI058.clw`, `GLO000.clw` e as 5 telas Clarion (zero necessidade de recompilar `.PRJ`).
- Garantir segurança de credencial opcional (sem mutar `DefaultRequestHeaders`, sem vazar `Authorization` em logs/erros e sem contaminar outras APIs no mesmo `HttpClient`).
- Permitir testes determinísticos do normalizador CNPJá v2 → XML sem depender de rede.

**Non-Goals:**
- Alterar arquivos `.clw`, `.prj` ou `.exp` do ERP Fewwords (a adoção do novo export opcional `ConfigurarApiKeyCNPJa` no Clarion fica documentada, mas fora do escopo obrigatório).
- Utilizar parâmetros `expand=` da API v2 do CNPJá (Simples Nacional, inscrições estaduais, SUFRAMA, geolocalização), que exigem plano pago.
- Integrar BrasilAPI ou qualquer terceiro provedor (apenas CNPJá v2 → ReceitaWS).
- Criar endpoints `*Buffer` v2 neste change (permanece escopo de `csharputil-p2-evolution-hygiene`).

## Decisions

1. **Separação de responsabilidades em 3 unidades:**
   - `Services/CNPJaService.cs`: resolução da API Key opcional, chamada a `GET https://api.cnpja.com/v2/establishments/{cnpj}`, validação mínima do JSON (`company.legalName`) e método puro `internal static string NormalizeToLegacyXml(string json)`.
   - `Services/Receitaws.cs`: mantém `IsValidCnpj` e `ConsultarCNPJ` (para compatibilidade interna/direta) e expõe `internal static bool TryConsultarCNPJ(string cnpjDigits, out string xml, out string error)` sem revalidar o CNPJ e sem gravar diretamente em `UiNotifier` quando chamado pelo orquestrador.
   - `Services/CnpjLookupService.cs`: normaliza dígitos do input, valida via `ReceitaWS.IsValidCnpj`, executa `CNPJaService.TryConsultarCNPJ`, registra transição para fallback via `LogService.Add` se falhar, executa `ReceitaWS.TryConsultarCNPJ`, limpa `UiNotifier.ClearError()` em sucesso do fallback ou chama `UiNotifier.RecordError(...)` com mensagem consolidada em falha dupla.
   - *Alternativa considerada:* embutir a lógica CNPJá dentro de `Receitaws.cs`. Descartada porque mistura provedores distintos e dificulta manutenção e testes isolados.

2. **Evolução retrocompatível de `HttpClientFactory` com `HttpRequestMessage`:**
   - Adicionar overload:
     ```csharp
     internal static bool GetStringWithRetry(
         string url,
         string context,
         IDictionary<string, string> headers,
         bool recordErrorOnFailure,
         out string content,
         out int statusCode,
         out string error)
     ```
   - O método existente delega para esse overload com `headers: null, recordErrorOnFailure: true`.
   - Em `FetchOnceAsync(url, headers)`, criar `using (var request = new HttpRequestMessage(HttpMethod.Get, url))` e aplicar cada header com `request.Headers.TryAddWithoutValidation(kvp.Key, kvp.Value)`. Usar `TryAddWithoutValidation` é essencial porque a API do CNPJá aceita a chave diretamente em `Authorization: <chave>` sem prefixo `Bearer` (algumas versões/formatos podem falhar com validação estrita).
   - *Alternativa considerada:* alterar `_client.DefaultRequestHeaders`. Descartada porque o `HttpClient` é estático/compartilhado entre ViaCEP, IBPT, ReceitaWS e CNPJá, causando vazamento da API Key para terceiros e condições de corrida.

3. **Leitura de `CSharpUtil.dll.config` via `XDocument` (sem `ConfigurationManager`):**
   - Como a DLL é hospedada pelo executável nativo Clarion (`FEW000.exe`), `ConfigurationManager.AppSettings` tentaria ler `FEW000.exe.config` em vez de `CSharpUtil.dll.config`, além de exigir nova referência `System.Configuration`.
   - Usar `System.Xml.Linq.XDocument` (já referenciado no `.csproj`) lendo `Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "CSharpUtil.dll.config")` (com `try/catch` silencioso se ausente/malformado) para buscar `//appSettings/add[@key='CNPJaApiKey']/@value`.
   - Fazer cache seguro em leitura ou reler somente quando não houver chave em memória nem variável de ambiente `CNPJA_API_KEY`, mantendo precedência:
     1. `_apiKeyOverride` (`ConfigurarApiKeyCNPJa`, protegido por `lock`)
     2. `Environment.GetEnvironmentVariable("CNPJA_API_KEY")`
     3. `CNPJaApiKey` em `CSharpUtil.dll.config`
     4. `null`/vazio → modo público gratuito (sem header `Authorization` e sem query params).

4. **Tabela de normalização CNPJá v2 (`GET /v2/establishments/{taxId}`) → XML `<root>`:**
   - Construir um `JObject` no formato exato da ReceitaWS e serializar via `JsonConvert.DeserializeXmlNode(normalized.ToString(Formatting.None), "root")?.InnerXml` (mesmo mecanismo já validado com `iQXML` no Clarion).

| Campo XML (`GlobalCNPJ:QReceitaWS`) | Origem CNPJá v2 | Regra de Formatação |
|---|---|---|
| `status` | fixo | `"OK"` |
| `ultima_atualizacao` | `updatedAt` | string ISO original (truncar/manter compatível com `STRING(20)`/`iQXML`) |
| `cnpj` | `taxId` | `##.###.###/####-##` (ex.: `37.335.118/0001-80`) |
| `tipo` | `type.code` / `type.label` | `"HEAD"` → `"MATRIZ"`, `"BRANCH"` → `"FILIAL"`, fallback `label.ToUpperInvariant()` |
| `porte` | `company.size.label` | texto direto (ou `""`) |
| `nome` | `company.legalName` | obrigatório (se vazio, considera resposta inválida e aciona fallback) |
| `fantasia` | `tradeName` | texto direto (ou `""`) |
| `abertura` | `incorporationDate` | `yyyy-MM-dd` → `dd/MM/yyyy` (exigido por `SUB(...,1,10)` em `CAD00175.clw:227`) |
| `natureza_juridica` | `company.legalNature.{code,label}` | `###-# - Label` se código tiver 4 dígitos; senão `"{code} - {label}"` |
| `logradouro` | `address.street` | texto direto |
| `numero` | `address.number` | texto direto |
| `complemento` | `address.details` | texto direto (ou `""`) |
| `cep` | `address.postalCode` | 8 dígitos → `##.###-###` (exigido por `DEFORMAT(...,@P##.###-###P)` nas 5 telas) |
| `bairro` | `address.district` | texto direto |
| `municipio` | `address.city` | texto direto |
| `uf` | `address.state` | 2 caracteres (caixa alta) |
| `email` | `emails[0].address` | primeiro endereço não vazio |
| `telefone` | `phones[]` | E.164 `+55...` ou `area`+`number` → `(DD) NNNN-NNNN` / `(DD) NNNNN-NNNN`; múltiplos unidos por `" / "` (exigido por `telefone[2:3]` e `INSTRING('/')`) |
| `efr` | — | `""` |
| `situacao` | `status.label` | `ToUpperInvariant()` (ex.: `"ATIVA"`) |
| `data_situacao` | `statusDate` | `yyyy-MM-dd` → `dd/MM/yyyy` |
| `motivo_situacao` | `statusReason.label` | texto direto (ou `""`) |
| `situacao_especial` | `statusSpecial` | string ou `statusSpecial.label` (ou `""`) |
| `data_situacao_especial` | `statusSpecialDate` | `yyyy-MM-dd` → `dd/MM/yyyy` (ou `""`) |
| `capital_social` | `company.shareCapital` | decimal formatado com `CultureInfo.InvariantCulture` `"0.00"` (ex.: `"1000.00"`) |
| `atividade_principal` | `primaryActivity` | array com `{ code, text }` (código formatado `##.##-#-##` se 7 dígitos) |
| `atividades_secundarias` | `secondaryActivities[]` | array de `{ code, text }` |
| `qsa` | `company.partners[]` | array de `{ nome: person.legalName, qual: "{role.code}-{role.label}" }` |

5. **Política de fallback ampla (incluindo `HTTP 404` após DV válido):**
   - Qualquer falha do CNPJá para um CNPJ com DV válido dispara fallback para a ReceitaWS: `429`, `5xx`, `401`/`403` (ex.: chave inválida/expirada/sem créditos), `404` (possível defasagem de cache para CNPJ recém-aberto), `400`, timeout, exceção de rede, corpo vazio ou JSON inválido/sem `company.legalName`.
   - Em falha do CNPJá, apenas `LogService.Add` registra o evento de fallback (com status/motivo resumido, sem credencial) e `recordErrorOnFailure: false` impede escrita prematura em `UiNotifier.UltimoErro`.
   - Se a ReceitaWS retornar sucesso, `UiNotifier.ClearError()` garante estado limpo para o chamador. Se também falhar, `UiNotifier.RecordError($"Falha ao consultar CNPJ {cnpjDigits}. CNPJá: {cnpjaError} | ReceitaWS: {receitaError}")`.

6. **Reconciliação com `csharputil-p2-evolution-hygiene`:**
   - A spec `p2-email-modernization-and-providers` ainda menciona fallback ReceitaWS → BrasilAPI. Durante a implementação deste change, essa referência no P2 será atualizada para refletir a decisão definitiva **CNPJá v2 → ReceitaWS** (BrasilAPI removida do escopo).

## Risks / Trade-offs

- **[Risk] Limite de requisições por IP no modo público gratuito do CNPJá (`HTTP 429`)** → **Mitigation:** O fallback automático para a ReceitaWS absorve rajadas; clientes de maior volume podem configurar API Key via `CSharpUtil.dll.config`, `CNPJA_API_KEY` ou `ConfigurarApiKeyCNPJa` sem recompilar o ERP.
- **[Risk] Latência acumulada no pior caso (CNPJá em timeout + retries + ReceitaWS em timeout + retries)** → **Mitigation:** Manter retries apenas para `502`/`503`/`504`/timeout conforme P1; erros `400`/`401`/`403`/`404`/`429` falham rápido e acionam a ReceitaWS imediatamente sem espera de backoff.
- **[Risk] Diferença de caixa/acentuação entre CNPJá (`"São Paulo"`, `"Jardim Paulistano"`) e ReceitaWS (`"SAO PAULO"`, `"JARDIM PAULISTANO"`)** → **Mitigation:** Validar na homologação de `CAD00028.clw` (onde o município é obtido prioritariamente por `FWCEP` via CEP `##.###-###`!) se há algum impacto visual/filtro em telas que exibem `municipio`/`logradouro` diretamente. Caso necessário futuramente, avaliar normalização opcional sem alterar o contrato atual.
- **[Risk] Tamanho do XML retornado exceder `ResultXML CSTRING(50000)` em `FEWLI058.clw`** → **Mitigation:** Serializar JSON normalizado de forma compacta (`Formatting.None`) e omitir campos irrelevantes de sócios/atividades (como UUID `person.id`, `domicileCountry`, `ageGroup`, `country`). Empresas com dezenas de CNAEs secundários ainda ficam bem abaixo de 50 KB.
- **[Risk] Mudança futura no schema da API v2 do CNPJá** → **Mitigation:** Parse defensivo via `JToken`/`JObject` com fallback para vazio nos campos opcionais e acionamento automático do fallback para ReceitaWS caso `company.legalName` ou estrutura mínima esteja ausente.
- **[Risk] Divergência de `ultima_atualizacao` (24 chars ISO-8601) vs `STRING(20)` em `GlobalCNPJ:QReceitaWS`** → **Mitigation:** O `iQXML` já trunca/carrega com o mesmo formato vindo da ReceitaWS (`2026-12-13T23:59:59.000Z`, 24 chars), mantendo comportamento idêntico ao atual.
