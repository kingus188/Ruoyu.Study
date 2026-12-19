/**
 * Portal skins: three visual schemes for the same pages.
 *
 * - 纸墨 (`paper`, the default): the Ink & Paper look — warm paper, serif headings,
 *   hairline rules and a wide dark ink navigation rail.
 * - 日知 (`rizhi`): the 青绿山水 workspace from the Rizhi prototype — rice-paper white,
 *   mineral blue and green with a cinnabar seal, a narrow icon rail and, on wide
 *   desktops, a third column of context beside the page. Key pages (daily study, the
 *   teacher's class overview) add landscape heroes and that context column.
 * - 明窗 (`mingchuang`): the clean indigo workspace from the K3 prototype (明窗净几) —
 *   a cool grey canvas, white cards, sans-serif type throughout, a white sidebar with
 *   the page title in the top bar, segmented tabs, card grids for homework and, on
 *   phones, four bottom tabs with 我的 reached from the account button.
 *
 * A skin changes tokens (colour, type, radius, shadow) in `@shared/styles/ink-paper.css`
 * and each portal's role tint, plus skin-scoped rules in the shells and a few pages.
 * The pages read the same data and offer the same actions under every skin. Light and
 * dark are left to the browser and operating system: no skin is a dark mode.
 *
 * The choice is a browser-local preference: it lives in `localStorage` under
 * `SKIN_STORAGE_KEY`, shared by both portals and their consoles on the same origin.
 * No server, account or database stores it, so another browser or device starts
 * from the default 纸墨 skin.
 *
 * Each HTML entry repeats `skinBootScript` inline in its <head>, so the stored skin
 * applies before the first paint instead of flashing the paper skin.
 */

export type Skin = 'paper' | 'rizhi' | 'mingchuang'

export const SKIN_STORAGE_KEY = 'portalSkin'
export const DEFAULT_SKIN: Skin = 'paper'

/** The browser chrome colour (`<meta name="theme-color">`) of each skin: its page background. */
export const SKIN_THEME_COLORS: Readonly<Record<Skin, string>> = Object.freeze({
  paper: '#f3efe6',
  rizhi: '#f6f4ee',
  mingchuang: '#f3f4f9',
})

export interface SkinOption {
  value: Skin
  label: string
  hint: string
}

export const SKIN_OPTIONS: readonly SkinOption[] = Object.freeze([
  { value: 'paper', label: '纸墨', hint: '书卷雅致' },
  { value: 'rizhi', label: '日知', hint: '青绿山水' },
  { value: 'mingchuang', label: '明窗', hint: '简洁靛蓝' },
])

type SkinStorage = Pick<Storage, 'getItem' | 'setItem' | 'removeItem'>

/** Anything that is not a known skin (missing, retired such as `sky`, or hand-edited) means the default. */
export function normalizeSkin(value: unknown): Skin {
  return value === 'rizhi' || value === 'mingchuang' ? value : DEFAULT_SKIN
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

/** The paper skin is the bare document; any other skin is `<html data-skin="<skin>">`. */
export function applySkin(doc: SkinDocument | null | undefined, skin: Skin): void {
  // A document without a root (server rendering, minimal test doubles) has nothing to mark.
  const root = doc?.documentElement
  if (!doc || !root) return
  if (skin === DEFAULT_SKIN) root.removeAttribute('data-skin')
  else root.setAttribute('data-skin', skin)
  doc.querySelector?.('meta[name="theme-color"]')?.setAttribute('content', SKIN_THEME_COLORS[skin])
}

/**
 * The inline <head> script of every portal and console entry. It runs before the
 * stylesheets paint and must stay self-contained ES5: Vite copies it verbatim.
 * `tests/frontend/portal-skin.test.cjs` checks each HTML entry carries exactly this text.
 */
export const skinBootScript = "(function(){try{var s=localStorage.getItem('portalSkin'),c=s==='rizhi'?'#f6f4ee':s==='mingchuang'?'#f3f4f9':'';if(c){document.documentElement.setAttribute('data-skin',s);var m=document.querySelector('meta[name=\"theme-color\"]');if(m)m.setAttribute('content',c)}}catch(e){}})()"
