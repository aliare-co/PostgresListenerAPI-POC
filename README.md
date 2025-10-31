# PostgreSQL LISTEN/NOTIFY API - Prova de Conceito

Esta POC demonstra uma API .NET 8 que controla um serviço de LISTEN em um canal do PostgreSQL, totalmente containerizada com Docker.

## 📋 Arquitetura

- **API .NET 8**: Minimal API com Swagger
- **PostgreSQL 16**: Banco de dados com suporte a LISTEN/NOTIFY
- **Docker Compose**: Orquestração dos containers

## 🚀 Como executar

### Pré-requisitos
- Docker e Docker Compose instalados

### Passo a passo

1. **Criar a estrutura de arquivos**
   ```
   postgres-listener-api/
   ├── Program.cs
   ├── PostgresListenerAPI.csproj
   ├── appsettings.json
   ├── Dockerfile
   ├── docker-compose.yml
   └── init.sql
   ```

2. **Iniciar os containers**
   ```bash
   docker-compose up --build
   ```

3. **Acessar a API**
   - Swagger UI: http://localhost:8080/swagger
   - API Base: http://localhost:8080

## 🔌 Endpoints disponíveis

### 1. Health Check (NOVO!)
```bash
GET http://localhost:8080/health
```
Retorna informações completas sobre:
- Status geral do sistema (Healthy/Degraded/Unhealthy)
- Estado do PostgreSQL (versão, database, uptime)
- Estado do Listener (rodando/parado, canal, mensagens recebidas)
- Timestamp e duração das verificações

Exemplo de resposta:
```json
{
  "status": "Healthy",
  "timestamp": "2025-10-31T14:30:00Z",
  "duration": "00:00:00.0523841",
  "checks": [
    {
      "name": "postgresql",
      "status": "Healthy",
      "description": null,
      "duration": "00:00:00.0401234",
      "data": {}
    },
    {
      "name": "listener",
      "status": "Healthy",
      "description": "Sistema operacional com listener ativo",
      "duration": "00:00:00.0122607",
      "data": {
        "listener_status": "Running",
        "channel": "test_channel",
        "messages_received": 5,
        "last_message_at": "2025-10-31T14:25:00Z",
        "postgres_version": "PostgreSQL 16.4",
        "database_name": "testdb",
        "postgres_uptime": "2025-10-31T14:00:00Z"
      }
    }
  ]
}
```

### 2. Verificar status do listener
```bash
GET http://localhost:8080/listener/status
```
Retorna:
```json
{
  "isRunning": true,
  "channel": "test_channel",
  "messagesReceived": 2,
  "lastMessage": {
    "channel": "test_channel",
    "payload": "Mensagem de teste",
    "receivedAt": "2025-10-31T10:30:00Z"
  }
}
```

### 3. Iniciar o listener
```bash
POST http://localhost:8080/listener/start
```

### 4. Parar o listener
```bash
POST http://localhost:8080/listener/stop
```

### 5. Ver todas as mensagens recebidas
```bash
GET http://localhost:8080/listener/messages
```

### 6. Enviar notificação de teste
```bash
POST http://localhost:8080/trigger-notification
```

## 🧪 Testando a POC

### Usando cURL

```bash
# 1. Verificar health check completo
curl http://localhost:8080/health

# 2. Verificar status do listener
curl http://localhost:8080/listener/status

# 3. Parar o listener
curl -X POST http://localhost:8080/listener/stop

# 4. Verificar health (deve mostrar Degraded)
curl http://localhost:8080/health

# 5. Iniciar novamente
curl -X POST http://localhost:8080/listener/start

# 6. Enviar uma notificação
curl -X POST http://localhost:8080/trigger-notification

# 7. Ver mensagens recebidas
curl http://localhost:8080/listener/messages
```

### Testando diretamente no PostgreSQL

```bash
# Conectar ao container do PostgreSQL
docker exec -it postgres_listener_db psql -U postgres -d testdb

# Enviar notificação manualmente
SELECT pg_notify('test_channel', 'Minha mensagem customizada');

# Inserir um evento (dispara notificação via trigger)
INSERT INTO events (event_type, event_data) 
VALUES ('payment_received', '{"amount": 150.00}');

# Sair
\q
```

## 🏗️ Funcionalidades implementadas

✅ **Serviço de Background**: `PostgresListenerService` roda como `IHostedService`  
✅ **Controle do LISTEN**: Start/Stop sob demanda via API  
✅ **Armazenamento de mensagens**: Todas as notificações são armazenadas em memória  
✅ **Health Check completo**: Verifica PostgreSQL e estado do Listener  
✅ **Health check customizado**: Retorna JSON com informações detalhadas  
✅ **Swagger/OpenAPI**: Documentação interativa  
✅ **Trigger automático**: Exemplo de notificação via banco de dados  

## 📊 Como funciona

1. A API inicia automaticamente o listener no canal `test_channel`
2. Quando uma notificação é enviada (via `pg_notify` ou trigger), o listener captura
3. Mensagens são armazenadas em um `ConcurrentBag` thread-safe
4. É possível parar e reiniciar o listener sem reiniciar a aplicação
5. O banco possui um trigger que envia notificações ao inserir dados na tabela `events`

## 🛠️ Tecnologias utilizadas

- **.NET 8**: Framework web moderno
- **Npgsql**: Driver PostgreSQL para .NET com suporte a LISTEN/NOTIFY
- **PostgreSQL 16**: Banco de dados relacional
- **Docker & Docker Compose**: Containerização

## 📝 Notas técnicas

- O listener mantém uma conexão persistente com o PostgreSQL
- Uso de `CancellationToken` para shutdown gracioso
- Thread-safe com `ConcurrentBag` para armazenar mensagens
- Reconexão automática em caso de falha (pode ser implementada)
- Logs detalhados para debugging

## 🔄 Parando a aplicação

```bash
docker-compose down

# Para remover também os volumes
docker-compose down -v
```