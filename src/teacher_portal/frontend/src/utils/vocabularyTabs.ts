/** Both tab rows in the student's drawer use automatic keyboard activation. */
export function navigateVocabularyTabs(event: KeyboardEvent) {
  if (event.ctrlKey || event.altKey || event.metaKey || !(event.currentTarget instanceof HTMLElement)) return
  const tabs = Array.from(event.currentTarget.querySelectorAll<HTMLButtonElement>('button:enabled'))
  const current = tabs.findIndex(tab => tab === event.target)
  if (current < 0) return
  const next = { ArrowLeft: current - 1, ArrowRight: current + 1, Home: 0, End: tabs.length - 1 }[event.key]
  if (typeof next !== 'number') return
  event.preventDefault()
  const tab = tabs[(next + tabs.length) % tabs.length]!
  tab.focus({ preventScroll: true })
  tab.click()
}

export function firstVisibleWord(list: Element, body: Element) {
  const viewport = body.getBoundingClientRect()
  const top = body.querySelector('.status-tabs')?.getBoundingClientRect().bottom ?? viewport.top
  for (const row of list.querySelectorAll('summary')) {
    const rect = row.getBoundingClientRect()
    if (rect.top >= viewport.bottom) break
    if (rect.top >= top) return row
    // An expanded record can fill a short screen with its heading above it.
    const record = row.closest('details[open]')
    if (record && record.getBoundingClientRect().bottom > top) return row
  }
}
