# Kubernetes deployment

The manifests deploy the Go frontend, Flask API, and MongoDB in the `api-demo` namespace. Services provide stable names for the three tiers. MongoDB uses a static local PersistentVolume and a matching claim.

## Prepare local storage

1. Choose a schedulable node and find its hostname label.

   ```sh
   kubectl get nodes -L kubernetes.io/hostname
   ```

2. On that node, create `/mnt/disks/api-demo-mongodb` and ensure the MongoDB container can write to it.
3. Replace `REPLACE_WITH_NODE_HOSTNAME` in `mongodb-storage.yaml` with that node's `kubernetes.io/hostname` label value.

The volume is tied to that node. If the node is lost, Kubernetes cannot move its data to another node. The declared 5 GiB capacity is used for binding and does not enforce a filesystem quota. Back up data separately. For kind, the directory must exist inside the selected kind node container or be mounted into it when the cluster is created.

## Build and deploy

Build the application images from the repository root.

```sh
docker build -t api-demo-api:local ./api
docker build -t api-demo-frontend:local ./frontend
```

Make these images available on every node that may run the app. For kind, load them into your cluster, replacing `<cluster-name>` with its name.

```sh
kind load docker-image api-demo-api:local api-demo-frontend:local --name <cluster-name>
```

For other clusters, load the images into the node runtime or push them to your registry and update the image names in `api.yaml` and `frontend.yaml`.

```sh
kubectl apply -k k8s
kubectl -n api-demo get pods,services,persistentvolumeclaims
kubectl get persistentvolume api-demo-mongodb-local
kubectl -n api-demo port-forward service/frontend 8080:8080
```

Open <http://localhost:8080>. The API and MongoDB are reachable through their Kubernetes services inside the cluster.

The frontend and API expose `/metrics`. Their pod annotations can be used by a Prometheus installation configured to discover annotated pods. This deployment does not install Prometheus or Grafana.

## Remove the deployment

```sh
kubectl delete -k k8s
```

The PersistentVolume uses `Retain`, so its node directory and data remain. Reusing the volume after deleting its claim requires handling the released volume and claim binding. Deleting the node or its local directory can remove the data.
