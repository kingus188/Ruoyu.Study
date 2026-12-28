import type { Directive } from 'vue'

export type ImageState = 'loading' | 'loaded' | 'failed'

/**
 * Marks the tile around a server image with `data-image-state="loading|loaded|failed"`.
 * `ink-paper.css` turns that into a quiet shimmer while the file loads and a calm
 * "图片加载失败" placeholder when it can't be shown, instead of the browser's broken-image
 * icon and raw alt text. Put it on the `<img>`; the parent element is the tile.
 */
const sources = new WeakMap<HTMLImageElement, string>()

function setState(img: HTMLImageElement, state: ImageState) {
  const tile = img.parentElement
  if (tile && tile.dataset.imageState !== state) tile.dataset.imageState = state
}

function sync(img: HTMLImageElement) {
  const src = img.getAttribute('src') || ''
  if (sources.get(img) === src) return
  sources.set(img, src)
  if (!src) setState(img, 'loading')
  // A cached image can finish before the listeners run; a finished image without pixels failed.
  else if (img.complete) setState(img, img.naturalWidth > 0 ? 'loaded' : 'failed')
  else setState(img, 'loading')
}

const onLoad = (event: Event) => setState(event.currentTarget as HTMLImageElement, 'loaded')
const onError = (event: Event) => {
  const img = event.currentTarget as HTMLImageElement
  if (img.getAttribute('src')) setState(img, 'failed')
}

/** Asks once more for every tile on the page that failed, for example after its picture did load in the viewer. */
export function retryFailedImages() {
  for (const img of document.querySelectorAll<HTMLImageElement>('[data-image-state="failed"] > img[src]')) {
    if (!sources.has(img)) continue
    setState(img, 'loading')
    img.src = img.getAttribute('src')!
  }
}

export const vImageState: Directive<HTMLImageElement> = {
  created(img) {
    img.addEventListener('load', onLoad)
    img.addEventListener('error', onError)
  },
  mounted: sync,
  updated: sync,
  beforeUnmount(img) {
    img.removeEventListener('load', onLoad)
    img.removeEventListener('error', onError)
    sources.delete(img)
  },
}
