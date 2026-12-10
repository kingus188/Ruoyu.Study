// Network reads, UTF-8 characters and SSE event boundaries are independent.
// Upper bound on the characters buffered for one streamed event.
const MAX_EVENT_CHARS = 8 * 1024 * 1024
export function createTutorSseDecoder(receive: (event: string, data: string) => void) {
  let line = '', event = 'message', data: string[] = [], skipLf = false, first = true, size = 0
  function endLine() {
    if (!line) {
      if (data.length) receive(event, data.join('\n'))
      event = 'message'; data = []; size = 0
    } else if (!line.startsWith(':')) {
      const colon = line.indexOf(':'), field = colon < 0 ? line : line.slice(0, colon)
      let value = colon < 0 ? '' : line.slice(colon + 1)
      if (value.startsWith(' ')) value = value.slice(1)
      if (field === 'event') event = value
      if (field === 'data') data.push(value)
    }
    line = ''
  }
  return {
    push(text: string) {
      if (first && text.length) { first = false; if (text.startsWith('\uFEFF')) text = text.slice(1) }
      for (const character of text) {
        if (skipLf) { skipLf = false; if (character === '\n') continue }
        if (character === '\r' || character === '\n') { endLine(); skipLf = character === '\r' }
        else {
          if (++size > MAX_EVENT_CHARS) throw new Error('答疑事件超过大小限制。')
          line += character
        }
      }
    },
  }
}
