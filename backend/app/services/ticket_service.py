from collections.abc import Sequence

from sqlalchemy import select
from sqlalchemy.ext.asyncio import AsyncSession

from app.models import Ticket
from app.schemas import TicketCreate, TicketUpdate


class TicketService:
    """All ticket database logic. Knows nothing about HTTP."""

    def __init__(self, session: AsyncSession) -> None:
        self.session = session

    async def create(self, data: TicketCreate) -> Ticket:
        # status and the timestamps are filled in by the model defaults.
        ticket = Ticket(**data.model_dump())
        self.session.add(ticket)
        await self.session.commit()
        return ticket

    async def list(self) -> Sequence[Ticket]:
        result = await self.session.scalars(select(Ticket).order_by(Ticket.id.desc()))
        return result.all()

    async def get(self, ticket_id: int) -> Ticket | None:
        return await self.session.get(Ticket, ticket_id)

    async def update(self, ticket: Ticket, data: TicketUpdate) -> Ticket:
        for field, value in data.model_dump().items():
            setattr(ticket, field, value)
        await self.session.commit()  # updated_at is refreshed by the model's onupdate
        return ticket

    async def delete(self, ticket: Ticket) -> None:
        await self.session.delete(ticket)
        await self.session.commit()
