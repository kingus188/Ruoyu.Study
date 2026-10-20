import { onScopeDispose, ref, type Ref } from 'vue'

/** Desktop layout breakpoint shared with PortalShell's rail layout. */
export const DESKTOP_QUERY = '(min-width: 1024px)'

/**
 * Reactive `matchMedia` result, released with the calling component's scope.
 * Without `matchMedia` (server rendering, Node tests) it reports `false`, the mobile layout.
 */
export function useMediaQuery(query: string): Ref<boolean> {
  const list = typeof window !== 'undefined' && typeof window.matchMedia === 'function' ? window.matchMedia(query) : null
  const matches = ref(list?.matches ?? false)
  if (!list) return matches
  const update = (event: MediaQueryListEvent) => { matches.value = event.matches }
  list.addEventListener('change', update)
  onScopeDispose(() => list.removeEventListener('change', update))
  return matches
}
