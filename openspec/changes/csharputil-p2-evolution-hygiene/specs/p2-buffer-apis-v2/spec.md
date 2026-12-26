# Spec Delta

## Purpose

Elimina o vazamento nativo de memória (`CoTaskMemAlloc`) em chamadas de string de alto volume ou retorno extenso ao introduzir APIs aditivas `v2` baseadas em buffer pré-alocado pelo chamador Clarion, preservando compatibilidade total com as assinaturas `v1`.

## ADDED Requirements

### Requirement: Exports `v2` com buffer pré-alocado eliminando vazamento `CoTaskMemAlloc`
`CSharpUtil.cs` MUST expose additive `*Buffer` overloads accepting `StringBuilder output, int maxLength` (`*CSTRING, LONG` in Clarion) and returning `int` (number of characters written or `-1` when buffer capacity is insufficient, recording the required size in `ObterUltimoErro()`), while preserving 100% compatibility with existing `v1` exports.

#### Scenario: Chamada de `*Buffer` com capacidade suficiente
- **WHEN** o Clarion invoca `MtbJsonEscapeBuffer`, `GetFilesBuffer`, `ObterUltimoErroBuffer`, `ViaCepGetAddressByCepBuffer`, `ConsultarCNPJBuffer`, `ConsultarIBPTProdutosBuffer`, `MtbObterUltimoErroBuffer` ou `MtbObterUltimaRespostaBuffer` com `maxLength` suficiente para o resultado + terminador nulo
- **THEN** o texto é escrito diretamente no buffer fornecido pelo Clarion sem alocar memória via `CoTaskMemAlloc`
- **AND** a função retorna o comprimento gravado (`>= 0`)

#### Scenario: Chamada de `*Buffer` com capacidade insuficiente
- **WHEN** o resultado possui comprimento igual ou maior que `maxLength`
- **THEN** o buffer não é estourado (truncamento seguro ou string vazia com terminador nulo), `ObterUltimoErro()` informa o tamanho mínimo necessário e a função retorna `-1`

#### Scenario: Compatibilidade retroativa com exports `v1`
- **WHEN** módulos Clarion legados continuam chamando `MtbJsonEscape`, `GetFiles`, `ViaCepGetAddressByCep`, `ConsultarCNPJ`, `ConsultarIBPTProdutos`, `MtbObterUltimoErro` ou `MtbObterUltimaResposta`
- **THEN** todas as assinaturas `v1` permanecem disponíveis e funcionais sem alteração de contrato

### Requirement: Documentação de integração Clarion para APIs `v2` e limites de buffer
`README.md` MUST document the Clarion 5.5 `MODULE('CSharpUtil.DLL')` prototypes for the new `*Buffer`, `ConfigurarModoSilencioso`, `ObterUltimoErro` and `SendEmailOAuth2` exports, and MUST include an operational warning regarding the `_Content CSTRING(256)` limit in `src/005/FEWLI075.clw`.

#### Scenario: Consulta ao `README.md` por desenvolvedor Clarion
- **WHEN** um desenvolvedor consulta a documentação para adotar os novos exports no ERP Fewwords
- **THEN** encontra os protótipos `PASCAL,RAW,DLL(TRUE)` completos e o alerta de que `src/005/FEWLI075.clw` trunca QR Codes acima de 255 bytes (Pix, NFC-e, MDFe) caso `_Content` não seja ampliado no `.CLW`
