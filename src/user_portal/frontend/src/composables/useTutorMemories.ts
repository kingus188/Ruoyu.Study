import { computed, onScopeDispose, ref, watch, type Ref } from 'vue'

export interface TutorMemory {
  id: string; content: string; kind: 'fact' | 'inference'; provenance: 'conversation' | 'user-correction'
  sourceConversationId: string | null; sourcePosition: number | null; sourceQuote: string | null
  version: number; updatedAt: string
}
type ApiFetch = (url: string, options?: RequestInit) => Promise<Response>
const uuid = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i
function readMemory(value: unknown): TutorMemory {
  if (!value || typeof value !== 'object') throw new Error('辅导记忆暂时无法读取。')
  const item = value as TutorMemory
  if (typeof item.id !== 'string' || !uuid.test(item.id) || typeof item.content !== 'string' || !item.content.trim() || [...item.content].length > 400
    || !['fact', 'inference'].includes(item.kind) || !['conversation', 'user-correction'].includes(item.provenance)
    || !Number.isInteger(item.version) || item.version < 1 || typeof item.updatedAt !== 'string' || !Number.isFinite(Date.parse(item.updatedAt))
    || (item.provenance === 'conversation' && (typeof item.sourceConversationId !== 'string' || !uuid.test(item.sourceConversationId)
      || !Number.isInteger(item.sourcePosition) || item.sourcePosition! < 0 || typeof item.sourceQuote !== 'string' || !item.sourceQuote || [...item.sourceQuote].length > 200)))
    throw new Error('辅导记忆暂时无法读取。')
  return { id: item.id, content: item.content, kind: item.kind, provenance: item.provenance, version: item.version, updatedAt: item.updatedAt,
    sourceConversationId: item.provenance === 'conversation' ? item.sourceConversationId : null,
    sourcePosition: item.provenance === 'conversation' ? item.sourcePosition : null, sourceQuote: item.provenance === 'conversation' ? item.sourceQuote : null }
}

export function useTutorMemories(sessionKey: Ref<string | null>, studentId: Ref<string | null>, apiFetch: ApiFetch) {
  const items = ref<TutorMemory[]>([]), busy = ref(false), error = ref(''), loaded = ref(false)
  let active: AbortController | undefined, generation = 0, disposed = false
  const available = computed(() => !!sessionKey.value && !!studentId.value && !disposed)
  function reset() { generation++; active?.abort(); active = undefined; items.value = []; error.value = ''; loaded.value = false; busy.value = false }
  async function execute(method: 'GET' | 'PUT' | 'DELETE', item?: TutorMemory, edit?: { content: string; kind: TutorMemory['kind'] }) {
    if (!available.value || busy.value) return false
    if (edit && (!edit.content.trim() || [...edit.content.trim()].length > 400 || !['fact', 'inference'].includes(edit.kind))) {
      error.value = '记忆内容须为 1–400 个字符，请选择事实或推断。'; return false
    }
    const own = new AbortController(), scope = generation
    const current = () => active === own && scope === generation && !disposed && !own.signal.aborted
    active = own; busy.value = true; error.value = ''
    try {
      const response = await apiFetch(`/api/ai-tutor/tutoring/memories${item ? '/' + item.id : ''}?studentId=${encodeURIComponent(studentId.value!)}`, {
        method, signal: own.signal, headers: { Accept: 'application/json', ...(item ? { 'Content-Type': 'application/json' } : {}) },
        ...(item ? { body: JSON.stringify({ version: item.version, ...(edit ? { content: edit.content.trim(), kind: edit.kind } : {}) }) } : {}),
      })
      if (!current()) return false
      if (!response.ok) throw new Error(response.status === 409 ? '记忆已被更正，请刷新后再操作。'
        : response.status === 404 ? '这条记忆已不存在，请刷新。' : response.status === 401 ? '登录已过期，请重新登录。'
          : response.status === 403 ? '无法访问该学生的记忆。' : '辅导记忆操作失败，请稍后重试。')
      if (!/^application\/json(?:\s*;|$)/i.test(response.headers.get('Content-Type') || '')) throw new Error('辅导记忆暂时无法读取。')
      const data = await response.json()
      if (!current()) return false
      if (method === 'GET') {
        if (!Array.isArray(data) || data.length > 50) throw new Error('辅导记忆暂时无法读取。')
        items.value = data.map(readMemory); loaded.value = true
      } else if (method === 'PUT') {
        const saved = readMemory(data)
        if (saved.id !== item!.id) throw new Error('辅导记忆暂时无法读取。')
        items.value = items.value.map(value => value.id === saved.id ? saved : value)
      } else {
        if (data?.ok !== true) throw new Error('辅导记忆暂时无法读取。')
        items.value = items.value.filter(value => value.id !== item!.id)
      }
      return true
    } catch (failure) { if (current()) error.value = failure instanceof Error ? failure.message : '辅导记忆操作失败。'; return false }
    finally { if (current()) { active = undefined; busy.value = false } }
  }
  watch([sessionKey, studentId], reset, { flush: 'sync' })
  onScopeDispose(() => { reset(); disposed = true })
  return { items, busy, error, loaded, refresh: () => execute('GET'),
    save: (item: TutorMemory, content: string, kind: TutorMemory['kind']) => execute('PUT', item, { content, kind }),
    remove: (item: TutorMemory) => execute('DELETE', item) }
}
