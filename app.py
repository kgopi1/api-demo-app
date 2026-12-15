import os
import time
from datetime import datetime, timezone

from bson import ObjectId
from flask import Flask, Response, jsonify, request
from prometheus_client import CONTENT_TYPE_LATEST, Counter, Histogram, generate_latest
from pymongo import MongoClient
from pymongo.errors import PyMongoError


REQUESTS = Counter(
    "api_http_requests_total",
    "HTTP requests handled by the API",
    ("method", "endpoint", "status"),
)
REQUEST_DURATION = Histogram(
    "api_http_request_duration_seconds",
    "HTTP request duration in seconds",
    ("method", "endpoint"),
)
DB_ERRORS = Counter("api_database_errors_total", "Database operation errors")


def create_app():
    app = Flask(__name__)
    mongo_uri = os.environ.get("MONGO_URI", "mongodb://mongo:27017/?retryWrites=false")
    database_name = os.environ.get("MONGO_DATABASE", "api_demo")
    collection_name = os.environ.get("MONGO_COLLECTION", "items")
    client = MongoClient(mongo_uri, serverSelectionTimeoutMS=3000)
    collection = client[database_name][collection_name]
    app.extensions["mongo_client"] = client
    app.extensions["items"] = collection

    @app.before_request
    def start_timer():
        request.start_time = time.perf_counter()

    @app.after_request
    def record_request(response):
        endpoint = request.endpoint or "unmatched"
        duration = time.perf_counter() - getattr(request, "start_time", time.perf_counter())
        REQUESTS.labels(request.method, endpoint, str(response.status_code)).inc()
        REQUEST_DURATION.labels(request.method, endpoint).observe(duration)
        return response

    def serialize(item):
        return {
            "id": str(item["_id"]),
            "name": item["name"],
            "description": item.get("description", ""),
            "created_at": item["created_at"].isoformat(),
        }

    def valid_object_id(value):
        return ObjectId.is_valid(value)

    @app.get("/")
    def index():
        return jsonify({"name": "API Demo", "version": "1.0.0", "docs": "See README.md"})

    @app.get("/healthz")
    def health():
        return jsonify({"status": "ok"})

    @app.get("/readyz")
    def ready():
        try:
            client.admin.command("ping")
            return jsonify({"status": "ready", "database": "connected"})
        except PyMongoError:
            DB_ERRORS.inc()
            return jsonify({"status": "not_ready", "database": "unavailable"}), 503

    @app.get("/metrics")
    def metrics():
        return Response(generate_latest(), mimetype=CONTENT_TYPE_LATEST)

    @app.get("/api/items")
    def list_items():
        try:
            items = collection.find().sort("created_at", -1).limit(100)
            return jsonify([serialize(item) for item in items])
        except PyMongoError:
            DB_ERRORS.inc()
            return jsonify({"error": "database unavailable"}), 503

    @app.post("/api/items")
    def create_item():
        payload = request.get_json(silent=True) or {}
        name = payload.get("name")
        if not isinstance(name, str) or not name.strip():
            return jsonify({"error": "'name' is required and must be a non-empty string"}), 400
        description = payload.get("description", "")
        if not isinstance(description, str):
            return jsonify({"error": "'description' must be a string"}), 400
        document = {
            "name": name.strip(),
            "description": description.strip(),
            "created_at": datetime.now(timezone.utc),
        }
        try:
            result = collection.insert_one(document)
            document["_id"] = result.inserted_id
            return jsonify(serialize(document)), 201
        except PyMongoError:
            DB_ERRORS.inc()
            return jsonify({"error": "database unavailable"}), 503

    @app.get("/api/items/<item_id>")
    def get_item(item_id):
        if not valid_object_id(item_id):
            return jsonify({"error": "invalid item id"}), 400
        try:
            item = collection.find_one({"_id": ObjectId(item_id)})
            if item is None:
                return jsonify({"error": "item not found"}), 404
            return jsonify(serialize(item))
        except PyMongoError:
            DB_ERRORS.inc()
            return jsonify({"error": "database unavailable"}), 503

    @app.put("/api/items/<item_id>")
    def update_item(item_id):
        if not valid_object_id(item_id):
            return jsonify({"error": "invalid item id"}), 400
        payload = request.get_json(silent=True) or {}
        updates = {}
        if "name" in payload:
            if not isinstance(payload["name"], str) or not payload["name"].strip():
                return jsonify({"error": "'name' must be a non-empty string"}), 400
            updates["name"] = payload["name"].strip()
        if "description" in payload:
            if not isinstance(payload["description"], str):
                return jsonify({"error": "'description' must be a string"}), 400
            updates["description"] = payload["description"].strip()
        if not updates:
            return jsonify({"error": "provide 'name' and/or 'description'"}), 400
        try:
            result = collection.update_one({"_id": ObjectId(item_id)}, {"$set": updates})
            if result.matched_count == 0:
                return jsonify({"error": "item not found"}), 404
            return jsonify(serialize(collection.find_one({"_id": ObjectId(item_id)})))
        except PyMongoError:
            DB_ERRORS.inc()
            return jsonify({"error": "database unavailable"}), 503

    @app.delete("/api/items/<item_id>")
    def delete_item(item_id):
        if not valid_object_id(item_id):
            return jsonify({"error": "invalid item id"}), 400
        try:
            result = collection.delete_one({"_id": ObjectId(item_id)})
            if result.deleted_count == 0:
                return jsonify({"error": "item not found"}), 404
            return "", 204
        except PyMongoError:
            DB_ERRORS.inc()
            return jsonify({"error": "database unavailable"}), 503

    return app


app = create_app()

if __name__ == "__main__":
    app.run(host="0.0.0.0", port=int(os.environ.get("PORT", "5000")))
