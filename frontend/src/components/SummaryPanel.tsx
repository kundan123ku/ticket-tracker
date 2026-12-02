import { PRIORITIES, PRIORITY_LABELS, STATUSES, STATUS_LABELS } from '../labels'
import type { Summary } from '../types'

interface Props {
  summary: Summary | null
  error: string | null
  onRetry: () => void
}

export function SummaryPanel({ summary, error, onRetry }: Props) {
  if (error) {
    return (
      <section className="summary message error" role="alert">
        <p>Could not load the summary: {error}</p>
        <button type="button" onClick={onRetry}>
          Try again
        </button>
      </section>
    )
  }
  if (!summary) {
    return (
      <section className="summary message" role="status">
        Loading summary…
      </section>
    )
  }

  const total = Object.values(summary.by_status).reduce((sum, n) => sum + n, 0)
  return (
    <section className="summary" aria-label="Summary">
      <h2>
        Summary <span className="total">{total} {total === 1 ? 'ticket' : 'tickets'}</span>
      </h2>
      <div className="charts">
        <BarChart
          title="By status"
          total={total}
          rows={STATUSES.map((s) => ({ key: s, label: STATUS_LABELS[s], count: summary.by_status[s] }))}
        />
        <BarChart
          title="By priority"
          total={total}
          rows={PRIORITIES.map((p) => ({ key: p, label: PRIORITY_LABELS[p], count: summary.by_priority[p] }))}
        />
      </div>
    </section>
  )
}

interface BarRow {
  key: string // also picks the bar colour: .bar-<key>
  label: string
  count: number
}

/** Horizontal bars made of plain divs. A bar's width is that row's share of all tickets. */
function BarChart({ title, rows, total }: { title: string; rows: BarRow[]; total: number }) {
  return (
    <div className="chart">
      <h3>{title}</h3>
      <ul>
        {rows.map((row) => (
          <li key={row.key}>
            <span className="bar-label">{row.label}</span>
            {/* The number next to it carries the data, so the bar itself is decoration. */}
            <span className="bar-track" aria-hidden="true">
              <span
                className={`bar-fill bar-${row.key}`}
                style={{ width: `${total > 0 ? (row.count / total) * 100 : 0}%` }}
              />
            </span>
            <span className="bar-count">{row.count}</span>
          </li>
        ))}
      </ul>
    </div>
  )
}
