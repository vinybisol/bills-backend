# Schema

Mapa de persistência, não uma segunda definição do banco. As **migrations versionadas em `src/Data/Migrations` são a origem** da evolução do schema. O **SQL gerado a partir delas é a representação autoritativa para a revisão e o intervalo de migrations selecionados**; não manter DDL escrito à mão em paralelo.

## Consultar o SQL das migrations

Para preparar o EF tooling e a configuração local, ver [README — Migrations locais](../README.md#migrations-locais). Na raiz do repositório, com `NEON_CONNECTION_STRING` configurada localmente na sessão PowerShell:

```powershell
dotnet ef migrations script --idempotent --project src\Data --configuration Release --output "$env:TEMP\bills-schema.sql"
```

- `AppDbContextFactory` usa `NEON_CONNECTION_STRING` para configurar o contexto do tooling em Release. Não incluir credenciais em documentação, scripts versionados ou exemplos preenchidos.
- Sem limites explícitos, o comando gera o intervalo da migration inicial até a última disponível na revisão local. Ao revisar outro intervalo, registrar a revisão e os limites utilizados junto à análise.
- O comando **gera um script; não aplica mudanças no banco**. Ser idempotente não atesta quais migrations foram aplicadas nem a ausência de drift no banco implantado.
- O arquivo temporário é um artefato de consulta: **não anexar nem versionar o SQL gerado neste fluxo**. Nenhum SQL gerado acompanha este documento.
- Usar Release evita a sobrescrita atual da conexão no caminho Debug da factory; esse comportamento é um débito do tooling, não uma regra de configuração. Ver [pendências em decisões](decisoes.md).

O modelo EF atual está em `src/Data/Contexts/AppDbContext.cs`; uma alteração nele só passa a compor a evolução versionada quando representada por migration. Confirmar tipos, defaults, índices e constraints no SQL gerado da revisão em análise, não inferi-los deste resumo.

## Tabelas
- **app_user**(id, name, email, firebase_uid, created_at) — identidade própria; provisionado no primeiro acesso autenticado. `firebase_uid` é obrigatório.
- **person**(id, owner_id, name, app_user_id NULL, active, created_at) — pessoa do owner; vínculo por login ainda pendente.
- **category**(id, owner_id, name, active, created_at) — UNIQUE(owner_id,name).
- **bill**(id, owner_id, name, category_id, kind, default_amount, split_ratio, person_id NULL, active, created_at) — `category_id` obrigatório.
- **income**(id, owner_id, name, kind, default_amount, active, created_at).
- **bill_entry**(id, owner_id, bill_id, ref_year, ref_month, planned_amount, actual_amount, split_ratio_snapshot, paid, paid_date, person_id, received, received_date, created_at) — UNIQUE(bill_id,ref_year,ref_month).
- **person_access_link**(id, owner_id, person_id, token_id, expires_at NULL, revoke_at NULL, created_at) — múltiplos links por pessoa; `token_id` UUID único e FK de `person_id` para `person`, com exclusão restrita. Não possui `active` nem `token_hash`. Criado pela migration `20261005224106_Add person link share`.
- **income_entry**(id, owner_id, income_id, ref_year, ref_month, planned_amount, actual_amount, received, received_date, created_at) — UNIQUE(income_id,ref_year,ref_month).

## Persistência física × regras de aplicação

- `owner_id` representa logicamente `app_user.id` (BIGINT), **nunca** o Firebase UID. As migrations atuais não criam FKs de owner para `app_user`; tampouco toda coluna terminada em `_id` implica FK física.
- O isolamento de consultas por owner e a filtragem de cadastros ativos são filtros globais do EF, **não** constraints ou políticas de acesso do PostgreSQL. Cuidados com `IgnoreQueryFilters()` em [arquitetura](arquitetura.md).
- Valores monetários e proporções são hoje `numeric` sem precisão/escala fixadas nas migrations. Não há CHECK físico de faixa de split ou mês nessas tabelas; a aplicação valida esses valores. Não inferir `NUMERIC(12,2)`/`NUMERIC(5,4)` nem arredondamento automático.
- `ref_year`/`ref_month` são `integer`; `paid_date`/`received_date` são instantes `timestamp with time zone`, não colunas `date`. A API recebe datas de negócio como `DateOnly`; adequação temporal à ADR 7 permanece em #91.
- UNIQUE por (molde, ano, mês) protege contra lançamentos duplicados. A projeção pula meses existentes e trata conflito concorrente; não depende de um exemplo SQL com `ON CONFLICT`.
- Snapshots de valores e soft delete por `active` são parte do modelo; congelamento e propagação de recálculo são regras executadas na aplicação/domínio, não triggers de banco.

Regras de negócio e implementação atual: [domínio](dominio.md). Contratos de projeção, recálculo e recebíveis: [API](api.md). Uma lacuna de garantia física não altera as regras das ADRs nem autoriza mudar comportamento.
