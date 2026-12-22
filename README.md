# PromptVault

PromptVault is migrating from a browser-only application to a full-stack ASP.NET Core application.

## Architecture

- ASP.NET Core 8 serves the website from `PromptVault.Api/wwwroot` and exposes the same-origin `/api` endpoints.
- Supabase remains the PostgreSQL database and authentication provider in this migration phase.
- The C# API forwards the signed-in user's Supabase access token to Supabase REST. Supabase Row Level Security (RLS) remains the authority for read/write permissions.
- No Supabase service-role key is stored in this repository.
- The private personal vault remains in browser IndexedDB/local storage for now. Existing browser data is not deleted or migrated automatically.

## Run locally

Requirements: .NET 8 SDK.

Set the Supabase configuration as environment variables:

```bash
# Linux/macOS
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

Open the local URL printed by ASP.NET Core. Health check: `/api/health`.

## Docker

Copy `.env.example` to `.env`, fill in the Supabase URL and publishable key, then run:

```bash
docker compose up --build -d
```

Open `http://localhost:8080`.

## API (phase 1)

- `GET /api/health`
- `GET /api/community-prompts`
- `POST /api/community-prompts`
- `PUT /api/community-prompts/{id}`
- `DELETE /api/community-prompts/{id}`

Writes require a valid Supabase access token and are additionally checked by the existing Supabase RLS policies. The API does not use a service-role key. Requests are rate-limited to 60 per minute per server instance.

## Deployment

GitHub Pages cannot run ASP.NET Core. Deploy the Docker image to a container-capable host or VPS and configure the two Supabase environment variables there. Put HTTPS in front of the application using the host's reverse proxy or managed TLS.

Do not commit `.env`, database passwords, JWT secrets, or Supabase service-role keys.

## Migration plan

1. **Foundation:** ASP.NET Core host, health endpoint, container setup, same-origin API.
2. **Community prompts:** browser calls now go through the C# API while Supabase Auth and RLS are retained.
3. **Accounts and private vault sync:** design user-owned tables and migrate local data only with explicit user opt-in.
4. **Operations:** add automated integration tests, backups, observability, upload storage, and abuse protection before public launch.
