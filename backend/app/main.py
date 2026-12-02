from fastapi import FastAPI

from app.errors import register_error_handlers
from app.routers import tickets

app = FastAPI(
    title="Ticket Tracker API",
    description="Create, list, update and close support tickets.",
    version="0.1.0",
)

register_error_handlers(app)
app.include_router(tickets.router, prefix="/api")


@app.get("/health", tags=["meta"])
async def health() -> dict[str, str]:
    return {"status": "ok"}
