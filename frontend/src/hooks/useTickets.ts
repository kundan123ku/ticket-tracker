import { useEffect, useState } from 'react'
import { errorMessage, listTickets } from '../api/ticketsApi'
import type { PagedResult, Ticket, TicketStatus } from '../types'
import { useDebouncedValue } from './useDebouncedValue'

const PAGE_SIZE = 10
const SEARCH_DELAY_MS = 300

// result of one request, tagged with the request it belongs to
interface Result {
  key: string
  data: PagedResult<Ticket> | null
  error: string | null
}

// owns the filters and loads the matching page of tickets
export function useTickets() {
  const [searchInput, setSearchInput] = useState('') // changes on every keystroke
  const [status, setStatusState] = useState<TicketStatus | undefined>()
  // a page number only counts for the search it was picked under (see `page` below)
  const [pageChoice, setPageChoice] = useState({ page: 1, search: '' })
  const [reloads, setReloads] = useState(0) // bump to reload the page
  const [result, setResult] = useState<Result | null>(null)

  const search = useDebouncedValue(searchInput.trim(), SEARCH_DELAY_MS)
  // a new search goes back to page 1; doing it here instead of in an effect means one request
  const page = pageChoice.search === search ? pageChoice.page : 1

  // identifies the request we want right now
  const key = `${status ?? ''}|${search}|${page}|${reloads}`

  useEffect(() => {
    let ignore = false // the request changed before this answer arrived
    listTickets({ status, search, page, page_size: PAGE_SIZE })
      .then((data) => {
        if (!ignore) setResult({ key, data, error: null })
      })
      .catch((e: unknown) => {
        if (ignore) return
        setResult({ key, data: null, error: errorMessage(e) })
      })
    return () => {
      ignore = true
    }
  }, [key, status, search, page])

  // loading = the latest result belongs to an older request
  const loading = result?.key !== key
  return {
    // kept from the previous request while the next one loads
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
    reload: () => setReloads((n) => n + 1),
  }
}
