# Ticket Tracker

A small support-ticket tracker: create tickets, search and filter them, change their status, delete them, and see a summary by status and priority. Anyone can read; creating, changing and deleting need a login.

- **Backend:** Python 3.12, FastAPI, SQLAlchemy 2.0 (async), Alembic, PostgreSQL, pytest
- **Frontend:** React + TypeScript (Vite)

```
backend/    FastAPI app, Alembic migrations, tests
frontend/   React app
docker-compose.yml   PostgreSQL + API + frontend
.github/workflows/ci.yml   backend tests and frontend build
```

## Run it with Docker

Needs Docker with Compose.

```bash
cp .env.example .env        # demo login settings; compose stops with a message if it is missing
docker compose up --build
```

| What | URL |
| --- | --- |
| Frontend | http://localhost:8080 |
| API docs (Swagger) | http://localhost:8000/docs |

The API container runs `alembic upgrade head` before it starts, so the database schema is created automatically. The database is not published to your machine, so it cannot clash with a Postgres you already run. Data lives in the `pgdata` volume; `docker compose down -v` deletes it.

Log in with the demo user **`demo` / `demo-password`** (see [Login](#login)).

The database password defaults to `tickets` (local use only). To change it, set `POSTGRES_PASSWORD` in your shell or in a `.env` file next to `docker-compose.yml`.

## Run it without Docker

Needs Python 3.12+, Node 22.12+ (the CI uses 24), and a running PostgreSQL.

**1. Backend**

```bash
cd backend
python3 -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt

createdb tickets                    # or create the database any way you like
cp .env.example .env                # then set DATABASE_URL (user, password, database name)
                                    # the login settings in it work as they are (see "Login")
alembic upgrade head                # create the tables
uvicorn app.main:app --reload       # http://localhost:8000/docs
```

**2. Frontend** (in a second terminal)

```bash
cd frontend
cp .env.example .env                # VITE_API_URL=http://localhost:8000
npm install
npm run dev                         # http://localhost:5173
```

### Configuration

| Variable | Where | Meaning |
| --- | --- | --- |
| `DATABASE_URL` | backend | `postgresql+asyncpg://user:password@host:5432/dbname`. Required; the app will not start without it. |
| `CORS_ORIGINS` | backend | JSON list of browser origins allowed to call the API. Default `["http://localhost:5173"]`. |
| `AUTH_USERNAME` | backend | Username of the one demo user. Required. |
| `AUTH_PASSWORD_HASH` | backend | Argon2 hash of that user's password (never the password itself). Required. Wrap it in single quotes in `.env` files: it contains `$`. |
| `JWT_SECRET` | backend | Signs the login tokens; at least 32 characters. Required. |
| `JWT_EXPIRE_MINUTES` | backend | How long a login token is valid. Default 60. |
| `TEST_DATABASE_URL` | backend tests | Database used by pytest. Its name must end in `_test`, because the tests drop its tables. |
| `VITE_API_URL` | frontend | Address the **browser** uses to reach the API. It is baked into the JavaScript at build time. |

## Login

There is one demo user, configured entirely through environment variables (nothing is hard-coded). The two `.env.example` files contain a ready-to-use demo user: **`demo` / `demo-password`**. Anyone can read tickets and the summary; the create form, the status dropdown and Delete only appear after logging in.

To use your own password and secret instead:

```bash
cd backend && source .venv/bin/activate
python -c "import getpass; from argon2 import PasswordHasher; print(PasswordHasher().hash(getpass.getpass()))"
openssl rand -hex 32                # a good JWT_SECRET
```

Put the printed hash in `AUTH_PASSWORD_HASH` (in single quotes) and the random string in `JWT_SECRET`. The example secret is public, so replace it for anything other than local use.

In Swagger (`/docs`), call `POST /api/auth/login`, then press **Authorize** and paste the `access_token`.

## Tests and checks

```bash
cd backend
createdb tickets_test               # once
pytest                              # TEST_DATABASE_URL: environment variable or backend/.env,
                                    # default postgresql+asyncpg://postgres:postgres@localhost:5432/tickets_test
alembic check                       # fails if the models and migrations disagree (needs DATABASE_URL)

cd ../frontend
npm run lint
npm run build                       # type-checks with tsc, then builds
```

The tests run against a real PostgreSQL (not SQLite), because the app relies on Postgres enums and case-insensitive search. Each test gets freshly created tables, and the app's database dependency is overridden to use them.

GitHub Actions (`.github/workflows/ci.yml`) does the same on every push to `main` and every pull request: backend job (Postgres service, migrations, `alembic check`, pytest) and frontend job (`npm ci`, lint, build).

## API

All endpoints are under `/api` and documented interactively at `/docs`. **`POST`, `PUT` and `DELETE` on tickets need the header `Authorization: Bearer <token>`**; without a valid token they return `401` (before any `400` or `404`). Reads are public.

| Method and path | Description |
| --- | --- |
| `POST /api/tickets` | Create a ticket. Returns `201` with a `Location` header. |
| `POST /api/auth/login` | Body `{ username, password }`. Returns `{ access_token, token_type }`, or `401`. |
| `GET /api/tickets` | List tickets. Query: `status`, `search` (title contains, case-insensitive), `page` (default 1), `page_size` (default 10, max 100). Returns `{ items, page, page_size, total_count, total_pages }`, newest first. |
| `GET /api/tickets/summary` | Counts per status and per priority (computed with `GROUP BY` in the database). |
| `GET /api/tickets/{id}` | One ticket, or `404`. |
| `PUT /api/tickets/{id}` | Replace a ticket (`title`, `description`, `status`, `priority`). |
| `DELETE /api/tickets/{id}` | Delete. Returns `204`. |

A ticket has `id`, `title` (1–120 characters, trimmed), `description`, `status` (`open`, `in_progress`, `closed`), `priority` (`low`, `medium`, `high`), and `created_at` / `updated_at` (UTC, set by the server).

**Errors** all use the RFC 7807 shape with content type `application/problem+json`:

```json
{
  "type": "about:blank",
  "title": "Bad Request",
  "status": 400,
  "detail": "Request validation failed",
  "errors": [{ "field": "body.title", "message": "String should have at least 1 character" }]
}
```

Invalid input returns `400` (not FastAPI's default `422`). Unknown URLs, wrong methods, missing tickets and missing or invalid tokens use the same shape, and so does an unexpected `500` (with a generic message, never internal details).

Values the database cannot store are rejected with `400` instead of crashing: a ticket id outside `1`–`2147483647`, a `page` above `1000000`, and the null character (`\u0000`) in a title, description or search text.

## Tech choices and why

- **FastAPI:** async by default, request validation from type hints, dependency injection (`Depends`) for the database session and the service, and automatic Swagger docs.
- **SQLAlchemy 2.0 async + asyncpg:** non-blocking database access that matches FastAPI's async handlers. Filtering, counting, sorting, paging and the summary all run in SQL; no tickets are loaded into memory to compute them.
- **PyJWT and argon2-cffi:** login returns a signed, expiring JWT (HS256) that the API checks in one `Depends` function, with no session table. Passwords are stored only as Argon2 hashes, and the check runs even for an unknown username so timing does not reveal which field was wrong. I used these two small libraries directly instead of a larger auth framework.
- **Alembic:** schema changes are versioned migrations instead of `create_all`. CI checks that migrations match the models.
- **PostgreSQL:** a real database with native enums, indexes (on `status` and `created_at`) and `ILIKE`. The test database is the same engine as production.
- **Layers:** router (HTTP only) → `TicketService` (database logic, no HTTP) → models. Pydantic schemas (`TicketCreate`, `TicketUpdate`, `TicketOut`) sit between the API and the ORM, so ORM objects are never returned directly.
- **React + TypeScript + Vite:** the login token is kept in a variable inside the API module, so it is never written to `localStorage` or a cookie and cannot be read from there by injected scripts. A typed API layer (`src/api`) turns error responses into a typed `ApiError`. The list logic lives in two small hooks (`useTickets`, `useSummary`). No UI or state library, and the bar charts are plain CSS, to keep the code small enough to read in one sitting.
- **Docker Compose:** one command starts the whole stack. The frontend is built once and served by nginx; the API image runs as a non-root user.

## Assumptions

- I used **FastAPI and PostgreSQL instead of the stack suggested in the brief**.
- There is a single demo user and no user model. Reading is public on purpose; only writes are protected.
- The token lives in memory, so **reloading the page logs you out**. I chose that over `localStorage` to keep the token out of reach of scripts, and accepted the inconvenience for a demo.
- Tokens are stateless and expire after 60 minutes (no refresh). Logging out only forgets the token in the browser; the server cannot revoke it earlier.
- When the API rejects a token (expired or invalid), the UI drops back to read-only with a message.
- `PUT` is a full replacement, so a missing `description` resets to empty. The UI always sends the whole ticket.
- New tickets default to `open` and `medium`; both can be chosen when creating.
- Search matches the title only, as a case-insensitive substring. `%` and `_` in the search text are treated as normal characters.
- The list is always newest first. The UI uses a page size of 10; the API allows up to 100.
- Deleting is permanent (no soft delete or undo), after a confirm step in the UI.
- The API's validation errors are `400`, as the brief required, rather than `422`.
- `VITE_API_URL` is fixed when the frontend is built, so changing it means rebuilding the frontend image.
- Migrations run when the API container starts. That is fine for one instance.

## What I would improve with more time

- **Frontend tests:** unit tests for the hooks and components (Vitest and Testing Library) and a Playwright end-to-end test. I checked the UI by hand in a browser, but those checks are not in the repo.
- **Validate API responses at runtime** (for example with Zod). Today the frontend trusts that the server matches its TypeScript types.
- **Edit page:** editing a ticket's title and description, and a ticket detail view. Only status can be changed after creation.
- **Concurrency:** two people editing the same ticket overwrite each other. An `updated_at` check (or ETag with `If-Match`) would catch that.
- **Better auth:** a users table with roles, refresh tokens in an `HttpOnly` cookie (so a reload keeps you signed in without exposing the token to scripts), token revocation, and rate limiting on the login endpoint.
- **Ownership:** assignees and per-user permissions.
- **Richer list:** sorting options, filtering by priority, and a "jump to page" control. Cursor-based paging would scale better than `OFFSET`.
- **500 responses and CORS:** Starlette sends an unexpected `500` from outside the CORS layer, so a browser app sees "Could not reach the server" instead of the problem message. A small catch-all middleware inside the CORS layer would fix that.
- **Operations:** run migrations as a separate step instead of on API start, a health check that also tests the database, structured logging, and split dev and runtime requirements so the image does not install pytest.
- **Pinned dependencies:** lock exact backend versions (a lock file), as the frontend already has.
- **Undo for delete,** or soft delete with an audit trail.
