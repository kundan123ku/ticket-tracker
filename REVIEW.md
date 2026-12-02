# Review

A final check of the finished project: what was verified, what was found and fixed, and what is still missing.

## How it was checked

From a **fresh `git clone`**, following the README steps in order:

- `pip install -r requirements.txt`, then `alembic upgrade head` on an empty database, `alembic check`, and a downgrade to base and back up
- `pytest`: **32 tests pass**
- `mypy --strict` on `app/` and `tests/`: no issues. `ruff` (errors, imports, bugbear, pyupgrade): no issues
- `npm ci`, `npm run lint`, `npm run build` (TypeScript strict): no errors; no `any`, `@ts-ignore` or lint-disable comments in `src/`
- The API and the frontend running together, driven by a real browser (headless Chromium): 18 end-to-end checks passed with no console errors
- The SQL the API sends was read from the logs (see "DB-side summary" below)

## Requirements

| Requirement | Status | How it was verified |
| --- | --- | --- |
| CRUD | Done | `POST`, `GET` list, `GET` by id, `PUT`, `DELETE` under `/api/tickets`; tests, and create / change status / delete in the browser. `POST`/`PUT`/`DELETE` also need a login (step 10). |
| Filter | Done | `status` query parameter; test, and the dropdown in the browser |
| Search | Done | Case-insensitive title match (`ILIKE`, `%` and `_` escaped); test, and the debounced search box (one request per pause) |
| Pagination | Done | `page`, `page_size` (max 100); response has `total_count` and `total_pages`; test, and the pager in the browser |
| Problem-style errors | Done | RFC 7807 body with `application/problem+json` for 400, 401, 404, 405 and unexpected 500; tests |
| Migrations | Done | Two Alembic migrations; upgrade, downgrade, upgrade again, and `alembic check` pass; CI repeats the check |
| DB-side summary | Done | `GET /api/tickets/summary` runs two `SELECT ... GROUP BY` queries. The list runs one `COUNT(*)` and one `SELECT ... WHERE ... ORDER BY ... LIMIT ... OFFSET`. No ticket rows are loaded to compute counts. |
| 3+ tests | Done | 32 test cases, including the required ones: create, empty and over-long title, 404, status filter, search, summary counts |
| Swagger | Done | `/docs` renders in a browser with the title, all endpoints and an Authorize button |
| Typed frontend | Done | TypeScript `strict` (set explicitly), typed API layer and `ApiError`, no `any` |
| Loading / error states | Done | List and summary each have loading, empty (list) and error states with retry; checked in the browser |
| Responsive layout | Done | No horizontal scroll at 360, 768 and 1440 px; rows become cards on narrow screens |

## Bugs found in the final check, and fixed

1. **Tests ignored `TEST_DATABASE_URL` set in `.env`.** The README and `.env.example` said to put it there, but only the real environment was read, so `pytest` fell back to a default address and failed on a fresh setup (23 of 24 tests errored). The tests now read `backend/.env` too (the environment still wins).
2. **A ticket id above 2,147,483,647 returned a plain-text `500`** (GET, PUT, DELETE), because the id column is a 32-bit integer. Ids must now be 1 to 2147483647, otherwise `400`.
3. **A huge `page` number returned `500`** (the offset overflowed). `page` is now limited to 1,000,000.
4. **The null character (`\u0000`) in a title, description or search text returned `500`**, because PostgreSQL cannot store it. It is now rejected with `400` and the field name.
5. **A login with a non-ASCII username returned `500`.** `secrets.compare_digest` does not accept non-ASCII `str`. The comparison now uses bytes.
6. **Unexpected errors were plain text, not problem responses.** They now return a generic `application/problem+json` 500 that never includes internal details.
7. **Typing and style:** `mypy --strict` reported two errors (a wrongly typed variable and a `Mapping` passed where a `dict` was expected) and ruff reported a missing exception chain. All fixed.

Each of bugs 2 to 6 has a regression test (`tests/test_robustness.py`) that was run and seen failing before the fix.

An earlier step also fixed a related startup bug: copying `.env.example` to `.env` crashed the app, because the settings class rejected unrelated keys in the file.

## Known gaps

Things that are not done or not verified:

- **Docker and GitHub Actions were never run.** Neither was available while building. The pieces they contain were run by hand (the container start command on an empty database, the CI steps, `npm ci` and the build), and the YAML parses, but `docker compose up` and the workflow have not been executed. Compose passes the password hash through the root `.env` in single quotes; that part is untested.
- **Python 3.12 was not run locally.** The code was tested on Python 3.13.0. Nothing in it needs 3.13, and the CI uses 3.12, so the first real 3.12 run will be there.
- **No frontend tests in the repo.** The UI was checked by hand in a browser, but those scripts are not committed.
- **A `500` has no CORS headers**, so a browser app shows "Could not reach the server" instead of the problem message. (Starlette sends it from outside the CORS layer.)
- **Login limits:** one demo user, no rate limiting, and the server cannot revoke a token before it expires. The token is kept in memory, so reloading the page logs you out.
- **The description has no length limit**, so a very large body is accepted.
- **`PUT` with unchanged values does not change `updated_at`** (SQLAlchemy skips the empty update).
- **Swagger UI** loads its scripts from a CDN, so `/docs` needs internet access.

More ideas are listed in the README under "What I would improve with more time".
