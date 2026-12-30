# CD: o que falta na infraestrutura

Situação em 29/12/2026: o workflow [`ecr-push.yml`](../.github/workflows/ecr-push.yml) está pronto, mas nunca rodou na AWS. Ele
fica pulado até existir a variável de repositório `AWS_ROLE_ARN`. Este documento lista tudo o que ele espera encontrar.

Escopo: só a API de Campanhas. O Worker de doações e a observabilidade não estão aqui.

## Checklist

| # | O que criar | Onde | Pronto quando |
|---|---|---|---|
| 1 | [Repositório ECR](#1-repositório-ecr) | AWS | `aws ecr describe-repositories --repository-names conexao-solidaria/campanhas-api` responde |
| 2 | [Role do GitHub Actions, com OIDC](#2-role-do-github-actions) | AWS | a role existe com a trust policy e as permissões abaixo |
| 3 | [Cluster EKS com acesso para a role](#3-cluster-eks) | AWS | `aws eks describe-cluster --name conexao-solidaria --query cluster.status` responde `ACTIVE` |
| 4 | [Namespace, PostgreSQL, RabbitMQ, Secret, Deployment e Service](#4-kubernetes) | Kubernetes | `kubectl get deployment campanhas-api -n conexao-solidaria` mostra as réplicas prontas |
| 5 | [Variável `AWS_ROLE_ARN`](#5-variável-no-github) | GitHub | o `ecr-push` deixa de aparecer como pulado |

Os itens 1, 2 e 5 bastam para publicar a imagem. Sem o 3 ou sem o Deployment do 4, o workflow publica e pula o deploy, sem falhar.

## O que o workflow faz

1. Roda em push na `main` e em tag `v*`. Compila e roda os testes de unidade e de integração.
2. Assume a role de `AWS_ROLE_ARN` por OIDC, sem access key.
3. Publica a imagem no ECR: `sha-<7 caracteres do commit>` na `main`, ou o nome da tag (`v1.0.0`).
4. Se o cluster estiver `ACTIVE` e o Deployment existir, roda `kubectl set image` e espera o rollout por até 5 minutos.

O workflow não cria nada na AWS nem no Kubernetes: não aplica manifestos, não cria Secret e não liga o cluster.

## Nomes que precisam coincidir

Estes nomes são uma proposta, ainda não confirmada pelo grupo. Se a infraestrutura usar outros, mude o bloco `env` no topo do
`ecr-push.yml` e os exemplos deste documento.

| Variável no workflow | Valor atual |
|---|---|
| `AWS_REGION` | `us-east-1` |
| `ECR_REPOSITORY` | `conexao-solidaria/campanhas-api` |
| `EKS_CLUSTER` | `conexao-solidaria` |
| `K8S_NAMESPACE` | `conexao-solidaria` |
| `K8S_DEPLOYMENT` | `campanhas-api` |
| `K8S_CONTAINER` | `campanhas-api` |

Nos exemplos, `<CONTA>` é o ID da conta AWS. O repositório é público: não grave aqui o ID da conta nem senhas.

## Se for reaproveitar o IaC da fase 4

Os templates do `FIAPCloudGames-fase4-Orchestration` servem de modelo, mas não funcionam para este repositório sem mudança:

- `github-oidc.yaml`: monta o nome do repositório com o prefixo `FIAPCloudGames-fase4-`. Incluir um item em `ServiceRepos` não
  resolve: é preciso uma role própria. O provider OIDC é único por conta; se já existir, reaproveite.
- `ecr.yaml`: cria os repositórios com o prefixo `fcg/`.
- `eks.yaml`: dá às roles do CI acesso só ao namespace `fcg`. Se o cluster for o mesmo (`fcg`), mude também `EKS_CLUSTER` no
  workflow e o ARN do cluster na política da role.

## 1. Repositório ECR

- Nome: `conexao-solidaria/campanhas-api`, privado, em `us-east-1`.
- Tags `IMMUTABLE`. O workflow confere se a tag já existe antes de publicar.
- Se houver regra de expiração para `sha-*`, ela também apaga a imagem em uso. No ambiente da apresentação, use uma tag `v*`.

## 2. Role do GitHub Actions

Requer o provider OIDC `token.actions.githubusercontent.com` na conta, com a audiência `sts.amazonaws.com`.

Trust policy. O `sub` leva os IDs numéricos do dono e do repositório, porque este repositório usa subject imutável:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Principal": {
        "Federated": "arn:aws:iam::<CONTA>:oidc-provider/token.actions.githubusercontent.com"
      },
      "Action": "sts:AssumeRoleWithWebIdentity",
      "Condition": {
        "StringEquals": {
          "token.actions.githubusercontent.com:aud": "sts.amazonaws.com"
        },
        "StringLike": {
          "token.actions.githubusercontent.com:sub": [
            "repo:FIAP-Grupo-1@350507928/conexao-solidaria-campanhas-api@1507443226:ref:refs/heads/main",
            "repo:FIAP-Grupo-1@350507928/conexao-solidaria-campanhas-api@1507443226:ref:refs/tags/v*"
          ]
        }
      }
    }
  ]
}
```

Para conferir o prefixo do `sub`:

```bash
curl -s https://api.github.com/repos/FIAP-Grupo-1/conexao-solidaria-campanhas-api/actions/oidc/customization/sub
```

Permissões:

```json
{
  "Version": "2012-10-17",
  "Statement": [
    {
      "Effect": "Allow",
      "Action": "ecr:GetAuthorizationToken",
      "Resource": "*"
    },
    {
      "Effect": "Allow",
      "Action": [
        "ecr:BatchCheckLayerAvailability",
        "ecr:BatchGetImage",
        "ecr:CompleteLayerUpload",
        "ecr:DescribeImages",
        "ecr:GetDownloadUrlForLayer",
        "ecr:InitiateLayerUpload",
        "ecr:PutImage",
        "ecr:UploadLayerPart"
      ],
      "Resource": "arn:aws:ecr:us-east-1:<CONTA>:repository/conexao-solidaria/campanhas-api"
    },
    {
      "Effect": "Allow",
      "Action": "eks:DescribeCluster",
      "Resource": "arn:aws:eks:us-east-1:<CONTA>:cluster/conexao-solidaria"
    }
  ]
}
```

## 3. Cluster EKS

- Kubernetes 1.30 ou mais novo, por causa do `preStop.sleep` do exemplo abaixo.
- O endpoint da API do cluster precisa ser acessível pelos runners do GitHub, que ficam na internet.
- Uma access entry para a role do item 2, com a política `AmazonEKSEditPolicy` limitada ao namespace `conexao-solidaria`. Sem
  ela, a role enxerga o cluster, mas o `kubectl` é recusado.
- A role dos nodes precisa poder baixar imagens do ECR (`AmazonEC2ContainerRegistryPullOnly`).

```bash
aws eks create-access-entry --cluster-name conexao-solidaria --principal-arn <ARN_DA_ROLE>
aws eks associate-access-policy --cluster-name conexao-solidaria --principal-arn <ARN_DA_ROLE> \
  --policy-arn arn:aws:eks::aws:cluster-access-policy/AmazonEKSEditPolicy \
  --access-scope type=namespace,namespaces=conexao-solidaria
```

## 4. Kubernetes

Namespace: `kubectl create namespace conexao-solidaria`.

Dependências, nas versões que os testes usam:

- PostgreSQL 17, com um banco e um usuário que possa criar schemas e tabelas nele. A API aplica as migrations ao subir, e mais de
  uma réplica pode subir ao mesmo tempo.
- RabbitMQ 4.3. A API declara as filas ao subir. A topologia está no [contrato](contrato-doacao-recebida.md).

Secret `campanhas-api`, no namespace `conexao-solidaria`. Crie fora do repositório, com estas chaves:

| Chave | Valor |
|---|---|
| `ConnectionStrings__DefaultConnection` | `Host=<host>;Port=5432;Database=conexao_solidaria;Username=conexao_solidaria;Password=<senha>;Maximum Pool Size=30` |
| `RabbitMq__Username` | usuário do broker |
| `RabbitMq__Password` | senha do broker |
| `Jwt__Key` | 32 bytes ou mais; gere com `openssl rand -base64 48` |
| `Seed__GestorEmail` | e-mail do gestor inicial |
| `Seed__GestorPassword` | de 8 caracteres a 72 bytes |

Todas são obrigatórias: sem uma delas, a API não sobe e o log diz qual falta. As opcionais e a conta de conexões por réplica estão
no [README](../README.md#variáveis-de-ambiente-da-api).

Deployment e Service. Troque a tag da imagem por uma que já esteja no ECR e `rabbitmq` pelo endereço do broker:

```yaml
apiVersion: apps/v1
kind: Deployment
metadata:
  name: campanhas-api
  namespace: conexao-solidaria
spec:
  replicas: 2
  strategy:
    type: RollingUpdate
    rollingUpdate: { maxUnavailable: 0, maxSurge: 1 }
  selector:
    matchLabels: { app: campanhas-api }
  template:
    metadata:
      labels: { app: campanhas-api }
    spec:
      containers:
        - name: campanhas-api
          image: <CONTA>.dkr.ecr.us-east-1.amazonaws.com/conexao-solidaria/campanhas-api:<TAG>
          ports:
            - containerPort: 8080
          envFrom:
            - secretRef: { name: campanhas-api }
          env:
            - name: RabbitMq__Host
              value: rabbitmq
          resources:
            requests: { cpu: 100m, memory: 256Mi }
            limits: { memory: 512Mi }
          livenessProbe:
            httpGet: { path: /health/live, port: 8080 }
            periodSeconds: 15
          readinessProbe:
            httpGet: { path: /health/ready, port: 8080 }
            periodSeconds: 10
          lifecycle:
            preStop:
              sleep: { seconds: 5 }
---
apiVersion: v1
kind: Service
metadata:
  name: campanhas-api
  namespace: conexao-solidaria
spec:
  type: ClusterIP
  selector: { app: campanhas-api }
  ports:
    - port: 8080
      targetPort: 8080
```

- O nome do container e o label `app: campanhas-api` são usados pelo workflow.
- `cpu` e `memory` são um ponto de partida, copiado da fase 4. Não foram medidos nesta API.
- Não use `/health` nem `/health/ready` no liveness: com o banco fora do ar, os pods seriam reiniciados à toa.
- Não publique `/metrics` no Ingress: a rota não tem autenticação.
- Aplicar o manifesto de novo volta a imagem para a tag escrita nele. Atualize a tag antes de reaplicar.

## 5. Variável no GitHub

Em Settings > Secrets and variables > Actions > **Variables** (não em Secrets), crie `AWS_ROLE_ARN` com o ARN da role do item 2.
Crie por último: a partir dela, o workflow passa a rodar, e a falta do ECR ou da role reprova a execução.

## Primeira publicação

O Deployment precisa de uma imagem no ECR, e o workflow só atualiza um Deployment que já existe. Por isso a ordem é:

1. Conclua os itens 1, 2, 3 e 5, e crie o namespace, o PostgreSQL, o RabbitMQ e o Secret do item 4.
2. Faça um push na `main` ou crie uma tag `v*`. O workflow publica a imagem e avisa que o Deployment não existe.
3. Aplique o Deployment e o Service com a tag publicada, que aparece no Summary da execução.
4. Faça outro push na `main`. Agora o job `Deploy no EKS` troca a imagem e espera o rollout.

Para conferir a API no cluster:

```bash
kubectl port-forward service/campanhas-api 8080:8080 -n conexao-solidaria
curl -i http://localhost:8080/health/ready               # 200
curl -i http://localhost:8080/api/v1/painel/campanhas    # 200
```

## Se o workflow falhar

| Sintoma | Causa provável |
|---|---|
| Todos os jobs pulados | `AWS_ROLE_ARN` não existe ou foi criada em Secrets |
| `Not authorized to perform sts:AssumeRoleWithWebIdentity` | o `sub` da trust policy não bate, ou falta o provider OIDC |
| `RepositoryNotFoundException` | o ECR não existe ou tem outro nome |
| `AccessDeniedException` em `DescribeCluster` | o ARN do cluster na política da role não bate com `EKS_CLUSTER` |
| `kubectl` responde `Unauthorized` ou `Forbidden` | falta a access entry, ou ela aponta para outro namespace |
| `Cluster ... desligado; deploy pulado` | esperado com o cluster desligado; a imagem foi publicada |
| Tempo esgotado no rollout | o pod novo não ficou pronto: veja `kubectl describe pod` e `kubectl logs` |
