# Domínio — Sistema de Orçamento Pessoal

## Propósito
Controle do **fluxo do orçamento mensal** (previsto vs real). Substitui uma planilha. **Fora de escopo:** saldo bancário acumulado, conciliação de extrato, integração bancária.

## Conceito central
Todo item (despesa ou receita) tem um **molde** (cadastro único) que origina lançamentos mensais, por projeção dos recorrentes ou inclusão manual dos avulsos. Cada lançamento carrega previsto, real e status.
- O orçamento parte do previsto e registra o realizado. O congelamento depende do estado pago/recebido, **não** de o mês estar no passado; não há bloqueio automático por virada de mês.
- Orçamento organizado **por ano** (jan–dez). Virada de ano = projeção do ano seguinte usando os valores atuais dos moldes.

## Entidades
- `app_user` — identidade própria. `firebase_uid` é só vínculo trocável com o provedor. Provisionado no 1º login.
- `category` — categorias de gasto (soft delete).
- `person` — quem deve diferenças de contas compartilhadas. `app_user_id` é reservado ao vínculo por login (Fase 2 pendente); seu preenchimento não implementa autorização.
- `bill` — molde de despesa: `kind` (recurring/one_off), `default_amount`, `split_ratio`, `category_id`, `person_id`.
- `income` — molde de receita: `kind`, `default_amount`.
- `bill_entry` — lançamento mensal de despesa (ver imutabilidade e a-receber abaixo).
- `income_entry` — lançamento mensal de receita.

## split_ratio (fração que é MINHA)
- `1.0` só minha · `0.5` dividida 50/50 · `0.0` passa por mim (débito na minha conta, valor de outra pessoa, ex: telefone).
- Numérico → permite proporções entre 0 e 1. `< 1` exige `person_id`; `= 1` exige sua ausência.
- Derivados por lançamento: `effective = COALESCE(actual, planned)`; `myShare = effective * split_snapshot`; `receivable = effective * (1 - split_snapshot)`.

## Projeção anual
Completa os 12 meses de `*_entry` por molde **recorrente e ativo**, copiando snapshots (`planned_amount ← default_amount`, `split_ratio_snapshot ← split_ratio`, `person_id`). Idempotente: pula meses já existentes e não sobrescreve lançamentos, pagos ou não. A implementação calcula meses faltantes e grava numa única operação atômica; inserção concorrente pode gerar conflito, permitindo repetir a chamada com segurança (contrato em [API](api.md#projeção)). `one_off` não entra na projeção — é adicionado manualmente no mês.

## Imutabilidade e recálculo
- Os valores de snapshot são cópias, não leituras dinâmicas do molde; o lançamento mantém seu identificador de molde. Editar o cadastro não reescreve esses valores.
- `bill_entry.paid` congela a despesa; `income_entry.received` congela a receita. Só unpay/unreceive desfaz esses estados. Já `bill_entry.received` registra o reembolso da pessoa e **não** congela a despesa.
- Recálculo de reajuste: atualiza `bill.default_amount` e propaga `planned_amount` para lançamentos existentes **não pagos** a partir do mês informado, inclusive nos anos seguintes, sem limite em dezembro. Pagos são pulados.

## Contas compartilhadas / a receber
- O "a receber" **vive dentro do `bill_entry`** (`person_id`, `received`, `received_date`) — sem entidade separada.
- `paid` (eu paguei a conta) e `received` (a pessoa me pagou de volta) são **independentes**.
- Painel do mês agrupa `receivable` por pessoa. Recebimento: individual ou em lote (pagamento único cobrindo várias contas). Valores sempre exatos (sem troco/parcial).

## Dashboards
- Mês: resumo (previsto/real, saldo) + quebra por categoria (usa `myShare`).
- Ano: série de 12 meses + por categoria + totais.

## Históricos (dois eixos distintos)
- **Por pessoa** — a-receber de uma pessoa somando várias contas ao longo do tempo.
- **Por conta** — evolução de um molde (`bill`) mês a mês, com variação.

## Identidade / auth
- Client-managed: front cria conta e loga no Firebase (SDK), envia JWT. Backend valida, traduz `firebase_uid → app_user.id` (provisiona se novo). Domínio usa só o id interno.

## Fase 2 (em andamento)
Objetivo do vínculo por login (`person.app_user_id`): dono vê tudo; pessoa vinculada vê só o que deve (a fatia a-receber). A coluna existe, mas esse fluxo de autorização ainda não está implementado.
- **Já implementado:** múltiplos links compartilháveis por pessoa, com token assinado, expiração opcional e revogação por `revoke_at`. `GET /api/v1/bills/shared` (token no header `X-Share-Token`) valida o link e devolve os recebíveis da pessoa no mês corrente. Contrato e débitos de tratamento de token em [API](api.md#links-de-acesso-fase-2-parcial); persistência em [schema](schema.md).
- **Pendente:** vínculo por login e adequação da orquestração do endpoint à arquitetura (#88).

## Tempo e datas (ADR 7)
- A ADR 7 governa instantes, datas e fuso. "Agora" deve vir do `TimeProvider` injetado na `Application`, com um instante de referência por operação; o `Domain` recebe instantes/datas por parâmetro.
- Instantes (`created_at`, `paid_date`/`received_date`, `revoke_at`, expiração de link) em UTC; datas de negócio informadas pelo usuário como `DateOnly`.
- A implementação ainda deriva mês/ano corrente em UTC no `SharedBillsEndpoint` e converte datas informadas em meia-noite UTC em `EntryCalculations.ResolveEventInstant`. Há também comparações distintas na borda de expiração (`<=` × `<`). **Adequação à ADR 7 pendente em #91**; esse legado não redefine o fuso nem as regras de datas/expiração.

## Onde as regras vivem no código
- Estado encapsulado e validações de entidade (split × person, valores, soft delete): `src/Domain/Entities`.
- Congelamento: hoje os serviços `BillEntryService`/`IncomeEntryService` bloqueiam operações por estado; `BillRecalculation` pula pagos. Os métodos de alteração das entidades não garantem sozinhos esse bloqueio.
- Cálculos (`effective`, `myShare`, `receivable`, saldos, agregações, projeção, recálculo): `src/Domain/Calculations`.
- Orquestração e validação de entrada: serviços em `src/Application/Services`.
- Isolamento por owner: filtros globais do `AppDbContext`. Detalhes em `docs/arquitetura.md`.
