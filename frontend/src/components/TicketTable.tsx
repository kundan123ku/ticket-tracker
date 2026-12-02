import { useState } from 'react'
import { PRIORITY_LABELS, STATUSES, STATUS_LABELS } from '../labels'
import type { Ticket, TicketStatus } from '../types'

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' })

interface Props {
  tickets: Ticket[]
  canEdit: boolean // logged in: show the status dropdown and Delete
  busy: boolean // an action is saving: every control is disabled
  onStatusChange: (ticket: Ticket, status: TicketStatus) => void
  onDelete: (ticket: Ticket) => void
}

// One markup for both layouts: a table on desktop, stacked cards on mobile (see index.css).
// data-label is shown next to each value on mobile.
export function TicketTable({ tickets, canEdit, busy, onStatusChange, onDelete }: Props) {
  return (
    <table className="tickets">
      <thead>
        <tr>
          <th>ID</th>
          <th>Title</th>
          <th>Status</th>
          <th>Priority</th>
          <th>Created</th>
          {canEdit && <th>Actions</th>}
        </tr>
      </thead>
      <tbody>
        {tickets.map((t) => (
          <TicketRow
            key={t.id}
            ticket={t}
            canEdit={canEdit}
            busy={busy}
            onStatusChange={onStatusChange}
            onDelete={onDelete}
          />
        ))}
      </tbody>
    </table>
  )
}

function TicketRow({
  ticket: t,
  canEdit,
  busy,
  onStatusChange,
  onDelete,
}: Omit<Props, 'tickets'> & { ticket: Ticket }) {
  const [confirming, setConfirming] = useState(false) // second step of delete

  return (
    <tr>
      <td data-label="ID">#{t.id}</td>
      <td data-label="Title" className="title">
        {t.title}
      </td>
      <td data-label="Status">
        {canEdit ? (
          <select
            className={`status-select status-${t.status}`}
            aria-label={`Status of ticket #${t.id}`}
            value={t.status}
            disabled={busy}
            // find() returns a TicketStatus, so no type cast is needed.
            onChange={(e) => {
              const next = STATUSES.find((s) => s === e.target.value)
              if (next) onStatusChange(t, next)
            }}
          >
            {STATUSES.map((s) => (
              <option key={s} value={s}>
                {STATUS_LABELS[s]}
              </option>
            ))}
          </select>
        ) : (
          <span className={`badge status-${t.status}`}>{STATUS_LABELS[t.status]}</span>
        )}
      </td>
      <td data-label="Priority">
        <span className={`badge priority-${t.priority}`}>{PRIORITY_LABELS[t.priority]}</span>
      </td>
      <td data-label="Created">{dateFormat.format(new Date(t.created_at))}</td>
      {canEdit && (
        <td data-label="Actions" className="actions">
          {confirming ? (
            <>
              <button type="button" className="danger" disabled={busy} onClick={() => onDelete(t)}>
                {busy ? 'Deleting…' : 'Yes, delete'}
              </button>
              <button type="button" disabled={busy} onClick={() => setConfirming(false)}>
                Cancel
              </button>
            </>
          ) : (
            <button type="button" disabled={busy} aria-label={`Delete ticket #${t.id}`} onClick={() => setConfirming(true)}>
              Delete
            </button>
          )}
        </td>
      )}
    </tr>
  )
}
