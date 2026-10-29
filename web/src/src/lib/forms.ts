import type { FieldValues, Path, UseFormSetError } from 'react-hook-form'
import { toast } from 'sonner'
import { ApiError } from './api'

/**
 * Shows a failed mutation: ValidationProblem errors go to their fields (the API uses PascalCase
 * member names), everything else becomes a toast with the ProblemDetails detail.
 */
export function showApiError<T extends FieldValues>(error: unknown, setError?: UseFormSetError<T>) {
  if (error instanceof ApiError && error.errors && setError) {
    for (const [key, messages] of Object.entries(error.errors)) {
      const field = (key.charAt(0).toLowerCase() + key.slice(1)) as Path<T>
      setError(field, { message: messages[0] })
    }
    return
  }
  toast.error(error instanceof ApiError ? (error.detail ?? error.title) : 'Não foi possível concluir a operação.')
}

/** Empty inputs become null so optional fields are cleared on the server. */
export function blankToNull(value: string | null | undefined): string | null {
  return value && value.trim() !== '' ? value.trim() : null
}

export const selectClassName =
  'border-input bg-background h-9 rounded-md border px-3 text-sm shadow-xs focus-visible:outline-none focus-visible:ring-2'
