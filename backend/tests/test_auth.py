from datetime import UTC, datetime, timedelta

import jwt
import pytest
from httpx import AsyncClient

from app.auth import ALGORITHM, auth_settings, create_access_token
from tests.conftest import TEST_PASSWORD, TEST_USERNAME

URL = "/api/tickets"
LOGIN_URL = "/api/auth/login"


def bearer(token: str) -> dict[str, str]:
    return {"Authorization": f"Bearer {token}"}


@pytest.mark.parametrize(
    ("method", "path", "body"),
    [
        ("POST", URL, {"title": "x"}),
        ("POST", URL, {"title": ""}),  # also invalid: 401 must win over the 400
        ("PUT", f"{URL}/1", {"title": "x", "status": "open", "priority": "low"}),
        ("DELETE", f"{URL}/1", None),  # the ticket does not exist: 401 must win over the 404
    ],
)
async def test_write_requires_token(
    anon_client: AsyncClient, method: str, path: str, body: dict[str, str] | None
) -> None:
    response = await anon_client.request(method, path, json=body)

    assert response.status_code == 401
    assert response.headers["content-type"] == "application/problem+json"
    assert response.headers["www-authenticate"] == "Bearer"
    assert response.json()["detail"] == "Not authenticated"


async def test_bad_tokens_are_rejected(anon_client: AsyncClient) -> None:
    expired = jwt.encode(
        {"sub": TEST_USERNAME, "exp": datetime.now(UTC) - timedelta(minutes=1)},
        auth_settings.jwt_secret,
        algorithm=ALGORITHM,
    )
    forged = jwt.encode(
        {"sub": TEST_USERNAME}, "some-other-secret-that-is-32-chars-long", algorithm=ALGORITHM
    )
    other_user = create_access_token("someone-else")

    for token in ["not-a-jwt", expired, forged, other_user]:
        response = await anon_client.post(URL, json={"title": "x"}, headers=bearer(token))
        assert response.status_code == 401, token
        assert response.json()["detail"] == "Invalid or expired token"


async def test_reads_are_public(anon_client: AsyncClient) -> None:
    assert (await anon_client.get(URL)).status_code == 200
    assert (await anon_client.get(f"{URL}/summary")).status_code == 200


async def test_login_gives_a_working_token(anon_client: AsyncClient) -> None:
    login = await anon_client.post(
        LOGIN_URL, json={"username": TEST_USERNAME, "password": TEST_PASSWORD}
    )

    assert login.status_code == 200
    body = login.json()
    assert body["token_type"] == "bearer"

    created = await anon_client.post(
        URL, json={"title": "With token"}, headers=bearer(body["access_token"])
    )
    assert created.status_code == 201


@pytest.mark.parametrize(
    ("username", "password"),
    [(TEST_USERNAME, "wrong"), ("nobody", TEST_PASSWORD), ("", "")],
)
async def test_login_rejects_bad_credentials(
    anon_client: AsyncClient, username: str, password: str
) -> None:
    response = await anon_client.post(
        LOGIN_URL, json={"username": username, "password": password}
    )

    assert response.status_code == 401
    assert response.json()["detail"] == "Incorrect username or password"  # same text for both


async def test_login_with_missing_fields_is_400(anon_client: AsyncClient) -> None:
    response = await anon_client.post(LOGIN_URL, json={"username": TEST_USERNAME})

    assert response.status_code == 400
    assert response.json()["errors"][0]["field"] == "body.password"
