import os
from collections.abc import AsyncIterator
from pathlib import Path

import pytest
from argon2 import PasswordHasher
from dotenv import dotenv_values
from httpx import ASGITransport, AsyncClient
from sqlalchemy.ext.asyncio import AsyncSession, async_sessionmaker, create_async_engine
from sqlalchemy.pool import NullPool

# TEST_DATABASE_URL may come from the environment or from backend/.env (the environment wins).
_settings = {**dotenv_values(Path(__file__).parents[1] / ".env"), **os.environ}
TEST_DATABASE_URL: str = (
    _settings.get("TEST_DATABASE_URL")
    or "postgresql+asyncpg://postgres:postgres@localhost:5432/tickets_test"
)
# Tables are dropped after every test, so never run against a real database.
if not TEST_DATABASE_URL.rsplit("/", 1)[-1].endswith("_test"):
    raise RuntimeError("TEST_DATABASE_URL must point to a database whose name ends in '_test'")

# The app reads DATABASE_URL when it is imported, so set it first. Even if a test
# forgot to override the session, it would still hit the test database.
os.environ["DATABASE_URL"] = TEST_DATABASE_URL

# The demo user for tests. Only the hash is configured, exactly like in production.
TEST_USERNAME = "tester"
TEST_PASSWORD = "test-password"
os.environ["AUTH_USERNAME"] = TEST_USERNAME
os.environ["AUTH_PASSWORD_HASH"] = PasswordHasher().hash(TEST_PASSWORD)
os.environ["JWT_SECRET"] = "test-secret-that-is-long-enough-0123456789"

from app.auth import create_access_token  # noqa: E402
from app.database import Base, get_session  # noqa: E402
from app.main import app  # noqa: E402


@pytest.fixture
async def anon_client() -> AsyncIterator[AsyncClient]:
    """Fresh empty tables and an HTTP client wired to them, with no login."""
    # NullPool: no connection is reused across event loops (each test has its own).
    engine = create_async_engine(TEST_DATABASE_URL, poolclass=NullPool)
    async with engine.begin() as conn:
        await conn.run_sync(Base.metadata.drop_all)
        await conn.run_sync(Base.metadata.create_all)

    sessions = async_sessionmaker(engine, expire_on_commit=False)

    async def override_get_session() -> AsyncIterator[AsyncSession]:
        async with sessions() as session:
            yield session

    app.dependency_overrides[get_session] = override_get_session
    async with AsyncClient(transport=ASGITransport(app=app), base_url="http://test") as c:
        yield c

    app.dependency_overrides.clear()
    async with engine.begin() as conn:
        await conn.run_sync(Base.metadata.drop_all)
    await engine.dispose()


@pytest.fixture
def client(anon_client: AsyncClient) -> AsyncClient:
    """The same client, but logged in: most tests are about tickets, not about login."""
    anon_client.headers["Authorization"] = f"Bearer {create_access_token(TEST_USERNAME)}"
    return anon_client
