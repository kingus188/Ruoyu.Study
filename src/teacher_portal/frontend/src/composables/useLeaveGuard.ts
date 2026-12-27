import { onBeforeUnmount, watch, type Ref } from 'vue'

/** While something typed or drawn is not saved, leaving or reloading the page asks first, in the browser's own words. */
export function useLeaveGuard(unsaved: Ref<boolean>) {
  const hold = (event: BeforeUnloadEvent) => event.preventDefault()
  watch(unsaved, value => window[value ? 'addEventListener' : 'removeEventListener']('beforeunload', hold as EventListener), { immediate: true })
  onBeforeUnmount(() => window.removeEventListener('beforeunload', hold))
}
