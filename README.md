# Ticket Tracker

A small support-ticket tracker. You can create tickets, search and filter them, change their status, delete them, and see a summary by status and priority. Anyone can read the tickets; creating, changing and deleting need a login.

- **Backend:** C#, ASP.NET Core Web API (.NET 10), Entity Framework Core, SQL Server, xUnit
- **Frontend:** React + TypeScript (Vite)

```
backend/TicketTracker.Api     the API (controllers, services, EF Core, migrations)
backend/TicketTracker.Tests   xUnit tests
backend/PasswordHasher        tiny tool that creates the hash for the demo user's password
frontend/                     React app
docker-compose.yml            SQL Server + API + frontend
REVIEW.md                     Part 2 (code review) and the bonus answer
```

**Live URL:** none. I did not deploy it (an Azure deployment is on the list at the end).

## Run it with Docker

Needs Docker with Compose.

```bash
cp .env.example .env
docker compose up --build
```

- App: http://localhost:8080
- API and Swagger: http://localhost:8000/swagger
- Login: `demo` / `demo-password`

The API creates the tables itself on start (`Database__MigrateOnStart`). The database is not published to your machine. On Apple Silicon the SQL Server image runs through emulation, so the first start is slow. `docker compose down -v` also deletes the data.

## Run it without Docker

Needs the .NET 10 SDK, Node 22.12+ and a SQL Server (LocalDB, Docker or Azure SQL). If you only have a newer .NET, set `DOTNET_ROLL_FORWARD=Major` first.

**1. Backend.** .NET does not read `.env` files, so I use [user-secrets](https://learn.microsoft.com/aspnet/core/security/app-secrets) for local settings (they are stored outside the repo). First the login settings (see [Login](#login) for the hash):

```bash
cd backend/TicketTracker.Api
dotnet user-secrets set "Auth:Username" "demo"
dotnet user-secrets set "Auth:PasswordHash" "<hash>"
dotnet user-secrets set "Jwt:Secret" "<at least 32 characters>"
```

Then pick a database:

```bash
# a) SQL Server
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost,1433;Database=TicketTracker;User Id=sa;Password=<your password>;TrustServerCertificate=True"
dotnet user-secrets set "Database:MigrateOnStart" "true"      # creates the tables on start

# b) SQLite, if you have no SQL Server. Only meant for a quick look and for the tests;
#    the migrations are written for SQL Server.
dotnet user-secrets set "Database:Provider" "Sqlite"
dotnet user-secrets set "ConnectionStrings:Default" "Data Source=tickets.db"
```

Then start it:

```bash
dotnet run                  # http://localhost:8000/swagger
```

**2. Frontend** (second terminal):

```bash
cd frontend
cp .env.example .env        # VITE_API_URL=http://localhost:8000
npm install
npm run dev                 # http://localhost:5173
```

### Login

There is one demo user and everything about it comes from configuration, nothing is in the code. `.env.example` has the hash of the password `demo-password`. To use your own:

```bash
dotnet run --project backend/PasswordHasher     # asks for a password, prints the hash
```

Put the hash in `Auth:PasswordHash` (user-secrets) or `AUTH_PASSWORD_HASH` (`.env`), and use a different `Jwt:Secret` / `JWT_SECRET` (at least 32 characters, for example `openssl rand -hex 32`). The secret in `.env.example` is only an example.

In Swagger: call `POST /api/auth/login`, press **Authorize** and paste the `access_token`.

### Settings

In configuration files and user-secrets they are written `Section:Name`; as environment variables `Section__Name`.

| Setting | Meaning |
| --- | --- |
| `ConnectionStrings:Default` | Database connection string. |
| `Database:Provider` | `SqlServer` (default) or `Sqlite`. |
| `Database:MigrateOnStart` | `true` applies the migrations when the API starts. Default `false`. |
| `Cors:Origins` | Websites that may call the API from a browser. Default `http://localhost:5173`. |
| `Auth:Username`, `Auth:PasswordHash` | The demo user. Required. |
| `Jwt:Secret` | Signs the login tokens, 32+ characters. Required. |
| `Jwt:ExpireMinutes` | Lifetime of a token. Default 60. |
| `VITE_API_URL` | (frontend) Address the browser uses to reach the API. It is fixed when the frontend is built. |

The API refuses to start if a required setting is missing or the secret is too short.

## Tests

```bash
cd backend
dotnet test                                   # uses SQLite, no setup needed
TEST_SQLSERVER="Server=localhost,1433;User Id=sa;Password=...;TrustServerCertificate=True" dotnet test   # on a real SQL Server

cd ../frontend
npm run lint
npm run build                                 # type-checks, then builds
```

The tests start the real API in memory (`WebApplicationFactory`) with an empty database for each test, and talk to it over HTTP. They cover creating, validation, 404, filtering, search, paging, summary, update, delete, login, the 401 cases, CORS and unexpected errors. With `TEST_SQLSERVER` set, each test gets its own temporary SQL Server database that is created from the migrations and removed afterwards.

GitHub Actions (`.github/workflows/ci.yml`) runs the backend tests on SQLite, the same tests on a SQL Server service container, a check that the model and the migrations still match, and the frontend lint and build. All three jobs pass on `main`.

## API

Everything is under `/api` and documented in Swagger.

| Method and path | Description |
| --- | --- |
| `POST /api/auth/login` | Body `{ username, password }`. Returns `{ access_token, token_type }`, or `401`. |
| `GET /api/tickets` | List. Query: `status`, `search` (title contains, ignoring case), `page` (default 1), `page_size` (default 10, max 100). Returns `{ items, page, page_size, total_count, total_pages }`, newest first. |
| `GET /api/tickets/summary` | Counts per status and per priority. |
| `GET /api/tickets/{id}` | One ticket, or `404`. |
| `POST /api/tickets` | Create. `201` with a `Location` header. Needs a token. |
| `PUT /api/tickets/{id}` | Replace a ticket. Needs a token. |
| `DELETE /api/tickets/{id}` | Delete, `204`. Needs a token. |

A ticket has `id`, `title` (1–120 characters, trimmed), `description`, `status` (`open`, `in_progress`, `closed`), `priority` (`low`, `medium`, `high`), `created_at` and `updated_at` (UTC, set by the server). JSON uses snake_case.

Protected endpoints need `Authorization: Bearer <token>`; without a valid one they return `401` (before any `400` or `404`).

Errors are ProblemDetails (`application/problem+json`): invalid input is `400`, a missing ticket `404`, a missing or bad token `401`, and an unexpected failure `500` with no internal details.

```json
{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "One or more validation errors occurred.",
  "status": 400,
  "errors": { "Title": ["The Title field is required."] },
  "traceId": "00-..."
}
```

## Tech choices

- **ASP.NET Core with controllers:** controllers keep each endpoint small and give automatic `400` validation responses with DataAnnotations. Controllers only deal with HTTP; `TicketService` does the database work.
- **EF Core with SQL Server:** filtering, counting, sorting and paging are all translated to SQL, and the summary is two `GROUP BY` queries, so no tickets are loaded into memory to count them. Search uses `LIKE` with `%`, `_` and `[` escaped so they match themselves. Indexes on `Status` and `CreatedAt` back the list.
- **Migrations:** a normal EF Core migration (`dotnet ef`, tool pinned in `dotnet-tools.json`). CI fails if the model changes without a migration.
- **DTOs and validation:** requests and responses are separate classes, not the entity. Unknown JSON fields are rejected, so a client cannot send its own `id` or `created_at`.
- **Time:** the service uses `TimeProvider`, so the tests can control the clock instead of sleeping.
- **JWT login:** a signed token that expires, checked by the standard JWT bearer middleware. The password is only kept as an ASP.NET Identity hash (PBKDF2), and the login runs both checks even when the username is wrong.
- **React + TypeScript:** a typed API layer turns every error response into a typed `ApiError`. The list logic is in two hooks (`useTickets`, `useSummary`). No UI or state library; the charts are plain CSS. The login token lives in memory only.
- **Docker Compose:** one command for SQL Server, the API and the frontend (built once, served by nginx). The API image runs as the non-root user of the aspnet image.

## Assumptions

- There is a single demo user and no user table. Reading is public; only writes are protected.
- The token is kept in memory, so reloading the page logs you out. I chose that over `localStorage` to keep the token away from scripts.
- Tokens expire after 60 minutes and cannot be revoked earlier. There is no refresh token.
- `PUT` replaces the whole ticket, so `title`, `status` and `priority` are required.
- New tickets default to `open` and `medium`; the create form can set both.
- Search only looks at the title, as a case-insensitive substring. (On SQL Server this relies on the default case-insensitive collation.)
- The list is newest first. The frontend uses a page size of 10; the API allows up to 100.
- Delete is permanent, with a confirm step in the UI.
- SQLite exists only so the project can run where SQL Server is not available. The real target is SQL Server.

## What I could not check

I built this on an Apple Silicon Mac with neither SQL Server nor Docker, so on my machine everything ran on SQLite. GitHub Actions covers part of that gap:

- **SQL Server:** the CI job `backend-sqlserver` runs the same 57 tests on a real SQL Server 2022 container, creating each test database from the migration, and they pass. I have not run the app against SQL Server by hand.
- **.NET 10:** CI builds and tests on .NET 10. Locally I used a newer runtime (11) with `DOTNET_ROLL_FORWARD=Major`.
- **Docker:** `docker compose up` and the two Dockerfiles were never run, and CI does not build the images. I ran what is inside them by hand (a Release publish, started in Production mode from environment variables), and the compose file parses.
- The frontend has no automated tests. I checked it by hand in a browser.

## What I would improve with more time

- Frontend tests (Vitest and Testing Library) and one Playwright end-to-end test.
- Check API responses at runtime in the frontend (for example with Zod) instead of trusting the TypeScript types.
- An edit page for the title and description (today only the status can be changed after creating a ticket).
- Concurrency control on `PUT`, so two people do not overwrite each other (a row version column).
- Users and roles instead of one demo user, refresh tokens in an `HttpOnly` cookie so a reload keeps you signed in, and rate limiting on login.
- Cleaner validation messages for bad JSON values (today they mention .NET type names).
- Sorting and a priority filter, and cursor paging instead of `Skip/Take` for very large tables.
- Structured logging, health checks that also test the database, and running migrations as a separate deploy step instead of on start.
- An Azure deployment (App Service plus Azure SQL).

## Part 2 and bonus

The code review of the two samples (C# and SQL) and the LLM bonus answer are in [REVIEW.md](REVIEW.md).
