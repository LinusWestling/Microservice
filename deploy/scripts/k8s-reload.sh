#!/usr/bin/env bash
# Build a service image, load it into containerd, and restart its deployment.
set -euo pipefail

SERVICE="${1:?Usage: $0 <bff|auth|user|message|bot>}"
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"

case "$SERVICE" in
  bff)     DOCKERFILE=deploy/docker/Dockerfile.bff;     IMAGE=chat/bff:dev;     DEPLOY=bff ;;
  auth)    DOCKERFILE=deploy/docker/Dockerfile.auth;    IMAGE=chat/auth-service:dev; DEPLOY=auth-service ;;
  user)    DOCKERFILE=deploy/docker/Dockerfile.user;    IMAGE=chat/user-service:dev; DEPLOY=user-service ;;
  message) DOCKERFILE=deploy/docker/Dockerfile.message; IMAGE=chat/message-service:dev; DEPLOY=message-service ;;
  bot)     DOCKERFILE=deploy/docker/Dockerfile.bot;     IMAGE=chat/bot-service:dev; DEPLOY=bot-service ;;
  *) echo "Unknown service: $SERVICE" >&2; exit 1 ;;
esac

cd "$ROOT"
echo "Building $IMAGE..."
docker build -f "$DOCKERFILE" -t "$IMAGE" .

"$SCRIPT_DIR/k8s-load-image.sh" "$IMAGE"

echo "Restarting deployment/$DEPLOY..."
kubectl rollout restart "deployment/$DEPLOY"
kubectl rollout status "deployment/$DEPLOY" --timeout=120s

POD_IMAGE_ID="$(kubectl get pod -l "app=$DEPLOY" -o jsonpath='{.items[0].status.containerStatuses[0].imageID}')"
CONFIG_ID="$(docker image inspect "$IMAGE" --format '{{.Id}}' 2>/dev/null || true)"

echo "Pod image:    $POD_IMAGE_ID"
echo "Docker tag:   $IMAGE ($CONFIG_ID)"

if [[ -n "$CONFIG_ID" && "$POD_IMAGE_ID" == *"${CONFIG_ID#sha256:}"* ]]; then
  echo "Image digests match (pod is running the imported build)."
elif docker exec desktop-control-plane ctr -n=k8s.io images ls 2>/dev/null | grep -q "${IMAGE##*/}"; then
  echo "Image is present in containerd. (Pod reports config digest; manifest index id may differ — that is normal.)"
else
  echo "Warning: could not confirm image in containerd. Check: ./deploy/scripts/k8s-load-image.sh $IMAGE" >&2
fi
