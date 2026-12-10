<template>
  <section :data-defer-update="busy || generating || manual || theme || candidates.length || removing ? '' : undefined">
    <div class="cx-page-head">
      <div>
        <p class="cx-eyebrow">LOGIN QUOTES</p>
        <h1>登录页激励语</h1>
        <p>{{ readers }}登录页每次打开时，从已启用的激励语里随机显示一句；一句都没有时显示默认的那句。</p>
      </div>
    </div>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="quote-grid">
      <div class="cx-card">
        <div class="cx-card-head">
          <h2>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m11 3 1.8 4.9L17.7 9.7l-4.9 1.8L11 16.4l-1.8-4.9-4.9-1.8 4.9-1.8z"/><path d="m18 14 .9 2.1 2.1.9-2.1.9-.9 2.1-.9-2.1-2.1-.9 2.1-.9z"/></svg>
            AI 生成候选
          </h2>
        </div>
        <div class="cx-card-body">
          <p v-if="pool && !pool.aiConfigured" class="cx-alert cx-alert-warn">还没有配置 AI 服务，暂时只能手动添加。</p>
          <form class="cx-toolbar generate" @submit.prevent="generate">
            <select v-model.number="count" class="cx-select" aria-label="生成数量">
              <option v-for="n in [5, 10, 15, 20]" :key="n" :value="n">{{ n }} 句</option>
            </select>
            <input v-model="theme" class="cx-input theme" maxlength="60" placeholder="主题（可选），如：背单词、期末复习" aria-label="主题">
            <button type="submit" class="cx-btn cx-btn-primary" :disabled="busy || !pool?.aiConfigured">
              <span v-if="generating" class="spin" aria-hidden="true"></span>{{ generating ? '正在生成…' : '生成' }}
            </button>
          </form>
          <template v-if="candidates.length">
            <div class="candidates">
              <label v-for="(text, i) in candidates" :key="text" class="candidate" :class="{ on: picked.includes(i) }">
                <input v-model="picked" type="checkbox" :value="i" :disabled="busy">
                <span>{{ text }}</span>
              </label>
            </div>
            <div class="candidate-actions">
              <button type="button" class="cx-btn cx-btn-ghost" :disabled="busy" @click="picked = picked.length === candidates.length ? [] : candidates.map((_, i) => i)">
                {{ picked.length === candidates.length ? '全不选' : '全选' }}
              </button>
              <button type="button" class="cx-btn cx-btn-primary" :disabled="busy || picked.length === 0" @click="addPicked">
                把选中的 {{ picked.length }} 句加入轮换池
              </button>
            </div>
          </template>
          <p v-else class="cx-muted hint">生成的句子不会自动保存，勾选满意的再加入轮换池。</p>
        </div>
      </div>

      <div class="cx-card">
        <div class="cx-card-head">
          <h2>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M12 20h9"/><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4z"/></svg>
            手动添加
          </h2>
        </div>
        <div class="cx-card-body">
          <form class="manual" @submit.prevent="addManual">
            <span class="manual-field">
              <input v-model="manual" class="cx-input" :maxlength="maxLength" :placeholder="`2 到 ${maxLength} 个字`" aria-label="激励语">
              <small class="counter" :class="{ full: manual.length >= maxLength }" aria-hidden="true">{{ manual.length }}/{{ maxLength }}</small>
            </span>
            <button type="submit" class="cx-btn" :disabled="busy || manual.trim().length < 2">添加</button>
          </form>
          <figure class="preview" aria-label="登录页预览">
            <figcaption>登录页预览</figcaption>
            <blockquote :class="{ placeholder: !previewText }">{{ previewText || '输入一句话，看看它在登录页上的样子' }}</blockquote>
          </figure>
        </div>
      </div>
    </div>

    <div class="cx-card cx-card-gap">
      <div class="cx-card-head pool-head">
        <h2>轮换池</h2>
        <span v-if="pool && pool.items.length" class="cx-toolbar-end">共 <b>{{ pool.items.length }}</b> 句 · 启用 <b>{{ enabledCount }}</b> 句</span>
      </div>
      <div v-if="!pool && loadFailed" class="cx-state">
        <strong>没有加载到轮换池</strong>
        <button type="button" class="cx-btn" @click="load">重试</button>
      </div>
      <div v-else-if="!pool" class="cx-skeleton" aria-busy="true" aria-label="正在加载"><span v-for="n in 4" :key="n"></span></div>
      <div v-else-if="pool.items.length === 0" class="cx-state">
        <span class="cx-state-icon" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M4 18V6a2 2 0 0 1 2-2h12a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H8z"/></svg></span>
        <strong>轮换池还是空的</strong>
        <span>登录页显示默认的那句。</span>
      </div>
      <div v-else class="cx-table-wrap pool">
        <table class="cx-table">
          <thead><tr><th>激励语</th><th>来源</th><th>启用</th><th class="cx-actions">操作</th></tr></thead>
          <tbody>
            <tr v-for="item in pool.items" :key="item.id" :class="{ off: !item.enabled }">
              <td class="cx-cell-main quote-text">{{ item.text }}</td>
              <td data-label="来源"><span class="source" :class="item.source === 'ai' ? 'source--ai' : ''">{{ item.source === 'ai' ? 'AI' : '手动' }}</span></td>
              <td data-label="启用">
                <button
                  type="button"
                  role="switch"
                  class="cx-switch"
                  :aria-checked="item.enabled"
                  :aria-label="`启用“${item.text}”`"
                  :title="item.enabled ? '已启用，点击停用' : '已停用，点击启用'"
                  :disabled="busy"
                  @click="toggle(item)"
                ></button>
              </td>
              <td class="cx-actions">
                <button type="button" class="cx-link cx-link-danger" :disabled="busy" @click="removing = item">删除</button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
    </div>

    <ConsoleDialog :open="removing !== null" title="删除激励语" width="420px" :locked="busy" @close="removing = null">
      <p v-if="removing">确定删除“{{ removing.text }}”吗？删除后不能恢复。</p>
      <template #footer>
        <button type="button" class="cx-btn" :disabled="busy" @click="removing = null">取消</button>
        <button type="button" class="cx-btn cx-btn-danger" :disabled="busy" @click="remove">删除</button>
      </template>
    </ConsoleDialog>
  </section>
</template>

<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import ConsoleDialog from '../layout/ConsoleDialog.vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'

interface LoginQuote { id: string, text: string, enabled: boolean, source: string }
interface Pool { items: LoginQuote[], aiConfigured: boolean, maxLength: number }

const props = withDefaults(defineProps<{
  api: ConsoleApi
  /** Whose sign-in page the pool serves, for example 学生. */
  readers?: string
}>(), { readers: '学生' })

const pool = ref<Pool | null>(null)
const maxLength = ref(40)
const error = ref('')
const notice = ref('')
const busy = ref(false)
const generating = ref(false)
const count = ref(10)
const theme = ref('')
const candidates = ref<string[]>([])
const picked = ref<number[]>([])
const manual = ref('')
const loadFailed = ref(false)
const removing = ref<LoginQuote | null>(null)

const enabledCount = computed(() => pool.value?.items.filter(i => i.enabled).length ?? 0)
// The typed line, or one enabled line from the pool, set in the sign-in page's quote style.
const previewText = computed(() => manual.value.trim() || pool.value?.items.find(i => i.enabled)?.text || '')

async function load() {
  loadFailed.value = false
  try {
    pool.value = await props.api.get<Pool>('/api/console/login-quotes')
    maxLength.value = pool.value.maxLength || 40
  } catch (e) {
    loadFailed.value = true
    error.value = consoleErrorMessage(e)
  }
}

async function run(action: () => Promise<string>) {
  busy.value = true
  error.value = ''
  notice.value = ''
  try {
    notice.value = await action()
    await load()
  } catch (e) {
    error.value = consoleErrorMessage(e)
  } finally {
    busy.value = false
  }
}

async function generate() {
  generating.value = true
  await run(async () => {
    const result = await props.api.post<{ candidates: string[] }>('/api/console/login-quotes/generate', { count: count.value, theme: theme.value.trim() || null })
    candidates.value = result.candidates
    picked.value = []
    return result.candidates.length ? `生成了 ${result.candidates.length} 句候选，勾选满意的加入轮换池` : '这次没有生成新的句子，可以换个主题再试'
  })
  generating.value = false
}

async function add(texts: string[], source: 'ai' | 'manual') {
  const result = await props.api.post<{ added: unknown[], skipped: number }>('/api/console/login-quotes', { texts, source })
  return result.skipped ? `已加入 ${result.added.length} 句，${result.skipped} 句已在池中` : `已加入 ${result.added.length} 句`
}

function addPicked() {
  // The selection is frozen while the request runs; the copy decides what leaves the candidate list.
  const chosen = [...picked.value]
  const texts = chosen.map(i => candidates.value[i])
  void run(async () => {
    const message = await add(texts, 'ai')
    candidates.value = candidates.value.filter((_, i) => !chosen.includes(i))
    picked.value = []
    return message
  })
}

function addManual() {
  const text = manual.value.trim()
  void run(async () => {
    const message = await add([text], 'manual')
    manual.value = ''
    return message
  })
}

function toggle(item: LoginQuote) {
  void run(async () => {
    await props.api.put(`/api/console/login-quotes/${item.id}`, { enabled: !item.enabled })
    return item.enabled ? '已停用' : '已启用'
  })
}

function remove() {
  const item = removing.value
  if (!item) return
  // The dialog closes at once, so a failure shows in the page's alert.
  removing.value = null
  void run(async () => {
    await props.api.del(`/api/console/login-quotes/${item.id}`)
    return '已删除'
  })
}

onMounted(() => { void load() })
</script>

<style scoped>
.quote-grid {
  display: grid;
  gap: 16px;
}

.quote-grid > .cx-card + .cx-card {
  margin-top: 0;
}

.cx-card-head h2 svg {
  color: var(--color-brand);
}

.generate {
  margin-bottom: 0;
}

.theme {
  flex: 1 1 220px;
}

.spin {
  width: 13px;
  height: 13px;
  border: 2px solid rgba(251, 248, 240, 0.35);
  border-top-color: var(--paper-high);
  border-radius: 50%;
  animation: quote-spin 0.8s linear infinite;
}

@keyframes quote-spin { to { transform: rotate(360deg); } }

.hint {
  margin-top: 12px;
  font-size: 12.5px;
}

.candidates {
  display: grid;
  gap: 6px;
  margin-top: 14px;
}

.candidate {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 9px 12px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 10px;
  background: var(--paper-high);
  font-size: 14px;
  cursor: pointer;
  transition: border-color 0.15s ease, background 0.15s ease;
}

.candidate:hover {
  border-color: var(--color-border-hover);
}

.candidate.on {
  border-color: color-mix(in srgb, var(--color-brand) 45%, transparent);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
}

.candidate input {
  width: 15px;
  height: 15px;
  flex: none;
  margin: 0;
  accent-color: var(--color-brand);
}

.candidate-actions {
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 12px;
}

.manual {
  display: flex;
  gap: 8px;
}

.manual-field {
  position: relative;
  flex: 1;
  min-width: 0;
}

.manual-field .cx-input {
  width: 100%;
  padding-right: 56px;
}

.counter {
  position: absolute;
  right: 10px;
  top: 50%;
  transform: translateY(-50%);
  color: var(--color-text-muted);
  font-size: 11.5px;
  font-variant-numeric: tabular-nums;
  pointer-events: none;
}

.counter.full {
  color: var(--color-accent-orange);
}

.preview {
  margin: 14px 0 0;
  padding: 16px 18px 18px;
  border-radius: 12px;
  background:
    radial-gradient(120% 90% at 100% 0%, color-mix(in srgb, var(--color-brand) 10%, transparent), transparent 60%),
    color-mix(in srgb, var(--paper) 60%, var(--paper-high));
  border: 1px solid var(--color-border-subtle);
}

.preview figcaption {
  color: var(--color-text-muted);
  font-family: var(--font-mono);
  font-size: 10px;
  letter-spacing: 0.16em;
}

.preview blockquote {
  margin: 10px 0 0;
  padding-left: 12px;
  border-left: 2px solid var(--seal);
  font-family: var(--font-display);
  font-size: 17px;
  line-height: 1.6;
  letter-spacing: 0.03em;
  overflow-wrap: anywhere;
}

.preview blockquote.placeholder {
  border-left-color: var(--color-border);
  color: var(--color-text-muted);
  font-size: 14px;
}

.pool-head {
  padding-bottom: 12px;
  border-bottom: 1px solid var(--color-border-subtle);
}

.quote-text {
  font-size: 14px;
}

.source {
  display: inline-flex;
  height: 22px;
  align-items: center;
  padding: 0 8px;
  border-radius: 6px;
  background: color-mix(in srgb, var(--ink) 6%, transparent);
  color: var(--color-text-secondary);
  font-size: 11.5px;
  font-weight: 500;
}

.source--ai {
  background: var(--color-accent-blue-bg);
  color: var(--color-accent-blue);
}

tr.off .quote-text {
  color: var(--color-text-muted);
}

@media (min-width: 1100px) {
  .quote-grid {
    grid-template-columns: minmax(0, 1.25fr) minmax(0, 1fr);
    align-items: start;
  }
}

@media (prefers-reduced-motion: reduce) {
  .spin { animation-duration: 2s; }
}
</style>
