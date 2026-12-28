<template>
  <component :is="dedicated ? 'div' : 'details'" class="grants" :class="dedicated ? 'is-dedicated' : 'ip-panel'" @toggle="open">
    <summary v-if="!dedicated" class="grants-summary">
      <span class="tile" aria-hidden="true">
        <svg viewBox="0 0 24 24"><path d="M12 3.5 13.9 10 20.5 12 13.9 14 12 20.5 10.1 14 3.5 12 10.1 10zM19 3v4M17 5h4"/></svg>
      </span>
      <span class="grants-title"><b>智能助手授权 · MCP</b><small>管理助手可访问的学生和操作</small></span>
      <span class="ip-chevron" aria-hidden="true"></span>
    </summary>

    <div class="layout">
      <div class="card consent-card" :aria-busy="phase === 'loading'">
        <div v-if="phase === 'loading'" class="skeleton" role="status">
          <span class="sr-only">正在加载授权信息…</span>
          <i v-for="n in 5" :key="n" aria-hidden="true"></i>
        </div>

        <div v-else-if="approved" class="done">
          <span class="done-mark" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M19 7 10 16.5 5 12"/></svg></span>
          <h2 ref="doneHeading" tabindex="-1">已授权，请回到助手完成连接</h2>
          <p>助手会自动继续。配对码到期前没有连上的话，需要重新配对。</p>
          <dl>
            <div><dt>学生</dt><dd>{{ approved.name }}</dd></div>
            <div><dt>配对码尾号</dt><dd class="mono">{{ approved.suffix }}</dd></div>
            <div><dt>允许操作</dt><dd>{{ describe(approved.tools) }}</dd></div>
          </dl>
          <button type="button" class="btn btn-quiet" @click="startAnother">再授权一个助手</button>
        </div>

        <div v-else-if="blocked" class="blocked" :role="blocked.alert ? 'alert' : 'status'">
          <span class="blocked-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><circle cx="12" cy="12" r="9"/><path d="M12 7.5v5M12 16h.01"/></svg></span>
          <h2>{{ blocked.title }}</h2>
          <p>{{ blocked.text }}</p>
          <button v-if="blocked.retry" type="button" class="btn btn-quiet" :disabled="busy" @click="refresh()">{{ blocked.retry }}</button>
        </div>

        <form v-else novalidate @submit.prevent="approve">
          <p v-if="replacing" class="notice" role="status">
            <span>重新连接尾号 {{ replacing.deviceSuffix }} 的助手。请填写新配对码，学生和权限保持不变。新设备连接后，旧令牌立即失效。</span>
            <button type="button" class="text-btn" :disabled="busy" @click="cancelReplacement">取消重新连接</button>
          </p>
          <section class="step">
            <header>
              <span class="step-no" aria-hidden="true">01</span>
              <h2><label :for="ids.code">输入配对码</label></h2>
              <span class="step-aside" :class="{ complete: codeReady && !codeError }">
                <svg v-if="codeReady && !codeError" viewBox="0 0 24 24" aria-hidden="true"><path d="M19 7 10 16.5 5 12"/></svg>{{ code.length }} / {{ PAIRING_CODE_LENGTH }}
              </span>
            </header>
            <McpCodeInput :id="ids.code" ref="codeField" v-model="code" :invalid="!!codeError" :describedby="ids.hint" @rejected="unreadable = $event" />
            <p :id="ids.hint" class="hint" :class="{ bad: codeError }" :role="codeError ? 'alert' : undefined">
              <span>{{ codeError || (unreadable ? '配对码只有数字和字母 A–F，其他字符已略过。' : '只输入你自己发起配对时得到的码，5 分钟内有效。') }}</span>
              <a href="/mcp/setup.html" target="_blank" rel="noopener">如何获取配对码</a>
            </p>
          </section>

          <fieldset class="step" :disabled="!!replacing">
            <legend class="sr-only">选择学生</legend>
            <header aria-hidden="true"><span class="step-no">02</span><h2>选择学生</h2><span class="step-aside">每次授权一位</span></header>
            <div class="students">
              <label v-for="s in students" :key="s.id" class="student" :class="{ on: s.id === student, only: students.length === 1 }">
                <input v-if="students.length > 1" v-model="student" type="radio" class="sr-only" :name="ids.student" :value="s.id" />
                <span class="avatar" aria-hidden="true">{{ nameInitial(s.name, '学') }}</span>
                <span class="student-text"><b>{{ s.name }}</b><small v-if="s.gradeName || s.grade">{{ s.gradeName || s.grade }}</small></span>
                <span class="radio" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M19 7 10 16.5 5 12"/></svg></span>
              </label>
            </div>
          </fieldset>

          <fieldset class="step" :disabled="!!replacing">
            <legend class="sr-only">允许查看的内容</legend>
            <header>
              <span class="step-no" aria-hidden="true">03</span><h2 aria-hidden="true">允许查看的内容</h2>
              <button v-if="mistakes.length" type="button" class="text-btn" @click="toggleReads">{{ allTools ? '只留统计' : '允许全部错题' }}</button>
            </header>
            <div v-if="mistakes.length" class="scopes">
              <label v-for="tool in mistakes" :key="tool" class="scope" :class="{ on: tools.includes(tool) }">
                <svg class="scope-icon" viewBox="0 0 24 24" aria-hidden="true"><path :d="SCOPES[tool].icon"/></svg>
                <span><b>{{ SCOPES[tool].label }}</b><small :id="`${ids.scope}-${tool}`">{{ SCOPES[tool].detail }}</small></span>
                <input v-model="tools" type="checkbox" :value="tool" :aria-label="SCOPES[tool].label" :aria-describedby="`${ids.scope}-${tool}`" />
              </label>
            </div>
            <p v-if="needsList" class="hint advice" role="status">
              <span>助手要先看到错题列表，才能打开具体的题目。</span>
              <button type="button" class="text-btn" @click="tools.push('list_mistakes')">一并允许列表</button>
            </p>
            <details v-for="group in groups" :key="group.name" class="query-group">
              <summary>{{ group.name }} · 已选 {{ group.selected }} / {{ group.items.length }}</summary>
              <div class="scopes">
                <label class="scope">
                  <b>允许全部{{ group.name }}查询</b>
                  <input type="checkbox" :checked="group.selected === group.items.length"
                    :indeterminate="group.selected > 0 && group.selected < group.items.length"
                    @change="toggleGroup(group.items, ($event.target as HTMLInputElement).checked)" />
                </label>
                <label v-for="item in group.items" :key="item.name" class="scope" :class="{ on: tools.includes(item.name) }">
                  <span>{{ item.label }}</span>
                  <input v-model="tools" type="checkbox" :value="item.name" />
                </label>
              </div>
            </details>
          </fieldset>

          <fieldset v-if="examOperations.length" class="step" :disabled="!!replacing || !chosen">
            <legend class="sr-only">试卷操作</legend>
            <header><span class="step-no" aria-hidden="true">04</span><h2>试卷操作</h2></header>
            <p class="hint">仅限所选学生和当前任教学科。标有“写入”的操作会修改数据或生成文件，请逐项确认。</p>
            <div class="scopes">
              <label v-for="op in examOperations" :key="op.name" class="scope" :class="{ on: tools.includes(op.name) }">
                <span aria-hidden="true" class="effect" :class="{ write: op.writes }">{{ op.writes ? '写入' : '读取' }}</span>
                <span><b>{{ op.label }}</b></span>
                <input v-model="tools" type="checkbox" :value="op.name" :aria-label="op.label" />
              </label>
            </div>
          </fieldset>
          <footer class="submit" :class="{ sticky: dedicated && !missing && tools.length <= 5 }">
            <p v-if="submitError" class="submit-note bad" role="alert">{{ submitError }}</p>
            <p v-else class="submit-note">
              <b>{{ missing || summary }}</b>
              <small>授权永久有效，可随时在这里撤销</small>
            </p>
            <button class="btn btn-primary" :disabled="busy || !!missing" :aria-busy="approving">
              <span v-if="approving" class="global-spinner" aria-hidden="true"></span>{{ approving ? '正在授权…' : replacing ? '确认重新连接' : '确认永久授权' }}
            </button>
          </footer>
        </form>
      </div>

      <aside v-if="phase !== 'failed'" class="card connected" :aria-labelledby="ids.list">
        <h2 :id="ids.list" ref="listHeading" tabindex="-1">已授权的助手<span v-if="grants.length" class="count">{{ grants.length }}</span></h2>
        <p v-if="notice" class="notice" :class="{ bad: notice.bad }" :role="notice.bad ? 'alert' : 'status'">
          <span>{{ notice.text }}</span>
          <button v-if="notice.retry" type="button" class="text-btn" :disabled="busy" @click="refresh()">重试</button>
        </p>
        <TransitionGroup v-if="grants.length" tag="ul" name="grant">
          <li v-for="grant in grants" :key="grant.id" :class="{ fresh: grant.id === approved?.id }">
            <div class="grant-head">
              <span class="avatar" aria-hidden="true">{{ nameInitial(nameOf(grant), '学') }}</span>
              <span class="grant-name"><b>{{ nameOf(grant) }}</b><small>配对码尾号 <span class="mono">{{ grant.deviceSuffix }}</span></small></span>
              <button type="button" class="revoke" :disabled="busy" :aria-label="`撤销授权：${nameOf(grant)}，配对码尾号 ${grant.deviceSuffix}`" @click="revoking = grant">撤销</button>
            </div>
            <p class="grant-tools">{{ describe(grant.tools) }}</p>
            <button v-if="grant.pending === false && !blocked && students.some(s => s.id === grant.studentId)"
              type="button" class="text-btn" :disabled="busy" @click="replace(grant)">重新连接</button>
          </li>
        </TransitionGroup>
        <p v-else-if="phase === 'loading'" class="empty">正在加载…</p>
        <p v-else class="empty">还没有已授权的助手。</p>
      </aside>
    </div>

    <ConfirmDialog
      :visible="!!revoking"
      managed-focus
      title="撤销这个助手的授权？"
      :description="revoking ? `尾号 ${revoking.deviceSuffix} 的助手将失去这位学生的全部已授权权限。要再次使用，需要重新配对。` : ''"
      confirm-text="撤销授权"
      confirm-loading-text="正在撤销…"
      :confirm-disabled="busy"
      :cancel-disabled="busy"
      @confirm="revoking && revoke(revoking.id)"
      @cancel="revoking = null"
    />
  </component>
</template>

<script setup lang="ts">
import { computed, nextTick, onMounted, ref, useId, watch } from 'vue'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'
import { nameInitial } from '@shared/utils/nameInitial'
import McpCodeInput from './McpCodeInput.vue'
import { PAIRING_CODE_LENGTH, cleanPairingCode } from '../utils/pairingCode'

/** The portal passes whole profiles; a teacher's own lookup returns only id and name. */
interface LinkedStudent { id: string; name: string; grade?: string; gradeName?: string }

const props = defineProps<{
  /** The /mcp/authorize page: always open, without the disclosure row. */
  dedicated?: boolean
  /** Left out for a teacher without student portal access: the panel then asks for the linked learners itself. */
  students?: LinkedStudent[]
  current: string
  fetcher: (url: string, init?: RequestInit) => Promise<Response>
}>()

const SCOPES = {
  mistake_summary: { label: '错题统计', detail: '各学科、年级的错题数量', icon: 'M4 20V10m6 10V4m6 16v-7m4 7H2' },
  list_mistakes: { label: '错题列表', detail: '逐页查看已确认的错题', icon: 'M9 6h11M9 12h11M9 18h11M4.5 6h.01M4.5 12h.01M4.5 18h.01' },
  get_mistake: { label: '题目、作答和解析', detail: '单道错题的完整内容', icon: 'M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5M9 13h6M9 17h4' },
  get_mistake_image: { label: '错题原图', detail: '题目对应的照片', icon: 'M5 4.5h14A1.5 1.5 0 0 1 20.5 6v12a1.5 1.5 0 0 1-1.5 1.5H5A1.5 1.5 0 0 1 3.5 18V6A1.5 1.5 0 0 1 5 4.5zM4 17l5-5 4 4 2.5-2.5L20 18M15.5 9h.01' },
}
type Tool = string
interface ExamOption { name: string; label: string; writes: boolean }
const examOperations = ref<ExamOption[]>([])
interface Grant { id: string; studentId: string; tools: Tool[]; deviceSuffix: string; pending?: boolean }
const TOOLS = Object.keys(SCOPES) as (keyof typeof SCOPES)[]

const uid = useId()
const ids = { code: `${uid}-code`, hint: `${uid}-hint`, student: `${uid}-student`, scope: `${uid}-scope`, list: `${uid}-list` }

const phase = ref<'loading' | 'failed' | 'closed' | 'ready'>('loading')
const busy = ref(false)
const approving = ref(false)
const grants = ref<Grant[]>([])
const code = ref('')
const student = ref('')
const tools = ref<Tool[]>(['mistake_summary'])
const codeError = ref('')
const submitError = ref('')
const unreadable = ref(false)
const notice = ref<{ text: string; bad?: boolean; retry?: boolean } | null>(null)
const approved = ref<{ id?: string; name: string; suffix: string; tools: Tool[] } | null>(null)
const replacing = ref<Grant | null>(null)
const revoking = ref<Grant | null>(null)
const codeField = ref<InstanceType<typeof McpCodeInput>>()
const doneHeading = ref<HTMLElement>()
const listHeading = ref<HTMLElement>()

// Teacher-only sessions keep MCP choices out of the student workspace and its profile cache.
const linked = ref<LinkedStudent[]>([])
const lookupFailed = ref(false)
const lookedUp = ref(false)
const students = computed(() => props.students ?? linked.value)
// Follow the portal's learner, but keep one already chosen here when only the profile refreshes.
watch([() => props.current, students], ([current, choices], [previous]) => {
  const wanted = replacing.value?.studentId ?? (props.students && current !== previous ? current : student.value)
  if (choices.length === 1) student.value = choices[0]!.id
  else student.value = choices.some(s => s.id === wanted) ? wanted : ''
}, { immediate: true })
watch([code, student, tools], () => { codeError.value = ''; submitError.value = '' }, { deep: true })

const chosen = computed(() => students.value.find(s => s.id === student.value))
const codeReady = computed(() => code.value.length === PAIRING_CODE_LENGTH)
interface QueryOption { name: string; label: string; group: string; available: boolean }
const catalog = ref<QueryOption[]>()
const mistakes = computed(() => TOOLS.filter(t => !catalog.value || catalog.value.some(q => q.available && q.name === t)))
const groups = computed(() => {
  const result = new Map<string, QueryOption[]>()
  for (const item of catalog.value ?? []) {
    if (!item.available || Object.prototype.hasOwnProperty.call(SCOPES, item.name)) continue
    const items = result.get(item.group) ?? []
    items.push(item)
    result.set(item.group, items)
  }
  return Array.from(result, ([name, items]) => ({
    name, items, selected: items.filter(item => tools.value.includes(item.name)).length,
  }))
})
function toggleGroup(items: QueryOption[], checked: boolean) {
  const names = items.map(item => item.name)
  const others = tools.value.filter(t => !names.includes(t))
  tools.value = checked ? [...others, ...names] : others
}
const allTools = computed(() => mistakes.value.every(t => tools.value.includes(t)))
function toggleReads() {
  const others = tools.value.filter(t => !Object.prototype.hasOwnProperty.call(SCOPES, t))
  tools.value = [...(allTools.value ? defaultReads() : mistakes.value), ...others]
}
watch(student, () => {
  if (!replacing.value) tools.value = tools.value.filter(t => !t.startsWith('emenda_'))
})
const needsList = computed(() => !tools.value.includes('list_mistakes') && tools.value.some(t => t === 'get_mistake' || t === 'get_mistake_image'))
const missing = computed(() => !codeReady.value ? '还需输入完整的配对码'
  : !chosen.value ? '还需选择学生'
  : !tools.value.length ? '还需选择允许查看的内容' : '')

const blocked = computed(() => {
  if (phase.value === 'failed') return { title: '授权信息加载失败', text: '请检查网络后重试。', retry: '重试', alert: true }
  if (phase.value === 'closed') return { title: '暂时不能新增授权', text: '当前服务暂未开放配对。已有的授权仍可查看和撤销。' }
  if (students.value.length) return null
  if (lookupFailed.value) return { title: '暂时无法获取关联学生', text: '请重试。已有的授权仍可查看和撤销。', retry: '重试', alert: true }
  return { title: '当前账号尚未关联学生', text: '关联后即可授权。已有的授权仍可查看和撤销。', retry: '重新获取关联学生' }
})

// A grant outlives the link to its learner, and stays here to be revoked.
const nameOf = (grant: Grant) => students.value.find(s => s.id === grant.studentId)?.name || (props.students || lookedUp.value ? '已取消关联的学生' : '未知学生')
function describe(list: Tool[]) {
  const reads = TOOLS.every(t => list.includes(t)) ? ['全部错题内容（含原图）']
    : TOOLS.filter(t => list.includes(t)).map(t => SCOPES[t].label)
  const exam = list.filter(t => t.startsWith('emenda_')).map(t => examOperations.value.find(op => op.name === t)?.label ?? t)
  const queries = list.filter(t => !Object.prototype.hasOwnProperty.call(SCOPES, t) && !t.startsWith('emenda_'))
    .map(t => catalog.value?.find(item => item.name === t)?.label ?? t)
  return [...reads, ...queries, ...exam].join('、')
}
const summary = computed(() => tools.value.some(t => t.startsWith('emenda_'))
  ? `为${chosen.value?.name ?? ''}授权：${describe(tools.value)}`
  : `助手将能查看${chosen.value?.name ?? ''}的${describe(tools.value)}`)

function open(event: Event) {
  if (event.target === event.currentTarget && event.target instanceof HTMLDetailsElement && event.target.open && !busy.value) void refresh()
}
onMounted(() => { if (props.dedicated) void refresh() })

async function refresh() {
  busy.value = true
  notice.value = null
  try {
    const response = await props.fetcher('/api/mcp/grants')
    if (!response.ok) throw new Error()
    const data: { enabled: boolean; grants: Grant[]; tools?: QueryOption[]; examOperations?: ExamOption[] } = await response.json()
    catalog.value = data.tools
    examOperations.value = data.examOperations ?? []
    if (!replacing.value) {
      const allowed = tools.value.filter(t => t.startsWith('emenda_')
        ? examOperations.value.some(op => op.name === t)
        : data.tools ? data.tools.some(item => item.available && item.name === t) : Object.prototype.hasOwnProperty.call(SCOPES, t))
      if (allowed.length !== tools.value.length) tools.value = allowed
    }
    if (data.enabled && !props.students) await loadLinkedStudents()
    grants.value = data.grants
    phase.value = data.enabled ? 'ready' : 'closed'
  } catch {
    // The form stays usable after one successful load; only the list says it is out of date.
    if (phase.value === 'loading' || phase.value === 'failed') phase.value = 'failed'
    else notice.value = { text: '授权列表没有更新。', bad: true, retry: true }
  } finally {
    busy.value = false
  }
}

async function loadLinkedStudents() {
  try {
    const response = await props.fetcher('/api/mcp/students', { cache: 'no-store' })
    if (!response.ok) throw new Error()
    const choices: LinkedStudent[] = await response.json()
    if (!Array.isArray(choices) || choices.some(item => !item?.id || typeof item.name !== 'string')) throw new Error()
    linked.value = choices
    lookupFailed.value = false
    lookedUp.value = true
  } catch {
    linked.value = []
    lookupFailed.value = true
    lookedUp.value = false
  }
}

function defaultReads() {
  return mistakes.value.includes('mistake_summary') ? ['mistake_summary'] : []
}

function cancelReplacement() {
  replacing.value = null
  code.value = ''
  tools.value = defaultReads()
  submitError.value = codeError.value = ''
}

function replace(grant: Grant) {
  if (busy.value) return
  cancelReplacement()
  replacing.value = grant
  student.value = grant.studentId
  tools.value = [...grant.tools]
  startAnother()
}

async function approve() {
  if (busy.value || missing.value) return
  busy.value = approving.value = true
  codeError.value = submitError.value = ''
  const request = { replaceGrantId: replacing.value?.id, code: cleanPairingCode(code.value), studentId: student.value, tools: [...tools.value] }
  const name = chosen.value!.name
  try {
    const response = await props.fetcher('/api/mcp/approve', {
      method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(request),
    })
    if (!response.ok) {
      if (response.status === 400 || response.status === 409) {
        codeError.value = replacing.value ? '请检查新配对码和原授权是否仍然有效。' : '配对码不对、已过期或已经用过。请核对，或让助手重新生成。'
        void nextTick(() => codeField.value?.focus())
      } else if (response.status === 403) submitError.value = `当前账号不能授权${name}，请确认学生关联关系。`
      else if (response.status === 503) submitError.value = '当前服务暂未开放配对。'
      else throw new Error()
      return
    }
    const result = await response.json().catch(() => null) as { id?: string } | null
    approved.value = { id: result?.id, name, suffix: request.code.slice(-4), tools: request.tools }
    cancelReplacement()
    void nextTick(() => doneHeading.value?.focus())
    await refresh()
  } catch {
    submitError.value = '授权没有确认，请检查网络后重试。'
    // The server may have saved the grant before the reply was lost, so the list has to show it.
    await refresh()
  } finally {
    busy.value = approving.value = false
  }
}

function startAnother() {
  approved.value = null
  void nextTick(() => codeField.value?.focus())
}

async function revoke(id: string) {
  const grant = grants.value.find(g => g.id === id)
  if (!grant || busy.value) return
  busy.value = true
  notice.value = null
  let done = false
  try {
    const response = await props.fetcher('/api/mcp/grants/' + grant.id, { method: 'DELETE' })
    if (!response.ok && response.status !== 404) throw new Error()
    done = true
  } catch {
    notice.value = { text: '撤销失败，这个助手仍有原来的权限。请重试。', bad: true }
  } finally {
    busy.value = false
    revoking.value = null
  }
  if (!done) return
  grants.value = grants.value.filter(g => g.id !== grant.id)
  if (replacing.value?.id === grant.id) cancelReplacement()
  if (approved.value?.id === grant.id) approved.value = null
  // Its button is gone, so focus would otherwise fall back to the top of the page. Moving it after the
  // reload could take it from a field the user has gone on to.
  await nextTick()
  listHeading.value?.focus()
  await refresh()
  notice.value ??= { text: `已撤销尾号 ${grant.deviceSuffix} 的授权。` }
}
</script>

<style scoped>
.query-group { margin-top: 12px; }
.query-group summary { padding: 10px 0; cursor: pointer; font-weight: 600; }
.query-group .scope { display: flex; justify-content: space-between; gap: 12px; }
.effect { font-size: 12px; color: var(--ink-soft); white-space: nowrap; }
.effect.write { color: var(--color-accent-red); font-weight: 650; }
.grants { container: grants / inline-size; font-size: 14px; line-height: 1.6; }
.grants.ip-panel { overflow: clip; margin-top: 18px; border-radius: var(--radius-xl); }

svg { fill: none; stroke: currentColor; stroke-width: 1.7; stroke-linecap: round; stroke-linejoin: round; }

.sr-only {
  position: absolute;
  width: 1px;
  height: 1px;
  margin: -1px;
  overflow: hidden;
  clip-path: inset(50%);
  white-space: nowrap;
}

.mono { font-family: 'SFMono-Regular', 'Cascadia Mono', Consolas, 'Roboto Mono', Menlo, monospace; letter-spacing: 0.04em; }

/* Disclosure row in 我的 */
.grants-summary {
  display: flex;
  align-items: center;
  gap: 14px;
  padding: 16px 22px;
  border-radius: inherit;
  list-style: none;
  cursor: pointer;
}
.grants-summary:focus-visible { outline-offset: -4px; }
.grants-summary::-webkit-details-marker { display: none; }
.tile {
  display: grid;
  flex: none;
  place-items: center;
  width: 40px;
  height: 40px;
  border-radius: var(--radius-md);
  background: var(--tint-brand);
  color: var(--color-brand);
}
.tile svg { width: 20px; height: 20px; }
.grants-title { display: grid; flex: 1; min-width: 0; }
.grants-title b { font-size: 14.5px; font-weight: 600; }
.grants-title small { color: var(--color-text-tertiary); font-size: 12.5px; }
.grants-summary .ip-chevron { color: var(--color-text-tertiary); }
details[open] > .grants-summary .ip-chevron { transform: rotate(180deg); }

/* Layout: on the consent page two cards; inside 我的 one card split by a hairline. */
.layout { display: grid; gap: 18px; }
.is-dedicated .card {
  overflow: clip;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}
.card { min-width: 0; }
.grants:not(.is-dedicated) .layout { gap: 0; border-top: 1px solid var(--color-border-subtle); }
.grants:not(.is-dedicated) .connected { border-top: 1px solid var(--color-border-subtle); }

/* Steps */
.step { min-width: 0; padding: 22px 24px; border: 0; }
.step + .step { border-top: 1px solid var(--color-border-subtle); }
.step > header { display: flex; align-items: center; gap: 10px; min-height: 28px; margin-bottom: 12px; }
.step h2 { margin-right: auto; font-family: var(--font-sans); font-size: 15px; font-weight: 600; letter-spacing: 0; }
.step-no {
  padding: 2px 6px;
  border-radius: 6px;
  background: var(--tint-brand);
  color: var(--color-brand);
  font-family: var(--font-mono);
  font-size: 11px;
  font-weight: 600;
  line-height: 1.5;
}
.step-aside { display: inline-flex; align-items: center; gap: 4px; color: var(--color-text-tertiary); font-size: 12.5px; font-variant-numeric: tabular-nums; }
.step-aside.complete { color: var(--color-brand); font-weight: 600; }
.step-aside svg { width: 14px; height: 14px; stroke-width: 2.4; }

.hint { display: flex; flex-wrap: wrap; gap: 0 10px; margin-top: 10px; color: var(--color-text-tertiary); font-size: 13px; }
.hint.bad { color: var(--color-accent-red); }
.hint a { color: var(--color-brand); font-weight: 500; text-decoration: underline; text-decoration-color: color-mix(in srgb, currentColor 35%, transparent); text-underline-offset: 3px; white-space: nowrap; }
.text-btn {
  min-height: 28px;
  margin: 0 -4px;
  padding: 0 4px;
  border: 0;
  border-radius: 6px;
  background: transparent;
  color: var(--color-brand);
  font-size: 13px;
  font-weight: 600;
  white-space: nowrap;
  cursor: pointer;
}
.text-btn:disabled { opacity: 0.5; cursor: default; }
.advice { padding: 8px 12px; border-radius: var(--radius-sm); background: var(--color-accent-yellow-bg); color: var(--color-accent-yellow); }

/* Students */
.students { display: grid; grid-template-columns: repeat(auto-fill, minmax(min(100%, 200px), 1fr)); gap: 10px; }
.student {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
  min-height: 62px;
  padding: 9px 14px 9px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  cursor: pointer;
  transition: border-color 0.18s var(--ease-out-quart), background-color 0.18s var(--ease-out-quart), box-shadow 0.18s var(--ease-out-quart);
}
.student.only { cursor: default; }
.student.on { border-color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 6%, var(--color-surface-elevated)); box-shadow: inset 0 0 0 1px var(--color-brand); }
.student:has(:focus-visible) { outline: 2px solid color-mix(in srgb, var(--color-brand) 55%, transparent); outline-offset: 2px; }
.avatar {
  display: grid;
  flex: none;
  place-items: center;
  width: 36px;
  height: 36px;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-family: var(--font-display);
  font-size: 16px;
  transition: background-color 0.18s var(--ease-out-quart), color 0.18s var(--ease-out-quart);
}
.student.on .avatar { background: var(--color-brand); color: var(--color-on-brand); }
.student-text, .grant-name { display: grid; flex: 1; min-width: 0; line-height: 1.45; }
.student-text b, .grant-name b { overflow: hidden; font-weight: 600; text-overflow: ellipsis; white-space: nowrap; }
.student-text small, .grant-name small { color: var(--color-text-tertiary); font-size: 12.5px; }
.radio { display: grid; flex: none; place-items: center; width: 18px; height: 18px; border: 1.5px solid var(--color-border-hover); border-radius: 50%; color: transparent; }
.radio svg { width: 11px; height: 11px; stroke-width: 3.2; }
.student.on .radio { border-color: var(--color-brand); background: var(--color-brand); color: var(--color-on-brand); }

/* Permissions */
.scopes { border: 1px solid var(--color-border); border-radius: var(--radius-md); overflow: hidden; }
.scope { display: flex; align-items: center; gap: 14px; min-height: 60px; padding: 9px 14px; cursor: pointer; transition: background-color 0.18s var(--ease-out-quart); }
.scope + .scope { border-top: 1px solid var(--color-border-subtle); }
.scope.on { background: color-mix(in srgb, var(--color-brand) 5%, transparent); }
.scope-icon { flex: none; width: 20px; height: 20px; color: var(--color-text-muted); transition: color 0.18s var(--ease-out-quart); }
.scope.on .scope-icon { color: var(--color-brand); }
.scope > span { display: grid; flex: 1; min-width: 0; line-height: 1.45; }
.scope b { font-weight: 600; }
.scope small { color: var(--color-text-tertiary); font-size: 12.5px; }
.scope:has(:focus-visible) { outline: 2px solid color-mix(in srgb, var(--color-brand) 55%, transparent); outline-offset: -3px; }
.scope input:focus-visible { outline: 0; }

/* Submit */
.submit {
  display: flex;
  align-items: center;
  gap: 16px 20px;
  padding: 16px 24px;
  border-top: 1px solid var(--color-border);
  background: color-mix(in srgb, var(--color-surface-subtle) 45%, var(--color-surface-elevated));
}
.submit-note { flex: 1; min-width: 0; }
.submit-note b { display: block; font-size: 13.5px; font-weight: 600; line-height: 1.5; text-wrap: pretty; }
.submit-note small { color: var(--color-text-tertiary); font-size: 12.5px; }
.submit-note.bad { color: var(--color-accent-red); font-size: 13.5px; font-weight: 500; }
.btn {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 44px;
  padding: 0 22px;
  border: 1px solid transparent;
  border-radius: var(--radius-md);
  font-size: 14.5px;
  font-weight: 600;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), opacity 0.2s var(--ease-out-quart);
}
.btn:disabled { opacity: 0.5; cursor: not-allowed; }
.btn-primary { background: var(--color-brand); color: var(--color-on-brand); }
.btn-primary[aria-busy="true"] { opacity: 0.8; }
.btn-primary .global-spinner { width: 15px; height: 15px; border-color: color-mix(in srgb, currentColor 35%, transparent); border-top-color: currentColor; }
.btn-quiet { border-color: var(--color-border); background: var(--color-surface-elevated); color: var(--color-text-secondary); }

/* Finished, closed and failed */
.done, .blocked { display: grid; justify-items: center; padding: clamp(32px, 6cqw, 52px) 24px; text-align: center; }
.done h2, .blocked h2 { font-size: 21px; line-height: 1.4; }
.done h2:focus, .connected h2:focus { outline: 0; }
.done > p, .blocked p { text-wrap: balance; max-width: 30em; margin-top: 8px; color: var(--color-text-secondary); }
.done-mark, .blocked-icon { display: grid; place-items: center; width: 60px; height: 60px; margin-bottom: 18px; border-radius: 50%; background: var(--color-brand); color: var(--color-on-brand); box-shadow: 0 0 0 8px var(--tint-brand); }
.done-mark svg { width: 28px; height: 28px; stroke-width: 2.4; stroke-dasharray: 24; animation: draw 0.5s 0.12s var(--ease-out-quart) backwards; }
.blocked-icon { background: var(--color-surface-subtle); color: var(--color-text-tertiary); box-shadow: none; }
.blocked-icon svg { width: 28px; height: 28px; }
.blocked .btn { margin-top: 18px; }
.done dl { width: min(100%, 400px); margin: 24px 0; border-block: 1px solid var(--color-border-subtle); text-align: left; }
.done dl > div { display: flex; justify-content: space-between; gap: 20px; padding: 11px 2px; }
.done dl > div + div { border-top: 1px solid var(--color-border-subtle); }
.done dt { flex: none; color: var(--color-text-tertiary); }
.done dd { font-weight: 600; text-align: right; }
@keyframes draw { from { stroke-dashoffset: 24; } to { stroke-dashoffset: 0; } }

/* Connected assistants */
.connected { padding: 20px 20px 22px; }
.connected h2 { display: flex; align-items: center; gap: 8px; min-height: 28px; font-family: var(--font-sans); font-size: 15px; font-weight: 600; letter-spacing: 0; }
.count { display: grid; place-items: center; min-width: 22px; height: 22px; padding: 0 7px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-text-secondary); font-size: 12px; font-variant-numeric: tabular-nums; }
.connected ul { position: relative; display: grid; margin-top: 6px; list-style: none; }
.connected li { padding: 14px 0; background: var(--color-surface-elevated); }
.connected li + li { border-top: 1px solid var(--color-border-subtle); }
.connected li:last-child { padding-bottom: 0; }
.grant-head { display: flex; align-items: center; gap: 12px; }
.grant-tools { margin-top: 8px; padding-left: 48px; color: var(--color-text-secondary); font-size: 13px; text-wrap: pretty; }
li.fresh .avatar { background: var(--color-brand); color: var(--color-on-brand); }
.revoke {
  flex: none;
  min-height: 34px;
  padding: 0 13px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: transparent;
  color: var(--color-accent-red);
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}
.revoke:disabled { opacity: 0.5; cursor: default; }
.empty { margin-top: 8px; color: var(--color-text-tertiary); font-size: 13.5px; }
.notice { display: flex; align-items: center; justify-content: space-between; gap: 8px; margin-top: 10px; padding: 7px 12px; border-radius: var(--radius-sm); background: var(--tint-brand); color: var(--color-brand); font-size: 13px; }
.notice.bad { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.notice.bad .text-btn { color: inherit; }

.grant-enter-active, .grant-leave-active, .grant-move { transition: opacity 0.25s var(--ease-out-quart), transform 0.25s var(--ease-out-quart); }
.grant-enter-from { opacity: 0; transform: translateY(-8px); }
.grant-leave-to { opacity: 0; }
.grant-leave-active { position: absolute; inset-inline: 0; }

/* Same outline as the form, so the card does not jump when the grants arrive. */
.skeleton { display: grid; gap: 18px; padding: 26px 24px; }
.skeleton i { height: 56px; border-radius: var(--radius-md); background: var(--color-surface-subtle); animation: pulse 1.4s ease-in-out infinite alternate; }
.skeleton i:nth-of-type(odd) { width: 34%; height: 18px; border-radius: 6px; }
@keyframes pulse { from { opacity: 0.9; } to { opacity: 0.45; } }

@media (hover: hover) {
  .student:not(.on, .only):hover { border-color: var(--color-border-hover); background: var(--color-surface); }
  .scope:not(.on):hover { background: var(--color-surface); }
  .btn-primary:hover:not(:disabled) { background: var(--color-brand-light); }
  .btn-quiet:hover:not(:disabled) { border-color: var(--color-border-hover); background: var(--color-surface); }
  .revoke:hover:not(:disabled) { border-color: var(--color-accent-red-border); background: var(--color-accent-red-bg); }
  .text-btn:hover:not(:disabled) { background: color-mix(in srgb, currentColor 9%, transparent); }
}

@media (pointer: coarse) {
  .revoke { min-height: 44px; padding: 0 16px; }
  .text-btn { min-height: 44px; margin-block: -8px; }
}

@container grants (min-width: 780px) {
  .layout { grid-template-columns: minmax(0, 1fr) minmax(272px, 312px); align-items: start; }
  .grants:not(.is-dedicated) .layout { align-items: stretch; }
  /* Room for two permissions a row, drawn like the student cards. */
  .scopes { display: grid; grid-template-columns: 1fr 1fr; gap: 10px; overflow: visible; border: 0; border-radius: 0; }
  .scope, .scope + .scope { border: 1px solid var(--color-border); border-radius: var(--radius-md); }
  .scope.on, .scope.on + .scope.on, .scope + .scope.on { border-color: color-mix(in srgb, var(--color-brand) 45%, var(--color-border)); }
  .grants:not(.is-dedicated) .connected { border-top: 0; border-left: 1px solid var(--color-border-subtle); }
}

@container grants (max-width: 560px) {
  .step { padding: 18px 16px; }
  .submit { flex-direction: column; align-items: stretch; gap: 12px; padding: 14px 16px max(14px, env(safe-area-inset-bottom)); }
  .submit.sticky { position: sticky; bottom: 0; z-index: 2; box-shadow: 0 -10px 24px -18px rgba(24, 34, 28, 0.4); }
  .connected { padding: 18px 16px; }
  .grants-summary { padding: 14px 16px; }
  .btn-primary { min-height: 48px; }
}

@media (prefers-reduced-motion: reduce) {
  .grants *, .grant-enter-active, .grant-leave-active, .grant-move { animation: none !important; transition: none !important; }
}
</style>
