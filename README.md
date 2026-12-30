# Conexão Solidária: API de Campanhas

API do Hackathon FIAP (Fase 5) para campanhas de arrecadação e doações. .NET 10, PostgreSQL 17 e RabbitMQ 4.3.

[![Diagrama da arquitetura: API de Campanhas, PostgreSQL, RabbitMQ, Worker de Doações e observabilidade](docs/arquitetura.png)](docs/arquitetura.png)

O que está tracejado ainda está em desenvolvimento pelo grupo.

## Stack

- .NET 10, com Minimal APIs
- PostgreSQL 17 com Entity Framework Core (Npgsql)
- RabbitMQ 4.3, com `RabbitMQ.Client` e outbox
- JWT com os papéis `GestorONG` e `Doador`, e senha com BCrypt
- Serilog em JSON, OpenTelemetry com métricas para o Prometheus, Swagger e health checks
- xUnit, Shouldly, NSubstitute e Testcontainers nos testes

## Estrutura de pastas

```text
src/
├── ConexaoSolidaria.API/              # rotas, autenticação, erros, Swagger e health
│   ├── Campanhas/                     # campanhas, painel e doações
│   ├── Identidade/                    # login e cadastro de doador
│   └── Configuration/
├── ConexaoSolidaria.Application/      # casos de uso, um por pasta
│   ├── Campanhas/
│   ├── Identidade/
│   └── Compartilhado/
├── ConexaoSolidaria.Domain/           # entidades, regras e exceções
│   ├── Campanhas/
│   ├── Identidade/
│   └── Compartilhado/
└── ConexaoSolidaria.Infrastructure/   # banco, broker e segurança
    ├── Campanhas/                     # persistência, outbox e mensageria
    ├── Identidade/                    # persistência, JWT, BCrypt e gestor inicial
    ├── Compartilhado/                 # DbContext, migrations, conexão com o broker e saúde
    └── DependencyInjection/
tests/
├── ConexaoSolidaria.UnitTests/
└── ConexaoSolidaria.IntegrationTests/
```

## Rotas

| Método | Rota | Acesso |
|---|---|---|
| POST | `/api/v1/auth/login` | público, com limite de chamadas |
| POST | `/api/v1/doadores` | público, com limite de chamadas |
| POST | `/api/v1/campanhas` | `GestorONG` |
| PUT | `/api/v1/campanhas/{id}` | `GestorONG` |
| GET | `/api/v1/campanhas` | `GestorONG` |
| GET | `/api/v1/campanhas/{id}` | `GestorONG` |
| GET | `/api/v1/painel/campanhas` | público |
| POST | `/api/v1/doacoes` | `Doador` |

Além delas, há `/health`, `/health/live`, `/health/ready` e [`/metrics`](#métricas), sem autenticação.

## Subir com Docker

```bash
cp .env.example .env      # troque as duas senhas e preencha JWT_KEY e GESTOR_PASSWORD antes de continuar
docker compose up -d --build
```

| Serviço | Endereço |
|---|---|
| API: processo no ar | <http://localhost:8080/health/live> |
| API: pronta para receber tráfego | <http://localhost:8080/health/ready> |
| API: mesma resposta do `ready` | <http://localhost:8080/health> |
| Métricas, no formato do Prometheus | <http://localhost:8080/metrics> |
| Swagger | <http://localhost:8080/swagger> |
| UI do RabbitMQ (usuário `conexao_solidaria`) | <http://localhost:15672> |
| PostgreSQL (banco e usuário `conexao_solidaria`) | `localhost:5433` |
| RabbitMQ (AMQP) | `localhost:5673` |

A API aplica as migrations e declara as filas ao subir. Com o PostgreSQL parado, `ready` responde 503 e `live` continua
em 200. O RabbitMQ parado não afeta nenhum dos dois.

Na primeira subida com o banco vazio, o log traz um `Error` do EF Core (evento 20102, consulta a
`__EFMigrationsHistory`, que ainda não existe). É esperado se depois vier `Migrations aplicadas`.

Na primeira subida também podem sair avisos (`Warning`) de RabbitMQ indisponível (evento 2001), porque a API não espera
o broker. É esperado se depois vier `Topologia do RabbitMQ declarada`.

Se `/health/ready` for consultado enquanto a API ainda se prepara, o log traz `Error` do health check (evento 103) e da
requisição respondida com 503. É esperado se depois o `ready` responder 200.

Para parar: `docker compose down`. Os dados ficam nos volumes.

### Se o RabbitMQ não subir

```bash
docker compose ps -a               # mostra o estado de cada serviço
docker compose logs rabbitmq       # mostra o motivo
docker compose up -d               # liga de novo o que parou
```

Porta ocupada aparece como erro na saída do próprio `docker compose up`, e `logs rabbitmq` fica vazio: troque `RABBITMQ_PORT`
ou `RABBITMQ_UI_PORT` no `.env` e rode `docker compose up -d`. Na primeira subida, a API nem chega a iniciar.

Se a API já estava no ar, ela continua aceitando doações. As que foram feitas nesse meio-tempo saem sozinhas, em até 90 s depois que o RabbitMQ voltar.
Não use `docker compose down -v` para tentar resolver: ele apaga os volumes, com todas as contas, campanhas e doações.

## Rodar com `dotnet run`

Para desenvolver, a API roda no computador e só o PostgreSQL e o RabbitMQ ficam no Docker. É preciso o SDK do .NET 10.
Preencha o `.env` como na seção anterior: o `docker compose` exige todas as variáveis, mesmo para subir só esses dois.

```bash
docker compose up -d postgres rabbitmq
```

A API não lê o `.env`. Guarde a configuração nos `user-secrets`, que ficam fora do repositório, trocando os valores entre
`< >` (entre aspas simples, no Git Bash ou no PowerShell). As senhas do banco e do broker são as do `.env`:

```bash
dotnet user-secrets set --project src/ConexaoSolidaria.API "ConnectionStrings:DefaultConnection" 'Host=localhost;Port=5433;Database=conexao_solidaria;Username=conexao_solidaria;Password=<POSTGRES_PASSWORD>'
dotnet user-secrets set --project src/ConexaoSolidaria.API "RabbitMq:Username" 'conexao_solidaria'
dotnet user-secrets set --project src/ConexaoSolidaria.API "RabbitMq:Password" '<RABBITMQ_PASSWORD>'
dotnet user-secrets set --project src/ConexaoSolidaria.API "Jwt:Key" '<chave com 32 bytes ou mais>'
dotnet user-secrets set --project src/ConexaoSolidaria.API "Seed:GestorEmail" 'gestor@example.com'
dotnet user-secrets set --project src/ConexaoSolidaria.API "Seed:GestorPassword" '<senha de 8 caracteres ou mais>'
dotnet run --project src/ConexaoSolidaria.API
```

A API sobe em <http://localhost:5080>, com o Swagger em <http://localhost:5080/swagger>. O
[`launchSettings.json`](src/ConexaoSolidaria.API/Properties/launchSettings.json) define o ambiente `Development` (sem ele os
`user-secrets` não são lidos), liga o Swagger e usa a porta 5673 do RabbitMQ. Se você mudou as portas no `.env`, ajuste a
connection string e, para o RabbitMQ, o `launchSettings.json`.

## Entrar como gestor pelo Swagger

1. Em `POST /api/v1/auth/login`, envie o `GESTOR_EMAIL` e a `GESTOR_PASSWORD` do seu `.env`.
2. Copie o `accessToken` da resposta.
3. Clique em **Authorize**, cole o token (sem a palavra `Bearer`) e confirme. Ele vale por 60 minutos.

O doador se cadastra em `POST /api/v1/doadores` e entra pelo mesmo login.

Os quatro campos do cadastro são obrigatórios:

- `nomeCompleto`: de 3 a 150 caracteres, sem contar os espaços das pontas, e sem quebra de linha ou outro caractere de
  controle;
- `email`: até 254 caracteres, sem acentos, com `@` e ponto no domínio. É guardado em minúsculas e não pode repetir
  (409);
- `cpf`: 11 dígitos ou no formato `000.000.000-00`, com dígitos verificadores válidos. Sequências como `111.111.111-11`
  são recusadas;
- `senha`: pelo menos 8 caracteres e no máximo 72 bytes em UTF-8 (letras acentuadas e emojis ocupam mais de um byte).
  Não pode ser só espaços.

A conta do gestor vem da configuração e é conferida a cada subida:

- trocar `GESTOR_PASSWORD` e recriar a API (`docker compose up -d`) atualiza a senha;
- trocar `GESTOR_EMAIL` cria outro gestor e **não** remove o antigo;
- se o e-mail já for de um doador, nada muda e o log traz um `Error` (evento 1102);
- trocar `JWT_KEY` invalida os tokens já emitidos. Todas as réplicas precisam da mesma chave.

## Criar uma campanha pelo Swagger

Depois do **Authorize** com o token do gestor:

1. Em `POST /api/v1/campanhas`, envie o exemplo. A resposta 201 traz o `id`.
2. Para editar, use `PUT /api/v1/campanhas/{id}` com os seis campos, não só o que mudou.
3. `GET /api/v1/campanhas` lista as de todos os status. `GET /api/v1/painel/campanhas` é público e mostra só as `Ativa`.

As duas listas aceitam `pagina` (de 1 a 1000000, padrão 1) e `tamanhoPagina` (de 1 a 100, padrão 20).

Todos os campos são obrigatórios:

- `titulo`: de 3 a 150 caracteres, sem quebra de linha;
- `descricao`: de 1 a 2000 caracteres;
- `dataInicio` e `dataFim`: data, hora e fuso, como `2027-01-31T23:59:59-03:00` ou `2027-02-01T02:59:59Z`. Sem o fuso, a
  resposta é 400. A API guarda e devolve em UTC, sem fração de segundo;
- `dataFim`: não pode ser anterior a `dataInicio` nem estar no passado. Na edição, o passado só é recusado se a data mudou:
  uma campanha vencida ainda pode ser concluída;
- `metaFinanceira`: maior que zero, com até 2 casas decimais;
- `status`: `Ativa`, `Concluida` ou `Cancelada`, escrito exatamente assim. Pode mudar em qualquer sentido.

A campanha não se encerra sozinha: vencida, ela continua `Ativa` e no painel até o gestor mudar o status.

## Doar pelo Swagger

1. Cadastre um doador em `POST /api/v1/doadores` e entre com ele em `POST /api/v1/auth/login`.
2. Em **Authorize**, clique em **Logout** para tirar o token do gestor e cole o do doador. O gestor não doa: a resposta é 403.
3. Em `POST /api/v1/doacoes`, troque o `idCampanha` do exemplo pelo `id` de uma campanha e envie. A resposta é 202.
   Antes da `dataInicio` da campanha, é 422, e a campanha do exemplo começa em 10/01/2027: para doar antes desse dia, crie uma
   com `dataInicio` no passado.

Os dois campos são obrigatórios:

- `idCampanha`: a campanha precisa estar `Ativa` e entre `dataInicio` e `dataFim`; senão, a resposta é 422. Se não existir, 404;
- `valorDoacao`: maior que zero, com até 2 casas decimais, e no máximo 999999999.99.

O doador é o dono do token: um `doadorId` no corpo é ignorado. A doação aceita é definitiva: vale mesmo se a campanha for
cancelada em seguida, e passar da meta não impede novas doações. Enviar duas vezes registra duas doações.

## Ver a mensagem no RabbitMQ

A API grava a doação e o evento na mesma transação e publica o evento em segundos. Na UI do RabbitMQ (usuário
`conexao_solidaria`, senha `RABBITMQ_PASSWORD` do `.env`), abra **Queues and Streams** → `arrecadacao.doacao-recebida` →
**Get messages**. Aumente o campo **Messages** antes de clicar: o padrão mostra só a mensagem mais antiga. Com o Worker
ligado, a mensagem sai da fila em instantes: pare-o antes, para vê-la.

Em **Ack Mode**, deixe **Nack message requeue true**, que devolve a mensagem à fila sem contar como falha. Não use
**Reject requeue true**: cada leitura conta no limite de 5 entregas, e, lida várias vezes, a mensagem vai para a DLQ
(`arrecadacao.doacao-recebida.dlq`).

Para testar com o broker parado:

```bash
docker compose stop rabbitmq     # a doação continua respondendo 202
docker compose start rabbitmq    # em até 90 s, as mensagens chegam à fila sozinhas
```

Enquanto o broker está fora, os eventos esperam na tabela `campanhas.outbox`, com `publicado_em` nulo, e o log traz avisos
(`Warning`) dos eventos 2001, 2002 ou 2004. Nenhum evento é descartado, mas uma mensagem pode chegar repetida, com o mesmo
`doacaoId`.

## Ver o total arrecadado mudar

Só o Worker grava o total: doar não muda o painel. Enquanto o Worker não existe, simule o processamento de uma doação de
R$ 150,00 com o SQL do contrato, trocando o id.
No Windows, rode o bloco no Git Bash: o PowerShell não aceita o `<<`.

```bash
docker compose exec -T postgres psql -U conexao_solidaria -v campanha_id=COLE_O_ID_AQUI <<'SQL'
WITH nova AS (
    INSERT INTO arrecadacao.doacoes_processadas (doacao_id, campanha_id, valor)
    VALUES (gen_random_uuid(), :'campanha_id', 150.00)
    RETURNING campanha_id, valor
)
INSERT INTO arrecadacao.totais_campanha AS t (campanha_id, valor_total, atualizado_em)
SELECT campanha_id, valor, now() FROM nova
ON CONFLICT (campanha_id) DO UPDATE
SET valor_total = t.valor_total + EXCLUDED.valor_total,
    atualizado_em = EXCLUDED.atualizado_em;
SQL
```

Consulte `GET /api/v1/painel/campanhas` de novo: `valorTotalArrecadado` aumenta a cada execução.

## Limite de login e cadastro

As duas rotas dividem 20 chamadas por minuto por IP. Acima disso, a resposta é 429 com `Retry-After`.

A API usa o IP da conexão e ignora `X-Forwarded-For`, para o limite não ser burlado. Por isso, no Docker todos os clientes do
computador dividem o mesmo limite, e no Kubernetes por port-forward, NodePort ou Ingress também. O contador é por réplica.
Para uma demonstração ou teste de carga, aumente `AUTH_PERMIT_LIMIT` no `.env` (no Kubernetes, `RateLimiting__AuthPermitLimit`).

## Testes

```bash
dotnet test tests/ConexaoSolidaria.UnitTests          # sem Docker
dotnet test tests/ConexaoSolidaria.IntegrationTests   # exige Docker
dotnet test tests/ConexaoSolidaria.UnitTests -p:CollectCoverage=true   # falha abaixo de 80% em Domain ou Application
```

## CI/CD

| Workflow | Quando roda | O que faz |
|---|---|---|
| [`ci.yml`](.github/workflows/ci.yml) | pull request e push na `main` | compila, roda os testes de unidade e gera a imagem Docker |
| [`test.yml`](.github/workflows/test.yml) | pull request | testes de integração e smoke test do `docker compose` |
| [`lint.yml`](.github/workflows/lint.yml) | pull request | roda o `dotnet format` e envia a correção para a branch do PR |
| [`security.yml`](.github/workflows/security.yml) | pull request, push na `main` e toda segunda | relatório de pacotes NuGet, imagem, segredos e CodeQL |
| [`ecr-push.yml`](.github/workflows/ecr-push.yml) | push na `main` e tag `v*` | testa, publica a imagem no ECR e atualiza o EKS |

O `ecr-push.yml` fica pulado até existir a variável de repositório `AWS_ROLE_ARN`. O que falta criar na AWS e no Kubernetes para
ligá-lo está em [docs/cd-infraestrutura.md](docs/cd-infraestrutura.md).

Quando o `lint.yml` envia uma correção, rode `git pull` antes de continuar. O CI não roda de novo para esse commit, só no
próximo push.

## Métricas

O Prometheus lê `/metrics` na porta 8080, sem autenticação. A rota é para uso dentro do cluster: não a publique no Ingress.
As chamadas a `/health*` e ao próprio `/metrics` não são contadas.

Consultas para o Grafana:

| Gráfico | Consulta |
|---|---|
| Requisições por segundo, por rota | `sum by (http_route) (rate(http_server_request_duration_seconds_count[1m]))` |
| Erros por segundo, por rota e status | `sum by (http_route, http_response_status_code) (rate(http_server_request_duration_seconds_count{http_response_status_code=~"[45].."}[1m]))` |
| Tempo de resposta (95% das requisições) | `histogram_quantile(0.95, sum by (le) (rate(http_server_request_duration_seconds_bucket[5m])))` |
| Memória do processo | `dotnet_process_memory_working_set_bytes` |
| CPU do processo, em núcleos | `sum by (instance) (rate(dotnet_process_cpu_time_seconds_total[1m]))` |

A CPU e a memória dos pods vêm do próprio Kubernetes, não desta rota.

## Variáveis de ambiente da API

| Variável | Obrigatória | Padrão |
|---|---|---|
| `ConnectionStrings__DefaultConnection` | sim | |
| `RabbitMq__Username` | sim | |
| `RabbitMq__Password` | sim | |
| `Jwt__Key` | sim, com 32 bytes ou mais | |
| `Seed__GestorEmail` | sim | |
| `Seed__GestorPassword` | sim, de 8 caracteres a 72 bytes | |
| `Jwt__Issuer` | não | `conexao-solidaria` |
| `Jwt__Audience` | não | `conexao-solidaria-api` |
| `Jwt__ExpirationMinutes` | não | `60` (de 1 a 1440) |
| `RateLimiting__AuthPermitLimit` | não | `20` |
| `RabbitMq__Host` | não | `localhost` |
| `RabbitMq__Port` | não | `5672` |
| `RabbitMq__VirtualHost` | não | `/` |
| `Swagger__Enabled` | não | `false` (`true` no compose) |
| `ASPNETCORE_HTTP_PORTS` | não | `8080` na imagem |

Sem uma variável obrigatória, ou com um valor inválido, a API não sobe e o log diz qual corrigir.

## Conexões com o PostgreSQL

O PostgreSQL aceita 100 conexões e reserva 3 para administração. Sem limite, uma única API sob carga ocupa todas. Por isso a
connection string do `docker-compose.yml` traz `Maximum Pool Size=30`.

A API não tem limite próprio: em outro ambiente, ponha o mesmo trecho em `ConnectionStrings__DefaultConnection`. A conta é
réplicas da API × 30, mais o limite do Worker, abaixo de 97. Conte também a réplica extra que sobe durante uma atualização.

Quando as 30 estão ocupadas, a requisição espera por uma livre. Se a espera passar de 15 s, a resposta é 500.

## Contrato com o Worker

Mensagem, filas, tabelas e SQL de gravação: [docs/contrato-doacao-recebida.md](docs/contrato-doacao-recebida.md).

## Documentos

| Documento | Para ler | Fonte para editar |
|---|---|---|
| Diagrama da arquitetura | [docs/arquitetura.png](docs/arquitetura.png) | [docs/arquitetura.svg](docs/arquitetura.svg) |
| Escolha do banco de dados | [docs/escolha-do-banco.pdf](docs/escolha-do-banco.pdf) | [docs/escolha-do-banco.html](docs/escolha-do-banco.html) |
| Modelo do relatório de entrega | [docs/relatorio-de-entrega-modelo.txt](docs/relatorio-de-entrega-modelo.txt) | o mesmo arquivo |

Depois de editar uma fonte, gere a imagem e o PDF de novo, no Windows, com o Microsoft Edge instalado:

```bash
powershell -NoProfile -ExecutionPolicy Bypass -File docs/gerar-documentos.ps1
```

O relatório preenchido tem dados pessoais e não entra no repositório: copie o modelo para `docs/relatorio-de-entrega.txt`, que o
Git ignora, e preencha a cópia.
