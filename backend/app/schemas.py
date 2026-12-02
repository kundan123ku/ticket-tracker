from datetime import datetime

from pydantic import BaseModel, ConfigDict, Field

from app.models import TicketPriority, TicketStatus


class TicketRead(BaseModel):
    """What the API returns for a ticket."""

    model_config = ConfigDict(from_attributes=True)

    id: int
    title: str = Field(max_length=120)
    description: str
    status: TicketStatus
    priority: TicketPriority
    created_at: datetime
    updated_at: datetime
