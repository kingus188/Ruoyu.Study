import { onBeforeUnmount, ref, watch } from 'vue'
import { portalStorageKeys } from '@shared/utils/portalSwitch'
import type { PortalRole } from '@shared/utils/portalAccess'

type Selection = readonly [token: string | null, account: string | undefined, studentId: string | undefined, subject: number | null, restoring: boolean]

export function useAgentContext(portal: PortalRole, current: () => Selection) {
  const launch = ref('')
  let request: AbortController | undefined
  let lastSelection = ''
  let signedIn = false
  // A watcher or bootstrap notification can supersede the first selection
  // before its response arrives. Transfer its intent only within this login.
  let initialToken: string | null = null
  const key = portalStorageKeys[portal]

  async function sync(prefer: boolean, login: boolean) {
    const [token, account, studentId, subject] = current()
    if (login || initialToken !== token) initialToken = login ? token : null
    const initial = !!token && initialToken === token
    request?.abort()
    launch.value = ''
    if (!token || !account || token !== localStorage.getItem(key.access)
      || localStorage.getItem('browser-session-enabled') !== '1') return
    request = new AbortController()
    const signal = AbortSignal.any([request.signal, AbortSignal.timeout(8000)])
    async function publish(path: string, access: string, body: object) {
      const session = localStorage.getItem(path === key.path ? key.session :
        portalStorageKeys[portal === 'teacher' ? 'student' : 'teacher'].session)
      return fetch(path + 'api/agent-questions/selection', {
        method: 'POST', redirect: 'error', signal, cache: 'no-store',
        headers: { ...(session ? { 'X-Portal-Session': session } : {}), Authorization: 'Bearer ' + access, 'Content-Type': 'application/json' },
        body: JSON.stringify(body),
      })
    }
    try {
      const selected = portal === 'teacher' && subject == null ? undefined : studentId
      const response = await publish(key.path, token, { studentId: selected, subject, prefer: initial || prefer })
      if (!response.ok) return
      const data = await response.json()
      signal.throwIfAborted()
      if (/^[a-f0-9]{64}$/.test(data.contextId)) launch.value = '/chat/#context=' + data.contextId
      // A fresh login rotates the browser generation. Rebind only a still-signed-in
      // sibling belonging to this account, without setting a new preference.
      if (initial) {
        const sibling = portalStorageKeys[portal === 'teacher' ? 'student' : 'teacher']
        const other = localStorage.getItem(sibling.access)
        if (other && JSON.parse(localStorage.getItem(sibling.data) || 'null')?.userInfo?.userId === account)
          await publish(sibling.path, other, { prefer: false })
        if (!signal.aborted && launch.value) initialToken = null
      }
    } catch {
      // Chat availability must never block the portal.
    } finally {
      if (!signal.aborted && 'BroadcastChannel' in window) {
        const channel = new BroadcastChannel('agent-context')
        channel.postMessage('changed')
        channel.close()
      }
    }
  }

  watch(current, ([token, account, student, subject, restoring]) => {
    if (restoring) return
    const selection = JSON.stringify([account, student, subject])
    const login = !!token && !signedIn && sessionStorage.getItem('agent-source') === portal
    if (login) sessionStorage.removeItem('agent-source')
    const prefer = login || (signedIn && selection !== lastSelection && document.visibilityState === 'visible')
    signedIn = !!token && !!account
    lastSelection = selection
    void sync(prefer, login)
  }, { immediate: true })
  const channel = 'BroadcastChannel' in window ? new BroadcastChannel('browser-session') : null
  if (channel) channel.onmessage = () => {
    // A login in another tab rotates the binding. Discard launch links
    // issued under the old generation even when the student did not change.
    void sync(false, false)
  }
  function invalidate(event: StorageEvent) {
    if (event.key === 'portal-session-ended' && current()[0]) window.location.reload()
  }
  window.addEventListener('storage', invalidate)
  onBeforeUnmount(() => {
    window.removeEventListener('storage', invalidate)
    request?.abort()
    channel?.close()
  })
  return launch
}
