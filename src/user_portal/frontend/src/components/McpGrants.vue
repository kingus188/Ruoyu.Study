<template>
  <details class="ip-panel grants" :open="dedicated" @toggle="open">
    <summary>智能助手授权 · MCP</summary>
    <p v-if="message" role="status">{{ message }}</p>
    <form v-if="enabled" @submit.prevent="approve">
      <p>请在 5 分钟内输入助手提供的配对码。<a href="/mcp/setup.html" target="_blank" rel="noopener">获取配对码</a></p>
      <label>配对码<input v-model.trim="code" required maxlength="12" pattern="[a-fA-F0-9]{12}" autocomplete="off" /></label>
      <p v-if="students.length === 1">授权学生 · {{ students[0]?.name }}</p>
      <label v-else>授权学生<select v-model="student" class="ip-select" required>
        <option v-for="s in students" :key="s.id" :value="s.id">{{ s.name }}</option>
      </select></label>
      <details>
        <summary>只读权限 · {{ tools.length === 4 ? '全部错题内容（含原图）' : tools.map(t => labels[t]).join('、') || '请选择' }}</summary>
        <label v-for="(label, name) in labels" :key="name"><input v-model="tools" type="checkbox" :value="name" />{{ label }}</label>
      </details>
      <small>授权永久有效，可随时在这里撤销。</small>
      <button :disabled="busy || !tools.length || !student || code.length !== 12">确认永久授权</button>
    </form>
    <section v-for="grant in grants" :key="grant.id">
      <strong>{{ students.find(s => s.id === grant.studentId)?.name || grant.studentId }} · 配对码尾号 {{ grant.deviceSuffix }}</strong>
      <p>{{ grant.tools.map(t => labels[t]).join('、') }}</p>
      <button type="button" :disabled="busy" @click="revoke(grant.id)">撤销授权</button>
    </section>
  </details>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'

const props = defineProps<{
  dedicated?: boolean
  students: { id: string; name: string }[]
  current: string
  fetcher: (url: string, init?: RequestInit) => Promise<Response>
}>()
const labels = { mistake_summary: '错题统计', list_mistakes: '错题列表', get_mistake: '题目、作答和解析', get_mistake_image: '错题原图' }
type Tool = keyof typeof labels
interface Grant { id: string; studentId: string; tools: Tool[]; deviceSuffix: string }
const code = ref('')
const student = ref('')
watch(() => [props.current, props.students] as const, ([current, students]) => {
  student.value = students.length === 1 ? students[0]!.id : current
}, { immediate: true })
const tools = ref<Tool[]>(['mistake_summary'])
const grants = ref<Grant[]>([])
const message = ref('')
const enabled = ref(false)
const busy = ref(false)

function open(event: Event) {
  if (event.target instanceof HTMLDetailsElement && event.target.open && !busy.value) void refresh()
}

async function refresh(status = '') {
  busy.value = true
  message.value = status
  try {
    const response = await props.fetcher('/api/mcp/grants')
    if (!response.ok) throw new Error()
    const data: { enabled: boolean; grants: Grant[] } = await response.json()
    enabled.value = data.enabled
    grants.value = data.grants
    if (!enabled.value) message.value = '当前服务暂未开放配对。'
  } catch {
    message.value = status + '授权列表加载失败，请重新展开查看。'
  } finally {
    busy.value = false
  }
}

async function approve() {
  if (busy.value) return
  busy.value = true
  try {
    const response = await props.fetcher('/api/mcp/approve', {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ code: code.value.toUpperCase(), studentId: student.value, tools: tools.value }),
    })
    if (!response.ok) throw new Error()
    code.value = ''
    tools.value = ['mistake_summary']
    await refresh('已授权，请回到助手完成连接。')
  } catch {
    message.value = '授权未确认，请检查配对码、有效期和学生权限。'
    busy.value = false
  }
}

async function revoke(id: string) {
  busy.value = true
  try {
    const response = await props.fetcher('/api/mcp/grants/' + id, { method: 'DELETE' })
    if (!response.ok && response.status !== 404) throw new Error()
    await refresh('已撤销授权。')
  } catch {
    message.value = '撤销失败，请重试。'
    busy.value = false
  }
}
</script>

<style scoped>
.grants { margin-top: 16px; padding: 18px; font-size: 14px; line-height: 1.6; }
summary { display: flex; align-items: center; gap: 8px; list-style: none; cursor: pointer; font-weight: 600; }
summary::-webkit-details-marker { display: none; }
summary::after { content: ''; flex: none; width: 7px; height: 7px; border: solid currentColor; border-width: 0 1.5px 1.5px 0; transform: translateY(-2px) rotate(45deg); }
details[open] > summary::after { transform: translateY(2px) rotate(225deg); }
form, section { display: grid; gap: 12px; margin-top: 14px; border-top: 1px solid #ddd; padding-top: 14px; }
p { margin: 0; }
label { display: flex; align-items: center; gap: 10px; }
select, input:not([type=checkbox]) { min-width: 0; padding: 8px; border: 1px solid #bbb; border-radius: 8px; font: inherit; }
form details label { margin-top: 8px; }
button { justify-self: start; padding: 9px 16px; background: #265847; color: white; border-radius: 8px; }
button:disabled { opacity: .5; }
section button { background: #913f34; }
</style>
