import { onBeforeUnmount, ref } from 'vue'
import { copyText } from '@shared/utils/shareActions'

/**
 * Copies a value (such as a full id) and marks it as copied, or as failed when the
 * browser refuses to copy, for a moment.
 */
export function useConsoleCopy() {
  const copied = ref<string | null>(null)
  const failed = ref<string | null>(null)
  let timer: ReturnType<typeof setTimeout> | undefined

  async function copy(value: string) {
    const ok = await copyText(value)
    copied.value = ok ? value : null
    failed.value = ok ? null : value
    clearTimeout(timer)
    timer = setTimeout(() => { copied.value = null; failed.value = null }, ok ? 1600 : 2400)
  }

  onBeforeUnmount(() => clearTimeout(timer))
  return { copied, failed, copy }
}

/** True while the reader has text selected, so a row click that ends a selection does not open the row. */
export function hasTextSelection(): boolean {
  return Boolean(window.getSelection()?.toString())
}

/** A stable avatar colour (tone-0 … tone-4) for a name or id. */
export function avatarTone(key: string): string {
  let sum = 0
  for (const char of key) sum = (sum + char.charCodeAt(0)) % 997
  return `tone-${sum % 5}`
}
