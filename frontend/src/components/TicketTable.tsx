import { PRIORITY_LABELS, STATUS_LABELS } from '../labels'
import type { Ticket } from '../types'

const dateFormat = new Intl.DateTimeFormat(undefined, { dateStyle: 'medium' })

// One markup for both layouts: a table on desktop, stacked cards on mobile (see index.css).
// data-label is shown next to each value on mobile.
export function TicketTable({ tickets }: { tickets: Ticket[] }) {
  return (
    <table className="tickets">
      <thead>
        <tr>
          <th>ID</th>
          <th>Title</th>
          <th>Status</th>
          <th>Priority</th>
          <th>Created</th>
        </tr>
      </thead>
      <tbody>
        {tickets.map((t) => (
          <tr key={t.id}>
            <td data-label="ID">#{t.id}</td>
            <td data-label="Title" className="title">
              {t.title}
            </td>
            <td data-label="Status">
              <span className={`badge status-${t.status}`}>{STATUS_LABELS[t.status]}</span>
            </td>
            <td data-label="Priority">
              <span className={`badge priority-${t.priority}`}>{PRIORITY_LABELS[t.priority]}</span>
            </td>
            <td data-label="Created">{dateFormat.format(new Date(t.created_at))}</td>
          </tr>
        ))}
      </tbody>
    </table>
  )
}
