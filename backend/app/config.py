from pydantic_settings import BaseSettings, SettingsConfigDict


class Settings(BaseSettings):
    # Read from the environment (or a local .env file). No default on purpose:
    # the app refuses to start if DATABASE_URL is missing.
    database_url: str
    # Browser origins allowed to call the API (JSON list). Default: Vite dev server.
    cors_origins: list[str] = ["http://localhost:5173"]

    model_config = SettingsConfigDict(env_file=".env")


settings = Settings()  # type: ignore[call-arg]
