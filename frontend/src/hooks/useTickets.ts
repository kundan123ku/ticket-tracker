import { useEffect, useState } from 'react'
import { ApiError, listTickets } from '../api/ticketsApi'
import type { PagedResult, Ticket, TicketStatus } from '../types'
import { useDebouncedValue } from './useDebouncedValue'

const PAGE_SIZE = 10
const SEARCH_DELAY_MS = 300

/** The outcome of one request, tagged with the request it answers. */
interface Result {
  key: string
  data: PagedResult<Ticket> | null
  error: string | null
}

/** Owns the list filters and loads the matching page of tickets. */
export function useTickets() {
  const [searchInput, setSearchInput] = useState('') // updates on every keystroke
  const [status, setStatusState] = useState<TicketStatus | undefined>()
  // A page number only counts for the search it was chosen under (see `page` below).
  const [pageChoice, setPageChoice] = useState({ page: 1, search: '' })
  const [reloads, setReloads] = useState(0) // bumped by "Try again"
  const [result, setResult] = useState<Result | null>(null)

  const search = useDebouncedValue(searchInput.trim(), SEARCH_DELAY_MS)
  // When the debounced search changes, the old page number no longer applies: use page 1.
  // Computing it here (not in an effect) means a new search causes only one request.
  const page = pageChoice.search === search ? pageChoice.page : 1

  // Identifies the request we want right now.
  const key = `${status ?? ''}|${search}|${page}|${reloads}`

  useEffect(() => {
    let ignore = false // set if the request changed before this response arrived
    listTickets({ status, search, page, page_size: PAGE_SIZE })
      .then((data) => {
        if (!ignore) setResult({ key, data, error: null })
      })
      .catch((e: unknown) => {
        if (ignore) return
        const error = e instanceof ApiError ? e.message : 'Could not reach the server.'
        setResult({ key, data: null, error })
      })
    return () => {
      ignore = true
    }
  }, [key, status, search, page])

  // Loading = the latest result is not for the request we want now.
  const loading = result?.key !== key
  return {
    // Kept from the previous request while a new one loads, so the table does not flash away.
    data: result?.data ?? null,
    loading,
    error: loading ? null : (result?.error ?? null),
    searchInput,
    status,
    hasFilters: status !== undefined || search !== '',
    setSearchInput,
    setStatus: (next: TicketStatus | undefined) => {
      setStatusState(next)
      setPageChoice({ page: 1, search })
    },
    setPage: (next: number) => setPageChoice({ page: next, search }),
    retry: () => setReloads((n) => n + 1),
  }
}
