export type TicketStatus = 'open' | 'in_progress' | 'closed'
export type TicketPriority = 'low' | 'medium' | 'high'

/** Dates are ISO strings in UTC. */
export interface Ticket {
  id: number
  title: string
  description: string
  status: TicketStatus
  priority: TicketPriority
  created_at: string
  updated_at: string
}

export interface TicketCreate {
  title: string
  description?: string
  status?: TicketStatus
  priority?: TicketPriority
}

/** PUT replaces the whole ticket. */
export interface TicketUpdate {
  title: string
  description?: string
  status: TicketStatus
  priority: TicketPriority
}

export interface PagedResult<T> {
  items: T[]
  page: number
  page_size: number
  total_count: number
  total_pages: number
}

export interface Summary {
  by_status: Record<TicketStatus, number>
  by_priority: Record<TicketPriority, number>
}

export interface TicketListParams {
  status?: TicketStatus
  search?: string
  page?: number
  page_size?: number
}

/** Error body of the API (ASP.NET Core ProblemDetails). */
export interface ProblemDetails {
  title: string
  status: number
  detail?: string
  errors?: Record<string, string[]> // validation errors only: field name -> messages
}

export interface AuthToken {
  access_token: string
  token_type: string
}
