import { useState } from 'react'
import type { FormEvent } from 'react'
import { ApiError, createTicket, errorMessage } from '../api/ticketsApi'
import { PRIORITIES, PRIORITY_LABELS, STATUSES, STATUS_LABELS } from '../labels'
import type { Ticket, TicketPriority, TicketStatus } from '../types'

const TITLE_MAX = 120 // same limit as the API

/** Returns an error message, or null when the title is fine. */
function validateTitle(title: string): string | null {
  const length = title.trim().length
  if (length === 0) return 'Title is required.'
  if (length > TITLE_MAX) return `Title must be at most ${TITLE_MAX} characters (now ${length}).`
  return null
}

interface ServerErrors {
  title?: string
  description?: string
  general?: string // anything that does not belong under a field
}

/** Sorts an API error's messages by form field. */
function toServerErrors(e: unknown): ServerErrors {
  if (!(e instanceof ApiError) || e.problem.errors.length === 0) return { general: errorMessage(e) }
  const result: ServerErrors = {}
  const other: string[] = []
  for (const { field, message } of e.problem.errors) {
    const name = field.replace(/^body\./, '') // "body.title" -> "title"
    if (name === 'title' || name === 'description') result[name] ??= message
    else other.push(`${name}: ${message}`)
  }
  if (other.length > 0) result.general = other.join(' ')
  return result
}

export function CreateTicketForm({ onCreated }: { onCreated: (ticket: Ticket) => void }) {
  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [priority, setPriority] = useState<TicketPriority>('medium')
  const [status, setStatus] = useState<TicketStatus>('open')
  const [submitted, setSubmitted] = useState(false) // show client errors only after the first submit
  const [saving, setSaving] = useState(false)
  const [serverErrors, setServerErrors] = useState<ServerErrors>({})

  const titleError = (submitted ? validateTitle(title) : null) ?? serverErrors.title

  async function handleSubmit(event: FormEvent) {
    event.preventDefault()
    setSubmitted(true)
    if (validateTitle(title) !== null) return // do not call the API with invalid input

    setSaving(true)
    setServerErrors({})
    try {
      const ticket = await createTicket({ title: title.trim(), description, priority, status })
      setTitle('')
      setDescription('')
      setPriority('medium')
      setStatus('open')
      setSubmitted(false)
      onCreated(ticket)
    } catch (e) {
      setServerErrors(toServerErrors(e)) // e.g. the API rejected something we did not check
    } finally {
      setSaving(false)
    }
  }

  return (
    // noValidate: we show our own inline messages instead of the browser's pop-ups.
    <form className="create-form" onSubmit={handleSubmit} noValidate>
      <h2>New ticket</h2>
      {/* A disabled fieldset disables every control inside it while saving. */}
      <fieldset disabled={saving}>
        <label>
          Title
          <input
            value={title}
            onChange={(e) => {
              setTitle(e.target.value)
              setServerErrors({})
            }}
            aria-invalid={titleError !== undefined && titleError !== null}
            aria-describedby="title-error"
          />
        </label>
        <p id="title-error" className="field-error" role="alert">
          {titleError}
        </p>

        <label>
          Description (optional)
          <textarea
            rows={3}
            value={description}
            onChange={(e) => {
              setDescription(e.target.value)
              setServerErrors({})
            }}
          />
        </label>
        {serverErrors.description && <p className="field-error">{serverErrors.description}</p>}

        <div className="row">
          <label>
            Priority
            <select
              value={priority}
              onChange={(e) => setPriority(PRIORITIES.find((p) => p === e.target.value) ?? 'medium')}
            >
              {PRIORITIES.map((p) => (
                <option key={p} value={p}>
                  {PRIORITY_LABELS[p]}
                </option>
              ))}
            </select>
          </label>
          <label>
            Status
            <select
              value={status}
              onChange={(e) => setStatus(STATUSES.find((s) => s === e.target.value) ?? 'open')}
            >
              {STATUSES.map((s) => (
                <option key={s} value={s}>
                  {STATUS_LABELS[s]}
                </option>
              ))}
            </select>
          </label>
        </div>

        {serverErrors.general && (
          <p className="field-error" role="alert">
            {serverErrors.general}
          </p>
        )}
        <button type="submit" className="primary">
          {saving ? 'Creating…' : 'Create ticket'}
        </button>
      </fieldset>
    </form>
  )
}
