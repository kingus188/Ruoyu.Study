<template>
  <PracticeDialog
    :landscape="teacher ? 'dai' : 'qing'"
    ref="surface"
    :title="task?.title || '错题重练'"
    @close="emit('close')"
  >
    <template v-if="fresh" #actions><PracticeTrail :current="3" /></template>
    <p v-if="error && !edit" class="ip-alert" role="alert">
      {{ error }} <button @click="reload">重新读取</button>
    </p>
    <p v-if="!task && !error" class="ip-loading" role="status">正在读取作业…</p>
    <template v-if="task && detail">
      <p v-if="fresh && task.state === 'pending'" class="rp-published" role="status">
        <i aria-hidden="true"><PracticeIcon name="check" /></i>
        <span><strong>作业已布置，正式试卷已生成</strong>{{ teacher ? '转发给学生或家长，或下载打印。' : '转发到微信，或下载打印。' }}</span>
      </p>
      <div class="ip-panel rp-card rp-stack rp-overview">
        <div class="rp-row">
          <span class="rp-tag" :data-state="task.state">{{ states[task.state] }}</span>
          <strong>{{ subjects[task.subject] }} · 错题重练</strong>
          <span v-if="task.late" class="rp-warning">逾期提交</span>
        </div>
        <div class="rp-muted ip-facts">
          <span>{{ task.total }} 道题</span>
          <span>{{ task.pageCount }} 页</span>
          <time v-if="task.deadline" :title="exactLabel(task.deadline)"
            >{{ momentLabel(task.deadline) }} 截止</time
          >
          <span v-else>无截止日期</span>
          <time v-if="task.submittedAt" :title="exactLabel(task.submittedAt)"
            >{{ momentLabel(task.submittedAt) }} 提交</time
          >
          <time v-if="task.confirmedAt" :title="exactLabel(task.confirmedAt)"
            >{{ momentLabel(task.confirmedAt) }} 确认</time
          >
        </div>
        <PracticeDeliver
          v-bind="context"
          :task="{ ...task, id }"
          :prominent="handingOut"
          :cover="cover"
        />
        <ol v-if="task.state !== 'canceled'" class="rp-progress" aria-label="重练进度">
          <li
            v-for="(step, i) in ['提交答卷', '批改', '核对结果', '完成']"
            :key="step"
            :class="{ 'is-done': i < stage }"
            :aria-current="stage === i ? 'step' : undefined"
          >
            <i
              ><PracticeIcon v-if="i < stage" name="check" /><template v-else>{{ i + 1 }}</template></i
            ><span>{{ step }}</span>
          </li>
        </ol>
        <p role="status" :class="task.state === 'failed' ? 'rp-warning' : 'rp-info'">{{ guidance }}</p>
        <div class="rp-counts" v-if="task.state === 'completed'">
          <span class="rp-tag" data-state="correct">正确 {{ task.correct }}</span>
          <span class="rp-tag" data-state="wrong">错误 {{ task.wrong }}</span>
          <span class="rp-tag" data-state="blank">未作答 {{ task.blank }}</span>
        </div>
      </div>
      <details class="ip-panel rp-card rp-gallery" :open="!reviewing && task.state !== 'canceled'">
        <summary>
          答卷照片 <span class="rp-muted">{{ detail.pages.length }} / {{ task.pageCount }} 页</span>
        </summary>
        <div v-if="canUpload" class="rp-row rp-upload">
          <div class="rp-grow">
            <strong>{{ missing.length ? '还缺第 ' + missing.join('、') + ' 页' : '答卷已齐' }}</strong>
            <p class="rp-muted">
              {{ task.state === 'pending' ? '照片自动保存，可分次上传。' : '替换照片后会重新提交答卷。' }}
            </p>
          </div>
          <label class="rp-picker" :class="{ 'is-busy': busy, 'is-quiet': handingOut }">
            <PracticeIcon name="camera" />{{ busy ? '处理中…' : '添加或替换照片' }}
            <input :disabled="busy" type="file" multiple accept="image/*" @change="choose" />
          </label>
        </div>
        <div class="rp-grid">
          <button
            v-for="n in task.pageCount"
            :key="n"
            class="rp-photo"
            :disabled="!photos[n]"
            @click="full = photos[n] || ''"
          >
            <span v-if="photos[n]"><img v-image-state :src="photos[n]" :alt="'答卷第 ' + n + ' 页'" /></span>
            <PracticeIcon v-else name="paper" />
            第 {{ n }} 页
            <small v-if="!detail.pages.includes(n)">{{
              task.state === 'canceled' ? '未上传' : '待上传'
            }}</small>
            <small v-else-if="!photos[n]">{{ error ? '暂不可用' : '读取中…' }}</small>
          </button>
        </div>
      </details>
      <div class="rp-row" v-if="task.canCancel">
        <button class="rp-flat rp-danger rp-end" :disabled="busy" @click="cancel">取消作业</button>
      </div>
      <template v-if="reviewing">
        <div class="rp-row">
          <h3 class="rp-grow">逐题核对</h3>
          <button v-if="unresolved" class="rp-soft" @click="jump(unresolved.number)">
            定位待判定题<PracticeIcon name="down" />
          </button>
        </div>
        <nav class="rp-row rp-index" aria-label="按题号查看">
          <button
            v-for="item in detail.items"
            :key="item.id"
            :data-state="item.result?.outcome"
            :aria-label="'第 ' + item.number + ' 题，' + outcomes[item.result?.outcome || 'uncertain']"
            @click="jump(item.number)"
          >
            {{ item.number }}
          </button>
        </nav>
        <article
          v-for="item in detail.items"
          :key="item.id"
          ref="results"
          :data-question="item.number"
          class="ip-panel rp-card rp-stack rp-result"
          tabindex="-1"
        >
          <div class="rp-row">
            <h3>第 {{ item.number }} 题</h3>
            <span class="rp-tag" :data-state="item.result?.outcome || 'uncertain'">{{
              outcomes[item.result?.outcome || 'uncertain']
            }}</span>
            <button
              v-if="item.result && (teacher || task.state === 'review')"
              class="rp-flat rp-end"
              :disabled="busy"
              @click="editItem(item)"
            >
              <PracticeIcon name="edit" />修正 / 重新分析
            </button>
          </div>
          <PracticeEvidence v-bind="props" :item="item" />
        </article>
        <div v-if="teacher" class="ip-panel rp-card rp-stack">
          <label class="rp-field">教师评语<textarea v-model="comment" maxlength="2000" /></label>
          <button
            class="rp-end"
            :disabled="busy || comment === (task.comment ?? '')"
            @click="act('comment', { comment })"
          >
            保存评语
          </button>
        </div>
        <div class="ip-panel rp-card" v-else-if="task.comment">
          <h3>教师评语</h3>
          <p>{{ task.comment }}</p>
        </div>
      </template>
    </template>
    <template v-if="task && (canUpload || ['submitted', 'failed', 'review'].includes(task.state))" #footer>
      <template v-if="task.state === 'pending'">
        <strong class="rp-grow">{{ missing.length ? '还缺 ' + missing.length + ' 页' : '答卷已齐' }}</strong>
        <button class="rp-primary" :disabled="busy || !!missing.length" @click="act('submit')">
          提交答卷
        </button>
      </template>
      <template v-else-if="task.state === 'review'">
        <button class="rp-flat rp-grow" v-if="unresolved" @click="jump(unresolved.number)">
          第 {{ unresolved.number }} 题待判定
        </button>
        <strong class="rp-grow" v-else>核对无误后确认</strong>
        <button class="rp-primary" :disabled="busy || !!unresolved" @click="confirmPaper">确认整卷</button>
      </template>
      <template v-else>
        <span class="rp-muted rp-grow">开始后将锁定答卷照片</span>
        <button class="rp-primary" :disabled="busy" @click="start">
          {{ task.state === 'failed' ? '重新批改' : '开始批改' }}
        </button>
      </template>
    </template>
    <template #confirm-extra>
      <label class="rp rp-pick" v-if="canceling"
        ><input type="checkbox" v-model="putBack" />将题目放回待组卷列表</label
      >
    </template>
    <PracticeDialog v-if="manual" title="选择答卷页码" panel @close="pickPage(0)">
      <p>未识别到二维码，请核对照片并选择对应的页码。</p>
      <div class="rp-row">
        <button v-for="n in task?.pageCount" :key="n" @click="pickPage(n)">
          第 {{ n }} 页{{ detail?.pages.includes(n) ? ' · 已上传' : '' }}
        </button>
      </div>
      <img class="rp-original" :src="manual" alt="待匹配的答卷照片" />
    </PracticeDialog>
    <PracticeDialog v-if="edit" ref="correction" title="修正批改结果" panel @close="!busy && (edit = null)">
      <p v-if="error" class="ip-alert" role="alert">{{ error }}</p>
      <template v-if="proposal">
        <h3>分析建议</h3>
        <p class="rp-muted">采用后将替换下列内容，保留已保存的判定和学生作答。</p>
        <div class="rp-card ip-panel rp-stack">
          <p v-for="(label, key) in fields" :key="key">
            <strong>{{ label }}</strong><br />{{ proposal.result[key] || '—' }}
          </p>
        </div>
      </template>
      <template v-else>
        <div v-for="(part, i) in edit.parts" :key="i" class="rp-card ip-panel rp-stack">
          <label class="rp-row"
            ><strong class="rp-grow">{{ part.label || '作答' }}</strong>
            <select class="ip-select" v-model="part.verdict" :disabled="busy">
              <option value="uncertain" disabled>待判定</option>
              <option value="correct">正确</option>
              <option value="wrong">错误</option>
              <option value="blank">未作答</option>
            </select>
          </label>
          <textarea v-model="part.response" aria-label="学生作答" :disabled="busy" />
        </div>
        <label class="rp-field" v-for="(label, key) in fields" :key="key"
          >{{ label }}<textarea v-model="edit[key]" :disabled="busy" />
        </label>
      </template>
      <template #footer>
        <span v-if="busy" role="status">处理中…</span>
        <template v-else-if="proposal">
          <button @click="proposal = null">放弃建议</button>
          <button class="rp-primary rp-grow" @click="act('adopt', { itemId, proposal: proposal.proposal })">
            确认采用
          </button>
        </template>
        <template v-else>
          <button @click="commit(true)">保存并重新分析</button>
          <button class="rp-primary rp-grow" @click="commit(false)">保存修正</button>
        </template>
      </template>
    </PracticeDialog>
    <PracticeDialog v-if="full" title="答卷原图" @close="full = ''">
      <div class="rp-sheet"><img v-image-state :src="full" alt="答卷" /></div>
    </PracticeDialog>
  </PracticeDialog>
</template>
<script setup lang="ts">
import PracticeIcon from './PracticeIcon.vue'
import { vImageState } from '@shared/utils/imageState'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import PracticeDialog from './PracticeDialog.vue'
import PracticeDeliver from './PracticeDeliver.vue'
import PracticeTrail from './PracticeTrail.vue'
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
const props = defineProps<Context & { id: string; fresh?: boolean; cover?: string }>()
const context: Context = { studentId: props.studentId, teacher: props.teacher, fetcher: props.fetcher }
const emit = defineEmits<{ close: [] }>()
const detail = ref<Detail>(),
  busy = ref(false),
  error = ref(''),
  putBack = ref(true),
  comment = ref(''),
  full = ref('')
const task = computed(() => detail.value?.summary)
const surface = ref<InstanceType<typeof PracticeDialog>>()
const correction = ref<InstanceType<typeof PracticeDialog>>()
const results = ref<HTMLElement[]>([])
const canceling = ref(false)
const manual = ref('')
let resolvePage: ((page: number) => void) | undefined
function pickPage(page: number) {
  manual.value = ''
  resolvePage?.(page)
  resolvePage = undefined
}
function jump(number: number) {
  const result = results.value.find((el) => el.dataset.question === String(number))
  result?.focus({ preventScroll: true })
  result?.scrollIntoView({ block: 'start' })
}
const fields = { answer: '参考答案', solution: '解析', cause: '错因', trend: '重练效果分析' } as const
const missing = computed(() =>
  Array.from({ length: task.value?.pageCount || 0 }, (_, i) => i + 1).filter(
    (n) => !detail.value?.pages.includes(n),
  ),
)
const stage = computed(() => {
  switch (task.value?.state) {
    case 'pending':
      return 0
    case 'review':
      return 2
    case 'completed':
      return 3
    default:
      return 1
  }
})
/** Nothing has come back yet, so getting the paper to the student is still the next step. */
const handingOut = computed(() => task.value?.state === 'pending' && !detail.value?.pages.length)
const reviewing = computed(() => stage.value >= 2)
const guidance = computed(() => {
  switch (task.value?.state) {
    case 'pending':
      return props.teacher
        ? '等待学生提交答卷。'
        : missing.value.length
          ? '打印试卷并在纸上作答。拍照时保留页眉二维码，系统会自动排序。'
          : '请检查照片是否清晰完整。提交后还需手动开始批改。'
    case 'submitted':
      return '答卷已提交，确认照片无误后即可开始批改。'
    case 'grading':
      return '正在批改，答卷照片已锁定。可以稍后回来查看结果。'
    case 'failed':
      return props.teacher
        ? '批改失败，请重试或联系学生检查照片。'
        : '可直接重新批改，也可以先替换不清晰的照片。'
    case 'review':
      return unresolved.value
        ? '还有题目需要判定，修正后才能确认整卷。'
        : '请对照手写作答核对批改结果，确认后将计入重练记录。'
    case 'completed':
      return '本次重练已计入错题本，点击题号查看作答与解析。'
    case 'canceled':
      return '本次作业已取消，不计入重练记录。'
  }
})
const canUpload = computed(
  () => !props.teacher && ['pending', 'submitted', 'failed'].includes(task.value?.state || ''),
)
const unresolved = computed(() =>
  detail.value?.items.find(
    (i) =>
      !i.result || i.result.outcome === 'uncertain' || i.result.parts.some((p) => p.verdict === 'uncertain'),
  ),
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
    if (task.value && task.value.state !== next.summary.state) {
      changed()
      surface.value?.top()
    }
    if (!task.value || comment.value === (task.value.comment ?? '')) {
      comment.value = next.summary.comment ?? ''
    }
    detail.value = next
    if (next.summary.state === 'grading') timer = window.setTimeout(reload, 4000)
    for (const page of next.pages) {
      if (disposed || detail.value?.summary.version !== next.summary.version) break
      if (photos.value[page]) continue
      const blob = await (await send(props, 'photo', { id: props.id, page })).blob()
      if (!disposed && detail.value?.summary.version === next.summary.version)
        photos.value[page] = URL.createObjectURL(blob)
    }
  } catch (e) {
    error.value = task.value ? '作业未完整刷新，' + message(e) : message(e)
  }
}
onMounted(reload)
onBeforeUnmount(() => {
  disposed = true
  clearTimeout(timer)
  pickPage(0)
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
    ;(correction.value ?? surface.value)?.top()
  } finally {
    busy.value = false
  }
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
async function cancel() {
  canceling.value = true
  const accepted = await surface.value?.confirmAction(
    '取消本次重练作业？',
    '取消后将无法提交答卷。',
    '确认取消作业',
  )
  canceling.value = false
  if (accepted) void act('cancel', { returnToList: putBack.value })
}
async function start() {
  if (
    await surface.value?.confirmAction(
      '开始批改？',
      '开始后将锁定照片，请先检查答卷是否完整、清晰。',
      '确认批改',
      true,
    )
  )
    void act('grade')
}
async function confirmPaper() {
  if (
    await surface.value?.confirmAction(
      '确认整卷？',
      '结果将计入重练记录。确认后只有任课教师可以修正。',
      '确认结果',
      true,
    )
  )
    void act('confirm')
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
    correction.value?.top()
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
          if (disposed) return
          page = await new Promise<number>((resolve) => {
            resolvePage = resolve
            manual.value = 'data:image/jpeg;base64,' + photo
          })
          if (!page) break
        } else if (res.duplicatePage) {
          page = res.duplicatePage
          if (
            !(await surface.value?.confirmAction(
              '替换第 ' + page + ' 页？',
              '新的照片会覆盖这一页已上传的照片。',
              '替换照片',
            ))
          )
            break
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
