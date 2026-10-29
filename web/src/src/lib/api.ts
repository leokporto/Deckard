import { InteractionRequiredAuthError } from '@azure/msal-browser'
import { apiScopes, msal } from '@/app/auth'

export interface ProblemDetails {
  status?: number
  title?: string
  detail?: string
  errors?: Record<string, string[]>
}

export class ApiError extends Error {
  readonly status: number
  readonly title: string
  readonly detail: string | undefined
  readonly errors: Record<string, string[]> | undefined

  constructor(status: number, problem: ProblemDetails) {
    super(problem.detail ?? problem.title ?? `HTTP ${status}`)
    this.status = status
    this.title = problem.title ?? `HTTP ${status}`
    this.detail = problem.detail
    this.errors = problem.errors
  }
}

async function getToken(): Promise<string> {
  const account = msal.getActiveAccount() ?? undefined
  try {
    const result = await msal.acquireTokenSilent({ scopes: apiScopes, account })
    return result.accessToken
  } catch (error) {
    if (error instanceof InteractionRequiredAuthError) {
      await msal.acquireTokenRedirect({ scopes: apiScopes, account })
    }
    throw error
  }
}

/**
 * Calls the API with the user's token. No client-side timeout: the first request after the
 * database auto-pauses can take about a minute (FR-033).
 */
export async function apiFetch<T>(path: string, init?: RequestInit): Promise<T> {
  const token = await getToken()
  const headers = new Headers(init?.headers)
  headers.set('Authorization', `Bearer ${token}`)
  if (init?.body !== undefined && !headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json')
  }

  const response = await fetch(path, { ...init, headers })
  if (!response.ok) {
    const problem = await readProblem(response)
    throw new ApiError(response.status, problem)
  }
  if (response.status === 204) {
    return undefined as T
  }
  return (await response.json()) as T
}

async function readProblem(response: Response): Promise<ProblemDetails> {
  try {
    return (await response.json()) as ProblemDetails
  } catch {
    return {}
  }
}

export function jsonBody(value: unknown): RequestInit {
  return { method: 'POST', body: JSON.stringify(value) }
}
