import type {
  AuthToken,
  PagedResult,
  ProblemDetails,
  Summary,
  Ticket,
  TicketCreate,
  TicketListParams,
  TicketUpdate,
} from '../types'

const API_URL = import.meta.env.VITE_API_URL
if (!API_URL) {
  throw new Error('VITE_API_URL is not set. Copy .env.example to .env.')
}

// The token is only kept in memory (not localStorage), so a page reload logs you out.
let authToken: string | null = null
let onUnauthorized: (() => void) | null = null

export function setAuthToken(token: string | null): void {
  authToken = token
}

// called when the server rejects the token we sent, e.g. because it expired
export function setUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorized = handler
}

// thrown for every non-2xx response
export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails

  constructor(problem: ProblemDetails) {
    super(problem.detail ?? problem.title)
    this.name = 'ApiError'
    this.status = problem.status
    this.problem = problem
  }
}

function isProblemDetails(body: unknown): body is ProblemDetails {
  if (typeof body !== 'object' || body === null) return false
  return (
    'status' in body && typeof body.status === 'number' && 'title' in body && typeof body.title === 'string'
  )
}

export function errorMessage(e: unknown): string {
  return e instanceof ApiError ? e.message : 'Could not reach the server.'
}

/**
 * First message per field of a validation error, with the field names lower-cased:
 * the API sends "Title" for a form field and "$.priority" for a bad JSON value.
 */
export function getFieldErrors(error: ApiError): Record<string, string> {
  const fields: Record<string, string> = {}
  for (const [name, messages] of Object.entries(error.problem.errors ?? {})) {
    const first = messages[0]
    if (first !== undefined) fields[name.replace(/^\$\./, '').toLowerCase()] = first
  }
  return fields
}

async function toApiError(response: Response): Promise<ApiError> {
  try {
    const body: unknown = await response.json()
    if (isProblemDetails(body)) return new ApiError(body)
  } catch {
    // not JSON (maybe an HTML error page from a proxy): use the fallback below
  }
  return new ApiError({ title: response.statusText || 'Request failed', status: response.status })
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${API_URL}${path}`, {
    ...init,
    headers: {
      'Content-Type': 'application/json',
      ...(authToken !== null && { Authorization: `Bearer ${authToken}` }),
    },
  })
  if (!response.ok) {
    // a 401 with a token means it is no longer valid (a failed login has no token yet)
    if (response.status === 401 && authToken !== null) onUnauthorized?.()
    throw await toApiError(response)
  }
  if (response.status === 204) return undefined as T // DELETE has no body
  // the cast trusts the server, the response is not checked at runtime
  return (await response.json()) as T
}

function toQuery(params: TicketListParams): string {
  const query = new URLSearchParams()
  for (const [key, value] of Object.entries(params)) {
    if (value !== undefined && value !== '') query.set(key, String(value))
  }
  const text = query.toString()
  return text ? `?${text}` : ''
}

export function listTickets(params: TicketListParams = {}): Promise<PagedResult<Ticket>> {
  return request(`/api/tickets${toQuery(params)}`)
}

export function getSummary(): Promise<Summary> {
  return request('/api/tickets/summary')
}

export function getTicket(id: number): Promise<Ticket> {
  return request(`/api/tickets/${id}`)
}

export function createTicket(data: TicketCreate): Promise<Ticket> {
  return request('/api/tickets', { method: 'POST', body: JSON.stringify(data) })
}

export function updateTicket(id: number, data: TicketUpdate): Promise<Ticket> {
  return request(`/api/tickets/${id}`, { method: 'PUT', body: JSON.stringify(data) })
}

export function deleteTicket(id: number): Promise<void> {
  return request(`/api/tickets/${id}`, { method: 'DELETE' })
}

export function login(username: string, password: string): Promise<AuthToken> {
  return request('/api/auth/login', { method: 'POST', body: JSON.stringify({ username, password }) })
}
