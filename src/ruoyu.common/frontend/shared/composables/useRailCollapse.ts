import { ref, type Ref } from 'vue'

/** Browser-local preference: both portals share it, since a reader wants the same rail width everywhere. */
export const RAIL_COLLAPSED_KEY = 'portalRailCollapsed'

function storage(): Storage | null {
  try {
    return typeof localStorage === 'undefined' ? null : localStorage
  } catch {
    return null
  }
}

/**
 * Whether the desktop navigation rail shows only icons. Starts expanded; the choice is remembered in
 * this browser. Storage that is missing or blocked (private mode, tests) only loses the memory.
 */
export function useRailCollapse(): { collapsed: Ref<boolean>, toggle: () => void } {
  let initial = false
  try { initial = storage()?.getItem(RAIL_COLLAPSED_KEY) === '1' } catch { /* keep the default */ }
  const collapsed = ref(initial)
  const toggle = () => {
    collapsed.value = !collapsed.value
    try {
      if (collapsed.value) storage()?.setItem(RAIL_COLLAPSED_KEY, '1')
      else storage()?.removeItem(RAIL_COLLAPSED_KEY)
    } catch { /* the rail still toggles for this page */ }
  }
  return { collapsed, toggle }
}
