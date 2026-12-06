import i18n from '../i18n'
import createClient from 'openapi-fetch'
import type { components, paths } from './schema'

export type Schemas = components['schemas']

// The access token lives only in memory (never in localStorage): a page script cannot
// find it after a reload, and it expires in 15 minutes. The refresh token is an HttpOnly
// cookie set by the API, so JavaScript cannot read it at all.
let accessToken: string | null = null
const sessionEndedListeners = new Set<() => void>()

export const tokenStore = {
  get: () => accessToken,
  set: (token: string | null) => {
    accessToken = token
  },
  /** Called when the session cannot be refreshed any more (log in again). */
  onSessionEnded: (listener: () => void) => {
    sessionEndedListeners.add(listener)
    return () => {
      sessionEndedListeners.delete(listener)
    }
  },
}

let refreshInFlight: Promise<boolean> | null = null

/**
 * Gets a new access token with the refresh cookie. Several requests that fail with 401
 * at the same time share one refresh call: the refresh token works only once.
 */
export function refreshAccessToken(): Promise<boolean> {
  refreshInFlight ??= (async () => {
    try {
      const response = await fetch('/api/v1/auth/refresh', { method: 'POST' })
      if (!response.ok) {
        tokenStore.set(null)
        return false
      }
      const tokens = (await response.json()) as Schemas['TokenResponse']
      tokenStore.set(tokens.accessToken ?? null)
      return true
    } catch {
      return false
    } finally {
      refreshInFlight = null
    }
  })()
  return refreshInFlight
}

const isAuthCall = (url: string) => /\/api\/v1\/auth\/(login|refresh|register)/.test(url)

/** fetch with the bearer token; on 401 refreshes once and repeats the request. */
async function authFetch(request: Request): Promise<Response> {
  const retry = request.clone()
  const send = (r: Request) => {
    const token = tokenStore.get()
    if (token) r.headers.set('Authorization', `Bearer ${token}`)
    return fetch(r)
  }

  const response = await send(request)
  if (response.status !== 401 || isAuthCall(request.url)) {
    return response
  }

  if (await refreshAccessToken()) {
    return send(retry)
  }

  sessionEndedListeners.forEach((listener) => listener())
  return response
}

export const api = createClient<paths>({ baseUrl: '', fetch: authFetch })

/** Title of an RFC 7807 problem response, or a generic message. */
export function problemTitle(error: unknown, fallback = i18n.t('common.somethingWrong')): string {
  if (error && typeof error === 'object' && 'title' in error && typeof error.title === 'string') {
    return error.title
  }
  return fallback
}

/** For TanStack Query: returns the data or throws, so the query gets an error state. */
/** An API error that keeps the HTTP status, so pages can show their own text (e.g. for 404). */
export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

export const isNotFound = (error: unknown) => error instanceof ApiError && error.status === 404

export async function unwrap<T>(request: Promise<{ data?: T; error?: unknown; response: Response }>): Promise<T> {
  const { data, error, response } = await request
  if (data === undefined) throw new ApiError(response.status, problemTitle(error))
  return data
}

/** Messages of a 400 ValidationProblemDetails ("Conditions[0].Value: ..."), or an empty list. */
export function validationMessages(error: unknown): string[] {
  if (!error || typeof error !== 'object' || !('errors' in error)) return []
  const errors = error.errors as Record<string, string[]> | null
  return Object.entries(errors ?? {}).flatMap(([field, messages]) => messages.map((m) => `${field}: ${m}`))
}
