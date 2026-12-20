import type { PortalRole } from '@shared/utils/portalAccess'
import { portalStorageKeys } from '@shared/utils/portalSwitch'

/** Browser session renewal through this Portal's own refresh token (ADR-0020). */
export type SessionRenewal =
  | { status: 'renewed', accessToken: string }
  // The refresh credential is gone or refused: this Portal must sign in again.
  | { status: 'rejected' }
  // Transient failure or an unrelated session change: keep stored credentials and retry later.
  | { status: 'unavailable' }

export const SESSION_EXPIRED_MESSAGE = '登录已过期，请重新登录'
export const SESSION_UNAVAILABLE_MESSAGE = '暂时无法续期登录，请稍后重试'

const RENEW_BEFORE_EXPIRY_MS = 60_000
const RENEW_REQUEST_TIMEOUT_MS = 10_000
const MS_PER_SECOND = 1000
const pending = new Map<PortalRole, Promise<SessionRenewal>>()

function claims(token: string | null): { exp?: unknown, sub?: unknown } | null {
  try {
    const part = token?.split('.')[1]
    return part ? JSON.parse(atob(part.replace(/-/g, '+').replace(/_/g, '/'))) : null
  } catch {
    return null
  }
}

function expiresAtMs(token: string): number | null {
  const exp = claims(token)?.exp
  return typeof exp === 'number' ? exp * MS_PER_SECOND : null
}

/** Same rule as the existing Portal check: a token without a readable exp is not treated as expired. */
export function isAccessTokenExpired(token: string, now = Date.now()): boolean {
  const expiresAt = expiresAtMs(token)
  return expiresAt !== null && now >= expiresAt
}

export function needsRenewal(token: string | null, now = Date.now()): boolean {
  if (!token) return true
  const expiresAt = expiresAtMs(token)
  return expiresAt !== null && now >= expiresAt - RENEW_BEFORE_EXPIRY_MS
}

function sameAccount(a: string | null, b: string): boolean {
  const first = claims(a)?.sub, second = claims(b)?.sub
  return typeof first !== 'string' || typeof second !== 'string' || first === second
}

/**
 * Exchange the stored refresh token once for a new pair. `unusable` is the access token the
 * caller could not use; a different, still-fresh stored token means another tab already renewed.
 * `url` is this Portal's `api/auth/refresh`, resolved the same way as its other API calls.
 * Calls share one request per Portal in this tab and are serialized across tabs with Web Locks.
 */
export function renewSession(portal: PortalRole, unusable: string | null, url: string,
  request: typeof fetch = fetch, storage: Storage = localStorage,
  locks: LockManager | undefined = typeof navigator === 'undefined' ? undefined : navigator.locks,
): Promise<SessionRenewal> {
  const current = pending.get(portal)
  if (current) return current
  const run = () => renew(portal, unusable, url, request, storage)
  const promise = (locks ? locks.request(`ruoyu-session-renewal:${portal}`, run) : run())
    .catch((): SessionRenewal => ({ status: 'unavailable' }))
    .finally(() => pending.delete(portal))
  pending.set(portal, promise)
  return promise
}

async function renew(portal: PortalRole, unusable: string | null, url: string,
  request: typeof fetch, storage: Storage): Promise<SessionRenewal> {
  const keys = portalStorageKeys[portal]
  const adopt = (): SessionRenewal => {
    const access = storage.getItem(keys.access)
    if (!storage.getItem(keys.refresh) && !storage.getItem(keys.session)) return { status: 'rejected' }
    return access && access !== unusable && !needsRenewal(access) && sameAccount(unusable, access)
      ? { status: 'renewed', accessToken: access } : { status: 'unavailable' }
  }
  const stored = storage.getItem(keys.access)
  if (stored && stored !== unusable && !needsRenewal(stored))
    return sameAccount(unusable, stored) ? { status: 'renewed', accessToken: stored } : { status: 'unavailable' }
  const refreshToken = storage.getItem(keys.refresh)
  const managed = storage.getItem(keys.session)
  if (!refreshToken && !managed) return { status: 'rejected' }

  const controller = new AbortController()
  const timer = setTimeout(() => controller.abort(), RENEW_REQUEST_TIMEOUT_MS)
  try {
    const response = await request(url, {
      method: 'POST', credentials: managed ? 'same-origin' : 'omit', cache: 'no-store', signal: controller.signal,
      headers: { 'Content-Type': 'application/json', ...(managed ? { 'X-Portal-Session': managed } : {}) },
      body: JSON.stringify(managed ? {} : { refreshToken }),
    })
    const data = response.ok ? await response.json().catch(() => null) : null
    // Logout, a new sign-in or another tab may have replaced the pair while this request ran;
    // a refused token that is no longer stored does not end the current session.
    if (storage.getItem(keys.refresh) !== refreshToken || storage.getItem(keys.session) !== managed) return adopt()
    if (response.status === 401) return { status: 'rejected' }
    if (data?.success !== true || typeof data.accessToken !== 'string' || !data.accessToken.trim()
      || (managed ? data.refreshToken || response.headers?.get('X-Portal-Session') !== managed : typeof data.refreshToken !== 'string' || !data.refreshToken.trim())) return { status: 'unavailable' }
    // SignaCore has consumed the old token: store the replacement pair, refresh token first.
    if (!sameAccount(unusable, data.accessToken)) return { status: 'unavailable' }
    if (!managed) storage.setItem(keys.refresh, data.refreshToken)
    storage.setItem(keys.access, data.accessToken)
    return sameAccount(unusable, data.accessToken)
      ? { status: 'renewed', accessToken: data.accessToken } : { status: 'unavailable' }
  } catch {
    return { status: 'unavailable' }
  } finally {
    clearTimeout(timer)
  }
}

export interface PortalSession {
  portal: PortalRole
  refreshUrl: string
  /** The access token currently held by the caller. */
  token: string | null
  renewed: (accessToken: string) => void
  /** Clear this Portal's session after its refresh credential was refused. */
  expired: () => void
  signal?: AbortSignal
}

/** A usable access token, renewing first when it is missing, expired or about to expire. */
export async function usableAccessToken(session: PortalSession): Promise<string> {
  if (session.token && !needsRenewal(session.token)) return session.token
  return renewOrThrow(session, session.token, true)
}

async function renewOrThrow(session: PortalSession, unusable: string | null, early: boolean): Promise<string> {
  const result = await renewSession(session.portal, unusable, session.refreshUrl)
  if (result.status === 'renewed') {
    session.renewed(result.accessToken)
    return result.accessToken
  }
  // An early renewal that failed transiently keeps the still-valid token.
  if (early && result.status === 'unavailable' && unusable && !isAccessTokenExpired(unusable)) return unusable
  session.signal?.throwIfAborted()
  if (result.status === 'rejected') {
    session.expired()
    throw new Error(SESSION_EXPIRED_MESSAGE)
  }
  throw new Error(SESSION_UNAVAILABLE_MESSAGE)
}

/** Send with a usable token; after a 401, renew once and repeat the request once. */
export async function sendWithSession(session: PortalSession,
  send: (accessToken: string) => Promise<Response>): Promise<Response> {
  // A usable token sends in the caller's turn, so request ordering stays as before.
  const token = session.token && !needsRenewal(session.token) ? session.token : await usableAccessToken(session)
  const response = await send(token)
  // A cancelled interaction must not sign out a replacement session.
  session.signal?.throwIfAborted()
  if (response.status !== 401) return response
  const renewed = await renewOrThrow(session, token, false)
  const retried = await send(renewed)
  session.signal?.throwIfAborted()
  if (retried.status === 401) {
    session.expired()
    throw new Error(SESSION_EXPIRED_MESSAGE)
  }
  return retried
}
