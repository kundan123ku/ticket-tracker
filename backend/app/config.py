from pydantic import Field
from pydantic_settings import BaseSettings, SettingsConfigDict

# extra="ignore": a shared .env file may hold variables this class does not use
# (for example TEST_DATABASE_URL), and that must not stop the app from starting.
_config = SettingsConfigDict(env_file=".env", extra="ignore")


class Settings(BaseSettings):
    # Read from the environment (or a local .env file). No default on purpose:
    # the app refuses to start if DATABASE_URL is missing.
    database_url: str
    # Browser origins allowed to call the API (JSON list). Default: Vite dev server.
    cors_origins: list[str] = ["http://localhost:5173"]

    model_config = _config


class AuthSettings(BaseSettings):
    """The one demo user and the token settings. Nothing here has a default."""

    auth_username: str
    # An Argon2 hash, never the plain password. See the README for how to create one.
    auth_password_hash: str
    # Signs the tokens. Anyone who knows it can forge a login, so keep it private.
    jwt_secret: str = Field(min_length=32)
    jwt_expire_minutes: int = 60

    model_config = _config


settings = Settings()  # type: ignore[call-arg]
# AuthSettings is created in app/auth.py, not here: Alembic imports this module
# and should not need login settings just to run migrations.
