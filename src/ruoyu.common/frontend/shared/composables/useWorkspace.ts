import { computed, ref, shallowRef, type Component } from 'vue'

export type WorkspaceState = 'loading' | 'ready' | 'failed'

/**
 * Loads a Portal's signed-in components as one chunk, so the sign-in page does not wait for them.
 * Render the parts only while `state` is `ready`; `WorkspaceStatus.vue` covers the other states.
 */
export function useWorkspace<M>(load: () => Promise<M>) {
  const state = ref<WorkspaceState>('loading')
  const loaded = shallowRef<M>()
  let pending: Promise<boolean> | undefined

  /**
   * Loads the chunk once and tells whether it is there. A failure lasts until the page is reloaded: the build's
   * preload helper never asks for a failed stylesheet again, so a second try would open the pages unstyled.
   */
  function start(): Promise<boolean> {
    if (!pending) {
      pending = load().then(module => {
        loaded.value = module
        state.value = 'ready'
        return true
      }, () => {
        state.value = 'failed'
        return false
      })
    }
    return pending
  }

  /** Fetches the chunk behind the sign-in page once that page has finished loading. */
  function startWhenIdle() {
    const idle = () => {
      if ('requestIdleCallback' in window) window.requestIdleCallback(() => { void start() }, { timeout: 3000 })
      else setTimeout(start, 500)
    }
    if (document.readyState === 'complete') idle()
    else window.addEventListener('load', idle, { once: true })
  }

  /**
   * One component of the chunk, for use as a template tag. It is a ref that the template unwraps, not an
   * async component: those render a tick late, and callers reach a page's ref right after `nextTick`.
   */
  function part<T extends Component>(pick: (module: M) => T): T {
    return computed(() => loaded.value && pick(loaded.value)) as unknown as T
  }

  return { state, start, startWhenIdle, part }
}
