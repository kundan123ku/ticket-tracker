from collections.abc import Sequence

from sqlalchemy import func, select
from sqlalchemy.ext.asyncio import AsyncSession
from sqlalchemy.orm import InstrumentedAttribute

from app.models import Ticket, TicketPriority, TicketStatus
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

    async def list_tickets(
        self, status: TicketStatus | None, search: str | None, page: int, page_size: int
    ) -> tuple[Sequence[Ticket], int]:
        """Return one page of tickets and the total number of matches."""
        filters = []
        if status is not None:
            filters.append(Ticket.status == status)
        if search:
            # icontains = case-insensitive LIKE; autoescape makes "%" and "_" literal.
            filters.append(Ticket.title.icontains(search, autoescape=True))

        total = await self.session.scalar(select(func.count()).select_from(Ticket).where(*filters))
        query = (
            select(Ticket)
            .where(*filters)
            .order_by(Ticket.created_at.desc(), Ticket.id.desc())  # id breaks ties
            .limit(page_size)
            .offset((page - 1) * page_size)
        )
        tickets = await self.session.scalars(query)
        return tickets.all(), total or 0

    async def count_by[T: (TicketStatus, TicketPriority)](
        self, column: InstrumentedAttribute[T], values: type[T]
    ) -> dict[T, int]:
        """SELECT column, COUNT(*) ... GROUP BY column, with 0 for missing values."""
        rows = await self.session.execute(select(column, func.count()).group_by(column))
        counts = {value: 0 for value in values}
        counts.update({value: count for value, count in rows})
        return counts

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
