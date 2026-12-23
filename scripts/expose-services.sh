#!/usr/bin/env bash
set -euo pipefail

LOG_DIR="${LOG_DIR:-/tmp/otel-port-forwards}"
mkdir -p "$LOG_DIR"

start_forward() {
	local name="$1"
	local namespace="$2"
	local service="$3"
	local local_port="$4"
	local remote_port="$5"
	local pid_file="$LOG_DIR/$name.pid"
	local log_file="$LOG_DIR/$name.log"

	if [[ -f "$pid_file" ]]; then
		local pid command
		pid=$(<"$pid_file")
		if kill -0 "$pid" 2>/dev/null; then
			command=$(ps -p "$pid" -o args= 2>/dev/null || true)
			if [[ "$command" == *"port-forward"* && "$command" == *"svc/$service"* ]]; then
				printf '%s is already running (PID %s)\n' "$name" "$pid"
				return
			fi
		fi
		rm -f "$pid_file"
	fi

	nohup kubectl port-forward --address 127.0.0.1 -n "$namespace" \
		"svc/$service" "$local_port:$remote_port" \
		>"$log_file" 2>&1 </dev/null &
	local pid=$!
	printf '%s\n' "$pid" > "$pid_file"
	printf '%s: http://localhost:%s (PID %s, log %s)\n' \
		"$name" "$local_port" "$pid" "$log_file"
}

#start_forward name namespace servicename hostport containerport
start_forward frontend api-demo frontend 8080 8080
start_forward api api-demo api 5000 5000
start_forward mongo api-demo mongo 27017 27017
start_forward grafana monitoring kube-prometheus-stack-grafana 3000 80
start_forward prometheus monitoring prometheus-operated 9090 9090
start_forward loki loki loki-gateway 3100 80