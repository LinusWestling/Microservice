# Chat Microservices

This repository implements `Laboration 2` as a distributed chat application in `.NET 10`. The system is built as a set of small ASP.NET Core services with a `BFF`, `Auth Service`, `User Service`, `Message Service`, `RabbitMQ`, `gRPC`, `JWT`, `Docker`, and `Kubernetes`.

The rebuild targets `VG` from the start, so the codebase is structured for:

- service isolation
- external REST communication through the `BFF`
- internal `gRPC` communication
- event-driven messaging with `RabbitMQ`
- JWT-based authentication
- Docker packaging
- Kubernetes deployment

## Solution layout

- `Chat.sln`: top-level solution
- `Directory.Packages.props`: central NuGet package versions
- `docs/lab2-requirements.md`: extracted assignment requirements
- `docs/architecture.md`: implementation architecture and contracts
- `proto/user.proto`: gRPC contract owned by `User Service`
- `src/Bff/Chat.Bff.Api`: client-facing BFF API
- `src/Services/Chat.Auth.Api`: login and JWT issuance
- `src/Services/Chat.User.Api`: user CRUD, password storage, gRPC profile service
- `src/Services/Chat.Message.Api`: message persistence and event publishing
- `src/Services/Chat.Bot.Service`: RabbitMQ consumer that auto-replies to chat messages
- `src/Shared/Chat.Contracts`: shared DTOs, event contracts, and security helpers
- `tests/Chat.Tests`: focused test project
- `deploy/docker`: Docker and Compose assets
- `deploy/k8s`: Kubernetes manifests

## Core architecture

- `BFF` is the only public backend entrypoint.
- `Auth Service` issues JWT tokens after verifying credentials.
- `User Service` owns user data in `UserDB`.
- `Message Service` owns message data in `MessageDB`.
- `Message Service` calls `User Service` over `gRPC` to retrieve sender profile data.
- `Message Service` publishes `message-published` to `RabbitMQ` after storing a message.
- `Bot Service` consumes `message-published` and can post automatic replies.

## Planned local ports

- `bff`: `8000`
- `auth-service`: `8001`
- `user-service`: `8002`
- `message-service`: `8003`
- `user-service gRPC`: `50051`

## Useful commands

Restore packages:

```bash
/usr/local/share/dotnet/dotnet restore
```

Restore local tools:

```bash
/usr/local/share/dotnet/dotnet tool restore
```

Build the solution:

```bash
/usr/local/share/dotnet/dotnet build Chat.sln
```

Run tests:

```bash
/usr/local/share/dotnet/dotnet test Chat.sln
```

Start the local container stack:

```bash
docker compose -f deploy/docker/compose.yaml up --build
```

Build local Docker images for Kubernetes:

```bash
docker build -f deploy/docker/Dockerfile.user -t chat/user-service:dev .
docker build -f deploy/docker/Dockerfile.auth -t chat/auth-service:dev .
docker build -f deploy/docker/Dockerfile.message -t chat/message-service:dev .
docker build -f deploy/docker/Dockerfile.bff -t chat/bff:dev .
docker build -f deploy/docker/Dockerfile.bot -t chat/bot-service:dev .
```

After changing code, rebuild **and** reload into the cluster (see notes below). Shortcut for one service:

```bash
chmod +x deploy/scripts/*.sh
./deploy/scripts/k8s-reload.sh bff
```

Run `kubectl apply -f deploy/k8s/services.yaml` **once** after pulling manifest changes (for example `imagePullPolicy: Never`). Do not paste shell comments on the same line as `kubectl` — `# ...` will be passed as arguments.

Deploy to Kubernetes on Docker Desktop:

1. Enable `Kubernetes` in Docker Desktop settings.
2. Verify the local cluster is available:

```bash
kubectl cluster-info
```

3. Apply the Kubernetes manifests:

```bash
kubectl apply -f deploy/k8s/configmap.yaml
kubectl apply -f deploy/k8s/secret.yaml
kubectl apply -f deploy/k8s/databases.yaml
kubectl apply -f deploy/k8s/rabbitmq.yaml
kubectl apply -f deploy/k8s/services.yaml
```

4. Check the workloads:

```bash
kubectl get pods
kubectl get svc
```

5. Expose the `BFF` locally:

```bash
kubectl port-forward service/bff 8000:8000
```

Then open `http://localhost:8000`.

Notes:

- The Kubernetes manifests use local Docker images tagged as `chat/*:dev` with `imagePullPolicy: Never` (cluster-local only).
- **Docker Desktop + Kubernetes:** the kubelet uses **containerd**, which is separate from the Docker daemon (`dockerd`) unless you enable **Settings → General → “Use containerd for pulling and storing images”**. If that setting is off, `docker build` updates dockerd but pods may keep an older `chat/*:dev` image in containerd. `kubectl rollout restart` alone does not pick up new code.

  **Option A — import after each build (default workflow):**

  ```bash
  docker build -f deploy/docker/Dockerfile.bff -t chat/bff:dev .
  ./deploy/scripts/k8s-load-image.sh chat/bff:dev
  kubectl rollout restart deployment/bff
  ```

  Or use `./deploy/scripts/k8s-reload.sh bff` to build, import, and restart in one step.

  **Option B — enable containerd image store in Docker Desktop** so `docker build` is visible to Kubernetes without `k8s-load-image.sh`.

  **Verify** the running pod uses the image you just built:

  ```bash
  kubectl get pod -l app=bff -o jsonpath='{.items[0].status.containerStatuses[0].imageID}{"\n"}'
  docker inspect chat/bff:dev --format '{{.Id}}{{"\n"}}'
  ```

  The digests should match after a successful import.

