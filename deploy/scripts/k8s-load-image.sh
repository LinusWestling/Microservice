#!/usr/bin/env bash
# Load a locally built Docker image into the Kubernetes node (containerd).
# Required on Docker Desktop when "Use containerd for pulling and storing images"
# is disabled: docker build writes to dockerd, but the kubelet reads containerd.
set -euo pipefail

IMAGE="${1:?Usage: $0 <image>   e.g. chat/bff:dev}"
CTR_NODE="${CTR_NODE:-desktop-control-plane}"

if ! docker image inspect "$IMAGE" >/dev/null 2>&1; then
  echo "Image not found in Docker: $IMAGE" >&2
  exit 1
fi

echo "Importing $IMAGE into containerd (node: $CTR_NODE)..."
docker save "$IMAGE" | docker exec -i "$CTR_NODE" ctr -n=k8s.io images import -

echo "Done. Restart the deployment, e.g.:"
echo "  kubectl rollout restart deployment/<name>"
