# API Demo Application

A small two-tier REST API: Flask serves the HTTP API and MongoDB stores the records. PyMongo is used as the storage driver, with the Mongo URI supplied through configuration. For Azure Cosmos DB's MongoDB API, provide the account connection string through `MONGO_URI`; Cosmos connection strings commonly require `retryWrites=false`. Cosmos compatibility depends on the MongoDB API version and supported features of the chosen account.

## Start the stack

```sh
docker compose up --build
```

Endpoints:

- API: <http://localhost:5000>
- Prometheus: <http://localhost:9090>
- Grafana: <http://localhost:3000> (login `admin` / `admin` for this local demo)
- Metrics: <http://localhost:5000/metrics>
- Liveness: <http://localhost:5000/healthz>
- Readiness (checks MongoDB): <http://localhost:5000/readyz>

## API examples

Create an item:

```sh
curl -X POST http://localhost:5000/api/items \
  -H 'Content-Type: application/json' \
  -d '{"name":"first item","description":"sample record"}'
```

List items:

```sh
curl http://localhost:5000/api/items
```

Read, update, and delete use `/api/items/<id>` with `GET`, `PUT`, and `DELETE`. `PUT` accepts either or both `name` and `description`. The list endpoint returns at most 100 newest records.

## Configuration

The API reads `MONGO_URI`, `MONGO_DATABASE`, `MONGO_COLLECTION`, and `PORT`. The local Compose setup uses `mongodb://mongo:27017/?retryWrites=false`. To use Cosmos DB, replace `MONGO_URI` with the connection string from the Azure portal, preserving required options such as `retryWrites=false`. Do not commit credentials; use an environment file or secret manager for deployments.

Prometheus scrapes `api:5000/metrics` every 15 seconds. Application metrics include HTTP request totals by method, endpoint, and status; request duration; and database errors.
