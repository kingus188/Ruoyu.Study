<template>
  <ConsoleDialog :open="record !== null" title="上传记录" width="880px" :locked="busy" @close="$emit('close')">
    <template v-if="record">
      <p v-if="message" class="cx-alert" :class="tone === 'ok' ? 'cx-alert-ok' : tone === 'warn' ? 'cx-alert-warn' : ''" role="status">{{ message }}</p>
      <div v-if="!detail" class="cx-state" aria-busy="true">{{ loadFailed ? '无法加载这条记录' : '正在加载…' }}</div>

      <template v-else>
        <dl class="cx-facts">
          <div><dt>学生</dt><dd>{{ detail.studentName || detail.studentId }}</dd></div>
          <div><dt>状态</dt><dd><span class="cx-status" :class="statusTone(detail.status)">{{ uploadStatusLabel(detail.status) }}</span></dd></div>
          <div><dt>上传时间</dt><dd class="cx-num">{{ formatDateTime(detail.createdAt) }}</dd></div>
          <div v-if="detail.comments"><dt>备注</dt><dd>{{ detail.comments }}</dd></div>
          <div v-if="detail.returnReason"><dt>退回原因</dt><dd>{{ detail.returnReason }}</dd></div>
        </dl>

        <div class="status-row">
          <label class="status-field">
            <span>重置状态</span>
            <select v-model.number="targetStatus" class="cx-select">
              <option v-for="s in RESETTABLE_STATUSES" :key="s" :value="s">{{ uploadStatusLabel(s) }}</option>
            </select>
          </label>
          <button type="button" class="cx-btn" :disabled="busy || targetStatus === detail.status" @click="resetStatus">设为此状态</button>
          <span class="cx-muted status-note">设为“待处理”或“处理中”都会交给错题服务自动处理。</span>
        </div>

        <h3 class="cx-section-title section-head">
          <span>图片 <em>{{ detail.images.length }}</em></span>
          <small v-if="picked.length" class="picked-count">已选 {{ picked.length }} 张</small>
        </h3>
        <div class="images">
          <figure v-for="image in detail.images" :key="image.path" class="image" :class="{ picked: picked.includes(image.index), locked: !isMistakeImage(image) }">
            <a class="image-frame" :href="imageUrl(image.path, true)" target="_blank" rel="noopener noreferrer" :aria-label="`查看第 ${image.index + 1} 张原图`">
              <img v-image-state :src="imageUrl(image.path)" :alt="`第 ${image.index + 1} 张`" loading="lazy">
              <span v-if="!isMistakeImage(image)" class="image-type">非错题图片</span>
              <span class="image-open" aria-hidden="true"><svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M14 4h6v6"/><path d="M20 4l-8 8"/><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/></svg></span>
            </a>
            <figcaption>
              <label class="pick" :title="isMistakeImage(image) ? undefined : '不是错题图片，不能分配'">
                <input v-model="picked" type="checkbox" :value="image.index" :disabled="!isMistakeImage(image)">第 {{ image.index + 1 }} 张
              </label>
              <span class="image-actions">
                <button type="button" class="cx-icon-btn" :disabled="busy" :aria-label="`第 ${image.index + 1} 张向左转`" title="向左转" @click="rotate(image, 270)">
                  <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 9a8 8 0 1 1 1.6 7.6"/><path d="M4 4v5h5"/></svg>
                </button>
                <button type="button" class="cx-icon-btn" :disabled="busy" :aria-label="`第 ${image.index + 1} 张向右转`" title="向右转" @click="rotate(image, 90)">
                  <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 9a8 8 0 1 0-1.6 7.6"/><path d="M20 4v5h-5"/></svg>
                </button>
                <button type="button" class="cx-icon-btn is-danger" :disabled="busy" :aria-label="`删除第 ${image.index + 1} 张`" title="删除" @click="removing = image">
                  <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 7h16"/><path d="M10 11v6M14 11v6"/><path d="M6 7l1 12a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-12"/><path d="M9 7V4h6v3"/></svg>
                </button>
              </span>
            </figcaption>
          </figure>
        </div>

        <section class="assign">
          <h3 class="cx-section-title">分配为错题</h3>
          <p class="cx-muted assign-lead">勾选上面的图片，选好学科和年级后加入分组；每组会创建为一道错题。全部加好后一起提交。</p>
          <div class="group-form">
            <select v-model.number="draft.subject" class="cx-select" aria-label="学科">
              <option :value="0" disabled>学科</option>
              <option v-for="s in options?.subjects ?? []" :key="s.value" :value="s.value">{{ s.label }}</option>
            </select>
            <select v-model.number="draft.grade" class="cx-select" aria-label="年级">
              <option :value="0" disabled>年级</option>
              <option v-for="g in options?.grades ?? []" :key="g.value" :value="g.value">{{ g.label }}</option>
            </select>
            <input v-model="draft.comments" class="cx-input group-comment" maxlength="2000" placeholder="备注（可选）" aria-label="备注">
            <button type="button" class="cx-btn" :disabled="busy" @click="addGroup">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>加入分组<template v-if="picked.length">（{{ picked.length }} 张）</template>
            </button>
          </div>

          <div v-if="groups.length" class="cx-list groups">
            <div v-for="(group, i) in groups" :key="group.requestKey" class="cx-list-row">
              <span class="group-index" :class="group.state === 'created' ? 'ok' : group.state ? 'bad' : ''" aria-hidden="true">{{ i + 1 }}</span>
              <div class="group-copy">
                <strong>第 {{ i + 1 }} 组 · {{ optionLabel(options?.subjects ?? [], group.subject) }} · {{ optionLabel(options?.grades ?? [], group.grade) }}</strong>
                <span class="cx-muted">图片 {{ group.imageIndices.map(n => n + 1).join('、') }}<template v-if="group.comments"> · {{ group.comments }}</template></span>
                <span v-if="group.state" class="group-state" :class="group.state === 'created' ? 'ok' : 'bad'">{{ assignStateMessage(group.state, group.errorKind) }}</span>
              </div>
              <button v-if="group.state !== 'created'" type="button" class="cx-link cx-link-danger" :disabled="busy" @click="groups.splice(i, 1)">移除</button>
            </div>
          </div>
        </section>
      </template>
    </template>

    <template #footer>
      <button type="button" class="cx-btn" :disabled="busy" @click="$emit('close')">关闭</button>
      <button
        type="button"
        class="cx-btn cx-btn-primary"
        :disabled="busy || pending.length === 0"
        @click="assign"
      >{{ busy ? '正在处理…' : pending.length ? `提交 ${pending.length} 组` : '提交分配' }}</button>
    </template>
  </ConsoleDialog>

  <ConsoleDialog :open="removing !== null" title="删除图片" width="420px" :locked="busy" @close="removing = null">
    <p>确定从这条记录里删除第 {{ (removing?.index ?? 0) + 1 }} 张图片吗？删除后无法恢复；如果这是最后一张，整条记录也会被删除。</p>
    <template #footer>
      <button type="button" class="cx-btn" :disabled="busy" @click="removing = null">取消</button>
      <button type="button" class="cx-btn cx-btn-danger" :disabled="busy" @click="removeImage">{{ busy ? '正在删除…' : '删除' }}</button>
    </template>
  </ConsoleDialog>
</template>

<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import { computed, reactive, ref, watch } from 'vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { optionLabel, type ConsoleOption } from './students'
import {
  RESETTABLE_STATUSES, assignStateMessage, formatDateTime, imageUrl, isMistakeImage, uploadStatusLabel,
  type AssignGroup, type ConsoleUploadDetail, type ConsoleUploadImage, type ConsoleUploadRow,
} from './uploads'

const props = defineProps<{ api: ConsoleApi, record: ConsoleUploadRow | null }>()
const emit = defineEmits<{ close: [], changed: [message: string, closed: boolean] }>()

const detail = ref<ConsoleUploadDetail | null>(null)
const loadFailed = ref(false)
const options = ref<{ grades: ConsoleOption[], subjects: ConsoleOption[] } | null>(null)
const busy = ref(false)
const message = ref('')
const tone = ref<'ok' | 'warn' | 'error'>('ok')
const targetStatus = ref(1)
const picked = ref<number[]>([])
const groups = ref<AssignGroup[]>([])
const draft = reactive({ subject: 0, grade: 0, comments: '' })
const removing = ref<ConsoleUploadImage | null>(null)
// The content revision the pending groups were built against; they mean nothing on another revision.
let groupsRevision: string | null = null
let sequence = 0

const STATUS_TONES: Record<number, string> = { 1: 'cx-status--warn', 2: 'cx-status--info', 3: 'cx-status--info', 4: 'cx-status--danger', 5: 'cx-status--muted' }
const statusTone = (status: number) => STATUS_TONES[status] ?? 'cx-status--muted'
const pending = computed(() => groups.value.filter(g => g.state !== 'created'))
const base = () => `/api/console/uploads/${props.record!.studentId}/${props.record!.id}`

watch(() => props.record, (record) => {
  sequence++
  detail.value = null
  loadFailed.value = false
  message.value = ''
  picked.value = []
  groups.value = []
  groupsRevision = null
  removing.value = null
  if (!record) return
  void load()
  if (!options.value) {
    props.api.get<{ grades: ConsoleOption[], subjects: ConsoleOption[] }>('/api/console/students/options')
      .then(o => { options.value = o })
      .catch(e => { show(`学科和年级列表没有加载：${consoleErrorMessage(e)}`, 'error') })
  }
})

function show(text: string, kind: 'ok' | 'warn' | 'error') {
  message.value = text
  tone.value = kind
}

async function load() {
  const current = ++sequence
  try {
    const data = await props.api.get<ConsoleUploadDetail>(base())
    if (current !== sequence) return
    const changed = detail.value !== null && detail.value.contentRevision !== data.contentRevision
    detail.value = data
    loadFailed.value = false
    targetStatus.value = RESETTABLE_STATUSES.includes(data.status) ? data.status : 1
    if (changed) {
      // Positions may now mean other images: selections and unsent groups are dropped.
      picked.value = []
      const dropped = groups.value.filter(g => g.state !== 'created').length
      groups.value = groups.value.filter(g => g.state === 'created')
      groupsRevision = null
      if (dropped > 0) show(`记录内容已经变化，${dropped} 个未提交的分组已清空，请重新选择图片`, 'warn')
    }
  } catch (e) {
    if (current !== sequence) return
    loadFailed.value = true
    show(consoleErrorMessage(e), 'error')
  }
}

async function run(action: () => Promise<string | null>) {
  busy.value = true
  try {
    message.value = ''
    const done = await action()
    // A warning from the reload (dropped groups, failed load) stays visible.
    if (done && !message.value) show(done, 'ok')
  } catch (e) {
    show(consoleErrorMessage(e), 'error')
  } finally {
    busy.value = false
  }
}

function resetStatus() {
  void run(async () => {
    await props.api.post(`${base()}/reset-status`, { targetStatus: targetStatus.value })
    await load()
    emit('changed', `已把记录设为“${uploadStatusLabel(targetStatus.value)}”`, false)
    return '状态已更新'
  })
}

function rotate(image: ConsoleUploadImage, rotation: number) {
  void run(async () => {
    await props.api.post(`${base()}/rotate`, { imageIndex: image.index, rotation, expectedPath: image.path })
    await load()
    return `第 ${image.index + 1} 张已旋转`
  })
}

function removeImage() {
  const image = removing.value
  if (image === null) return
  void run(async () => {
    const result = await props.api.del<{ recordDeleted: boolean }>(`${base()}/images/${image.index}?path=${encodeURIComponent(image.path)}`)
    removing.value = null
    if (result.recordDeleted) {
      emit('changed', '最后一张图片已删除，整条记录也已删除', true)
      return null
    }
    await load()
    emit('changed', `已删除第 ${image.index + 1} 张图片`, false)
    return `已删除第 ${image.index + 1} 张图片`
  })
}

function addGroup() {
  if (picked.value.length === 0) { show('请先勾选图片', 'error'); return }
  if (!draft.subject || !draft.grade) { show('请选择学科和年级', 'error'); return }
  if (groups.value.every(g => g.state === 'created')) groupsRevision = detail.value?.contentRevision ?? null
  groups.value.push({
    requestKey: crypto.randomUUID(),
    subject: draft.subject,
    grade: draft.grade,
    imageIndices: [...picked.value].sort((a, b) => a - b),
    comments: draft.comments.trim(),
  })
  picked.value = []
  draft.comments = ''
  message.value = ''
}

function assign() {
  const current = detail.value
  if (!current) return
  const sending = pending.value
  void run(async () => {
    const result = await props.api.post<{ completed: boolean, groups: Array<{ requestKey: string, state: AssignGroup['state'], errorKind: string | null }> }>(
      `${base()}/assign`,
      {
        contentRevision: groupsRevision ?? current.contentRevision,
        groups: sending.map(g => ({ requestKey: g.requestKey, subject: g.subject, grade: g.grade, imageIndices: g.imageIndices, comments: g.comments || null })),
      })
    for (const outcome of result.groups) {
      const group = groups.value.find(g => g.requestKey === outcome.requestKey)
      if (group) {
        group.state = outcome.state
        group.errorKind = outcome.errorKind
      }
    }
    emit('changed', result.completed ? '错题已创建' : '部分分组没有创建成功', false)
    if (result.completed) return `已创建 ${sending.length} 组错题`
    show('部分分组没有创建成功，可以处理后重新提交剩下的分组', 'warn')
    return null
  })
}
</script>

<style scoped>
.status-row {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 10px;
  padding: 10px 12px;
  border: 1px dashed var(--color-border);
  border-radius: 12px;
}

.status-field {
  display: inline-flex;
  align-items: center;
  gap: 10px;
  color: var(--color-text-secondary);
  font-size: 12.5px;
  font-weight: 500;
}

.status-note {
  flex: 1 1 220px;
  font-size: 12px;
}

.section-head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  margin-top: 22px;
}

.section-head em {
  margin-left: 4px;
  color: var(--color-text-muted);
  font-style: normal;
  font-weight: 500;
}

.picked-count {
  color: var(--color-brand);
  font-size: 12px;
  font-weight: 500;
}

.images {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(168px, 1fr));
  gap: 12px;
}

.image {
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--paper-high);
  overflow: hidden;
  transition: border-color 0.15s ease, box-shadow 0.15s ease;
}

.image:hover {
  border-color: var(--color-border-hover);
}

.image.picked {
  border-color: var(--color-brand);
  box-shadow: 0 0 0 2px color-mix(in srgb, var(--color-brand) 30%, transparent);
}

.image-frame {
  position: relative;
  display: block;
  background: var(--color-surface-subtle);
}

.image-frame img {
  display: block;
  width: 100%;
  height: 168px;
  object-fit: contain;
}

.image-frame:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: -2px;
}

.image-type {
  position: absolute;
  left: 8px;
  top: 8px;
  padding: 2px 8px;
  border-radius: var(--radius-full);
  background: rgba(24, 34, 28, 0.66);
  color: #fbf8f0;
  font-size: 11px;
}

.image-open {
  position: absolute;
  right: 8px;
  top: 8px;
  width: 26px;
  height: 26px;
  display: grid;
  place-items: center;
  border-radius: 7px;
  background: rgba(251, 248, 240, 0.92);
  color: var(--ink);
  opacity: 0;
  transition: opacity 0.15s ease;
}

.image-frame:hover .image-open,
.image-frame:focus-visible .image-open {
  opacity: 1;
}

.image figcaption {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 4px;
  padding: 6px 6px 6px 10px;
  border-top: 1px solid var(--color-border-subtle);
  font-size: 12.5px;
}

.pick {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  cursor: pointer;
  font-weight: 500;
}

.pick input {
  width: 15px;
  height: 15px;
  margin: 0;
  accent-color: var(--color-brand);
}

.image.locked .pick {
  color: var(--color-text-muted);
  cursor: not-allowed;
}

.image-actions {
  display: inline-flex;
}

.image-actions .cx-icon-btn {
  width: 28px;
  height: 28px;
}

.assign {
  margin-top: 22px;
  padding: 16px;
  border-radius: 14px;
  background: color-mix(in srgb, var(--paper) 55%, var(--paper-high));
}

.assign .cx-section-title {
  margin-top: 0;
}

.assign-lead {
  font-size: 12.5px;
  line-height: 1.7;
}

.group-form {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 12px;
}

.group-comment {
  flex: 1 1 200px;
}

.groups {
  margin-top: 12px;
}

.groups .cx-list-row {
  justify-content: flex-start;
}

.group-index {
  width: 26px;
  height: 26px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 50%;
  background: color-mix(in srgb, var(--ink) 7%, transparent);
  color: var(--color-text-secondary);
  font-size: 12px;
  font-weight: 600;
}

.group-index.ok {
  background: var(--color-accent-green-bg);
  color: var(--color-accent-green);
}

.group-index.bad {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

.group-copy {
  flex: 1;
  min-width: 0;
}

.group-copy .cx-muted {
  display: block;
  font-size: 12px;
}

.group-state {
  display: block;
  margin-top: 2px;
  font-size: 12px;
}

.group-state.ok {
  color: var(--color-accent-green);
}

.group-state.bad {
  color: var(--color-accent-red);
}

@media (max-width: 640px) {
  .images {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 8px;
  }

  .image-frame img {
    height: 132px;
  }

  .image figcaption {
    flex-wrap: wrap;
    padding-left: 8px;
  }

  .image-open {
    opacity: 1;
  }

  .assign {
    margin-inline: -4px;
    padding: 14px 12px;
  }
}
</style>
