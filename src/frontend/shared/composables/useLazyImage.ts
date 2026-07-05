import { ref, onMounted, onUnmounted, type Ref } from 'vue'

export interface LazyImageOptions {
  /** rootMargin passed to IntersectionObserver (default '200px' to pre-load before entering viewport) */
  rootMargin?: string
  /** threshold passed to IntersectionObserver (default 0.01) */
  threshold?: number
}

/**
 * Lazy image loader based on IntersectionObserver.
 *
 * Behavior:
 * - When the bound element enters the viewport (with rootMargin pre-fetch), `shouldLoad` becomes true
 *   and the caller can set the img `src`. `loading` stays true until `onLoad`/`onError` is called.
 * - On load/error, `loading` becomes false and `loaded`/`errored` reflects the final state.
 * - If IntersectionObserver is unavailable (SSR or old browsers), `shouldLoad` is set to true
 *   immediately as a fallback so images still display.
 *
 * Usage in a component:
 * ```vue
 * <template>
 *   <div class="card-image" ref="containerRef">
 *     <div v-if="state.loading" class="img-loading"></div>
 *     <img v-if="state.shouldLoad" :src="src" @load="onLoad" @error="onError" />
 *   </div>
 * </template>
 *
 * <script setup lang="ts">
 * import { useLazyImage } from '@shared/composables/useLazyImage'
 * const containerRef = ref<HTMLElement | null>(null)
 * const { state, onLoad, onError } = useLazyImage(containerRef)
 * </script>
 * ```
 */
export function useLazyImage(
  containerRef: Ref<HTMLElement | null>,
  options: LazyImageOptions = {},
) {
  const rootMargin = options.rootMargin ?? '200px'
  const threshold = options.threshold ?? 0.01

  const shouldLoad = ref(false)
  const loading = ref(false)
  const loaded = ref(false)
  const errored = ref(false)

  let observer: IntersectionObserver | null = null

  const start = () => {
    const el = containerRef.value
    if (!el) return

    // Fallback: no IntersectionObserver support → load immediately.
    if (typeof IntersectionObserver === 'undefined') {
      shouldLoad.value = true
      loading.value = true
      return
    }

    observer = new IntersectionObserver(
      (entries) => {
        for (const entry of entries) {
          if (entry.isIntersecting) {
            shouldLoad.value = true
            loading.value = true
            // Once triggered, no need to keep observing.
            observer?.disconnect()
            observer = null
            break
          }
        }
      },
      { rootMargin, threshold },
    )
    observer.observe(el)
  }

  const onLoad = () => {
    loading.value = false
    loaded.value = true
  }

  const onError = () => {
    loading.value = false
    errored.value = true
  }

  onMounted(start)

  onUnmounted(() => {
    observer?.disconnect()
    observer = null
  })

  return {
    state: { shouldLoad, loading, loaded, errored },
    onLoad,
    onError,
  }
}
