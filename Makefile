CLUSTER_NAME          ?= kind-app
APP_NAMESPACE         ?= api-demo
MONITORING_NAMESPACE  ?= monitoring
LOKI_NAMESPACE        ?= loki
HELM_RELEASE          ?= kube-prometheus-stack
LOKI_RELEASE          ?= loki


.PHONY: up down cluster-build deploy monitoring loki alloy expose delete cluster-destroy

up:
	docker start app-control-plane


cluster-build:
	kind create cluster --config kind/app.yaml



deploy:
	kubectl create -k k8s


# Deploys k8s-prometheus-grafana-stack
monitoring:
	helm repo add prometheus-community https://prometheus-community.github.io/helm-charts >/dev/null 2>&1 || true
	helm repo update >/dev/null
	kubectl create namespace $(MONITORING_NAMESPACE) --dry-run=client -o yaml | kubectl apply -f -
	helm upgrade --install $(HELM_RELEASE) prometheus-community/kube-prometheus-stack \
		--namespace $(MONITORING_NAMESPACE) \
		-f prometheus/values.yaml \
		--wait --timeout 5m

# Loki Deployment 
loki:
	helm repo add grafana-community https://grafana-community.github.io/helm-charts >/dev/null 2>&1 || true
	helm repo update >/dev/null 
	kubectl create namespace $(LOKI_NAMESPACE) --dry-run=client -o yaml | kubectl apply -f -
	helm upgrade --install $(LOKI_RELEASE) grafana-community/loki \
		--namespace $(LOKI_NAMESPACE) \
		-f loki/values.yaml \
		--wait --timeout 5m

# Deploy Grafana Alloy for logs forwarding to Loki
alloy:
	helm repo add grafana https://grafana.github.io/helm-charts  >/dev/null 2>&1 || true
	helm repo update >/dev/null
	helm upgrade --install k8s-monitoring grafana/k8s-monitoring --version 4.6.1 \
		--namespace $(MONITORING_NAMESPACE) \
		-f alloy/values.yaml \
		--wait --timeout 5m

expose:
	@bash scripts/expose-services.sh

servicemonitor:
	kubectl apply -f k8s/service-monitor-api.yaml 
	kubectl apply -f k8s/service-monitor-frontend.yaml 

dashboard:
	kubectl create configmap api-demo-dashboard \
		--from-file=app-dashboard.json=grafana/dashboards/app-dashboard.json \
		-n $(MONITORING_NAMESPACE) \
		--dry-run=client -o yaml | kubectl apply -f -
	kubectl label configmap api-demo-dashboard -n $(MONITORING_NAMESPACE) grafana_dashboard=1 --overwrite

down: 
	docker stop app-control-plane

delete:
	kubectl delete -k k8s

cluster-destroy:
	kind delete cluster app