import { onMounted, onUnmounted, ref } from 'vue'

/** The teacher web image also serves its own root on the LAN. */
export function usePortalRelease() {
  const manifest = location.pathname.startsWith('/teacher/') ? '/teacher/version.json' : '/version.json'
  const entry = location.pathname.includes('/console/') ? 'console' : 'portal'
  const storageKey = `release-notice:${manifest}:${entry}`
  const pending = ref('')
  let dismissed = ''
  let request: AbortController | undefined
  let timer: number | undefined

  async function check() {
    if (document.hidden || request) return
    const active = new AbortController()
    request = active
    const timeout = window.setTimeout(() => active.abort(), 10000)
    try {
      const response = await fetch(manifest, { cache: 'no-store', signal: active.signal })
      if (!response.ok) return
      const { buildId } = await response.json()
      if (active.signal.aborted || typeof buildId !== 'string' || !buildId.trim()) return
      pending.value = buildId !== import.meta.env.VITE_PORTAL_BUILD_ID && buildId !== dismissed ? buildId : ''
    } catch { /* Offline, timed out, or an older deployment without a manifest. */ }
    finally {
      window.clearTimeout(timeout)
      request = undefined
    }
  }

  function dismiss() {
    dismissed = pending.value
    pending.value = ''
    try { sessionStorage.setItem(storageKey, dismissed) } catch { /* Keep the in-memory choice. */ }
  }

  onMounted(() => {
    if (!import.meta.env.PROD) return
    try { dismissed = sessionStorage.getItem(storageKey) || '' } catch { /* Storage is optional. */ }
    void check()
    timer = window.setInterval(check, 300000)
    document.addEventListener('visibilitychange', check)
    window.addEventListener('pageshow', check)
    window.addEventListener('vite:preloadError', check)
  })
  onUnmounted(() => {
    request?.abort()
    window.clearInterval(timer)
    document.removeEventListener('visibilitychange', check)
    window.removeEventListener('pageshow', check)
    window.removeEventListener('vite:preloadError', check)
  })
  return { pending, dismiss }
}
