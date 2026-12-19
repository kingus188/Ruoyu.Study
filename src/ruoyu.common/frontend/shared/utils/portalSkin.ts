/**
 * Portal skins: two visual schemes for the same pages.
 *
 * - 纸墨 (`paper`, the default): the Ink & Paper look — warm paper, serif headings,
 *   hairline rules and a dark ink navigation rail.
 * - 晴空 (`sky`): a bright, modern look — cool white surfaces, sans-serif headings,
 *   rounder floating cards with soft shadows, saturated role colours and a light rail.
 *
 * A skin changes tokens (colour, type, radius, shadow) in `@shared/styles/ink-paper.css`
 * and each portal's role tint, plus a few skin-scoped rules in the shells; markup and
 * behaviour stay the same. Light and dark are left to the browser and operating system:
 * neither skin is a dark mode.
 *
 * The choice is a browser-local preference: it lives in `localStorage` under
 * `SKIN_STORAGE_KEY`, shared by both portals and their consoles on the same origin.
 * No server, account or database stores it, so another browser or device starts
 * from the default 纸墨 skin.
 *
 * Each HTML entry repeats `skinBootScript` inline in its <head>, so the stored skin
 * applies before the first paint instead of flashing the paper skin.
 */

export type Skin = 'paper' | 'sky'

export const SKIN_STORAGE_KEY = 'portalSkin'
export const DEFAULT_SKIN: Skin = 'paper'

/** The browser chrome colour (`<meta name="theme-color">`) of each skin: its page background. */
export const SKIN_THEME_COLORS: Readonly<Record<Skin, string>> = Object.freeze({
  paper: '#f3efe6',
  sky: '#f4f6fb',
})

export interface SkinOption {
  value: Skin
  label: string
  hint: string
}

export const SKIN_OPTIONS: readonly SkinOption[] = Object.freeze([
  { value: 'paper', label: '纸墨', hint: '书卷雅致' },
  { value: 'sky', label: '晴空', hint: '明亮清爽' },
])

type SkinStorage = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>

/** Anything that is not a known skin (missing, retired or hand-edited) means the default. */
export function normalizeSkin(value: unknown): Skin {
  return value === 'sky' ? 'sky' : DEFAULT_SKIN
}

/** Storage that is missing or blocked (private mode, tests) reads as the default. */
export function readSkin(storage: SkinStorage | null | undefined): Skin {
  try {
    return normalizeSkin(storage?.getItem(SKIN_STORAGE_KEY))
  } catch {
    return DEFAULT_SKIN
  }
}

/** The default is stored as no entry at all. Returns false when the browser refused to store it. */
export function writeSkin(storage: SkinStorage | null | undefined, skin: Skin): boolean {
  if (!storage) return false
  try {
    if (skin === DEFAULT_SKIN) storage.removeItem(SKIN_STORAGE_KEY)
    else storage.setItem(SKIN_STORAGE_KEY, skin)
    return true
  } catch {
    return false
  }
}

interface SkinDocument {
  documentElement: { setAttribute(name: string, value: string): void, removeAttribute(name: string): void }
  querySelector(selector: string): { setAttribute(name: string, value: string): void } | null
}

/** The paper skin is the bare document; the sky skin is `<html data-skin="sky">`. */
export function applySkin(doc: SkinDocument | null | undefined, skin: Skin): void {
  if (!doc) return
  const root = doc.documentElement
  if (skin === 'sky') root.setAttribute('data-skin', 'sky')
  else root.removeAttribute('data-skin')
  doc.querySelector('meta[name="theme-color"]')?.setAttribute('content', SKIN_THEME_COLORS[skin])
}

/**
 * The inline <head> script of every portal and console entry. It runs before the
 * stylesheets paint and must stay self-contained ES5: Vite copies it verbatim.
 * `tests/frontend/portal-skin.test.cjs` checks each HTML entry carries exactly this text.
 */
export const skinBootScript = "(function(){try{if(localStorage.getItem('portalSkin')==='sky'){document.documentElement.setAttribute('data-skin','sky');var m=document.querySelector('meta[name=\"theme-color\"]');if(m)m.setAttribute('content','#f4f6fb')}}catch(e){}})()"
