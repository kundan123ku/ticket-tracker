# Ticket Tracker

A small support-ticket tracker: create tickets, search and filter them, change their status, delete them, and see a summary by status and priority.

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
docker compose up --build
```

| What | URL |
| --- | --- |
| Frontend | http://localhost:8080 |
| API docs (Swagger) | http://localhost:8000/docs |

The API container runs `alembic upgrade head` before it starts, so the database schema is created automatically. The database is not published to your machine, so it cannot clash with a Postgres you already run. Data lives in the `pgdata` volume; `docker compose down -v` deletes it.

The database password defaults to `tickets` (local use only). To change it, set `POSTGRES_PASSWORD` in your shell or in a `.env` file next to `docker-compose.yml`.

## Run it without Docker

Needs Python 3.12+, Node 22+ (the CI uses 24), and a running PostgreSQL.

**1. Backend**

```bash
cd backend
python3 -m venv .venv && source .venv/bin/activate
pip install -r requirements.txt

createdb tickets                    # or create the database any way you like
cp .env.example .env                # then set DATABASE_URL (user, password, database name)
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
| `TEST_DATABASE_URL` | backend tests | Database used by pytest. Its name must end in `_test`, because the tests drop its tables. |
| `VITE_API_URL` | frontend | Address the **browser** uses to reach the API. It is baked into the JavaScript at build time. |

## Tests and checks

```bash
cd backend
createdb tickets_test               # once
pytest                              # uses TEST_DATABASE_URL, default ...localhost:5432/tickets_test
alembic check                       # fails if the models and migrations disagree (needs DATABASE_URL)

cd ../frontend
npm run lint
npm run build                       # type-checks with tsc, then builds
```

The tests run against a real PostgreSQL (not SQLite), because the app relies on Postgres enums and case-insensitive search. Each test gets freshly created tables, and the app's database dependency is overridden to use them.

GitHub Actions (`.github/workflows/ci.yml`) does the same on every push to `main` and every pull request: backend job (Postgres service, migrations, `alembic check`, pytest) and frontend job (`npm ci`, lint, build).

## API

All endpoints are under `/api` and documented interactively at `/docs`.

| Method and path | Description |
| --- | --- |
| `POST /api/tickets` | Create a ticket. Returns `201` with a `Location` header. |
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

Invalid input returns `400` (not FastAPI's default `422`). Unknown URLs, wrong methods and missing tickets use the same shape.

## Tech choices and why

- **FastAPI:** async by default, request validation from type hints, dependency injection (`Depends`) for the database session and the service, and automatic Swagger docs.
- **SQLAlchemy 2.0 async + asyncpg:** non-blocking database access that matches FastAPI's async handlers. Filtering, counting, sorting, paging and the summary all run in SQL; no tickets are loaded into memory to compute them.
- **Alembic:** schema changes are versioned migrations instead of `create_all`. CI checks that migrations match the models.
- **PostgreSQL:** a real database with native enums, indexes (on `status` and `created_at`) and `ILIKE`. The test database is the same engine as production.
- **Layers:** router (HTTP only) → `TicketService` (database logic, no HTTP) → models. Pydantic schemas (`TicketCreate`, `TicketUpdate`, `TicketOut`) sit between the API and the ORM, so ORM objects are never returned directly.
- **React + TypeScript + Vite:** a typed API layer (`src/api`) turns error responses into a typed `ApiError`. The list logic lives in two small hooks (`useTickets`, `useSummary`). No UI or state library, and the bar charts are plain CSS, to keep the code small enough to read in one sitting.
- **Docker Compose:** one command starts the whole stack. The frontend is built once and served by nginx; the API image runs as a non-root user.

## Assumptions

- I used **FastAPI and PostgreSQL instead of the stack suggested in the brief**.
- Anyone can use the app: there is no authentication or user model.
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
- **Auth and ownership:** users, assignees, and per-user permissions.
- **Richer list:** sorting options, filtering by priority, and a "jump to page" control. Cursor-based paging would scale better than `OFFSET`.
- **Operations:** run migrations as a separate step instead of on API start, a health check that also tests the database, structured logging, and split dev and runtime requirements so the image does not install pytest.
- **Pinned dependencies:** lock exact backend versions (a lock file), as the frontend already has.
- **Undo for delete,** or soft delete with an audit trail.
