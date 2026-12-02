from datetime import datetime
from typing import Annotated

from pydantic import AfterValidator, BaseModel, ConfigDict, Field, StringConstraints

from app.models import TicketPriority, TicketStatus


def reject_null_chars[T: str | None](value: T) -> T:
    """PostgreSQL cannot store the NUL character in text, so refuse it up front (400, not 500)."""
    if value is not None and "\x00" in value:
        raise ValueError("must not contain null characters")
    return value


NoNullChars = AfterValidator(reject_null_chars)

# Whitespace is trimmed first, then the length is checked,
# so "   " is rejected as empty.
Title = Annotated[
    str, StringConstraints(strip_whitespace=True, min_length=1, max_length=120), NoNullChars
]
Description = Annotated[str, NoNullChars]


class TicketCreate(BaseModel):
    """Body of POST. status defaults to "open"."""

    # Unknown fields (e.g. created_at, id) are rejected instead of silently ignored.
    model_config = ConfigDict(extra="forbid")

    title: Title
    description: Description = ""
    status: TicketStatus = TicketStatus.OPEN
    priority: TicketPriority = TicketPriority.MEDIUM


class TicketUpdate(BaseModel):
    """Body of PUT. A full replacement: omitted description resets to empty."""

    model_config = ConfigDict(extra="forbid")

    title: Title
    description: Description = ""
    status: TicketStatus
    priority: TicketPriority


class TicketOut(BaseModel):
    """What the API returns. Built from the ORM object, never the ORM object itself."""

    model_config = ConfigDict(from_attributes=True)

    id: int
    title: str = Field(max_length=120)
    description: str
    status: TicketStatus
    priority: TicketPriority
    created_at: datetime
    updated_at: datetime


class TicketPage(BaseModel):
    """One page of the ticket list plus the numbers needed to build a pager."""

    items: list[TicketOut]
    page: int
    page_size: int
    total_count: int
    total_pages: int


class TicketSummary(BaseModel):
    """Ticket counts per status and per priority (zero when there are none)."""

    by_status: dict[TicketStatus, int]
    by_priority: dict[TicketPriority, int]


class LoginRequest(BaseModel):
    username: str
    password: str


class TokenOut(BaseModel):
    access_token: str
    token_type: str = "bearer"
