# Three-tier API demo

This sample has three runtime tiers: a Go web frontend, a Python/Flask REST API, and MongoDB. The browser talks to the Go frontend; the frontend calls the Flask API over the private Compose network; only the API tier connects to the database.

## Frontend screenshot

![API Demo Go frontend showing item creation and the items list](docs/images/frontend-screenshot.png)

## Start

```sh
docker compose up --build
```

- Web frontend: <http://localhost:8080>
- Prometheus: <http://localhost:9090>
- Grafana: <http://localhost:3000> (demo login: `admin` / `admin`)
- Flask API metrics: available inside the Compose network at `http://api:5000/metrics`
- Go frontend metrics: <http://localhost:8080/metrics>

The frontend supports creating, listing, and deleting items. The API also provides `GET /api/items/<id>`, `PUT /api/items/<id>`, and `DELETE /api/items/<id>` for REST clients inside the Compose network.

## Kubernetes

See the [Kubernetes deployment guide](k8s/README.md) for the three deployments and MongoDB local volume setup.

## Data store configuration

The API reads `MONGO_URI`, `MONGO_DATABASE`, and `MONGO_COLLECTION`. The default local connection is `mongodb://mongo:27017/?retryWrites=false`. Copy `.env.example` to `.env` before changing settings. For Azure Cosmos DB's MongoDB API, set `MONGO_URI` to the connection string from the Azure portal, preserving required options such as `retryWrites=false`. Cosmos compatibility depends on the account's MongoDB API version and supported features.

## Monitoring

Prometheus scrapes both app tiers every 15 seconds. The Flask API exposes request totals, request duration, and database error counters. The Go frontend exposes request totals, request duration, and API failure counters. Metric labels use fixed route names to avoid high-cardinality labels.
