# Contrato: doação recebida (versão 1)

## 1. Resumo

| Item | Valor |
|---|---|
| Quem publica | API de Campanhas (`conexao-solidaria-campanhas-api`) |
| Quem consome | Worker de arrecadação |
| Evento | `DoacaoRecebidaEvent`, versão 1 |
| Garantia de entrega | pelo menos uma vez: a mesma doação pode chegar repetida |
| Chave para descartar repetição | `doacaoId` |

## 2. Topologia

A API declara tudo ao subir. Todos os objetos são duráveis, com `autoDelete=false`; as filas têm `exclusive=false`.

| Objeto | Tipo | Durável | Argumentos |
|---|---|---|---|
| exchange `conexao-solidaria.doacoes` | `topic` | sim | nenhum |
| exchange `conexao-solidaria.doacoes.dlx` | `direct` | sim | nenhum |
| fila `arrecadacao.doacao-recebida` | quorum | sim | `x-queue-type`=`quorum` (texto); `x-delivery-limit`=`5` (inteiro); `x-dead-letter-exchange`=`conexao-solidaria.doacoes.dlx` (texto); `x-dead-letter-routing-key`=`arrecadacao.doacao-recebida` (texto) |
| fila `arrecadacao.doacao-recebida.dlq` | classic | sim | `x-queue-type`=`classic` (texto) |

| Binding (fila) | Exchange | Routing key |
|---|---|---|
| `arrecadacao.doacao-recebida` | `conexao-solidaria.doacoes` | `doacao.recebida` |
| `arrecadacao.doacao-recebida.dlq` | `conexao-solidaria.doacoes.dlx` | `arrecadacao.doacao-recebida` |

> **Aviso:** argumento diferente, a mais ou a menos na fila faz o broker recusar a declaração com
> `406 PRECONDITION_FAILED`. O Worker declara exatamente igual ou só consome. Mudar um argumento exige apagar a fila.

## 3. Mensagem

Corpo em JSON, UTF-8 sem BOM, nomes em camelCase.

| Campo | Tipo JSON | Regra |
|---|---|---|
| `eventId` | texto | UUID do evento |
| `doacaoId` | texto | UUID da doação; chave de idempotência |
| `campanhaId` | texto | UUID da campanha que recebe o valor |
| `doadorId` | texto | UUID do doador; nenhum outro dado pessoal é enviado |
| `valor` | número | maior que 0, sempre com 2 casas decimais |
| `ocorridoEm` | texto | ISO 8601 em UTC, com milissegundos e `Z` |

Exemplo com dados fictícios, idêntico a [`exemplos/doacao-recebida.json`](exemplos/doacao-recebida.json):

```json
{
  "eventId": "0b9f6c1e-6a0e-4c56-9d0b-3f6f6b1f2a11",
  "doacaoId": "7f1f3f0a-2c55-4c0e-8e0e-5b8f1f0c9d22",
  "campanhaId": "c2a7f6de-91b4-4a3b-bb1e-1d2f3a4b5c33",
  "doadorId": "e4d3c2b1-0f9e-4d8c-a7b6-958473625144",
  "valor": 150.00,
  "ocorridoEm": "2027-01-10T14:30:00.000Z"
}
```

| Propriedade AMQP | Valor |
|---|---|
| `message_id` | igual a `eventId` |
| `type` | `DoacaoRecebidaEvent` |
| `content_type` | `application/json` |
| `delivery_mode` | `2` (persistente) |
| `correlation_id` | id de correlação da requisição de origem |
| header `x-schema-version` | `1` (inteiro) |

## 4. Confirmação da mensagem

| Situação | O que o Worker faz | Resultado |
|---|---|---|
| Gravou, ou já estava gravada | `basic.ack`, só depois do commit | sai da fila |
| Falha passageira (banco fora) | espera e `basic.reject(requeue: true)` | volta; conta no limite |
| Mensagem inválida (JSON, campo, valor ≤ 0) | `basic.reject(requeue: false)` | vai direto para a DLQ |

- **Não usar `basic.nack` com requeue.** Texto oficial: "Before 4.3, a message requeued using `basic.nack` counted
  towards the delivery limit. Starting with 4.3, it does not." A mensagem pode voltar para sempre.
  Fonte: <https://www.rabbitmq.com/docs/quorum-queues>. Conferido no `rabbitmq:4.3-management-alpine`: com `nack`,
  100 entregas seguidas sem ir para a DLQ; com `reject`, 6 entregas e DLQ.
- **O limite 5 conta falhas, não entregas:** a mensagem é entregue até 6 vezes e vai para a DLQ na 6ª falha. Queda do
  Worker com a mensagem sem confirmação também conta.
- **`reject` devolve na hora.** Sem espera, as 6 entregas acabam em instantes e uma queda curta do banco manda doação boa
  para a DLQ. Espere antes do `reject`, conforme o header `x-delivery-count` (ausente = 0): 1, 2, 4, 8 e 16 s. Com o valor 5
  (última entrega), rejeite sem esperar.
- **Some mesmo se a campanha já tiver sido cancelada ou concluída.** A API só publica doação aceita, e doação aceita é definitiva. A
  ordem de chegada não é garantida.

## 5. Banco

As tabelas são criadas pela API, por migration. Só o Worker escreve nelas, e ele não cria migration nesse schema.

```sql
CREATE SCHEMA IF NOT EXISTS arrecadacao;

CREATE TABLE arrecadacao.totais_campanha (
    campanha_id   uuid          NOT NULL,
    valor_total   numeric(18,2) NOT NULL DEFAULT 0,
    atualizado_em timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT pk_totais_campanha PRIMARY KEY (campanha_id),
    CONSTRAINT ck_totais_campanha_valor_total CHECK (valor_total >= 0)
);

CREATE TABLE arrecadacao.doacoes_processadas (
    doacao_id     uuid          NOT NULL,
    campanha_id   uuid          NOT NULL,
    valor         numeric(18,2) NOT NULL,
    processado_em timestamptz   NOT NULL DEFAULT now(),
    CONSTRAINT pk_doacoes_processadas PRIMARY KEY (doacao_id),
    CONSTRAINT ck_doacoes_processadas_valor CHECK (valor > 0)
);
```

## 6. Gravação idempotente

<!-- sql:registrar-doacao -->
```sql
WITH nova AS (
    INSERT INTO arrecadacao.doacoes_processadas (doacao_id, campanha_id, valor)
    VALUES (@doacao_id, @campanha_id, @valor)
    ON CONFLICT (doacao_id) DO NOTHING
    RETURNING campanha_id, valor
)
INSERT INTO arrecadacao.totais_campanha AS t (campanha_id, valor_total, atualizado_em)
SELECT campanha_id, valor, now() FROM nova
ON CONFLICT (campanha_id) DO UPDATE
SET valor_total = t.valor_total + EXCLUDED.valor_total,
    atualizado_em = EXCLUDED.atualizado_em;
```

É um comando só, portanto atômico. Linhas afetadas: `1` = somou; `0` = duplicada, só confirmar a mensagem.
Os testes de integração da API executam este bloco exatamente como está escrito aqui.

## 7. Versionamento

- Campo novo e opcional mantém a versão 1. O Worker ignora os campos que não conhece.
- Remover, renomear ou mudar o tipo de um campo exige a versão 2 e a routing key `doacao.recebida.v2`.

## 8. Testar pela UI do RabbitMQ

1. Abra `http://localhost:15672` com o usuário `conexao_solidaria` e a senha `RABBITMQ_PASSWORD` do `.env`.
2. Em **Exchanges** → `conexao-solidaria.doacoes` → **Publish message**, preencha:
   - Routing key: `doacao.recebida`
   - Delivery mode: o formulário do RabbitMQ 4.3 não mostra este campo; a mensagem já vai persistente (`2`)
   - Properties: `content_type` = `application/json`
   - Payload: o JSON da seção 3
3. Confira em **Queues** → `arrecadacao.doacao-recebida` → **Get messages**.

Para simular uma nova doação, troque `eventId` e `doacaoId`. Para testar duplicidade, repita o mesmo `doacaoId`.

## 9. Conectar o Worker local

| Serviço | Endereço | Identificação |
|---|---|---|
| RabbitMQ (AMQP) | `localhost:5673` | usuário `conexao_solidaria`, senha `RABBITMQ_PASSWORD` do `.env` |
| PostgreSQL | `localhost:5433` | banco e usuário `conexao_solidaria`, senha `POSTGRES_PASSWORD` do `.env` |
