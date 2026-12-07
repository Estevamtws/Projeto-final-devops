# TaskFlow

API REST de gerenciamento de tarefas desenvolvida para o trabalho acadêmico da disciplina **Integração DevOps**. O projeto reúne backend em ASP.NET Core, testes automatizados, Docker, pipeline CI/CD no GitHub Actions, verificações de segurança (DevSecOps) e publicação da imagem no GitHub Container Registry (GHCR).

## Sumário

- [Tecnologias](#tecnologias)
- [Estrutura](#estrutura)
- [Endpoints](#endpoints)
- [Execução local (.NET)](#execução-local-net)
- [Testes automatizados](#testes-automatizados)
- [Docker](#docker)
- [GitHub Flow: branches e Pull Requests](#github-flow-branches-e-pull-requests)
- [CI/CD](#cicd)
- [DevSecOps](#devsecops)
- [Publicação no GHCR e deploy](#publicação-no-ghcr-e-deploy)
- [Rollback](#rollback)
- [Demonstração de falha e correção](#demonstração-de-falha-e-correção)
- [Logs e Health Check](#logs-e-health-check)
- [Comandos essenciais da apresentação](#comandos-essenciais-da-apresentação)
- [Integrante 2 — Git, CI e testes automatizados](#integrante-2--git-ci-e-testes-automatizados)
- [Integrante 3 — Docker, CD, DevSecOps e observabilidade](#integrante-3--docker-cd-devsecops-e-observabilidade)
- [Configurações manuais no GitHub](#configurações-manuais-no-github)
- [Evidências](#evidências)

## Tecnologias

- C#, ASP.NET Core e .NET 10; Entity Framework Core 10 com SQLite; Swagger (Swashbuckle).
- xUnit e `Microsoft.AspNetCore.Mvc.Testing` para testes automatizados.
- `ILogger` (logs JSON no console) e Health Checks nativos do ASP.NET Core.
- Docker (multi-stage) e Docker Compose.
- GitHub Actions (CI/CD), Trivy e auditoria NuGet (DevSecOps), GHCR (registro de imagens), Dependabot.

## Estrutura

```text
.
├── .github/
│   ├── workflows/
│   │   ├── ci.yml          # Pipeline principal: CI -> Segurança -> CD
│   │   ├── security.yml    # Reutilizável: NuGet + Trivy
│   │   └── cd.yml          # Reutilizável: publicação no GHCR (somente main)
│   └── dependabot.yml      # Atualizações semanais (NuGet, Actions, Docker)
├── src/TaskFlow.API/       # API (Controllers, Services, Models, DTOs, Data, Migrations)
├── tests/TaskFlow.Tests/   # Testes xUnit
├── scripts/demo-failure.ps1# Falha controlada para a apresentação
├── Dockerfile
├── compose.yaml
└── TaskFlow.sln
```

## Endpoints

| Método | Rota | Respostas |
| --- | --- | --- |
| GET | `/api/tasks` | 200, 400 |
| GET | `/api/tasks/{id}` | 200, 404 |
| POST | `/api/tasks` | 201 com Location, 400 |
| PUT | `/api/tasks/{id}` | 200, 400, 404, 409 |
| DELETE | `/api/tasks/{id}` | 204, 404, 409 |
| PATCH | `/api/tasks/{id}/complete` | 200, 404, 409 |
| GET | `/health` | 200 saudável, 503 indisponível |
| GET | `/api/version` | 200 com nome, versão e SHA do commit |

GET aceita os filtros opcionais `status=Pending` e `priority=High`, inclusive combinados: `/api/tasks?status=Pending&priority=High`.

Criar (`POST /api/tasks`):

```json
{ "title": "Documentar o backend", "description": "Preparar a apresentação", "priority": "High" }
```

Atualizar (`PUT /api/tasks/1`):

```json
{ "title": "Documentar o backend", "description": "Revisar exemplos", "status": "InProgress", "priority": "Medium" }
```

Concluir: `PATCH /api/tasks/1/complete`, sem corpo.

Erros utilizam ProblemDetails (`application/problem+json`). Exceções inesperadas retornam 500 sem detalhes internos.

### Regras de negócio

- Título obrigatório, com 3 a 100 caracteres após remover espaços das extremidades.
- Descrição opcional com até 500 caracteres.
- Nova tarefa sempre `Pending`; prioridade padrão `Medium`.
- Status: `Pending`, `InProgress`, `Completed`. Prioridade: `Low`, `Medium`, `High`.
- Conclusão somente via `PATCH`; concluir novamente ou reabrir tarefa concluída retorna 409.
- Recursos inexistentes retornam 404.

## Execução local (.NET)

Requisito: SDK .NET 10.

```bash
dotnet restore
dotnet build
dotnet run --project src/TaskFlow.API --urls http://localhost:5080
```

Swagger: http://localhost:5080/swagger. As migrations são aplicadas automaticamente na inicialização; o banco local fica em `src/TaskFlow.API/data/taskflow.db` (não versionado).

### Configuração por variáveis de ambiente

| Configuração | Variável | Padrão |
| --- | --- | --- |
| Conexão SQLite | `ConnectionStrings__DefaultConnection` | `Data Source=data/taskflow.db` (Docker: `/data/taskflow.db`) |
| Swagger | `Swagger__Enabled` | `true` |
| Porta HTTP (Docker) | `ASPNETCORE_HTTP_PORTS` | `8080` |
| Ambiente | `ASPNETCORE_ENVIRONMENT` | `Production` |
| Nível de log | `Logging__LogLevel__Default` | `Information` |

## Testes automatizados

Projeto `tests/TaskFlow.Tests` (xUnit), incluído na solução. Cada teste de regra de negócio usa um banco SQLite **em memória** próprio; os testes HTTP sobem a API com um arquivo SQLite temporário. O banco da aplicação nunca é usado.

```bash
dotnet test
```

| Teste | O que verifica |
| --- | --- |
| `CreateAsync_ValidTask_ReturnsPendingTaskWithId` | Criar tarefa válida (status inicial `Pending`) |
| `CreateAsync_WithoutTitle_ThrowsBadRequestAndDoesNotSave` (3 casos) | Impedir tarefa sem título (`null`, vazio, espaços) |
| `GetByIdAsync_NonexistentTask_ThrowsNotFound` | Buscar tarefa inexistente (404) |
| `UpdateAsync_ExistingTask_ChangesFieldsAndSetsUpdatedAt` | Atualizar tarefa |
| `CompleteAsync_PendingTask_MarksAsCompleted` | Concluir tarefa (e 409 ao concluir de novo) |
| `DeleteAsync_ExistingTask_RemovesIt` | Excluir tarefa |
| `Health_WhenDatabaseIsAvailable_Returns200Healthy` | `GET /health` |
| `Version_ReturnsApplicationNameAndVersion` | `GET /api/version` |
| `PostTask_WithoutTitle_Returns400` | Validação via HTTP |

## Docker

A imagem usa build multi-stage (`sdk:10.0` → `aspnet:10.0`), compila em Release, expõe a porta 8080, executa com o usuário não root `app` e grava o SQLite no volume `/data`.

```bash
docker build -t taskflow:local .
docker compose up -d
docker compose ps
docker compose logs
```

- Swagger: http://localhost:8080/swagger
- Health: http://localhost:8080/health
- Versão: http://localhost:8080/api/version

Não é necessário criar arquivo `.env`: o `compose.yaml` define valores padrão. A imagem é escolhida pela variável `TASKFLOW_IMAGE` (padrão `taskflow:local`). O banco fica no volume nomeado `taskflow_taskflow-data`, preservado em `docker compose up -d --force-recreate` e em `docker compose down`. **Somente `docker compose down -v` apaga os dados.**

Opcional: para que a imagem local exiba o commit em `/api/version`, use `docker build --build-arg GIT_SHA=$(git rev-parse HEAD) -t taskflow:local .` (sem isso, o commit aparece como `unknown`). No pipeline, o SHA é sempre informado.

## GitHub Flow: branches e Pull Requests

1. `main` é sempre estável e é a única branch que publica imagens.
2. Todo trabalho é feito em uma branch curta a partir da `main`: `feature/<nome>`, `fix/<nome>` ou `hotfix/<nome>`.
3. Cada push na branch executa o CI e a Segurança (sem publicar nada).
4. Abre-se um Pull Request para `main`; o pipeline roda novamente sobre o PR.
5. Com o pipeline verde (e revisão de um colega), o PR é mergeado. O push resultante na `main` executa CI → Segurança → CD e publica a imagem.

## CI/CD

Estrutura escolhida: **um único pipeline disparado** (`.github/workflows/ci.yml`, nome "CI/CD"), que chama os workflows reutilizáveis `security.yml` e `cd.yml`. A ordem é garantida por `needs`, sem execuções duplicadas:

```text
push / pull_request
      │
      ▼
CI - Build, testes e artefato ──► Segurança (NuGet + Trivy) ──► CD - Publicar no GHCR
   (ci.yml)                          (security.yml)                (cd.yml, só push na main)
```

Gatilhos: push em `main`, `feature/**`, `fix/**`, `hotfix/**`, `demo/**`; pull requests para `main`; execução manual.

**CI** (job "CI - Build, testes e artefato"): checkout → setup do .NET 10 → `dotnet restore` → `dotnet build` (Release) → `dotnet test` → relatório dos testes (resumo da execução + artefato `test-results` com `.trx` e `.html`) → `dotnet publish` → artefato `taskflow-api-<sha>`. Erro de compilação ou teste interrompe o pipeline.

**CD** (job "CD / Publicar imagem no GHCR"): só executa em push na `main`, depois que CI e Segurança passaram. Baixa o `.tar` da imagem aprovada pelo Trivy, confere que o ID é o mesmo escaneado, autentica no GHCR com `GITHUB_TOKEN` e publica as tags `latest` e `<SHA completo do commit>`. Branches de feature (incluindo `feature/demo-failure`) e PRs **nunca** publicam imagens.

## DevSecOps

Executado em todo push/PR (workflow `security.yml`), após o CI:

| Verificação | Ferramenta | Bloqueia o pipeline quando | Relatório |
| --- | --- | --- | --- |
| Dependências NuGet vulneráveis (diretas e transitivas) | `dotnet list package --vulnerable` | houver vulnerabilidade High ou Critical | log + artefato `nuget-audit-report` |
| Imagem Docker | Trivy (imagem oficial, versão fixada por digest) | houver HIGH/CRITICAL **com correção disponível** | log (tabela) + resumo + artefato `trivy-reports` |

- Vulnerabilidades HIGH/CRITICAL **sem correção disponível** são listadas explicitamente no log, no resumo da execução e em `trivy-unfixed.txt`, com aviso, sem bloquear.
- O Trivy escaneia o mesmo arquivo `.tar` que o CD publica: a imagem publicada é exatamente a imagem analisada.
- Nenhuma credencial é armazenada nos workflows; o GHCR usa o `GITHUB_TOKEN` com permissão mínima (`packages: write` apenas no job de publicação).
- O Dependabot (`.github/dependabot.yml`) abre PRs semanais para NuGet, GitHub Actions e imagens Docker, sem merge automático.
- O `.gitignore` e o `.dockerignore` excluem `.env`, bancos SQLite, logs, `bin/obj`, resultados de testes e arquivos de chaves.

## Publicação no GHCR e deploy

Imagem: `ghcr.io/estevamtws/projeto-final-devops` (o nome é convertido para minúsculas no workflow).

Tags publicadas em cada push aprovado na `main`:

- `ghcr.io/estevamtws/projeto-final-devops:latest`
- `ghcr.io/estevamtws/projeto-final-devops:<SHA completo do commit>`

Deploy local da imagem publicada (PowerShell):

```powershell
$env:TASKFLOW_IMAGE="ghcr.io/estevamtws/projeto-final-devops:latest"
docker compose pull
docker compose up -d --force-recreate
```

Depois consulte http://localhost:8080/api/version: o campo `commit` mostra o SHA da imagem em execução. Para voltar à imagem local: `Remove-Item Env:TASKFLOW_IMAGE` e `docker compose up -d --force-recreate`.

Em Bash, use `export TASKFLOW_IMAGE=...` e `unset TASKFLOW_IMAGE`.

## Rollback

O rollback consiste em executar uma imagem anterior do GHCR, identificada pelo SHA do commit (lista de tags em *Packages* → `projeto-final-devops` no GitHub):

```powershell
docker pull ghcr.io/estevamtws/projeto-final-devops:<SHA_ANTERIOR>
$env:TASKFLOW_IMAGE="ghcr.io/estevamtws/projeto-final-devops:<SHA_ANTERIOR>"
docker compose up -d --force-recreate
```

Confirme em http://localhost:8080/api/version que o `commit` mudou para `<SHA_ANTERIOR>`. Os dados continuam no volume.

Requisitos e limitações:

- É preciso ter **pelo menos duas imagens publicadas** (dois pushes aprovados na `main`).
- As versões precisam ter **esquemas de banco compatíveis**. As migrations são aplicadas na inicialização e não são revertidas automaticamente; uma versão antiga pode não funcionar com um banco migrado por uma versão mais nova.

## Demonstração de falha e correção

O script `scripts/demo-failure.ps1` altera temporariamente uma regra de negócio real (nova tarefa criada como `InProgress` em vez de `Pending`), fazendo falhar o teste `CreateAsync_ValidTask_ReturnsPendingTaskWithId`. O script verifica se o diretório de trabalho está limpo, recusa a `main`, só executa na branch `feature/demo-failure`, informa o arquivo alterado e **não** faz commit nem push.

Fluxo completo (PowerShell):

```powershell
git checkout -b feature/demo-failure
.\scripts\demo-failure.ps1
dotnet test
git add .
git commit -m "test: demonstrate pipeline failure"
git push -u origin feature/demo-failure
```

No GitHub Actions: o job de CI falha em "Executar testes automatizados"; Segurança e CD são ignorados. Correção:

```powershell
git revert HEAD --no-edit
dotnet test
git push
```

Se o Windows bloquear o script ("execution of scripts is disabled"), execute antes, na mesma janela: `Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass`.

## Logs e Health Check

- Logs estruturados em JSON via `ILogger`, no console do container: inicialização (com versão e commit), criação, atualização, conclusão e exclusão de tarefas (apenas o Id) e erros inesperados.
- `GET /health` usa Health Checks nativos com verificação do banco (EF Core): 200 `Healthy` ou 503 `Unhealthy`, sem detalhes de exceções.

```bash
docker compose logs
docker compose logs -f api
```

## Comandos essenciais da apresentação

```powershell
dotnet test
docker build -t taskflow:local .
docker compose up -d
docker compose ps
docker compose logs
Invoke-RestMethod -Method Post -Uri http://localhost:8080/api/tasks -ContentType "application/json" -Body '{"title":"Apresentar o TaskFlow"}'
Invoke-RestMethod http://localhost:8080/api/tasks
Invoke-RestMethod http://localhost:8080/health
Invoke-RestMethod http://localhost:8080/api/version
docker compose up -d --force-recreate
Invoke-RestMethod http://localhost:8080/api/tasks
```

## Integrante 2 — Git, CI e testes automatizados

Executar em PowerShell, na ordem:

1. Clonar e testar localmente:

```powershell
git clone https://github.com/Estevamtws/Projeto-final-devops.git
cd Projeto-final-devops
dotnet restore
dotnet build
dotnet test
```

2. Criar a branch de demonstração e provocar a falha:

```powershell
git checkout main
git checkout main
git checkout -b feature/demo-failure
.\scripts\demo-failure.ps1
dotnet test
git add .
git commit -m "test: demonstrate pipeline failure"
git push -u origin feature/demo-failure
```

3. No GitHub → **Actions** → execução "CI/CD" da branch `feature/demo-failure`: mostrar o job "CI - Build, testes e artefato" falhando em "Executar testes automatizados", o resumo com o teste que falhou e os jobs de Segurança/CD ignorados.

4. Corrigir:

```powershell
git revert HEAD --no-edit
dotnet test
git push
```

5. Em **Actions**, mostrar a nova execução verde, o resumo dos testes e os artefatos `test-results` e `taskflow-api-<sha>`.

6. No GitHub, abrir um **Pull Request** de `feature/demo-failure` para `main`, mostrar as verificações do PR passando e fazer o merge (GitHub Flow). O merge dispara o CD (parte do Integrante 3).

## Integrante 3 — Docker, CD, DevSecOps e observabilidade

Executar em PowerShell, na raiz do repositório, na ordem:

1. Build e execução local:

```powershell
docker build -t taskflow:local .
docker compose up -d
docker compose ps
docker compose logs
```

2. Abrir http://localhost:8080/swagger, http://localhost:8080/health e http://localhost:8080/api/version. Criar uma tarefa e mostrar os logs:

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:8080/api/tasks -ContentType "application/json" -Body '{"title":"Apresentar o TaskFlow"}'
docker compose logs api
```

3. Mostrar a persistência dos dados após recriar o container:

```powershell
docker compose up -d --force-recreate
Invoke-RestMethod http://localhost:8080/api/tasks
```

4. No GitHub → **Actions** → execução "CI/CD" da `main` (após o merge do Integrante 2): mostrar os jobs "Segurança / Dependências NuGet vulneráveis", "Segurança / Imagem Docker (Trivy)" (tabela do Trivy, vulnerabilidades sem correção, artefato `trivy-reports`) e "CD / Publicar imagem no GHCR". Depois mostrar o pacote em **Packages** com as tags `latest` e SHA.

5. Deploy da imagem publicada:

```powershell
$env:TASKFLOW_IMAGE="ghcr.io/estevamtws/projeto-final-devops:latest"
docker compose pull
docker compose up -d --force-recreate
Invoke-RestMethod http://localhost:8080/api/version
```

6. Rollback para a imagem anterior (substituir `<SHA_ANTERIOR>` por uma tag SHA listada em Packages):

```powershell
docker pull ghcr.io/estevamtws/projeto-final-devops:<SHA_ANTERIOR>
$env:TASKFLOW_IMAGE="ghcr.io/estevamtws/projeto-final-devops:<SHA_ANTERIOR>"
docker compose up -d --force-recreate
Invoke-RestMethod http://localhost:8080/api/version
Invoke-RestMethod http://localhost:8080/api/tasks
```

7. Voltar à imagem local e encerrar:

```powershell
Remove-Item Env:TASKFLOW_IMAGE
docker compose up -d --force-recreate
docker compose down
```

## Configurações manuais no GitHub

1. **Proteção da `main`** (Settings → Branches → Add rule para `main`): exigir Pull Request antes do merge e exigir os status checks `CI - Build, testes e artefato`, `Segurança / Dependências NuGet vulneráveis` e `Segurança / Imagem Docker (Trivy)` (aparecem na lista após a primeira execução).
2. **Visibilidade do pacote**: após a primeira publicação, em *Packages* → `projeto-final-devops` → *Package settings* → *Change visibility* → **Public**, para permitir `docker pull` sem login. (Alternativa: `docker login ghcr.io` com um token pessoal com escopo `read:packages`.)
3. **Dependabot**: em Settings → Code security, manter *Dependabot alerts* e *security updates* habilitados.

Nenhum secret adicional é necessário: o pipeline usa apenas o `GITHUB_TOKEN`.

## Evidências

| Evidência | Link |
| --- | --- |
| Execução do CI com falha (`feature/demo-failure`) | _a preencher_ |
| Execução do CI corrigida (`feature/demo-failure`) | _a preencher_ |
| Pull Request para `main` | _a preencher_ |
| Execução CI/CD completa na `main` (CI → Segurança → CD) | _a preencher_ |
| Relatório do Trivy (artefato `trivy-reports`) | _a preencher_ |
| Pacote no GHCR (tags `latest` e SHA) | _a preencher_ |
| Rollback (`/api/version` antes/depois) | _a preencher_ |
