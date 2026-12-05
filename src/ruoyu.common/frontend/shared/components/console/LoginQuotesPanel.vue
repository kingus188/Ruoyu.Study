<template>
  <section :data-defer-update="busy || generating || manual || theme || candidates.length ? '' : undefined">
    <div class="cx-page-head">
      <div>
        <h1>登录页激励语</h1>
        <p>{{ readers }}登录页每次打开时，从已启用的激励语里随机显示一句；一句都没有时显示默认的那句。</p>
      </div>
    </div>

    <p v-if="notice" class="cx-alert cx-alert-ok" role="status">{{ notice }}</p>
    <p v-if="error" class="cx-alert" role="alert">{{ error }}</p>

    <div class="cx-card block">
      <h2>AI 生成候选</h2>
      <p v-if="pool && !pool.aiConfigured" class="cx-alert cx-alert-warn">还没有配置 AI 服务，暂时只能在下方手动添加。</p>
      <form class="cx-toolbar" @submit.prevent="generate">
        <select v-model.number="count" class="cx-select" aria-label="生成数量">
          <option v-for="n in [5, 10, 15, 20]" :key="n" :value="n">{{ n }} 句</option>
        </select>
        <input v-model="theme" class="cx-input theme" maxlength="60" placeholder="主题（可选），如：背单词、期末复习" aria-label="主题">
        <button type="submit" class="cx-btn cx-btn-primary" :disabled="busy || !pool?.aiConfigured">{{ generating ? '正在生成…' : '生成' }}</button>
      </form>
      <template v-if="candidates.length">
        <label v-for="(text, i) in candidates" :key="text" class="cx-list-row candidate">
          <span><input v-model="picked" type="checkbox" :value="i" :disabled="busy"> {{ text }}</span>
        </label>
        <div class="cx-toolbar actions">
          <button type="button" class="cx-btn" :disabled="busy" @click="picked = candidates.map((_, i) => i)">全选</button>
          <button type="button" class="cx-btn cx-btn-primary" :disabled="busy || picked.length === 0" @click="addPicked">
            把选中的 {{ picked.length }} 句加入轮换池
          </button>
        </div>
      </template>
    </div>

    <div class="cx-card block">
      <h2>手动添加</h2>
      <form class="cx-toolbar" @submit.prevent="addManual">
        <input v-model="manual" class="cx-input theme" :maxlength="maxLength" :placeholder="`2 到 ${maxLength} 个字`" aria-label="激励语">
        <button type="submit" class="cx-btn" :disabled="busy || manual.trim().length < 2">添加</button>
      </form>
    </div>

    <div class="cx-card">
      <div v-if="!pool && loadFailed" class="cx-state">
        没有加载到轮换池。
        <button type="button" class="cx-btn" @click="load">重试</button>
      </div>
      <div v-else-if="!pool" class="cx-state" aria-busy="true">正在加载…</div>
      <div v-else-if="pool.items.length === 0" class="cx-state">轮换池还是空的，登录页显示默认的那句。</div>
      <div v-else class="cx-table-wrap">
        <table class="cx-table">
          <thead><tr><th>激励语</th><th>来源</th><th>状态</th><th class="cx-actions">操作</th></tr></thead>
          <tbody>
            <tr v-for="item in pool.items" :key="item.id" :class="{ off: !item.enabled }">
              <td>{{ item.text }}</td>
              <td class="cx-muted">{{ item.source === 'ai' ? 'AI' : '手动' }}</td>
              <td><span class="cx-tag">{{ item.enabled ? '启用' : '停用' }}</span></td>
              <td class="cx-actions">
                <button type="button" class="cx-link" :disabled="busy" @click="toggle(item)">{{ item.enabled ? '停用' : '启用' }}</button>
                <button type="button" class="cx-link cx-link-danger" :disabled="busy" @click="remove(item)">删除</button>
              </td>
            </tr>
          </tbody>
        </table>
      </div>
      <div v-if="pool && pool.items.length" class="cx-pager">
        <span>共 {{ pool.items.length }} 句，启用 {{ pool.items.filter(i => i.enabled).length }} 句</span>
      </div>
    </div>
  </section>
</template>

<script setup lang="ts">
import { onMounted, ref } from 'vue'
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

function remove(item: LoginQuote) {
  if (!window.confirm(`确定删除“${item.text}”吗？`)) return
  void run(async () => {
    await props.api.del(`/api/console/login-quotes/${item.id}`)
    return '已删除'
  })
}

onMounted(() => { void load() })
</script>

<style scoped>
.block {
  margin-bottom: 16px;
  padding: 16px 18px;
}

.block h2 {
  margin-bottom: 12px;
  font-size: 15px;
  font-weight: 500;
}

.theme {
  flex: 1 1 260px;
}

.candidate {
  cursor: pointer;
  font-size: 14px;
}

.actions {
  margin: 12px 0 0;
}

tr.off td:first-child {
  color: var(--color-text-tertiary);
}
</style>
