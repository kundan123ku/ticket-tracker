import pytest
from httpx import AsyncClient, Response

URL = "/api/tickets"


async def create(client: AsyncClient, title: str, **fields: str) -> Response:
    return await client.post(URL, json={"title": title, **fields})


async def set_status(client: AsyncClient, ticket: dict[str, object], status: str) -> None:
    body = {"title": ticket["title"], "priority": ticket["priority"], "status": status}
    assert (await client.put(f"{URL}/{ticket['id']}", json=body)).status_code == 200


async def test_create_ticket(client: AsyncClient) -> None:
    response = await create(client, "  Printer broken  ", priority="high")

    assert response.status_code == 201
    ticket = response.json()
    assert ticket["title"] == "Printer broken"  # trimmed
    assert ticket["status"] == "open"  # new tickets start open
    assert ticket["priority"] == "high"
    assert response.headers["location"].endswith(f"{URL}/{ticket['id']}")
    assert (await client.get(f"{URL}/{ticket['id']}")).json() == ticket


async def test_create_with_explicit_status(client: AsyncClient) -> None:
    created = await create(client, "Already started", status="in_progress")
    assert created.status_code == 201
    assert created.json()["status"] == "in_progress"

    bad = await create(client, "Nope", status="done")
    assert bad.status_code == 400
    assert bad.json()["errors"][0]["field"] == "body.status"


@pytest.mark.parametrize("title", ["", "   ", "a" * 121])
async def test_create_rejects_bad_title(client: AsyncClient, title: str) -> None:
    response = await create(client, title)

    assert response.status_code == 400
    assert response.headers["content-type"] == "application/problem+json"
    problem = response.json()
    assert problem["status"] == 400
    assert problem["errors"][0]["field"] == "body.title"


async def test_missing_ticket_returns_404(client: AsyncClient) -> None:
    response = await client.get(f"{URL}/999")

    assert response.status_code == 404
    assert response.headers["content-type"] == "application/problem+json"
    assert response.json()["detail"] == "Ticket 999 not found"


async def test_update_and_delete(client: AsyncClient) -> None:
    ticket = (await create(client, "Old title")).json()

    body = {"title": "New title", "status": "closed", "priority": "low"}
    updated = (await client.put(f"{URL}/{ticket['id']}", json=body)).json()
    assert updated["title"] == "New title"
    assert updated["status"] == "closed"
    assert updated["updated_at"] > ticket["updated_at"]

    assert (await client.delete(f"{URL}/{ticket['id']}")).status_code == 204
    assert (await client.get(f"{URL}/{ticket['id']}")).status_code == 404


async def test_filter_by_status(client: AsyncClient) -> None:
    await create(client, "Stays open")
    done = (await create(client, "Gets closed")).json()
    await set_status(client, done, "closed")

    page = (await client.get(URL, params={"status": "closed"})).json()

    assert page["total_count"] == 1
    assert [t["title"] for t in page["items"]] == ["Gets closed"]


async def test_search_by_title(client: AsyncClient) -> None:
    for title in ["Login BUG", "Printer jam", "100% sure"]:
        await create(client, title)

    def titles(page: dict[str, list[dict[str, str]]]) -> list[str]:
        return [t["title"] for t in page["items"]]

    assert titles((await client.get(URL, params={"search": "bug"})).json()) == ["Login BUG"]
    # "%" is a literal character, not a LIKE wildcard.
    assert titles((await client.get(URL, params={"search": "%"})).json()) == ["100% sure"]
    assert titles((await client.get(URL, params={"search": "zzz"})).json()) == []


async def test_pagination(client: AsyncClient) -> None:
    for i in range(1, 6):
        await create(client, f"Ticket {i}")

    page = (await client.get(URL, params={"page": 3, "page_size": 2})).json()

    assert (page["page"], page["page_size"]) == (3, 2)
    assert (page["total_count"], page["total_pages"]) == (5, 3)
    assert [t["title"] for t in page["items"]] == ["Ticket 1"]  # newest first, so oldest is last

    assert (await client.get(URL, params={"page_size": 101})).status_code == 400


async def test_summary_counts(client: AsyncClient) -> None:
    await create(client, "A", priority="high")
    await create(client, "B", priority="high")
    closed = (await create(client, "C", priority="low")).json()
    await set_status(client, closed, "closed")

    summary = (await client.get(f"{URL}/summary")).json()

    assert summary["by_status"] == {"open": 2, "in_progress": 0, "closed": 1}
    assert summary["by_priority"] == {"low": 1, "medium": 0, "high": 2}


async def test_cors_allows_frontend_origin(client: AsyncClient) -> None:
    headers = {"Origin": "http://localhost:5173", "Access-Control-Request-Method": "POST"}
    response = await client.options(URL, headers=headers)

    assert response.status_code == 200
    assert response.headers["access-control-allow-origin"] == "http://localhost:5173"

    other = await client.options(URL, headers={**headers, "Origin": "http://evil.example"})
    assert "access-control-allow-origin" not in other.headers
