from typing import Annotated

from fastapi import APIRouter, Depends, HTTPException, Request, Response, status
from sqlalchemy.ext.asyncio import AsyncSession

from app.database import get_session
from app.models import Ticket
from app.schemas import TicketCreate, TicketOut, TicketUpdate
from app.services.ticket_service import TicketService

router = APIRouter(prefix="/tickets", tags=["tickets"])


def get_ticket_service(session: Annotated[AsyncSession, Depends(get_session)]) -> TicketService:
    return TicketService(session)


Service = Annotated[TicketService, Depends(get_ticket_service)]


async def get_ticket_or_404(ticket_id: int, service: Service) -> Ticket:
    """Dependency shared by every route that takes a ticket id."""
    ticket = await service.get(ticket_id)
    if ticket is None:
        raise HTTPException(status_code=404, detail=f"Ticket {ticket_id} not found")
    return ticket


FoundTicket = Annotated[Ticket, Depends(get_ticket_or_404)]


@router.post("", response_model=TicketOut, status_code=status.HTTP_201_CREATED)
async def create_ticket(
    data: TicketCreate, request: Request, response: Response, service: Service
) -> Ticket:
    ticket = await service.create(data)
    response.headers["Location"] = str(request.url_for("get_ticket", ticket_id=ticket.id))
    return ticket


@router.get("", response_model=list[TicketOut])
async def list_tickets(service: Service) -> list[Ticket]:
    return list(await service.list())


@router.get("/{ticket_id}", response_model=TicketOut)
async def get_ticket(ticket: FoundTicket) -> Ticket:
    return ticket


@router.put("/{ticket_id}", response_model=TicketOut)
async def update_ticket(data: TicketUpdate, ticket: FoundTicket, service: Service) -> Ticket:
    return await service.update(ticket, data)


@router.delete("/{ticket_id}", status_code=status.HTTP_204_NO_CONTENT)
async def delete_ticket(ticket: FoundTicket, service: Service) -> None:
    await service.delete(ticket)
