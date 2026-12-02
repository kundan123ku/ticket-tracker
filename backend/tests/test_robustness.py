"""Unusual input must give a clean 4xx problem response, never a 500."""

import pytest
from httpx import ASGITransport, AsyncClient

from app.database import get_session
from app.main import app
from tests.conftest import TEST_PASSWORD, TEST_USERNAME

URL = "/api/tickets"
TOO_BIG_FOR_INT32 = 2_147_483_648


@pytest.mark.parametrize("ticket_id", [0, -1, TOO_BIG_FOR_INT32, 99999999999])
async def test_ticket_id_out_of_range_is_400(client: AsyncClient, ticket_id: int) -> None:
    body = {"title": "x", "status": "open", "priority": "low"}
    responses = [
        await client.get(f"{URL}/{ticket_id}"),
        await client.put(f"{URL}/{ticket_id}", json=body),
        await client.delete(f"{URL}/{ticket_id}"),
    ]

    for response in responses:
        assert response.status_code == 400
        assert response.headers["content-type"] == "application/problem+json"
        assert response.json()["errors"][0]["field"] == "path.ticket_id"


async def test_null_character_is_rejected(client: AsyncClient) -> None:
    # PostgreSQL cannot store "\x00" in text, so it must be refused before the database.
    title = await client.post(URL, json={"title": "a\u0000b"})
    description = await client.post(URL, json={"title": "ok", "description": "a\u0000b"})
    search = await client.get(URL, params={"search": "a\u0000b"})

    assert [r.status_code for r in (title, description, search)] == [400, 400, 400]
    assert title.json()["errors"][0]["field"] == "body.title"
    assert description.json()["errors"][0]["field"] == "body.description"
    assert search.json()["errors"][0]["field"] == "query.search"


async def test_huge_page_number_is_400(client: AsyncClient) -> None:
    for page in ["99999999999999999999", "9223372036854775807"]:
        response = await client.get(URL, params={"page": page, "page_size": 100})
        assert response.status_code == 400, page
        assert response.json()["errors"][0]["field"] == "query.page"


async def test_login_with_non_ascii_username_is_401(anon_client: AsyncClient) -> None:
    for username in ["é", "ユーザー", "😀"]:
        response = await anon_client.post(
            "/api/auth/login", json={"username": username, "password": TEST_PASSWORD}
        )
        assert response.status_code == 401, username
    # ...and the real user still works.
    ok = await anon_client.post(
        "/api/auth/login", json={"username": TEST_USERNAME, "password": TEST_PASSWORD}
    )
    assert ok.status_code == 200


async def test_unexpected_error_is_a_problem_response() -> None:
    async def broken_session() -> None:
        raise RuntimeError("secret internal detail")

    app.dependency_overrides[get_session] = broken_session
    # raise_app_exceptions=False: behave like a real server and return the 500 response.
    transport = ASGITransport(app=app, raise_app_exceptions=False)
    try:
        async with AsyncClient(transport=transport, base_url="http://test") as client:
            response = await client.get(URL)
    finally:
        app.dependency_overrides.clear()

    assert response.status_code == 500
    assert response.headers["content-type"] == "application/problem+json"
    assert response.json()["status"] == 500
    assert "secret" not in response.text  # internal details are not leaked
