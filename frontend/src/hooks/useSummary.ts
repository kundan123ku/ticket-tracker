import { useEffect, useState } from 'react'
import { errorMessage, getSummary } from '../api/ticketsApi'
import type { Summary } from '../types'

/** The outcome of one request, tagged with the reload count it answers. */
interface Result {
  key: number
  data: Summary | null
  error: string | null
}

/** Loads the ticket counts. Call `reload` after anything that changes tickets. */
export function useSummary() {
  const [reloads, setReloads] = useState(0)
  const [result, setResult] = useState<Result | null>(null)

  useEffect(() => {
    let ignore = false // set if another reload started before this response arrived
    getSummary()
      .then((data) => {
        if (!ignore) setResult({ key: reloads, data, error: null })
      })
      .catch((e: unknown) => {
        if (!ignore) setResult({ key: reloads, data: null, error: errorMessage(e) })
      })
    return () => {
      ignore = true
    }
  }, [reloads])

  return {
    // The old numbers stay on screen while a reload is in flight, so the panel does not flash.
    data: result?.data ?? null,
    error: result?.key === reloads ? result.error : null,
    reload: () => setReloads((n) => n + 1),
  }
}
