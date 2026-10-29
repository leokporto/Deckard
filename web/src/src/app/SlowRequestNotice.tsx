import { useEffect, useState } from 'react'
import { useIsFetching, useIsMutating } from '@tanstack/react-query'
import { Alert, AlertDescription } from '@/components/ui/alert'

export const slowRequestMessage = 'O banco de dados está sendo iniciado, isso pode levar até 1 minuto'
const slowAfterMs = 5000

/**
 * FR-033: when a request has been pending for 5 s, the database is probably resuming from auto-pause.
 * The Entra ID sync is excluded: it can be slow because of Entra, not the database.
 */
export function SlowRequestNotice() {
  const fetching = useIsFetching()
  const mutating = useIsMutating({ predicate: (mutation) => mutation.options.mutationKey?.[0] !== 'sync-entra' })
  // Remounting the timer whenever the app becomes busy restarts the 5 s countdown.
  return fetching + mutating > 0 ? <SlowTimer /> : null
}

function SlowTimer() {
  const [slow, setSlow] = useState(false)

  useEffect(() => {
    const timer = setTimeout(() => setSlow(true), slowAfterMs)
    return () => clearTimeout(timer)
  }, [])

  if (!slow) return null
  return (
    <Alert className="mb-4" role="status">
      <AlertDescription>{slowRequestMessage}</AlertDescription>
    </Alert>
  )
}
