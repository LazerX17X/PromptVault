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

Open `http://localhost:8080`. The container listens on port 8080 in local Compose.

## Deploy free on Render (Frankfurt)

The repository includes a root `Dockerfile` and `render.yaml` Blueprint. Render builds the .NET 10 container from GitHub.

1. Sign in at https://dashboard.render.com/.
2. Choose **New → Blueprint** and connect the repository `LazerX17X/PromptVault`, branch `main`.
3. Render detects the root `render.yaml`. Review the service named `promptvault`.
4. Enter the two prompted values from your Supabase project:
   - `Supabase__Url`: your Supabase project URL
   - `Supabase__PublishableKey`: your Supabase publishable key (never use the service-role key)
5. Confirm the region is **Frankfurt** and the compute plan is **Free**, then apply.
6. Wait for the first deploy to finish. Open the generated `.onrender.com` URL.
7. Verify `/api/health` returns HTTP 200 and JSON containing `"status":"ok"`.

Render supplies the `PORT` environment variable (default 10000). The ASP.NET Core app binds to `0.0.0.0:$PORT`; local Docker Compose overrides it to 8080. The Render health check uses `/api/health`.

### Free-tier limitations

Render Free web services have 512 MB RAM and spin down after 15 minutes without inbound traffic; waking up can take about a minute. Their filesystem is ephemeral, so do not store user uploads or persistent data on the container. The free tier is intended for hobby/testing, not production. Render may restart free instances, and monthly included instance-hours, bandwidth, and build minutes apply. Check the current dashboard usage before deployment.

## API (phase 1)

- `GET /api/health`
- `GET /api/community-prompts`
- `POST /api/community-prompts`
- `PUT /api/community-prompts/{id}`
- `DELETE /api/community-prompts/{id}`

Writes require a valid Supabase access token and are additionally checked by the existing Supabase RLS policies. The API does not use a service-role key. Community API requests are rate-limited to 60 per minute per server instance.

## Security and cost notes

- Never commit `.env`, database passwords, JWT secrets, or Supabase service-role keys.
- Use only the Supabase publishable key in this app; RLS must protect the database.
- The Render Free instance has tight memory and CPU limits. Monitor memory and deployment logs.
- Supabase free projects may pause after inactivity. Check the current Supabase plan limits separately.

## Migration plan

1. **Foundation:** ASP.NET Core host, health endpoint, container setup, same-origin API. (Implemented)
2. **Community prompts:** browser calls go through the C# API while Supabase Auth and RLS are retained. (Initial migration implemented)
3. **Accounts and private vault sync:** design user-owned tables and migrate local data only with explicit user opt-in.
4. **Operations:** add automated integration tests, backups, observability, upload storage, and abuse protection before public launch.
