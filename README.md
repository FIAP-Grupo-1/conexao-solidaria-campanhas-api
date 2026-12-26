# Conexão Solidária: API de Campanhas

API do Hackathon FIAP (Fase 5) para campanhas de arrecadação e doações. .NET 10, PostgreSQL 17 e RabbitMQ 4.3.

## Subir com Docker

```bash
cp .env.example .env      # troque as duas senhas e preencha JWT_KEY e GESTOR_PASSWORD antes de continuar
docker compose up -d --build
```

| Serviço | Endereço |
|---|---|
| API: processo no ar | <http://localhost:8080/health/live> |
| API: pronta para receber tráfego | <http://localhost:8080/health/ready> |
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

## Entrar como gestor pelo Swagger

1. Em `POST /api/v1/auth/login`, envie o `GESTOR_EMAIL` e a `GESTOR_PASSWORD` do seu `.env`.
2. Copie o `accessToken` da resposta.
3. Clique em **Authorize**, cole o token (sem a palavra `Bearer`) e confirme. Ele vale por 60 minutos.

Nesta versão ainda não há rota protegida para chamar depois do **Authorize**: login e cadastro são abertos. As rotas de
campanha vêm na próxima etapa.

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

## Contrato com o Worker

Mensagem, filas, tabelas e SQL de gravação: [docs/contrato-doacao-recebida.md](docs/contrato-doacao-recebida.md).
