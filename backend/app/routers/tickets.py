from math import ceil
from typing import Annotated

from fastapi import (
    APIRouter,
    Depends,
    HTTPException,
    Path,
    Query,
    Request,
    Response,
    status,
)
from sqlalchemy.ext.asyncio import AsyncSession

from app.auth import get_current_user
from app.database import get_session
from app.models import Ticket, TicketPriority, TicketStatus
from app.schemas import (
    NoNullChars,
    TicketCreate,
    TicketOut,
    TicketPage,
    TicketSummary,
    TicketUpdate,
)
from app.services.ticket_service import TicketService

router = APIRouter(prefix="/tickets", tags=["tickets"])


def get_ticket_service(session: Annotated[AsyncSession, Depends(get_session)]) -> TicketService:
    return TicketService(session)


Service = Annotated[TicketService, Depends(get_ticket_service)]

# The id column is a 32-bit integer; a bigger number would make PostgreSQL fail (500).
TicketId = Annotated[int, Path(ge=1, le=2_147_483_647)]
# Keeps (page - 1) * page_size far below the database's 64-bit limit.
MAX_PAGE = 1_000_000


async def get_ticket_or_404(ticket_id: TicketId, service: Service) -> Ticket:
    """Dependency shared by every route that takes a ticket id."""
    ticket = await service.get(ticket_id)
    if ticket is None:
        raise HTTPException(status_code=404, detail=f"Ticket {ticket_id} not found")
    return ticket


FoundTicket = Annotated[Ticket, Depends(get_ticket_or_404)]


# Reads are public. The three write routes require a valid token; this check runs
# first, so a missing token gives 401 even if the body or the id is also wrong.
require_login = [Depends(get_current_user)]


@router.post(
    "", response_model=TicketOut, status_code=status.HTTP_201_CREATED, dependencies=require_login
)
async def create_ticket(
    data: TicketCreate, request: Request, response: Response, service: Service
) -> Ticket:
    ticket = await service.create(data)
    response.headers["Location"] = str(request.url_for("get_ticket", ticket_id=ticket.id))
    return ticket


@router.get("", response_model=TicketPage)
async def list_tickets(
    service: Service,
    status: Annotated[
        TicketStatus | None, Query(description="Only tickets with this status")
    ] = None,
    search: Annotated[
        str | None, Query(description="Case-insensitive match in the title"), NoNullChars
    ] = None,
    page: Annotated[int, Query(ge=1, le=MAX_PAGE)] = 1,
    page_size: Annotated[int, Query(ge=1, le=100)] = 10,
) -> TicketPage:
    tickets, total_count = await service.list_tickets(status, search, page, page_size)
    return TicketPage(
        items=[TicketOut.model_validate(t) for t in tickets],
        page=page,
        page_size=page_size,
        total_count=total_count,
        total_pages=ceil(total_count / page_size),
    )


# Declared before "/{ticket_id}" so "summary" is not read as a ticket id.
@router.get("/summary", response_model=TicketSummary)
async def get_summary(service: Service) -> TicketSummary:
    return TicketSummary(
        by_status=await service.count_by(Ticket.status, TicketStatus),
        by_priority=await service.count_by(Ticket.priority, TicketPriority),
    )


@router.get("/{ticket_id}", response_model=TicketOut)
async def get_ticket(ticket: FoundTicket) -> Ticket:
    return ticket


@router.put("/{ticket_id}", response_model=TicketOut, dependencies=require_login)
async def update_ticket(
    data: TicketUpdate, ticket: FoundTicket, service: Service
) -> Ticket:
    return await service.update(ticket, data)


@router.delete(
    "/{ticket_id}", status_code=status.HTTP_204_NO_CONTENT, dependencies=require_login
)
async def delete_ticket(ticket: FoundTicket, service: Service) -> None:
    await service.delete(ticket)
