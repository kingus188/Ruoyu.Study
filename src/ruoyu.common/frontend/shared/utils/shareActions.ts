import { detectShareContext, smsHref, WECHAT_URL, type ShareContext } from './shareText'

/** How long a jump to WeChat may take before the page assumes the browser blocked it. */
const APP_JUMP_TIMEOUT_MS = 2000

export function currentShareContext(): ShareContext {
  return detectShareContext({
    userAgent: navigator.userAgent,
    maxTouchPoints: navigator.maxTouchPoints || 0,
    hasShare: typeof navigator.share === 'function',
  })
}

/**
 * Copies inside the click that asked for it. The selection-based copy runs synchronously first,
 * because some in-app browsers (WeChat on iOS and Android) reject the asynchronous Clipboard API;
 * the Clipboard API is the second try.
 */
export async function copyText(text: string): Promise<boolean> {
  if (copyBySelection(text)) return true
  try {
    if (!window.isSecureContext || !navigator.clipboard?.writeText) return false
    await navigator.clipboard.writeText(text)
    return true
  } catch {
    return false
  }
}

function copyBySelection(text: string): boolean {
  const area = document.createElement('textarea')
  area.value = text
  area.setAttribute('readonly', '')
  area.style.cssText = 'position:fixed;top:0;left:0;width:1px;height:1px;opacity:0;font-size:16px'
  // Everything outside an open modal dialog is inert: a selection there stays empty and nothing is copied.
  const host = [...document.querySelectorAll('dialog[open]')].pop() ?? document.body
  host.appendChild(area)
  const focused = document.activeElement as HTMLElement | null
  try {
    area.select()
    area.setSelectionRange(0, text.length)
    return document.execCommand('copy')
  } catch {
    return false
  } finally {
    area.remove()
    focused?.focus?.({ preventScroll: true })
  }
}

/** Opens WeChat; `onBlocked` runs when the page is still in front after a moment, i.e. the jump did not happen. */
export function openWeChat(onBlocked: () => void): void {
  let left = false
  const leave = () => { left = true }
  const onVisibility = () => { if (document.visibilityState === 'hidden') left = true }
  document.addEventListener('visibilitychange', onVisibility)
  window.addEventListener('pagehide', leave)
  window.addEventListener('blur', leave)
  window.setTimeout(() => {
    document.removeEventListener('visibilitychange', onVisibility)
    window.removeEventListener('pagehide', leave)
    window.removeEventListener('blur', leave)
    if (!left && document.visibilityState === 'visible') onBlocked()
  }, APP_JUMP_TIMEOUT_MS)
  window.location.href = WECHAT_URL
}

export function openSms(context: ShareContext, body: string): void {
  window.location.href = smsHref(context.platform, body)
}

/** Opens the system share sheet; a person closing it counts as cancelled, not failed. */
export async function shareText(text: string): Promise<'shared' | 'cancelled' | 'failed'> {
  try {
    await navigator.share({ text })
    return 'shared'
  } catch (error) {
    return error instanceof DOMException && error.name === 'AbortError' ? 'cancelled' : 'failed'
  }
}

/** Whether this browser can hand a file to another app through the system share sheet. */
export function canShareFile(file: File): boolean {
  try {
    return currentShareContext().canShare && !!navigator.canShare?.({ files: [file] })
  } catch {
    return false
  }
}

/**
 * Offers one file in the system share sheet, where WeChat is one of the apps. Only the file is sent:
 * WeChat drops out of the sheet when a text comes with it. `blocked` means the click that asked for it
 * is too long ago (the file was still loading), so the person has to tap once more.
 */
export async function shareFile(file: File): Promise<'shared' | 'cancelled' | 'blocked' | 'failed'> {
  try {
    await navigator.share({ files: [file] })
    return 'shared'
  } catch (error) {
    const name = error instanceof DOMException ? error.name : ''
    return name === 'AbortError' ? 'cancelled' : name === 'NotAllowedError' ? 'blocked' : 'failed'
  }
}
