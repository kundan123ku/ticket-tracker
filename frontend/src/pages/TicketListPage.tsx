import { Pagination } from '../components/Pagination'
import { TicketTable } from '../components/TicketTable'
import { useTickets } from '../hooks/useTickets'
import { STATUSES, STATUS_LABELS } from '../labels'

export function TicketListPage() {
  const t = useTickets()

  return (
    <main>
      <h1>Tickets</h1>

      <div className="filters">
        <input
          type="search"
          placeholder="Search by title…"
          aria-label="Search by title"
          value={t.searchInput}
          onChange={(e) => t.setSearchInput(e.target.value)}
        />
        <select
          aria-label="Filter by status"
          value={t.status ?? ''}
          // find() returns a TicketStatus (or undefined for "All"), so no type cast is needed.
          onChange={(e) => t.setStatus(STATUSES.find((s) => s === e.target.value))}
        >
          <option value="">All statuses</option>
          {STATUSES.map((s) => (
            <option key={s} value={s}>
              {STATUS_LABELS[s]}
            </option>
          ))}
        </select>
      </div>

      {t.error ? (
        <div className="message error" role="alert">
          <p>Could not load tickets: {t.error}</p>
          <button type="button" onClick={t.retry}>
            Try again
          </button>
        </div>
      ) : !t.data ? (
        <p className="message" role="status">
          Loading tickets…
        </p>
      ) : t.data.items.length === 0 ? (
        <p className="message">
          {t.hasFilters ? 'No tickets match your filters.' : 'No tickets yet.'}
        </p>
      ) : (
        // While the next page loads, the current one stays visible but dimmed.
        <div aria-busy={t.loading} className={t.loading ? 'loading' : undefined}>
          <TicketTable tickets={t.data.items} />
          <Pagination
            page={t.data.page}
            totalPages={t.data.total_pages}
            totalCount={t.data.total_count}
            onPageChange={t.setPage}
          />
        </div>
      )}
    </main>
  )
}
