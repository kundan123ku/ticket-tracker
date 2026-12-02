from fastapi import FastAPI
from fastapi.middleware.cors import CORSMiddleware

from app.config import settings
from app.errors import register_error_handlers
from app.routers import auth, tickets

app = FastAPI(
    title="Ticket Tracker API",
    description=(
        "Create, list, update and close support tickets. Reading is public; creating, "
        "updating and deleting need a token from POST /api/auth/login "
        "(use the Authorize button)."
    ),
    version="0.1.0",
)

app.add_middleware(
    CORSMiddleware,
    allow_origins=settings.cors_origins,
    allow_methods=["*"],
    allow_headers=["*"],
)
register_error_handlers(app)
app.include_router(auth.router, prefix="/api")
app.include_router(tickets.router, prefix="/api")


@app.get("/health", tags=["meta"])
async def health() -> dict[str, str]:
    return {"status": "ok"}
