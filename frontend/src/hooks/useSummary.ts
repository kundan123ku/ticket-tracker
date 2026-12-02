import { useEffect, useState } from 'react'
import { errorMessage, getSummary } from '../api/ticketsApi'
import type { Summary } from '../types'

// result of one request, tagged with the reload it belongs to
interface Result {
  key: number
  data: Summary | null
  error: string | null
}

// call reload() after anything that changes tickets
export function useSummary() {
  const [reloads, setReloads] = useState(0)
  const [result, setResult] = useState<Result | null>(null)

  useEffect(() => {
    let ignore = false // a newer request has started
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
    // keep showing the old numbers while reloading
    data: result?.data ?? null,
    error: result?.key === reloads ? result.error : null,
    reload: () => setReloads((n) => n + 1),
  }
}
