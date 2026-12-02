from pathlib import Path

import pytest

from app.config import Settings


def test_unrelated_variables_in_env_file_are_ignored(
    tmp_path: Path, monkeypatch: pytest.MonkeyPatch
) -> None:
    """Regression: copying .env.example to .env (which has extra keys) must not crash."""
    monkeypatch.delenv("DATABASE_URL")  # conftest sets it, and the environment beats the file
    env_file = tmp_path / ".env"
    env_file.write_text("DATABASE_URL=postgresql+asyncpg://u:p@h/db\nTEST_DATABASE_URL=x\nAUTH_USERNAME=y\n")

    settings = Settings(_env_file=env_file)  # type: ignore[call-arg]

    assert settings.database_url == "postgresql+asyncpg://u:p@h/db"
