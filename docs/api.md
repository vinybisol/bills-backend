# API — Endpoints

Os endpoints descritos aqui vivem sob o prefixo **`/api/v1`** e exigem `Authorization: Bearer <firebase-jwt>`, salvo as rotas anônimas de compartilhamento e health indicadas abaixo. Nas rotas autenticadas, `owner_id` é resolvido a partir da identidade Firebase; no compartilhamento, a partir do link validado. Derivados (`effective`, `myShare`, `receivable`) são calculados na resposta, não persistidos.

Camadas, fluxo da requisição e adaptador `Result` → HTTP: ver [arquitetura](arquitetura.md). Este documento distingue o comportamento atual dos débitos de implementação; as [ADRs](decisoes.md) continuam sendo a regra.

> ⚠️ **Mudança planejada (ADR 9, #86):** a regra é que coleção bem-sucedida responda **200 com o array, inclusive vazio (`[]`)**, nunca 204. Este documento descreve o comportamento **atual** (204 para lista vazia nos itens marcados "204 se vazia"); quando a #86 for entregue, todos passam a 200 `[]` de uma vez (breaking change para o frontend). Endpoints novos devem nascer com 200 `[]`.

## Contrato de erro (RFC 9457)
A ADR 3 exige `Content-Type: application/problem+json` no formato [RFC 9457](https://www.rfc-editor.org/rfc/rfc9457) para erros 4xx/5xx. O adaptador de resultados e os middlewares implementam esse formato, mas há desvios atuais: readiness 503 ainda retorna relatório JSON e Development mantém o diagnóstico de exceções do framework. Não são exceções normativas; ver pendências em [decisões](decisoes.md).

Campos dos `ProblemDetails` emitidos atualmente:

| Campo | Conteúdo |
|---|---|
| `type` | URI do tipo do problema (default do ASP.NET para o status, ex.: `https://tools.ietf.org/html/rfc9110#section-15.5.5`). |
| `title` | Resumo legível **do status** (ex.: `Not Found`, `One or more validation errors occurred.`). **Não** é o código do erro. |
| `status` | Status HTTP. |
| `detail` | Mensagem da ocorrência (a `Error.Message` do serviço). Ausente em erros gerados pelo framework. |
| `instance` | Caminho da requisição (ex.: `/api/v1/persons/access-links/42/revoke`). |
| `traceId` | Id de correlação (W3C `Activity.Id`, ou `HttpContext.TraceIdentifier`) — use para achar a requisição nos logs. |
| `code` | Código estável do erro para o cliente (ex.: `Error.NotFound`, `Error.Conflict`, `BillEntry.Frozen`, `Error.Validation`). Só em erros vindos dos serviços. |
| `errors` | Só no 400 de validação (`ValidationProblem`): mapa de mensagens por chave. Normalmente é o campo; no token ausente, hoje é `Error.Validation` (ver "Links de acesso"). |

- Fora de Development, erros sem corpo do framework recebem `ProblemDetails`: 401 sem JWT/JWT inválido, 404 de rota inexistente, 405 método não suportado, 415 content-type não suportado e 400 de JSON malformado / enum desconhecido no binding.
- 500 por exceção não tratada → `ProblemDetails` genérico, **sem** mensagem de exceção nem stack trace fora de Development. O diagnóstico em Development pode produzir resposta diferente, inclusive em falhas de binding; é um desvio pendente, não um contrato alternativo autorizado.
- Clientes decidem por `type`/`code`, nunca por `title`/`detail`, e devem tolerar extensões desconhecidas (ADR 3).
- ⚠️ **Alinhamento pendente com a ADR 3 (#90):** `type` deve ser um URI estável e documentado por tipo de problema da aplicação (hoje é o default do ASP.NET por status); `instance`, quando presente, deve identificar a ocorrência sem expor partes sensíveis da URL (hoje é o caminho da rota); erros do framework e 500 devem ter `code` controlado.

## Infra
- `GET /api/v1/health` → resolve/provisiona o app_user e confirma liveness autenticada.
- `GET /api/v1/health/live` — **anônimo** (sem JWT, não desafia mesmo com token inválido). 200: `{"status": "healthy", "version": "0.2.0+e4f5a6b"}`, sujeito ao rate limit abaixo. Uso: liveness probe da hospedagem.
- `GET /api/v1/health/ready` — **anônimo**. Verifica conectividade com o PostgreSQL e migrations pendentes. Corpo:
  ```json
  {
    "status": "healthy | degraded | unhealthy",
    "totalDurationMs": 12,
    "checks": [
      { "name": "postgres", "status": "healthy", "durationMs": 8, "description": null },
      { "name": "migrations", "status": "healthy", "durationMs": 3, "description": null }
    ]
  }
  ```
  200 quando `status` é `healthy` ou `degraded` (migrations pendentes); **503** quando `status` é `unhealthy` (banco inacessível). **Hoje o 503 também usa esse relatório, com `application/json`, divergindo da ADR 3** — alinhamento pendente em [decisões](decisoes.md). O relatório não expõe mensagem de exceção, connection string, host ou nome de migration — só descrições fixas e genéricas (ex.: `"Database unreachable."`, `"Pending migrations detected."`).
- **Rate limit** (`/health/live` e `/health/ready`): janela fixa de **10 requisições por minuto**, compartilhada pelas duas rotas e global por instância (não por cliente). Excedeu → **429** `ProblemDetails` com header `Retry-After` (segundos). Política `health` registrada em `HealthEndpoints.AddHealthRateLimiting`. O `GET /api/v1/health` autenticado não é limitado. Configure o monitor/probe para no máximo ~1 chamada a cada 6 s.
- **Readiness × liveness (ADR 10):** liveness não depende de serviço externo (queda do banco não deve reiniciar o processo); readiness reflete as dependências **críticas** — hoje só o PostgreSQL. Migration pendente é `degraded`, não falha. Os checks são leves, com timeout e sem efeito colateral (nunca aplicam migration). Dependência externa nova deve ser classificada (crítica/opcional) aqui. O uso de `/live` e `/ready` como gate de deploy está no [fluxo](fluxo-git.md#deploy-_deploy-cloud-runyml).
- **Versão (ADR 19):** `version` em `/health/live` (e o log `Starting Bills API {Version}` na subida) vem do `AssemblyInformationalVersionAttribute` (`Api/Versioning/AppVersion`): release `X.Y.Z+<sha curto>` (CD-PROD, pela tag), pré-release `X.Y.Z-dev.<run>+<sha curto>` (CD-DEV, pela última tag alcançável; sem tag, `0.0.0`). Build local sem versão injetada reporta o padrão do SDK (`1.0.0`) e a imagem Docker, `0.0.0-local`; sem o atributo, `unknown`. Nunca é uma release. O `Directory.Build.props` impede o SDK de duplicar o sufixo de revisão. Não há telemetria no projeto; quando houver, a versão entra como atributo de recurso. Os smoke tests do CD conferem a versão retornada pelo `/live`.

## Identidade
- `GET /api/v1/me` → perfil do app_user (id, name, email). Provisiona se novo.

## Cadastros (soft delete)
- `/api/v1/categories` — {name}. Nome único por owner.
  - `POST` → 201 + `Location: /api/v1/categories/{id}` + {id,name}. `GET` → 200 (ordenado por nome, só ativas) ou **204 se vazia**. `PUT /{id}` → 200 com o DTO. `DELETE /{id}` → 204 (soft delete).
  - 404 ProblemDetails se não existe/inativa/de outro owner; 409 se o nome já existe.
  - Nome ausente/vazio/só espaços (POST e PUT) → 400 `ValidationProblem` com `errors.name` (validado no `CategoryService`, antes de qualquer acesso ao banco).
- `/api/v1/persons` — {name}. Mesmo contrato de categorias (201/200/204/404/409); nome vazio → 400 `ProblemDetails` (`Error.Validation`, sem `errors` por campo).
- `/api/v1/incomes` — idem (molde: kind, default_amount). Contrato padronizado (Result → HTTP):
  - `POST` {name, kind: `recurring`|`one_off`, defaultAmount ≥ 0} → 201 + `Location: /api/v1/incomes/{id}` + {id,name,kind,defaultAmount}.
  - `GET` → 200 com a lista (ordenada por nome, só ativos) ou **204 se vazia**.
  - `PUT /{id}` {name,kind,defaultAmount} → 200 com o DTO atualizado; 404 (ProblemDetails) se não existe/inativo/de outro owner.
  - `DELETE /{id}` → 204 (soft delete, `active=false`); 404 (ProblemDetails) se não existe/já inativo/de outro owner.
  - Validação → 400 `application/problem+json` (ValidationProblem) com `errors` por campo: `name` (vazio), `kind` (valor fora do enum), `defaultAmount` (negativo). `kind` string desconhecido → 400 no binding.
- `/api/v1/bills` — molde: categoryId, kind, defaultAmount, splitRatio, personId. Contrato padronizado (Result → HTTP):
  - `POST` {name, categoryId, kind: `recurring`|`one_off`, defaultAmount ≥ 0, splitRatio ∈ [0,1], personId?} → 201 + `Location: /api/v1/bills/{id}` + {id,name,categoryId,kind,defaultAmount,splitRatio,personId}.
  - `GET` → 200 com a lista (ordenada por nome, só ativos) ou **204 se vazia**.
  - `PUT /{id}` (mesmo corpo) → 200 com o DTO atualizado; 404 (ProblemDetails) se o molde não existe/inativo/de outro owner.
  - `DELETE /{id}` → 204 (soft delete, `active=false`); 404 (ProblemDetails) se não existe/já inativo/de outro owner.
  - Validação → 400 ValidationProblem com `errors` por campo: `name` (vazio), `kind` (fora do enum), `defaultAmount` (negativo), `splitRatio` (fora de [0,1]), `personId` (split<1 exige; =1 proíbe). Validação roda antes de qualquer acesso ao banco.
  - `categoryId`/`personId` inexistente, inativo ou de outro owner → 404 (ProblemDetails) em POST/PUT.

## Links de acesso (Fase 2, parcial)
Link compartilhável para leitura dos recebíveis de uma pessoa. O token completo só é devolvido na criação: payload JSON com `PersonId`, `TokenId` e `ExpiresAt`, codificado em Base64Url, seguido de `.` e assinatura HMAC-SHA256 em hexadecimal. O banco guarda `token_id`, expiração e revogação, **não** hash do token nem o token completo. Clientes devem tratar o token como opaco.
- `POST /api/v1/persons/access-links` {personId, expiresAt?} → 200 {token}, sem `Location`. `expiresAt` é um instante opcional. 400 `ProblemDetails` (`Error.Validation`) se `personId ≤ 0` ou expiração informada não for futura; 404 se a pessoa não existe/inativa/de outro owner. **São permitidos múltiplos links por pessoa**, sem 409 por esse motivo.
- `GET /api/v1/persons/access-links` → 200 [{id, personName, expiresAt, revokeAt}] ou **204 se vazia** (#86). Lista do owner, ordenada por `personId`, limitada atualmente a 1000 registros; não filtra por expiração/revogação. A resolução da pessoa usa seu filtro de ativo.
- `PUT /api/v1/persons/access-links/{id}/revoke` → 204; grava `revoke_at`, sem campo `active`. Repetir a revogação é idempotente. 404 se o link não existe/de outro owner.
- `GET /api/v1/bills/shared` com o header `X-Share-Token: <token>` — **anônimo** (sem JWT). Com link válido, retorna 200 com o objeto de recebíveis mensais descrito em "A receber", restrito à pessoa do link (não booleano). O owner vem do registro do link. O mês corrente é obtido hoje em UTC; adequação à ADR 7 pendente em #91. O token não vai mais na query string (evita vazamento via logs de acesso/histórico do navegador).
  - Ausente/vazio/só espaços → 400 `ValidationProblem` com `errors["Error.Validation"]`, **não** `errors.token`.
  - Token sem as duas partes esperadas → 400 `ProblemDetails` (`Error.Validation`); token validado sem registro correspondente → 404; link revogado → 403.
  - Token malformado (Base64Url/hexadecimal/JSON inválidos) ou com assinatura inválida → 400 `ProblemDetails` (`Error.Validation`); token expirado → 403 (`Error.Forbidden`). Não há contrato `200 false` para token inválido. Expiração ainda comparada em UTC (#91).

O vínculo por login ainda não está implementado. A orquestração no `SharedBillsEndpoint` é legado pendente de adequação arquitetural (#88), não modelo para endpoints novos.

## Projeção
- `POST /api/v1/projection/{year}` → completa os 12 meses de entries por molde **recorrente ativo** (bills e incomes; `one_off` e moldes desativados são ignorados). Cada entry mantém o identificador do molde e leva **cópias** de `plannedAmount` (e, em bills, `splitRatioSnapshot`/`personId`), sem depender de leituras dinâmicas desses valores do molde. Idempotente: meses que já têm entry (por molde + ano + mês) são pulados; entries existentes (inclusive pagas) nunca são alteradas. Contrato padronizado (Result → HTTP):
  - 200 {year, billEntriesCreated, incomeEntriesCreated, skipped} (também quando nada é criado).
  - 400 ValidationProblem com `errors.year` se `year` fora de **2000–2100**; nada é persistido. `year` não numérico → 404 (constraint de rota `{year:int}`).
  - 409 ProblemDetails se uma projeção/lançamento concorrente inserir o mesmo mês entre a leitura e a gravação (nada é persistido; repetir a chamada é seguro).
  - 401 sem token válido.

## Lançamentos
Contrato padronizado (Result → HTTP). Todas as rotas: 401 sem token válido; lançamentos inexistentes ou de outro owner → 404 ProblemDetails; validação → 400 ValidationProblem com `errors` por campo (roda antes de qualquer acesso ao banco). Lançamento **pago** (bill) / **recebido** (income) é congelado → 409 ProblemDetails (`BillEntry.Frozen` / `IncomeEntry.Frozen`); só `unpay`/`unreceive` descongela. `paid` (eu paguei) e `received` (a pessoa me pagou de volta) são independentes: `pay`/`unpay` nunca alteram `received`.
- `GET /api/v1/entries?year=&month=` → **200 sempre** (mesmo sem lançamentos: listas vazias e totais zerados — a resposta é um objeto, não uma lista, por isso não há 204) com {year, month, bills[], incomes[], totals}. Bills ordenados por categoria e nome; nomes de molde/categoria/pessoa resolvidos mesmo se desativados; `person` só quando o snapshot tem `personId`. 400 com `errors.year` (ausente ou fora de **2000–2100**) e/ou `errors.month` (ausente ou fora de 1–12). `totals.receivable` = a receber **pendente** (bill entries com `received=false`, alias de `receivablePending`); `totals.received` = já recebido no mês (alias de `receivableReceived`). `received + receivable` = total a receber do mês. `totals.paidFull` = valor cheio (não myShare) dos bill entries pagos. Três saldos: `saldoPrevistoOtimista` (= `saldoPrevisto`, assume que todo pendente será recebido) = incomesPlanned − mySharePlanned; `saldoPrevistoPiorCaso` = saldoPrevistoOtimista − receivablePending (assume que o pendente nunca será pago); `saldoRealizado` (= `saldoReal`) = (incomesReceived + receivableReceived) − paidFull. Nota: `saldoReal` mudou de semântica — antes era baseado no myShare dos bills pagos, agora usa o valor cheio pago (`paidFull`).
- `POST /api/v1/entries/bill` {billId, year, month, plannedAmount?} → 201 + `Location: /api/v1/entries/bill/{id}` + {id, billId, refYear, refMonth, plannedAmount, actualAmount, splitRatioSnapshot, personId, paid, paidDate, received, receivedDate}. Só moldes `one_off`; o lançamento leva **snapshot** de `plannedAmount` (default do molde se omitido), `splitRatioSnapshot` e `personId`. 400: `year` (2000–2100), `month` (1–12), `plannedAmount` (negativo), `billId` (molde recorrente). 404 se o molde não existe/inativo/de outro owner. 409 se já existe lançamento do molde no mês.
- `POST /api/v1/entries/income` {incomeId, year, month, plannedAmount?} → 201 + `Location: /api/v1/entries/income/{id}` + {id, incomeId, refYear, refMonth, plannedAmount, actualAmount, received, receivedDate}. Mesmas regras (400 com `incomeId` para molde recorrente; 404; 409 duplicado).
- `DELETE /api/v1/entries/bill/{id}` → 204 se não pago; 409 se pago. `DELETE /api/v1/entries/income/{id}` → 204 se não recebido; 409 se recebido.
- `PATCH /api/v1/entries/bill/{id}` {plannedAmount?, actualAmount?} → 200 com o DTO; 409 se congelado; 400 `plannedAmount`/`actualAmount` negativos. `PATCH /api/v1/entries/income/{id}` idem.
- `POST /api/v1/entries/bill/{id}/pay` {actualAmount?, paidDate?} (corpo opcional) → 200 com o DTO; congela. `actualAmount` omitido = `plannedAmount`; `paidDate` omitido = agora (UTC), informado = meia-noite UTC do dia. 400 `actualAmount` negativo; 409 se já pago (valores congelados não são sobrescritos). `/unpay` → 200 com o DTO; descongela (limpa `paid`/`paidDate`, mantém `actualAmount` e `received`); idempotente.
- `POST /api/v1/entries/income/{id}/receive` {actualAmount?, receivedDate?} (corpo opcional) → 200; mesmas regras de `pay` (409 se já recebido). `/unreceive` → 200; descongela; idempotente.

## Recálculo
- `POST /api/v1/bills/{billId}/recalculate` {fromYear,fromMonth,newAmount} → atualiza default_amount + planned dos não-pagos ≥ mês, **incluindo lançamentos existentes dos anos seguintes**, sem limite em dezembro (pagos ficam congelados). 200 {billId, updatedEntries, skippedPaid, newDefaultAmount}. 400 ValidationProblem (`fromMonth` fora de 1–12, `newAmount` negativo); 404 ProblemDetails se o molde não existe/inativo/de outro owner.

## Dashboards
Contrato padronizado (Result → HTTP). Todas as rotas: 401 sem token válido; validação → 400 ValidationProblem com `errors` por campo (roda antes de qualquer acesso ao banco); respostas são objetos → **200 sempre** (sem dados: estrutura zerada, nunca 204). Só dados do owner autenticado; lançamentos cujo molde/categoria foi desativado continuam contando, e o nome da categoria é resolvido mesmo assim.
- `GET /api/v1/dashboard/month?year=&month=` → {year, month, summary, byCategory[{categoryId, category, plannedMyShare, actualMyShare, diff}]}. `byCategory` agrupa por `categoryId`, ordenado por `plannedMyShare` desc; categorias sem lançamentos no mês são omitidas. 400 `errors.year` (ausente ou fora de 2000–2100) e/ou `errors.month` (ausente ou fora de 1–12). `summary` = {plannedExpense, actualExpense, plannedIncome, actualIncome, saldoPrevisto, saldoReal, billsPaid, billsTotal, incomesReceived, incomesTotal, receivablePending, receivableReceived, paidFull, saldoPrevistoOtimista, saldoPrevistoPiorCaso, saldoRealizado}; despesas são myShare (planejado sobre todos; real só dos pagos). `summary` inclui `receivablePending`, `receivableReceived`, `paidFull` (valor cheio dos bill entries pagos) e os três saldos `saldoPrevistoOtimista`/`saldoPrevistoPiorCaso`/`saldoRealizado` — mesma semântica de `GET /api/v1/entries` (ver acima), incluindo a mudança de `saldoReal` para usar `paidFull` em vez do myShare dos bills pagos.
- `GET /api/v1/dashboard/year?year=` → {year, months[12]{month, plannedExpense, actualExpense, plannedIncome, actualIncome, saldoPrevisto, saldoReal}, byCategory[{categoryId, category, plannedMyShare, actualMyShare}], totals}. `months` sempre tem 12 itens (1–12, zerados quando sem dados); aqui `saldoReal` = actualIncome − actualExpense (myShare dos pagos). `totals` = soma dos 12 meses. 400 `errors.year` (ausente ou fora de 2000–2100).

## A receber
Contrato padronizado (Result → HTTP). "A receber" vive dentro do `bill_entry` (`personId`, `received`, `receivedDate`); só lançamentos com `splitRatioSnapshot < 1` (e `personId`) são recebíveis. `received` (a pessoa me pagou de volta) é independente de `paid`: nenhuma rota abaixo altera `paid`/`paidDate`, e lançamento pago **não** bloqueia marcar/desmarcar. Todas as rotas: 401 sem token válido; lançamento/pessoa inexistente ou de outro owner → 404 ProblemDetails; validação → 400 ValidationProblem com `errors` por campo.
- `GET /api/v1/receivables/month?year=&month=` → **200 sempre** (objeto; sem recebíveis: `byPerson: []`, `totalPendenteGeral: 0`) com {year, month, byPerson[{personId, name, totalDevido, jaRecebido, pendente, items[{entryId, bill, receivable, received}]}], totalPendenteGeral}. Pessoas ordenadas por nome, itens por id; nomes de molde/pessoa resolvidos mesmo se desativados. 400 `year` (ausente ou fora de 2000–2100) / `month` (ausente ou fora de 1–12).
- `POST /api/v1/receivables/{entryId}/mark` {receivedDate?} (corpo opcional) → 200 com o DTO do bill entry {id, billId, refYear, refMonth, plannedAmount, actualAmount, splitRatioSnapshot, personId, paid, paidDate, received, receivedDate}. `receivedDate` omitido = agora (UTC), informado = meia-noite UTC do dia. Idempotente (remarcar reaplica a data). 400 `errors.entryId` se o lançamento não é recebível (split = 1).
- `POST /api/v1/receivables/{entryId}/unmark` → 200 com o DTO; limpa `received`/`receivedDate`; idempotente.
- `POST /api/v1/receivables/mark-batch` {entryIds, receivedDate?} → 200 {marked} (quantidade de ids **distintos**). **Tudo-ou-nada** (uma única transação): se algum id não existir/for de outro owner → 404 ProblemDetails (lista os ids); se algum não for recebível → 400 `errors.entryIds`; em ambos os casos nada é marcado. 400 `errors.entryIds` se a lista vier ausente ou vazia.
- `GET /api/v1/receivables/history?personId=&fromYear=&fromMonth=&toYear=&toMonth=&status=` → **200 sempre** {personId, name, totals{totalDevido, totalRecebido, totalPendente}, items[{entryId, bill, year, month, receivable, received, receivedDate}]}; itens do mais recente ao mais antigo; totais sobre o recorte filtrado. Período: um limite só vale com ano **e** mês. `status` = `received` | `pending`; qualquer outro valor (ou ausente) = todos. 400 `errors.personId` se ausente; 404 se a pessoa não existe, está desativada ou é de outro owner.

## Históricos
- `GET /api/v1/bills/{billId}/history?fromYear=&fromMonth=&toYear=&toMonth=` → 200 header do molde {billId,name,category,splitRatio,person} + summary(avgEffective/minEffective/maxEffective/totalPaidMyShare) + items (com variation vs anterior). Resolve também moldes desativados. 404 ProblemDetails se não existe/de outro owner.

## Códigos comuns
- 401 sem JWT/JWT inválido · 403 link revogado · 404 recurso de outro owner · 400 validação · 409 imutabilidade/duplicado · 500 erro inesperado. Para formato e desvios atuais, ver "Contrato de erro" e "Links de acesso".
