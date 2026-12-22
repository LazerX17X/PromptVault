# PromptVault

PromptVault is a full-stack ASP.NET Core application with a browser-based frontend.

## Architecture

- **ASP.NET Core 10 LTS** serves the website from `PromptVault.Api/wwwroot` and exposes same-origin `/api` endpoints.
- **Supabase** remains the PostgreSQL database and authentication provider during this migration phase.
- The C# API forwards the signed-in user's Supabase access token to Supabase REST. Supabase Row Level Security (RLS) remains the authority for read/write permissions.
- No Supabase service-role key is stored in this repository.
- The private personal vault remains in browser IndexedDB/local storage for now. Existing browser data is not deleted or migrated automatically.

## Run locally

Requirements: .NET 10 SDK.

Set the Supabase configuration as environment variables:

```bash
export Supabase__Url="https://YOUR_PROJECT.supabase.co"
export Supabase__PublishableKey="YOUR_SUPABASE_PUBLISHABLE_KEY"
dotnet run --project PromptVault.Api
```

On Windows PowerShell:

```powershell
$env:Supabase__Url="https://YOUR_PROJECT.supabase.co"
$env:Supabase__PublishableKey="YOUR_SUPABASE_PUBLISHABLE_KEY"
dotnet run --project PromptVault.Api
```

Open the local URL printed by ASP.NET Core. Health endpoint: `GET /api/health`.

## Docker

Copy `.env.example` to `.env`, fill in the Supabase URL and publishable key, then run:

```bash
docker compose up --build -d
```

Open `http://localhost:8080`. The container listens on port `8080`.

## API (phase 1)

- `GET /api/health`
- `GET /api/community-prompts`
- `POST /api/community-prompts`
- `PUT /api/community-prompts/{id}`
- `DELETE /api/community-prompts/{id}`

Writes require a valid Supabase access token and are additionally checked by the existing Supabase RLS policies. The API does not use a service-role key. Community API requests are rate-limited to 60 per minute per server instance.

## Deploy to Koyeb (free instance)

The repository root contains a Dockerfile that Koyeb can build directly.

1. Sign in at https://app.koyeb.com/ and connect GitHub.
2. Create **Web Service** → choose repository `LazerX17X/PromptVault` and branch `main`.
3. Select the **Dockerfile** builder. Dockerfile path: `Dockerfile`; work directory: repository root.
4. Choose region **Frankfurt (FRA)**.
5. Choose the **Free** instance type. The free instance is limited to 512 MB RAM, 0.1 vCPU and 2 GB SSD, and scales to zero after one hour without traffic. It is intended for testing/hobby projects, not production.
6. In Exposed ports, configure port `8080`, protocol `HTTP`, and route `/` to port `8080`.
7. Add these environment variables (use the actual values from your Supabase project):
   - `Supabase__Url` = your Supabase project URL
   - `Supabase__PublishableKey` = your Supabase publishable key
   - `ASPNETCORE_ENVIRONMENT` = `Production`
   - `ASPNETCORE_HTTP_PORTS` = `8080`
8. Under Health checks, customize the check for port 8080:
   - Protocol: `HTTP`
   - Path: `/api/health`
   - Method: `GET`
   - Expected response: any `2xx` status (the endpoint returns `200 OK`).
9. Deploy and wait until the deployment is Healthy. Open the generated `.koyeb.app` URL and verify `/api/health` returns JSON with `"status":"ok"`.

Koyeb terminates HTTPS at its edge and forwards traffic to the container over its internal HTTP port. The application therefore listens on HTTP port 8080; do not enable a second HTTPS listener inside the container.

The free Koyeb instance is one per organization and is not intended for production workloads. It may cold-start after being scaled to zero. Koyeb may require account verification or a payment method depending on its current onboarding checks; do not select a paid instance.

## Security and cost notes

- Never commit `.env`, database passwords, JWT secrets, or Supabase service-role keys.
- Use only the Supabase publishable key in this app; RLS must protect the database.
- The current free Koyeb instance has tight memory and CPU limits. Monitor memory and deployment logs.
- Supabase free projects may pause after inactivity. Check the current Supabase plan limits separately.

## Migration plan

1. **Foundation:** ASP.NET Core host, health endpoint, container setup, same-origin API. (Implemented)
2. **Community prompts:** browser calls go through the C# API while Supabase Auth and RLS are retained. (Initial migration implemented)
3. **Accounts and private vault sync:** design user-owned tables and migrate local data only with explicit user opt-in.
4. **Operations:** add automated integration tests, backups, observability, upload storage, and abuse protection before public launch.
