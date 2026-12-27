# Fluxo Git, release e deploy

Local único das regras operacionais de branch, release e deploy (ADRs 6, 10 e 12–24). As decisões estão nas ADRs; a execução autorizada, na [skill release](../.claude/skills/release/SKILL.md); a configuração dos ambientes e as variáveis dos workflows, no [README](../README.md). Os demais documentos apontam para cá, sem repetir estas regras.

## Sequência de uma release

```text
feature/*  ──squash──►  develop                                   (1 PR por mudança)
feature/release-vX.Y.Z ──squash──► develop                        (CHANGELOG: [Unreleased] → [X.Y.Z])
develop    ──merge commit──►  main                                (PR "Release vX.Y.Z")
git tag -a vX.Y.Z <sha-do-merge> ; git push origin vX.Y.Z         (CD-PROD, aprovação em production)
main       ──merge commit──►  develop                             (back-merge aberto automaticamente)
```

Hotfix: `hotfix/<nome>` a partir de `main` → PR para `main` (merge commit) → tag PATCH → back-merge automático.

## Quem protege cada passo

| Passo | Proteção |
|---|---|
| Origem do PR | Check obrigatório `Branch policy`: `main` ← `develop`/`hotfix/*`; `develop` ← `feature/*`/`main`. Comenta no PR o método de merge esperado. |
| Método em `main` | Ruleset `main`: só merge commit. Sem bypass. |
| Método em `develop` | Ruleset `develop`: squash ou merge commit (o GitHub não distingue pela origem). Siga o comentário do `Branch policy`. |
| Erro de método em `develop`/`main` | Workflow `Merge guard` após o push: abre issue se o commit não tiver os pais esperados. Correção por merge commit explícito, nunca reescrevendo histórico. |
| Tag | Rulesets `Release tags immutable` (sem exclusão/alteração, sem bypass) e `Release tags creation` (somente o mantenedor cria `v*`). |
| Produção | Environment `production`: aprovação obrigatória e somente tags `v*`. |
| Back-merge | Workflow `Back-merge`: após CD-PROD com sucesso, abre PR `main` → `develop` (com `skip-changelog` quando o diff não toca o changelog). Mesclar com merge commit. |

Rebase está desabilitado no repositório. Em emergência, um admin altera a ruleset temporariamente e registra o motivo; não há bypass permanente.

## Pipelines

| Workflow | Disparo | O que faz |
|---|---|---|
| `CI` | PR para qualquer branch; chamado pelos CDs | Build, testes unitários, integração e cobertura. |
| `CD-DEV` | Push em `develop` ou `workflow_dispatch` | CI → imagens `dev-<sha>` com versão `0.0.0-dev.<run>.<tentativa>` → deploy em `development`. Imagens descartáveis, retidas por sete dias (ADR 24). |
| `CD-PROD` | Push da tag `vX.Y.Z` | Valida a tag (formato, anotada, aponta para o commit do run, commit em `main`) e confere a versão com a primeira seção versionada do `CHANGELOG.md` → CI → imagens com a tag e versão `X.Y.Z+<sha curto>` → GitHub Release sem notas nem artefatos → aprovação em `production` → deploy. Merge em `main` sem tag não publica nada. |
| `Back-merge` | CD-PROD com sucesso ou `workflow_dispatch` | Abre o PR `main` → `develop`. |

Cada CD gera suas imagens (API e migrations) **uma vez**, a partir do próprio commit, e as referencia por digest. A imagem de produção é gerada pela tag, não promovida de development (ADR 23).

## Deploy (`_deploy-cloud-run.yml`)

Igual nos dois ambientes, sem build:

1. **Migrations (ADR 6):** atualiza e executa o job de migrations com a imagem do run, pela conexão Neon direta (sem pooler). Falha interrompe o deploy.
2. **Candidata:** implanta a API como revisão sem tráfego.
3. **Gate (ADR 10):** até 10 tentativas; exige `/api/v1/health/live` com a `version` esperada e `/api/v1/health/ready` com sucesso. Falha encerra o deploy e a revisão anterior continua servindo.
4. **Promoção:** move 100% do tráfego para a candidata.

Deploys no mesmo environment são serializados (`concurrency`), sem cancelar o que está em andamento.

## Falhas e nova tentativa

- Não há redeploy manual nem republicação de versão: imagens antigas podem não estar mais no registry (ADR 23).
- **Falha transitória** (rede, GCP, runner): reexecute o mesmo run (`gh run rerun <id> --failed`) enquanto as imagens dele existirem.
- **Falha que exige mudança** (código, migration, configuração versionada): nova versão PATCH com nova tag. A tag publicada nunca é movida, apagada ou recriada.
- Migration aplicada não é revertida automaticamente; investigue o estado do banco antes de qualquer nova tentativa (ADR 6).

## Pré-requisito do back-merge automático

PRs abertos com `GITHUB_TOKEN` não disparam workflows, então os checks obrigatórios nunca rodariam. O workflow usa um GitHub App instalado só neste repositório, com permissões **Contents: Read**, **Pull requests: Read and write** e **Issues: Read and write**:

- variável do repositório `BACKMERGE_APP_CLIENT_ID` — Client ID do App;
- secret do repositório `BACKMERGE_APP_PRIVATE_KEY` — chave privada `.pem` do App.

`workflow_run` só dispara pelo arquivo na branch padrão (`main`). Se a automação falhar, abra o back-merge pela skill release ou por `workflow_dispatch` do `Back-merge`.
