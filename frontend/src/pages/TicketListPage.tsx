import { useState } from 'react'
import { deleteTicket, errorMessage, updateTicket } from '../api/ticketsApi'
import { useAuth } from '../auth/useAuth'
import { CreateTicketForm } from '../components/CreateTicketForm'
import { Pagination } from '../components/Pagination'
import { SummaryPanel } from '../components/SummaryPanel'
import { TicketTable } from '../components/TicketTable'
import { useSummary } from '../hooks/useSummary'
import { useTickets } from '../hooks/useTickets'
import { STATUSES, STATUS_LABELS } from '../labels'
import type { Ticket, TicketStatus } from '../types'

export function TicketListPage({ onLoginClick }: { onLoginClick: () => void }) {
  const { username, sessionExpired, logout } = useAuth()
  const t = useTickets()
  const summary = useSummary()
  const [busy, setBusy] = useState(false) // a status change or delete is being saved
  const [notice, setNotice] = useState<string | null>(null)
  const [actionError, setActionError] = useState<string | null>(null)

  /** Runs one save, disables the controls meanwhile, and shows an error if it fails. */
  async function runAction(action: () => Promise<void>) {
    setBusy(true)
    setNotice(null)
    setActionError(null)
    try {
      await action()
    } catch (e) {
      setActionError(errorMessage(e))
      t.reload() // the list may be out of date (for example the ticket was already deleted)
    } finally {
      summary.reload() // counts change after every save, successful or not
      setBusy(false)
    }
  }

  function changeStatus(ticket: Ticket, status: TicketStatus) {
    // PUT replaces the whole ticket, so send the unchanged fields too.
    const { title, description, priority } = ticket
    return runAction(async () => {
      await updateTicket(ticket.id, { title, description, priority, status })
      t.reload()
    })
  }

  function remove(ticket: Ticket) {
    return runAction(async () => {
      await deleteTicket(ticket.id)
      setNotice(`Ticket #${ticket.id} deleted.`)
      // Deleting the only ticket on the last page would leave an empty page: step back.
      if (t.data && t.data.items.length === 1 && t.data.page > 1) t.setPage(t.data.page - 1)
      else t.reload()
    })
  }

  return (
    <main>
      <header className="page-header">
        <h1>Tickets</h1>
        {username === null ? (
          <button type="button" onClick={onLoginClick}>
            Log in
          </button>
        ) : (
          <div className="user">
            <span>Signed in as {username}</span>
            <button type="button" onClick={logout}>
              Log out
            </button>
          </div>
        )}
      </header>

      <SummaryPanel summary={summary.data} error={summary.error} onRetry={summary.reload} />

      {sessionExpired && (
        <p className="message error" role="alert">
          Your session expired. Log in again to make changes.
        </p>
      )}

      {username === null ? (
        <p className="read-only-hint">You are viewing tickets read-only. Log in to create, edit or delete them.</p>
      ) : (
        <CreateTicketForm
          onCreated={(ticket) => {
            setActionError(null)
            setNotice(`Ticket #${ticket.id} created.`)
            t.reload()
            summary.reload()
          }}
        />
      )}

      {notice && (
        <p className="notice" role="status">
          {notice}
        </p>
      )}
      {actionError && (
        <p className="message error" role="alert">
          {actionError}
        </p>
      )}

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
          <button type="button" onClick={t.reload}>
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
          <TicketTable
            tickets={t.data.items}
            canEdit={username !== null}
            busy={busy} onStatusChange={changeStatus}
            onDelete={remove}
          />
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
