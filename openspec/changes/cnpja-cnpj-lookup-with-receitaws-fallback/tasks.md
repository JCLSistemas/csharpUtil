# Tasks

## 1. Infraestrutura HTTP (`HttpClientFactory`)

- [x] 1.1 Adicionar overload `GetStringWithRetry(string url, string context, IDictionary<string, string> headers, bool recordErrorOnFailure, out string content, out int statusCode, out string error)` em `CSharpUtil/Services/HttpClientFactory.cs`, criando `HttpRequestMessage` por requisição com `TryAddWithoutValidation` (sem mutar `DefaultRequestHeaders`) e delegando a assinatura antiga com `headers: null, recordErrorOnFailure: true`; verificar compilação sem erros e que nenhuma requisição sem `headers` recebe `Authorization`.

## 2. Serviço CNPJá v2 (`Services/CNPJaService.cs`)

- [x] 2.1 Criar `CSharpUtil/Services/CNPJaService.cs` com resolução thread-safe da API Key opcional obedecendo à precedência: (1) `ConfigurarApiKey` em memória (passar `""`/espaços limpa o override), (2) variável de ambiente `CNPJA_API_KEY`, (3) `<appSettings><add key="CNPJaApiKey" value="..."/></appSettings>` lido via `XDocument` em `CSharpUtil.dll.config` na pasta da DLL, e (4) modo público gratuito; verificar todos os cenários de precedência e limpeza sem vazar a chave em logs.
- [x] 2.2 Implementar chamada `TryConsultarCNPJ(string cnpjDigits, out string xml, out string error)` em `CSharpUtil/Services/CNPJaService.cs` para `GET https://api.cnpja.com/v2/establishments/{cnpjDigits}` usando `HttpClientFactory` com `recordErrorOnFailure: false`, sem *query parameters* e sem header `Authorization` no modo público (e `Authorization: <chave>` sem prefixo `Bearer` quando configurada); verificar que a URL gerada não contém *query string* e que falhas HTTP/timeout não gravam credencial em `error` nem em log.
- [x] 2.3 Implementar normalizador puro `internal static string NormalizeToLegacyXml(string json)` em `CSharpUtil/Services/CNPJaService.cs` mapeando todos os 25 campos escalares de `GlobalCNPJ:QReceitaWS` (incluindo `status="OK"`, `cnpj` `##.###.###/####-##`, `cep` `##.###-###`, `telefone` `(DD) NNNN-NNNN`/`(DD) NNNNN-NNNN` unidos por `" / "` a partir de E.164 `+55...` ou `area`+`number`, `abertura`/`data_situacao`/`data_situacao_especial` em `dd/MM/yyyy`, `capital_social` com `InvariantCulture` `"0.00"`, `tipo` `MATRIZ`/`FILIAL`, `situacao` em caixa alta e `natureza_juridica` `###-# - Label`) mais arrays `atividade_principal`, `atividades_secundarias` e `qsa`, com escape XML seguro e validação de `company.legalName` obrigatório; verificar com payloads JSON reais/simulados (completos e com campos nulos/opcionais ausentes) que o XML gerado possui nó raiz `<root>` e formatos esperados.

## 3. Adaptação do `ReceitaWS` e Orquestrador (`CnpjLookupService`)

- [x] 3.1 Refatorar `CSharpUtil/Services/Receitaws.cs` para expor `internal static bool TryConsultarCNPJ(string cnpjDigits, out string xml, out string error)` reutilizando `HttpClientFactory` com `recordErrorOnFailure: false` (sem duplicar validação de CNPJ nem poluir `UiNotifier` quando chamado como fallback), preservando o comportamento público de `ReceitaWS.ConsultarCNPJ`; verificar que resposta `HTTP 200` com `status != "ERROR"` retorna `true` e payload `"ERROR"`/HTTP inválido retorna `false` com descrição clara em `error`.
- [x] 3.2 Criar `CSharpUtil/Services/CnpjLookupService.cs` com fluxo: sanitizar dígitos → validar via `ReceitaWS.IsValidCnpj` (rejeitando localmente sem HTTP se inválido) → tentar `CNPJaService.TryConsultarCNPJ` → em sucesso retornar XML sem chamar ReceitaWS → em falha (`429`, `5xx`, `401`, `403`, `404`, `400`, timeout, erro de rede, corpo vazio ou JSON inválido/incompleto) registrar transição em `LogService.Add` (sem credencial), executar `ReceitaWS.TryConsultarCNPJ`, limpar `UiNotifier.ClearError()` em sucesso do fallback ou chamar `UiNotifier.RecordError(...)` consolidando ambos os motivos em falha dupla; verificar cada ramo de decisão.

## 4. Exports, Projeto e Documentação

- [x] 4.1 Atualizar `CSharpUtil/CSharpUtil.cs` para que `ConsultarCNPJ` delegue para `CnpjLookupService.ConsultarCNPJ(SafeString(cnpj))` e adicionar o export aditivo `[DllExport("ConfigurarApiKeyCNPJa", CallingConvention = CallingConvention.StdCall)]`; registrar `Services/CNPJaService.cs` e `Services/CnpjLookupService.cs` em `CSharpUtil/CSharpUtil.csproj`; verificar que a assinatura de `ConsultarCNPJ` permanece idêntica à declarada em `src/005/FEWLIB.clw:695`.
- [x] 4.2 Documentar no `README.md` de `tools/CSharpUtil` o fluxo CNPJá v2 → ReceitaWS, a configuração opcional de `CNPJaApiKey` (export `ConfigurarApiKeyCNPJa`, env `CNPJA_API_KEY`, `<appSettings>` em `CSharpUtil.dll.config`) e o protótipo Clarion opcional para `FEWLIB.clw`; verificar que os nomes de export, chave XML e variável de ambiente coincidem exatamente com o código.

## 5. Alinhamento do Backlog P2

- [x] 5.1 Atualizar os artefatos pendentes em `openspec/changes/csharputil-p2-evolution-hygiene/` (`proposal.md`, `design.md`, `specs/p2-email-modernization-and-providers/spec.md` e `tasks.md`) removendo a referência ao fallback BrasilAPI e apontando para este change (`cnpja-cnpj-lookup-with-receitaws-fallback`) com a cadeia CNPJá v2 → ReceitaWS; verificar ausência de requisito conflitante de BrasilAPI no P2.

## 6. Build e Verificação Integrada

- [x] 6.1 Compilar `CSharpUtil.sln` em `Debug|x86` e `Release|x86` confirmando 0 erros, saída PE32 (`x86`) e presença dos exports `ConsultarCNPJ` e `ConfigurarApiKeyCNPJa` na DLL gerada.
- [x] 6.2 Executar verificação funcional dos cenários principais: (a) CNPJ inválido/DV incorreto rejeitado localmente sem HTTP; (b) consulta CNPJá pública `HTTP 200` sem chamar ReceitaWS e com `cep`, `telefone`, `abertura`, `capital_social` e `status="OK"` corretos; (c) consulta CNPJá com API Key enviada em `Authorization` (sem `Bearer`) sem vazar para outros endpoints/logs; (d) fallback automático para ReceitaWS em `429`/`5xx`/`401`/`404`/timeout com `ObterUltimoErro()` vazio quando fallback sucede; (e) falha dupla retornando `""` e erro consolidado em `ObterUltimoErro()`.
- [ ] 6.3 Validar a DLL atualizada junto ao ERP Fewwords (via `src/005/FEWLI058.clw` / `CAD00028.clw` e conferência em `CAD00175.clw` ou `SGC00062.clw`), confirmando preenchimento de razão social, fantasia, endereço, CEP, município/UF (incluindo acentuação/caixa no `FWCEP` e campos exibidos), telefone/DDD, e-mail, abertura, situação e capital social sem erro de `iQXML` ou estouro de `CSTRING(50000)`.

## Workflow follow-up

- Após validação em produção/homologação, arquivar o change com `openspec archive cnpja-cnpj-lookup-with-receitaws-fallback` e sincronizar a spec principal.
- Atualizar `src/005/CSharpUtil.dll` (e `CSharpUtil.dll.config` se usar API Key) no pacote de implantação do Fewwords.
