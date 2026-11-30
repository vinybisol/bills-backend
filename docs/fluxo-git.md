# Fluxo Git e release (cola)

Resumo operacional das ADRs 12–17. A regra está nas ADRs; a execução autorizada, na [skill release](../.claude/skills/release/SKILL.md).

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

## Pré-requisito do back-merge automático

PRs abertos com `GITHUB_TOKEN` não disparam workflows, então os checks obrigatórios nunca rodariam. O workflow usa um GitHub App instalado só neste repositório, com permissões **Contents: Read**, **Pull requests: Read and write** e **Issues: Read and write**:

- variável do repositório `BACKMERGE_APP_CLIENT_ID` — Client ID do App;
- secret do repositório `BACKMERGE_APP_PRIVATE_KEY` — chave privada `.pem` do App.

`workflow_run` só dispara pelo arquivo na branch padrão (`main`): a automação passa a valer depois que o workflow for liberado. Até lá, ou se falhar, abra o back-merge pela skill release ou por `workflow_dispatch` do `Back-merge`.
