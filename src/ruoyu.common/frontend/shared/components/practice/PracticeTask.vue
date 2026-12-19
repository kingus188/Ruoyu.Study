<template>
  <PracticeDialog :title="task?.title || '错题重练'" @close="emit('close')">
    <p v-if="error" class="rp-alert" role="alert">{{ error }} <button @click="reload">重新读取</button></p>
    <p v-if="busy" role="status">正在处理，请稍候…</p>
    <template v-if="task && detail">
      <div class="rp-row">
        <strong class="tag">错题重练 · {{ subjects[task.subject] }} · {{ states[task.state] }}</strong>
        <button class="primary" :disabled="busy" @click="download">下载 / 打印 PDF</button>
      </div>
      <p>
        共 {{ task.total }} 道题 · {{ task.pageCount }} 页　{{
          task.deadline ? '截止 ' + momentLabel(task.deadline) : '不限截止'
        }}
        <span v-if="task.late" class="warning">逾期提交</span>
      </p>
      <p v-if="task.submittedAt">提交于 {{ momentLabel(task.submittedAt) }}</p>
      <div class="rp-card">
        <div class="rp-row">
          <strong>答卷照片　{{ detail.pages.length }} / {{ task.pageCount }}</strong>
          <label v-if="canUpload"
            >添加或替换照片 <input :disabled="busy" type="file" multiple accept="image/*" @change="choose"
          /></label>
        </div>
        <div class="rp-grid">
          <button
            v-for="n in task.pageCount"
            :key="n"
            :disabled="!detail.pages.includes(n)"
            @click="full = photos[n] || ''"
          >
            <img v-if="photos[n]" :src="photos[n]" :alt="'答卷第 ' + n + ' 页'" />第 {{ n }} 页
            {{ detail.pages.includes(n) ? '' : '待上传' }}
          </button>
        </div>
        <p v-if="canUpload" class="muted">
          照片自动保存。可分次拍摄，全部上传后再提交。已提交的答卷替换照片后会重新提交。
        </p>
        <button
          v-if="!teacher && task.state === 'pending'"
          class="primary"
          :disabled="busy || detail.pages.length !== task.pageCount"
          @click="act('submit')"
        >
          提交答卷
        </button>
        <button
          v-if="['submitted', 'failed'].includes(task.state)"
          class="primary"
          :disabled="busy"
          @click="start"
        >
          {{ task.state === 'failed' ? '重新批改' : '开始批改' }}
        </button>
        <p v-if="task.state === 'grading'" role="status">正在批改，照片已锁定。可稍后返回查看。</p>
      </div>
      <div v-if="task.canCancel" class="rp-row">
        <label class="rp-grow"><input type="checkbox" v-model="putBack" />取消时将题目放回待组卷列表</label>
        <button :disabled="busy" @click="cancel">取消作业</button>
      </div>
      <p v-if="task.state === 'completed'">
        正确 {{ task.correct }} · 错误 {{ task.wrong }} · 未作答 {{ task.blank }}　已于
        {{ momentLabel(task.confirmedAt!) }} 确认
      </p>
      <template v-if="['review', 'completed'].includes(task.state)">
        <article v-for="item in detail.items" :key="item.id" class="rp-card">
          <div class="rp-row">
            <strong>第 {{ item.number }} 题 · {{ outcomes[item.result?.outcome || 'uncertain'] }}</strong>
            <button v-if="teacher || task.state === 'review'" :disabled="busy" @click="editItem(item)">
              修正 / 重新分析
            </button>
          </div>
          <PracticeEvidence v-bind="props" :item="item" />
        </article>
        <div v-if="teacher">
          <label>教师评语</label><textarea v-model="comment" maxlength="2000" />
          <button :disabled="busy" @click="act('comment', { comment })">保存评语</button>
        </div>
        <p v-else-if="task.comment">教师评语　{{ task.comment }}</p>
        <footer v-if="task.state === 'review'" class="rp-row rp-foot">
          <strong>{{ unresolved ? '请先修正所有待判定的小问' : '核对无误后可整卷确认' }}</strong>
          <button class="primary" :disabled="busy || unresolved" @click="act('confirm')">确认整卷</button>
        </footer>
      </template>
    </template>
    <PracticeDialog v-if="edit" title="修正批改结果" panel @close="edit = null">
      <p v-if="error" class="rp-alert">{{ error }}</p>
      <div v-for="(part, i) in edit.parts" :key="i" class="rp-card">
        <label
          >{{ part.label || '作答' }}
          <select class="ip-select" v-model="part.verdict">
            <option value="uncertain" disabled>待判定</option>
            <option value="correct">正确</option>
            <option value="wrong">错误</option>
            <option value="blank">未作答</option>
          </select></label
        >
        <textarea v-model="part.response" aria-label="学生作答" />
      </div>
      <label>参考答案</label><textarea v-model="edit.answer" /> <label>解析</label
      ><textarea v-model="edit.solution" /> <label>错因</label><textarea v-model="edit.cause" />
      <label>重练效果分析</label><textarea v-model="edit.trend" />
      <div class="rp-row">
        <button class="primary" :disabled="busy" @click="commit(false)">保存修正</button>
        <button :disabled="busy" @click="commit(true)">保存并重新分析</button>
      </div>
      <p v-if="busy">处理中…</p>
      <div class="rp-card" v-if="proposal">
        <strong>分析建议</strong>
        <p>答案　{{ proposal.result.answer }}</p>
        <p>解析　{{ proposal.result.solution }}</p>
        <p>错因　{{ proposal.result.cause }}</p>
        <p>重练效果　{{ proposal.result.trend }}</p>
        <button :disabled="busy" @click="act('adopt', { itemId, proposal: proposal.proposal })">
          确认采用
        </button>
        <button @click="proposal = null">放弃建议</button>
      </div>
    </PracticeDialog>
    <PracticeDialog v-if="full" title="答卷原图" @close="full = ''"
      ><img style="width: 100%" :src="full" alt="答卷"
    /></PracticeDialog>
  </PracticeDialog>
</template>
<script setup lang="ts">
import { momentLabel } from '@shared/utils/dateTime'
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import PracticeDialog from './PracticeDialog.vue'
import PracticeEvidence from './PracticeEvidence.vue'
import {
  request,
  message,
  send,
  states,
  subjects,
  outcomes,
  changed,
  type Detail,
  type Context,
  type Result,
  type Item,
} from './practice'
const props = defineProps<Context & { id: string }>()
const emit = defineEmits<{ close: [] }>()
const detail = ref<Detail>(),
  busy = ref(false),
  error = ref(''),
  putBack = ref(true),
  comment = ref(''),
  full = ref('')
const task = computed(() => detail.value?.summary)
const canUpload = computed(
  () => !props.teacher && ['pending', 'submitted', 'failed'].includes(task.value?.state || ''),
)
const unresolved = computed(() =>
  detail.value?.items.some((i) => !i.result || i.result.outcome === 'uncertain'),
)
const edit = ref<Result | null>(null),
  itemId = ref(''),
  proposal = ref<{ proposal: string; result: Result } | null>(null)
const photos = ref<Record<number, string>>({})
let disposed = false,
  timer: number | undefined
function cleanup() {
  Object.values(photos.value).forEach((url) => URL.revokeObjectURL(url))
  photos.value = {}
}
async function reload() {
  clearTimeout(timer)
  error.value = ''
  try {
    const next = await request<Detail>(props, 'detail', { id: props.id })
    if (disposed) return
    if (task.value && task.value.state !== next.summary.state) changed()
    detail.value = next
    comment.value = next.summary.comment
    if (next.summary.state === 'grading') timer = window.setTimeout(reload, 4000)
    for (const page of next.pages) {
      if (disposed || detail.value?.summary.version !== next.summary.version) break
      if (photos.value[page]) continue
      const blob = await (await send(props, 'photo', { id: props.id, page })).blob()
      if (!disposed && detail.value?.summary.version === next.summary.version)
        photos.value[page] = URL.createObjectURL(blob)
    }
  } catch (e) {
    error.value = message(e)
  }
}
onMounted(reload)
onBeforeUnmount(() => {
  disposed = true
  clearTimeout(timer)
  cleanup()
})
async function run(fn: () => Promise<void>) {
  if (busy.value) return
  busy.value = true
  error.value = ''
  try {
    await fn()
  } catch (e) {
    error.value = message(e)
  } finally {
    busy.value = false
  }
}
function download() {
  return run(async () => {
    const blob = await (await send(props, 'file', { id: props.id })).blob()
    const a = document.createElement('a')
    a.href = URL.createObjectURL(blob)
    a.download = task.value!.title + '.pdf'
    a.click()
    setTimeout(() => URL.revokeObjectURL(a.href), 60000)
  })
}
function payload(extra: object = {}) {
  return { id: props.id, version: task.value?.version, ...extra }
}
function act(op: string, extra: object = {}) {
  return run(async () => {
    await request(props, op, payload(extra))
    edit.value = null
    changed()
    await reload()
  })
}
function cancel() {
  if (confirm('确认取消本次重练作业？')) void act('cancel', { returnToList: putBack.value })
}
function start() {
  if (confirm('开始批改后将锁定答卷照片，是否继续？')) void act('grade')
}
function editItem(i: Item) {
  itemId.value = i.id
  proposal.value = null
  edit.value = JSON.parse(JSON.stringify(i.result))
  error.value = ''
}
function commit(again: boolean) {
  return run(async () => {
    if (edit.value?.parts.some((p) => p.verdict === 'uncertain')) throw new Error('请先判定所有小问')
    await request(props, 'edit', payload({ itemId: itemId.value, edit: edit.value }))
    changed()
    await reload()
    if (!again) {
      edit.value = null
      return
    }
    proposal.value = await request(props, 'reanalyze', payload({ itemId: itemId.value }))
  })
}
async function choose(event: Event) {
  const el = event.target as HTMLInputElement
  const files = Array.from(el.files || [])
  el.value = ''
  await run(async () => {
    for (const file of files) {
      if (disposed) return
      const bitmap = await createImageBitmap(file)
      const cv = document.createElement('canvas')
      const scale = Math.min(1, 3200 / Math.max(bitmap.width, bitmap.height))
      cv.width = Math.round(bitmap.width * scale)
      cv.height = Math.round(bitmap.height * scale)
      cv.getContext('2d')!.drawImage(bitmap, 0, 0, cv.width, cv.height)
      bitmap.close()
      const photo = cv.toDataURL('image/jpeg', 0.94).split(',')[1]
      let page = 0,
        replace = false
      for (;;) {
        const res = await request<{ needsPage?: boolean; duplicatePage?: number }>(
          props,
          'upload',
          payload({ photo, page, replace }),
        )
        if (res.needsPage) {
          page = Number(
            prompt('未识别二维码，请输入 ' + file.name + ' 的页码（1–' + task.value!.pageCount + '）'),
          )
          if (!Number.isInteger(page) || page < 1 || page > task.value!.pageCount) break
        } else if (res.duplicatePage) {
          page = res.duplicatePage
          if (!confirm('第 ' + page + ' 页已有照片，是否替换？')) break
          replace = true
        } else {
          if (page && photos.value[page]) {
            URL.revokeObjectURL(photos.value[page]!)
            delete photos.value[page]
          }
          await reload()
          changed()
          break
        }
      }
    }
  })
}
</script>
