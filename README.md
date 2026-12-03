# TaskFlow

API REST de gerenciamento de tarefas para o trabalho acadêmico de Integração DevOps. O backend privilegia simplicidade, separação de responsabilidades e facilidade de evolução pelos demais integrantes da equipe.

## Tecnologias e requisitos

- C#, ASP.NET Core e .NET 10 (SDK 10; runtime ASP.NET Core 10 para execução).
- Entity Framework Core 10.0.14, SQLite e Swagger/OpenAPI com Swashbuckle 6.6.2.
- ILogger e Health Checks nativos do ASP.NET Core; Git para versionamento.
- Acesso ao NuGet na primeira restauração e permissão de escrita no diretório do banco.

## Estrutura

```text
TaskFlow/
├── src/TaskFlow.API/
│   ├── Controllers/     # HTTP e códigos de resposta
│   ├── Models/          # TaskItem e enums
│   ├── DTOs/            # Contratos de entrada e saída
│   ├── Services/        # Regras de negócio e tratamento de exceções
│   ├── Interfaces/      # ITaskService
│   ├── Data/            # AppDbContext e mapeamento EF
│   ├── Migrations/      # Migration inicial e snapshot
│   ├── Program.cs
│   ├── appsettings.json
│   └── TaskFlow.API.csproj
├── tests/               # Reservado, sem testes nesta entrega
├── TaskFlow.sln
├── .gitignore
└── README.md
```

## Execução

Na raiz do projeto:

```sh
dotnet restore TaskFlow.sln
dotnet build TaskFlow.sln --no-restore
dotnet run --project src/TaskFlow.API --no-build --urls http://localhost:5080
```

Swagger: http://localhost:5080/swagger

Health check: http://localhost:5080/health

As migrations são aplicadas automaticamente antes de aceitar requisições. O banco padrão é `src/TaskFlow.API/data/taskflow.db` ao usar o comando acima. Caminhos relativos são resolvidos a partir do content root da aplicação. Bancos e ferramentas locais não são versionados.

### Ambiente usado nesta entrega

Neste computador, o SDK 10.0.302 está em `%USERPROFILE%\.dotnet`, fora do PATH. Na raiz do projeto, execute em PowerShell:

```powershell
& "$env:USERPROFILE\.dotnet\dotnet.exe" restore TaskFlow.sln
& "$env:USERPROFILE\.dotnet\dotnet.exe" build TaskFlow.sln --no-restore
& "$env:USERPROFILE\.dotnet\dotnet.exe" run --project src/TaskFlow.API --no-build --urls http://localhost:5080
```

No WSL, instale o SDK .NET 10 para Linux e execute:

```bash
cd /mnt/c/Users/pedro.estevam/Documents/TaskFlow
dotnet restore TaskFlow.sln
dotnet build TaskFlow.sln --no-restore
dotnet run --project src/TaskFlow.API --no-build --urls http://0.0.0.0:5080
```

A instalação Windows não substitui o SDK Linux. O runtime .NET 8 antigo em `.tools` não é mais necessário. `.tools` permanece ignorado pelo Git.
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

GET aceita os filtros opcionais `status=Pending` e `priority=High`, inclusive combinados: `/api/tasks?status=Pending&priority=High`. A listagem é ordenada por Id. A versão inicial não possui paginação.

## Exemplos JSON

Criar (`POST /api/tasks`, Content-Type: application/json):

```json
{
  "title": "Documentar o backend",
  "description": "Preparar a apresentação acadêmica",
  "priority": "High"
}
```

`description` e `priority` são opcionais na criação. Não envie `status`, Id ou datas; propriedades desconhecidas são rejeitadas.

Atualizar (`PUT /api/tasks/1`):

```json
{
  "title": "Documentar o backend",
  "description": "Revisar exemplos HTTP",
  "status": "InProgress",
  "priority": "Medium"
}
```

PUT exige título; descrição omitida vira null, prioridade omitida vira Medium, e status omitido/null preserva o status atual. Tarefas concluídas podem ter título, descrição e prioridade editados, mantendo Status e CompletedAt.

Concluir: `PATCH /api/tasks/1/complete`, sem corpo. Exemplo de resposta:

```json
{
  "id": 1,
  "title": "Documentar o backend",
  "description": "Revisar exemplos HTTP",
  "status": "Completed",
  "priority": "Medium",
  "createdAt": "2026-12-03T12:00:00Z",
  "updatedAt": "2026-12-03T12:10:00Z",
  "completedAt": "2026-12-03T12:10:00Z"
}
```

Erros utilizam ProblemDetails (`application/problem+json`); validações do binding podem incluir `errors`. Exceções inesperadas retornam 500 sem detalhes internos. Logs de operações incluem apenas o Id, sem título ou descrição.

Logs estruturados são emitidos como JSON no console via ILogger, sem depender do Event Log do Windows.

## Regras de negócio

- Título obrigatório, aparado nas extremidades, com 3 a 100 caracteres após trim; somente espaços é inválido.
- Descrição opcional com até 500 caracteres.
- Nova tarefa sempre Pending; prioridade padrão Medium.
- Status: Pending, InProgress, Completed. Prioridade: Low, Medium, High.
- JSON usa nomes dos enums; números e valores desconhecidos são rejeitados. Filtros também validam valores definidos.
- Conclusão ocorre exclusivamente via PATCH, preenchendo CompletedAt e UpdatedAt em UTC.
- Concluir novamente ou reabrir tarefa concluída retorna 409. PUT pode alternar Pending/InProgress.
- Atualizações preenchem UpdatedAt. Datas lidas do SQLite também são marcadas como UTC.
- Recursos inexistentes retornam 404; conflito de alteração concorrente de status retorna 409.
- Regras ficam em TaskService; ITaskService permite isolar controllers, e TimeProvider permite controlar o relógio em futuros testes. Serviços podem ser exercitados com SQLite em memória e conexão aberta, sem repositórios artificiais.

## Configuração e variáveis de ambiente

| Configuração | Variável | Padrão |
| --- | --- | --- |
| ConnectionStrings:DefaultConnection | `ConnectionStrings__DefaultConnection` | `Data Source=data/taskflow.db` |
| Swagger:Enabled | `Swagger__Enabled` | `true` para demonstração |
| URLs do servidor | `ASPNETCORE_URLS` | padrão do host; use 5080 conforme exemplo |
| Ambiente | `ASPNETCORE_ENVIRONMENT` | Production |
| Logging:LogLevel:Default | `Logging__LogLevel__Default` | Information |

Exemplo PowerShell:

```powershell
$env:ConnectionStrings__DefaultConnection = 'Data Source=C:/dados/taskflow.db'
$env:Swagger__Enabled = 'true'
dotnet run --project src/TaskFlow.API --urls http://localhost:5080
```

Para futura execução em Docker, pode-se configurar `Data Source=/data/taskflow.db` e montar um volume gravável em `/data`, junto com `ASPNETCORE_URLS=http://+:8080`. Swagger pode ser habilitado ou desabilitado em qualquer ambiente. `/health` utiliza HealthCheckService e o check EF Core para verificar conectividade com o banco, sem expor exceções na resposta.

A inicialização automática de migrations atende à demonstração com uma instância; a equipe deve definir a coordenação de migrations antes de escalar para múltiplas instâncias. SQLite mantém o escopo acadêmico simples.

Para criar migrations futuras, com a ferramenta EF 10 instalada:

```sh
dotnet tool install --global dotnet-ef --version 10.0.14
dotnet ef migrations add NomeDaAlteracao --project src/TaskFlow.API
```

## Testes automatizados — a implementar pela equipe

Reservado para xUnit, cobertura e instruções de execução. Nenhum teste automatizado foi incluído.

Validação original em .NET 8, realizada em 03/12/2026: restore e build sem avisos/erros; migration aplicada no primeiro início e reinício idempotente; ausência de alterações pendentes no modelo; criação com 201 e Location; GET, PUT e PATCH com 200; DELETE com 204; filtros combinados; datas UTC; defaults Pending/Medium; entradas inválidas com 400; recursos inexistentes com 404; conclusão repetida, conclusão via PUT e reabertura com 409; Swagger UI e documento OpenAPI acessíveis; health check com banco Healthy. API executada com runtime ASP.NET Core 8.0.34. Não foram realizados testes automatizados, testes de carga, simulação de indisponibilidade do banco ou execução em Docker.

Validação após atualização para .NET 10: restore e build sem avisos/erros; execução no runtime ASP.NET Core 10.0.10; banco existente inicializado sem novas migrations; modelo sem alterações pendentes com EF Core 10.0.14; CRUD, filtros, erros 400/404/409, Swagger UI, OpenAPI e health check validados por HTTP. Execução no WSL não foi validada nesta atualização.

## CI/CD — a implementar pela equipe

Reservado para GitHub Actions e critérios de aprovação.

## Segurança / DevSecOps — a implementar pela equipe

Reservado para Trivy e gestão de vulnerabilidades. Sem credenciais no código.

## Docker — a implementar pela equipe

Reservado para Dockerfile, Compose, volumes e publicação no GHCR.

## Implantação e rollback — a implementar pela equipe

Reservado para deploy local, versionamento de imagens e rollback. Sem push ou implantação remota nesta entrega.


