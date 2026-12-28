# CSharpUtil

Biblioteca .NET Framework 4.8 (`x86`, `DllExport` 1.8.1) para auxiliar sistemas legados desenvolvidos em **Clarion 5.5** (ERP Fewwords).

## Protótipos Clarion 5.5 (`MODULE('CSharpUtil.DLL')`)

Os exports `v1` retornando `CSTRING` continuam 100% compatíveis. Para eliminar o vazamento nativo `CoTaskMemAlloc` em chamadas de alto volume ou retornos extensos, prefira as variantes `v2` (`*Buffer`), nas quais o próprio Clarion aloca o `CSTRING` de saída e informa seu tamanho total em bytes (incluindo o terminador nulo `\0`).

```clarion
MODULE('CSharpUtil.DLL')
  ! Controle silencioso e diagnóstico de erro
  ConfigurarModoSilencioso      (LONG),NAME('ConfigurarModoSilencioso'),PASCAL,RAW,DLL(TRUE)
  ConfigurarApiKeyCNPJa         (*CSTRING),NAME('ConfigurarApiKeyCNPJa'),PASCAL,RAW,DLL(TRUE)
  ObterUltimoErro               (),CSTRING,NAME('ObterUltimoErro'),PASCAL,RAW,DLL(TRUE)
  ObterUltimoErroBuffer         (*CSTRING, LONG),SIGNED,NAME('ObterUltimoErroBuffer'),PASCAL,RAW,DLL(TRUE)

  ! E-mail moderno (MailKit 4.x / XOAUTH2)
  SendEmail                     (*CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, |
                                 *CSTRING, *CSTRING, *CSTRING, *CSTRING, LONG, LONG, LONG, LONG),LONG,NAME('SendEmail'),PASCAL,RAW,DLL(TRUE)
  SendEmailOAuth2               (*CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, |
                                 *CSTRING, *CSTRING, *CSTRING, *CSTRING, LONG, LONG),LONG,NAME('SendEmailOAuth2'),PASCAL,RAW,DLL(TRUE)

  ! Variantes v2 (*Buffer) - retornam bytes ANSI (Windows-1252) gravados ou -1 se buffer insuficiente
  MtbJsonEscapeBuffer           (*CSTRING, *CSTRING, LONG),SIGNED,NAME('MtbJsonEscapeBuffer'),PASCAL,RAW,DLL(TRUE)
  GetFilesBuffer                (*CSTRING, *CSTRING, LONG, *CSTRING, LONG),SIGNED,NAME('GetFilesBuffer'),PASCAL,RAW,DLL(TRUE)
  ViaCepGetAddressByCepBuffer   (*CSTRING, *CSTRING, LONG),SIGNED,NAME('ViaCepGetAddressByCepBuffer'),PASCAL,RAW,DLL(TRUE)
  ConsultarCNPJBuffer           (*CSTRING, *CSTRING, LONG),SIGNED,NAME('ConsultarCNPJBuffer'),PASCAL,RAW,DLL(TRUE)
  ConsultarIBPTProdutosBuffer   (*CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, *CSTRING, |
                                 *CSTRING, *CSTRING, *CSTRING, *CSTRING, LONG),SIGNED,NAME('ConsultarIBPTProdutosBuffer'),PASCAL,RAW,DLL(TRUE)
  MtbObterUltimoErroBuffer      (*CSTRING, LONG),SIGNED,NAME('MtbObterUltimoErroBuffer'),PASCAL,RAW,DLL(TRUE)
  MtbObterUltimaRespostaBuffer  (*CSTRING, LONG),SIGNED,NAME('MtbObterUltimaRespostaBuffer'),PASCAL,RAW,DLL(TRUE)
END
```

### Exemplo de uso de `*Buffer` em Clarion 5.5

```clarion
_Xml      CSTRING(32768)
_Erro     CSTRING(1024)
_Bytes    LONG

  ConfigurarModoSilencioso(1)
  _Bytes = ConsultarCNPJBuffer(_Cnpj, _Xml, SIZE(_Xml))
  IF _Bytes < 0
     ObterUltimoErroBuffer(_Erro, SIZE(_Erro))
     MESSAGE('Falha ao consultar CNPJ: ' & CLIP(_Erro), 'Atenção', ICON:Exclamation)
  END
```

- **Retorno `>= 0`:** quantidade de bytes (Windows-1252) gravados no buffer de saída (sem contar o `\0`).
- **Retorno `-1`:** buffer insuficiente (ou erro interno). O buffer não é estourado e `ObterUltimoErro()` / `ObterUltimoErroBuffer()` informa o tamanho mínimo necessário (ex.: `"Buffer insuficiente: necessário X bytes (disponível: Y)."`).

## Consulta de CNPJ (CNPJá v2 → Fallback ReceitaWS)

`ConsultarCNPJ` e `ConsultarCNPJBuffer` validam o CNPJ localmente (14 dígitos, rejeição de dígitos repetidos e 2 dígitos verificadores) e consultam os provedores na seguinte ordem:

1. **CNPJá v2 (principal):** `GET https://api.cnpja.com/v2/establishments/{cnpj}` — modo público gratuito por padrão (sem cabeçalho `Authorization` e sem *query parameters*).
2. **ReceitaWS (fallback automático):** `GET https://www.receitaws.com.br/v1/cnpj/{cnpj}` — acionada automaticamente em qualquer falha do CNPJá (`429`, `5xx`, `401`, `403`, `404`, `400`, timeout, erro de rede, corpo vazio ou JSON inválido/sem `company.legalName`).

O retorno XML `<root>...</root>` é normalizado para preservar os 25 campos e formatos esperados por `GlobalCNPJ:QReceitaWS` (`status="OK"`, `cep` `##.###-###`, `telefone` `(DD) NNNN-NNNN` / `(DD) NNNNN-NNNN` separados por ` / `, `abertura`/`data_situacao`/`data_situacao_especial` em `dd/MM/yyyy`, `cnpj` `##.###.###/####-##`, `capital_social` com ponto decimal e 2 casas, `tipo` `MATRIZ`/`FILIAL` e `situacao` em caixa alta).

### API Key Opcional do CNPJá

Quando desejar utilizar uma chave autenticada do CNPJá (enviada em `Authorization: <chave>`, sem prefixo `Bearer` e nunca gravada em logs/erros), a resolução segue esta precedência:

1. **Em memória (runtime):** chamar `ConfigurarApiKeyCNPJa('SUA_CHAVE')` (passar `''` limpa o override e retorna às demais fontes).
2. **Variável de ambiente:** `CNPJA_API_KEY`.
3. **Arquivo `CSharpUtil.dll.config`** na mesma pasta da `CSharpUtil.dll` (lido diretamente via `XDocument`, independente de `*.exe.config` do host Clarion):
   ```xml
   <configuration>
     <appSettings>
       <add key="CNPJaApiKey" value="SUA_CHAVE" />
     </appSettings>
   </configuration>
   ```
4. **Modo público gratuito** (nenhuma chave configurada).

## Alerta Operacional: Limite de Buffer em `FEWLI075.clw`

> **Atenção:** A rotina de geração de QR Code em `src/005/FEWLI075.clw` declara `_Content CSTRING(256)`.
> Esse limite trunca qualquer payload acima de **255 bytes**, afetando QR Codes extensos de **Pix**, **NFC-e** e **MDFe**.
> Ao evoluir o wrapper Clarion para QR Codes longos, amplie `_Content` (ex.: `CSTRING(2048)` ou superior).

## Formato Padrão de Imagens (Clarion 5.5)

Para compatibilidade nativa com controles `IMAGE` em `REPORT` do Clarion 5.5 (que não suportam `.png`), `Code128`, `CodeInter25` e `QRCode` geram arquivos **`.bmp`** (`ImageFormat.Bmp`, sem perda e com `InterpolationMode.NearestNeighbor`) por padrão quando o caminho de destino não informa extensão explícita. Quando uma extensão explícita (`.bmp`, `.jpg`, `.jpeg`, `.gif` ou `.png`) é informada, o formato correspondente é respeitado.

## Implantação em Host Nativo Clarion (`x86`)

O CLR do .NET Framework 4.8 **ignora `CSharpUtil.dll.config`** para `<bindingRedirect>` quando a DLL é carregada por executáveis nativos Clarion (`fewwords.exe`, `few000.exe`, `fewserver.exe`) que não possuem `*.exe.config`.

Para garantir funcionamento confiável sem exigir `*.exe.config` em cada executável do ERP:
1. `CSharpUtil` registra automaticamente um handler idempotente `AppDomain.CurrentDomain.AssemblyResolve` no construtor estático, resolvendo assemblies gerenciados transitórios por nome simples diretamente da pasta de `CSharpUtil.dll`.
2. Sempre distribua `CSharpUtil.dll` (`Release|x86`) acompanhada de **todas** as DLLs geradas em `CSharpUtil\bin\x86\Release\` (incluindo `MailKit.dll`, `MimeKit.dll`, `BouncyCastle.Cryptography.dll`, `System.Formats.Asn1.dll`, `System.Memory.dll`, `System.Buffers.dll`, `System.Numerics.Vectors.dll`, `System.Runtime.CompilerServices.Unsafe.dll`, `System.Threading.Tasks.Extensions.dll`, `EPPlus.dll`, `itextsharp.dll`, `Newtonsoft.Json.dll` e `QRCoder.dll`).
3. Mantenha `src/005/CSharpUtil.dll.config` sincronizado com `CSharpUtil/app.config` para uso em hosts gerenciados/testes.
