# Seyal

Seyal is a HRMS monorepo. The application source is organized as:

- `backend/` — ASP.NET Core API and persistence.
- `frontend/` — React client.

## Run

Copy the existing development settings into the root `.env` (or edit the
generated file with your local values), then provision a fresh database from the repository root. Use the Clerk ID
of an active user with a verified primary email for the first admin:

```sh
docker compose build app
docker compose run --rm app provision \
  --Provisioning:Name "Example Company" \
  --Provisioning:Timezone "Asia/Kolkata" \
  --Provisioning:Type PrivateLimited \
  --Provisioning:OwnerClerkId "user_your_clerk_id"
```

Start the application after provisioning:

```sh
docker compose up --build
```

The frontend API client is regenerated from `frontend/openapi.yaml` during the
image build, then Vite builds the frontend and the resulting static files are
served by the ASP.NET backend from one application container on port 8080.

Each database hosts one organization. The owner can sign in, create the first branch, and
invite employees from the app. The readiness endpoint is `/health/ready`.
