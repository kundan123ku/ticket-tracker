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

// The login token lives only in this variable (memory): never in localStorage or a cookie.
// A page reload therefore logs you out. That is a deliberate trade-off, see the README.
let authToken: string | null = null
let onUnauthorized: (() => void) | null = null

export function setAuthToken(token: string | null): void {
  authToken = token
}

/** Called when the server rejects a token we were sending (for example, it expired). */
export function setUnauthorizedHandler(handler: (() => void) | null): void {
  onUnauthorized = handler
}

/** Thrown for every non-2xx response. Carries the parsed problem body. */
export class ApiError extends Error {
  readonly status: number
  readonly problem: ProblemDetails

  constructor(problem: ProblemDetails) {
    super(problem.detail)
    this.name = 'ApiError'
    this.status = problem.status
    this.problem = problem
  }
}

function isProblemDetails(body: unknown): body is ProblemDetails {
  if (typeof body !== 'object' || body === null) return false
  return (
    'status' in body &&
    typeof body.status === 'number' &&
    'detail' in body &&
    typeof body.detail === 'string' &&
    'errors' in body &&
    Array.isArray(body.errors)
  )
}

/** Text to show a user for anything thrown by this module. */
export function errorMessage(e: unknown): string {
  return e instanceof ApiError ? e.message : 'Could not reach the server.'
}

async function toApiError(response: Response): Promise<ApiError> {
  try {
    const body: unknown = await response.json()
    if (isProblemDetails(body)) return new ApiError(body)
  } catch {
    // The body was not JSON (for example an HTML page from a proxy). Fall through.
  }
  return new ApiError({
    type: 'about:blank',
    title: response.statusText,
    status: response.status,
    detail: response.statusText || 'Request failed',
    errors: [],
  })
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
    // A 401 while we hold a token means the token is no longer valid. (A failed
    // login also returns 401, but then there is no token yet.)
    if (response.status === 401 && authToken !== null) onUnauthorized?.()
    throw await toApiError(response)
  }
  if (response.status === 204) return undefined as T // DELETE has no body
  // The cast trusts the server to match our types; there is no runtime check.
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
