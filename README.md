# Conexão Solidária: API de Campanhas

API do Hackathon FIAP (Fase 5) para campanhas de arrecadação e doações. .NET 10, PostgreSQL 17 e RabbitMQ 4.3.

## Subir com Docker

```bash
cp .env.example .env      # troque as duas senhas antes de continuar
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

Para parar: `docker compose down`. Os dados ficam nos volumes.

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
| `RabbitMq__Host` | não | `localhost` |
| `RabbitMq__Port` | não | `5672` |
| `RabbitMq__VirtualHost` | não | `/` |
| `Swagger__Enabled` | não | `false` (`true` no compose) |
| `ASPNETCORE_HTTP_PORTS` | não | `8080` na imagem |

Sem uma variável obrigatória, a API não sobe e o log diz qual falta.

## Contrato com o Worker

Mensagem, filas, tabelas e SQL de gravação: [docs/contrato-doacao-recebida.md](docs/contrato-doacao-recebida.md).
