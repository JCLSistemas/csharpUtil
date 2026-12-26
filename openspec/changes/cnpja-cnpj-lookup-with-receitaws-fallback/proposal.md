# Proposal

## Why

Atualmente, a consulta de CNPJ do ERP Fewwords (`ConsultarCNPJ` na `CSharpUtil.dll`, consumida por `src/005/FEWLI058.clw` e por 5 telas do sistema) depende exclusivamente da API pública da ReceitaWS (`https://www.receitaws.com.br/v1/cnpj/{cnpj}`), que impõe limite estrito de 3 requisições por minuto e está sujeita a indisponibilidade (`HTTP 429` / `5xx`). Integrar a API v2 do CNPJá (`https://api.cnpja.com/v2/establishments/{cnpj}`) como provedor principal — em acesso público gratuito por padrão e com suporte opcional a API Key — mantendo a ReceitaWS como fallback automático elimina o ponto único de falha e melhora a disponibilidade sem exigir alteração nos módulos Clarion.

## What Changes

- **Novo serviço `CSharpUtil/Services/CNPJaService.cs`:**
  - Integração HTTP com `GET https://api.cnpja.com/v2/establishments/{cnpj}` usando o `HttpClientFactory` compartilhado.
  - Modo público gratuito por padrão (sem cabeçalho `Authorization` e sem *query parameters*).
  - Suporte opcional a API Key com precedência determinística: export em memória `[DllExport("ConfigurarApiKeyCNPJa")]`, variável de ambiente `CNPJA_API_KEY` e chave `CNPJaApiKey` em `<appSettings>` de `CSharpUtil.dll.config` (na pasta da DLL).
  - Normalizador puro do payload JSON da API v2 do CNPJá para o mesmo XML `<root>...</root>` esperado por `GlobalCNPJ:QReceitaWS` e pelas 5 telas Clarion (`CAD00028.clw`, `CAD00175.clw`, `SGC00061.clw`, `SGC00062.clw`, `VEN00109.clw`), preservando todos os 25 campos e os formatos estritos de `cep`, `telefone`, `abertura`, `data_situacao`, `data_situacao_especial`, `cnpj`, `capital_social`, `tipo`, `situacao` e `status`.
- **Novo orquestrador `CSharpUtil/Services/CnpjLookupService.cs`:**
  - Valida localmente o CNPJ (14 dígitos, rejeição de dígitos repetidos e 2 dígitos verificadores) antes de qualquer chamada HTTP.
  - Consulta o CNPJá v2 como provedor principal; em qualquer falha para um CNPJ válido (`HTTP 429`, `5xx`, `401`, `403`, `404`, `400`, timeout/erro de rede, resposta vazia ou JSON inválido/sem `company.legalName`), aciona automaticamente a ReceitaWS como fallback.
  - Limpa erros intermediários em `UiNotifier` quando o fallback obtém sucesso e consolida o diagnóstico dos dois provedores quando ambos falham.
- **Evolução retrocompatível de `CSharpUtil/Services/HttpClientFactory.cs`:**
  - Novo overload com `HttpRequestMessage` por requisição aceitando `IDictionary<string, string> headers` (via `TryAddWithoutValidation`, sem mutar `DefaultRequestHeaders` compartilhado) e flag `recordErrorOnFailure` para evitar poluição prematura de `UiNotifier` durante tentativas que ainda têm fallback.
- **Adaptação de `CSharpUtil/Services/Receitaws.cs`:**
  - Exposição de método interno `TryConsultarCNPJ(string cnpjDigits, out string xml, out string error)` sem duplicar validação de CNPJ nem poluir `UiNotifier` quando acionado como fallback, mantendo `ReceitaWS.ConsultarCNPJ` compatível.
- **Exports e projeto (`CSharpUtil/CSharpUtil.cs`, `CSharpUtil/CSharpUtil.csproj`):**
  - `ConsultarCNPJ` passa a delegar para `CnpjLookupService.ConsultarCNPJ` (100% compatível com a assinatura atual).
  - Novo export aditivo `[DllExport("ConfigurarApiKeyCNPJa", CallingConvention = CallingConvention.StdCall)]` para configurar ou limpar a chave de API em tempo de execução.
  - Registro de `Services/CNPJaService.cs` e `Services/CnpjLookupService.cs` em `CSharpUtil/CSharpUtil.csproj`.
- **Alinhamento com o backlog `csharputil-p2-evolution-hygiene`:**
  - Substitui a cadeia anteriormente planejada (ReceitaWS → BrasilAPI) pela cadeia aprovada **CNPJá v2 (principal) → ReceitaWS (fallback)**. BrasilAPI é desconsiderada neste fluxo.

## Capabilities

### New Capabilities
- `cnpja-cnpj-lookup`: Consulta de CNPJ com API v2 do CNPJá como provedor principal (acesso público gratuito por padrão e API Key opcional), normalização para o contrato XML legado do Clarion (`GlobalCNPJ:QReceitaWS`) e fallback automático para a ReceitaWS.

### Modified Capabilities
<!-- Nenhuma spec pré-existente em openspec/specs/. -->

## Impact

- **Código afetado (`tools/CSharpUtil`):** `CSharpUtil/CSharpUtil.cs`, `CSharpUtil/CSharpUtil.csproj`, `CSharpUtil/Services/HttpClientFactory.cs`, `CSharpUtil/Services/Receitaws.cs`, novos arquivos `CSharpUtil/Services/CNPJaService.cs` e `CSharpUtil/Services/CnpjLookupService.cs`, e atualização documental em `README.md`.
- **Configuração opcional (implantação):** `src/005/CSharpUtil.dll.config` pode receber opcionalmente `<appSettings><add key="CNPJaApiKey" value="..."/></appSettings>` sem recompilar o Clarion.
- **Compatibilidade Clarion (`src/005/`):** Nenhuma alteração obrigatória nos arquivos `.clw`, `.prj` ou `.exp` do ERP Fewwords; o contrato de `FEWLIB.clw` (`ConsultarCNPJ (*CSTRING),CSTRING,NAME('ConsultarCNPJ'),PASCAL,RAW,DLL(TRUE)`), `FEWLI058.clw` e `GlobalCNPJ:QReceitaWS` (`GLO000.clw`) é preservado integralmente.
- **Alinhamento OpenSpec:** Atualiza o requisito/tarefa correspondente em `openspec/changes/csharputil-p2-evolution-hygiene/` durante a etapa de implementação para remover a referência ao fallback BrasilAPI.
- **Dependências:** Nenhuma nova dependência NuGet necessária (`Newtonsoft.Json` 13.0.4 e `System.Xml.Linq` já estão referenciados no `CSharpUtil.csproj`).
