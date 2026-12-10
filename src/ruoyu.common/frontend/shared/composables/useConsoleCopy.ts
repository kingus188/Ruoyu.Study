import { onBeforeUnmount, ref } from 'vue'

/** Copies a value (such as a full id) and marks it as copied for a moment. */
export function useConsoleCopy() {
  const copied = ref<string | null>(null)
  let timer: ReturnType<typeof setTimeout> | undefined

  async function copy(value: string) {
    try {
      await navigator.clipboard.writeText(value)
    } catch {
      return
    }
    copied.value = value
    clearTimeout(timer)
    timer = setTimeout(() => { copied.value = null }, 1600)
  }

  onBeforeUnmount(() => clearTimeout(timer))
  return { copied, copy }
}

/** A stable avatar colour (tone-0 … tone-4) for a name or id. */
export function avatarTone(key: string): string {
  let sum = 0
  for (const char of key) sum = (sum + char.charCodeAt(0)) % 997
  return `tone-${sum % 5}`
}
