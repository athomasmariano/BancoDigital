# Banco Digital — API com Mensageria

**Disciplina:** Advanced Business Development with .NET — 2TDSPA — 2026  
**Professor:** Rafael S. Novo Pereira  

---

## 1. Identificação

| RM | Nome |
|---|---|
| RM 561061 | Arthur Thomas Mariano de Souza |
| RM 559873 | Davi Cavalcanti Jorge |
| RM 559728 | Mateus da Silveira Lima |

---

## 2. Produtos Bancários Escolhidos

### Produto 1 — Cartão de Crédito (`CartaoDeCredito`)
Contratação de cartão de crédito com bandeira (VISA/MASTERCARD), limite inicial, dia de vencimento e taxa de juros rotativo. O Consumer analisa o score do cliente e ajusta o limite aprovado proporcionalmente: score 900+ dobra o limite; score baixo reduz para 50% do limite inicial.

### Produto 2 — Empréstimo (`Emprestimo`)
Solicitação de empréstimo pessoal com valor e prazo definidos pelo cliente (dentro dos limites do produto). A taxa de juros é **variável por score** (diferencial de trio): quanto maior o score, menor a taxa. O Consumer calcula a parcela pelo **sistema Price (juros compostos)**.

---

## 3. Modelagem de Filas — Decisão e Justificativa

**Escolha:** Exchange do tipo `topic` com duas filas dedicadas.

```
Exchange: banco.contratacoes (topic)
  ├── routing key: contratacao.CARTAO     → fila: fila.cartao
  └── routing key: contratacao.EMPRESTIMO → fila: fila.emprestimo
```

**Justificativa:** O exchange topic oferece o melhor equilíbrio entre flexibilidade e organização:

- **Isolamento de carga**: filas separadas por tipo de produto permitem escalar consumers independentemente. Se houver pico de empréstimos, podemos adicionar mais consumers só para `fila.emprestimo` sem afetar cartões.
- **Flexibilidade futura**: adicionar um terceiro produto requer apenas declarar nova fila e vincular ao exchange com nova routing key — sem alterar código existente.
- **Rastreabilidade**: logs e painel do RabbitMQ mostram métricas separadas por produto, facilitando monitoramento.
- **Trade-off**: mais complexo que uma fila única, porém evita o acoplamento de um discriminator no payload e a necessidade de filtrar mensagens no consumer.

---

## 4. Diagrama de Classes

![Diagrama de Classes](docs/diagrama-classes.png)

---

## 5. Como Rodar Localmente

### Pré-requisitos
- .NET SDK 8.0
- Docker + Docker Compose
- Acesso à rede da FIAP (para Oracle)

### 1. Subir RabbitMQ + Jaeger
```bash
docker compose up -d
```

- Painel RabbitMQ: http://localhost:15672 (guest/guest)
- Jaeger UI: http://localhost:16686

### 2. Configurar connection string Oracle
Edite `BancoDigital/appsettings.json`:
```json
{
  "ConnectionStrings": {
    "Oracle": "Data Source=oracle.fiap.com.br:1521/ORCL;User Id=RM561061;Password=SUA_SENHA;"
  }
}
```

### 3. Aplicar migrations
```bash
cd BancoDigital
dotnet add package Microsoft.EntityFrameworkCore.Design --version 8.0.0
dotnet ef migrations add Initial
dotnet ef database update
```

### 4. Inserir produtos no Oracle
```sql
INSERT INTO PRODUTOS (ID, NOME, DESCRICAO, ATIVO, TIPO, LIMITE_INICIAL, BANDEIRA, DIA_VENCIMENTO, TAXA_JUROS_ROTATIVO)
VALUES (1, 'Cartão Prata', 'Cartão de crédito sem anuidade', 1, 'CARTAO', 5000, 'VISA', 10, 0.15);

INSERT INTO PRODUTOS (ID, NOME, DESCRICAO, ATIVO, TIPO, VALOR_MINIMO, VALOR_MAXIMO, PRAZO_MAXIMO_MESES, TAXA_JUROS_BASE)
VALUES (2, 'Empréstimo Pessoal', 'Empréstimo com taxa variável por score', 1, 'EMPRESTIMO', 1000, 50000, 60, 0.03);

COMMIT;
```

### 5. Rodar a API
```bash
dotnet run
```

Acesse o Swagger: http://localhost:5233

---

## 6. Endpoints Disponíveis

### POST /api/agencias
```json
// Request
{
  "nome": "Agência Centro",
  "numero": "0001",
  "cidade": "São Paulo",
  "estado": "SP"
}
// Response 201
{
  "id": 1,
  "nome": "Agência Centro",
  "numero": "0001",
  "cidade": "São Paulo",
  "estado": "SP",
  "criadoEm": "2026-05-10T14:00:00Z"
}
```

### GET /api/agencias/{id}
```json
// Response 200
{
  "id": 1,
  "nome": "Agência Centro",
  "numero": "0001",
  "cidade": "São Paulo",
  "estado": "SP",
  "criadoEm": "2026-05-10T14:00:00Z"
}
```

### POST /api/clientes/pf
```json
// Request
{
  "nome": "João Silva",
  "email": "joao@email.com",
  "telefone": "11999990000",
  "agenciaId": 1,
  "cpf": "123.456.789-00",
  "dataNascimento": "1990-06-15",
  "rendaMensal": 8000.00
}
// Response 201
{
  "id": 1,
  "tipo": "PF",
  "nome": "João Silva",
  "cpf": "123.456.789-00",
  "rendaMensal": 8000.00,
  "agenciaId": 1,
  "agenciaNome": "Agência Centro",
  "criadoEm": "2026-05-10T14:01:00Z"
}
```

### POST /api/clientes/pj
```json
// Request
{
  "nome": "Empresa ABC",
  "email": "contato@abc.com.br",
  "telefone": "1130000000",
  "agenciaId": 1,
  "cnpj": "12.345.678/0001-90",
  "razaoSocial": "Empresa ABC LTDA",
  "faturamentoAnual": 1200000.00
}
// Response 201
{
  "id": 2,
  "tipo": "PJ",
  "nome": "Empresa ABC",
  "cnpj": "12.345.678/0001-90",
  "razaoSocial": "Empresa ABC LTDA",
  "faturamentoAnual": 1200000.00,
  "agenciaId": 1,
  "agenciaNome": "Agência Centro",
  "criadoEm": "2026-05-10T14:02:00Z"
}
```

### GET /api/clientes/{id}
```json
// Response 200 — mesmo formato do POST
```

### POST /api/contratacoes
```json
// Request — Cartão de Crédito
{
  "clienteId": 1,
  "produtoId": 1,
  "valorSolicitado": null,
  "prazoMeses": null
}

// Request — Empréstimo
{
  "clienteId": 1,
  "produtoId": 2,
  "valorSolicitado": 15000.00,
  "prazoMeses": 36
}

// Response 202 Accepted
{
  "id": 1,
  "clienteId": 1,
  "clienteNome": "João Silva",
  "produtoId": 1,
  "produtoNome": "Cartão Prata",
  "status": "Pendente",
  "scoreCalculado": 0,
  "solicitadoEm": "2026-05-10T14:03:00Z",
  "processadoEm": null
}
```

### GET /api/contratacoes/{id}
```json
// Response 200 — após processamento aprovado
{
  "id": 1,
  "clienteId": 1,
  "clienteNome": "João Silva",
  "produtoId": 1,
  "produtoNome": "Cartão Prata",
  "status": "Aprovada",
  "observacoes": "Cartão VISA aprovado. Limite: R$ 3.500,00. Vencimento dia 10.",
  "limiteAprovado": 3500.00,
  "taxaAplicada": 0.15,
  "scoreCalculado": 450,
  "solicitadoEm": "2026-05-08T22:16:15Z",
  "processadoEm": "2026-05-08T22:16:15Z"
}
```

### GET /health
```json
{
  "status": "Healthy",
  "checks": [
    { "name": "oracle-db", "status": "Healthy" }
  ]
}
```

---

## 7. Testes Automatizados

```bash
cd BancoDigital.Tests
dotnet test --logger "console;verbosity=normal"
```

**Resultado: 19 testes, 0 falhas.**

![Testes](docs/tests.png)

---

## 8. Painel RabbitMQ

### Filas processadas normalmente
Filas `fila.cartao` e `fila.emprestimo` em estado `running`. Mensagens processadas com ACK confirmado (Ready: 0, Unacked: 0).

![RabbitMQ](docs/rabbit.png)

### Comprovação de reprocessamento (Unacked)
Simulação de falha no Consumer antes do ACK: a mensagem permanece em estado `Unacked` na fila e retorna para reprocessamento quando o Consumer reinicia.

![Unacked](docs/unacked.png)

---

## 9. API no Swagger — Contratação Aprovada

Contratação id=1 com status `Aprovada`, score 450, limite R$ 3.500,00, cartão VISA, vencimento dia 10.

![Swagger](docs/swagger.png)
