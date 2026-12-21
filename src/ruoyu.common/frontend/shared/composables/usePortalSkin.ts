import { readonly, ref, type Ref } from 'vue'
import {
  DEFAULT_SKIN,
  SKIN_STORAGE_KEY,
  applySkin,
  normalizeSkin,
  readSkin,
  writeSkin,
  type Skin,
} from '../utils/portalSkin'

function storage(): Storage | null {
  try {
    return typeof localStorage === 'undefined' ? null : localStorage
  } catch {
    return null
  }
}

const skin = ref<Skin>(DEFAULT_SKIN)
let started = false

function start() {
  if (started) return
  started = true
  skin.value = readSkin(storage())
  // Another tab of either portal changed the skin: follow it here too.
  if (typeof window !== 'undefined') {
    window.addEventListener('storage', event => {
      if (event.key !== SKIN_STORAGE_KEY && event.key !== null) return
      skin.value = normalizeSkin(event.newValue)
      apply()
    })
  }
  apply()
}

function apply() {
  applySkin(typeof document === 'undefined' ? null : document, skin.value)
}

/**
 * The page skin, shared by every component of the page: one value, one listener for
 * the page's lifetime. Choosing a skin applies it at once and remembers it in this
 * browser only; if the browser refuses to store it, it still applies to this page.
 */
export function usePortalSkin(): {
  skin: Readonly<Ref<Skin>>
  setSkin: (next: Skin) => void
} {
  start()
  const setSkin = (next: Skin) => {
    skin.value = normalizeSkin(next)
    writeSkin(storage(), skin.value)
    apply()
  }
  return { skin: readonly(skin), setSkin }
}
