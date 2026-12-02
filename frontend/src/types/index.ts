export type TicketStatus = 'open' | 'in_progress' | 'closed'
export type TicketPriority = 'low' | 'medium' | 'high'

/** A ticket exactly as the API returns it. Dates are ISO 8601 strings (UTC). */
export interface Ticket {
  id: number
  title: string
  description: string
  status: TicketStatus
  priority: TicketPriority
  created_at: string
  updated_at: string
}

/** Body of POST /api/tickets. */
export interface TicketCreate {
  title: string
  description?: string
  status?: TicketStatus
  priority?: TicketPriority
}

/** Body of PUT /api/tickets/{id}. A full replacement. */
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

/** Query parameters of GET /api/tickets. All optional. */
export interface TicketListParams {
  status?: TicketStatus
  search?: string
  page?: number
  page_size?: number
}

/** One field-level problem inside a validation error. */
export interface FieldError {
  field: string
  message: string
}

/** RFC 7807 error body sent by the API. */
export interface ProblemDetails {
  type: string
  title: string
  status: number
  detail: string
  errors: FieldError[]
}

/** Response of POST /api/auth/login. */
export interface AuthToken {
  access_token: string
  token_type: string
}
