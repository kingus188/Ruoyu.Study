<template>
  <ConsoleDialog :open="record !== null" title="上传记录" width="1080px" :locked="busy" @close="requestClose">
    <template v-if="record">
      <p v-if="message" class="cx-alert dialog-alert" :class="tone === 'ok' ? 'cx-alert-ok' : tone === 'warn' ? 'cx-alert-warn' : ''" role="status">{{ message }}</p>
      <div v-if="!detail" class="cx-state" :aria-busy="!loadFailed">
        <template v-if="loadFailed">
          <strong>无法加载这条记录</strong>
          <button type="button" class="cx-btn" @click="load">重试</button>
        </template>
        <div v-else class="loading-grid" aria-label="正在加载"><span v-for="n in 4" :key="n"></span></div>
      </div>

      <div v-else class="record">
        <!-- Images: click to select, Shift+click for a run, the corner button to enlarge. -->
        <section class="record-images" aria-labelledby="record-images-title">
          <header class="images-head">
            <h3 id="record-images-title" class="images-title">
              图片 <span class="cx-num">{{ detail.images.length }}</span>
              <small v-if="detail.images.length">可分配 {{ selectableCount }} 张</small>
            </h3>
            <span class="images-tools">
              <button v-if="picked.length" type="button" class="cx-link" @click="picked = []">取消选择</button>
              <button v-else-if="selectableCount" type="button" class="cx-link" :disabled="busy" @click="pickAll">全选可分配的</button>
            </span>
          </header>

          <p v-if="detail.images.length === 0" class="cx-muted no-images">这条记录没有图片。</p>
          <ul v-else class="tiles">
            <li
              v-for="(image, position) in detail.images"
              :key="image.path"
              class="tile"
              :class="[{
                'is-picked': picked.includes(image.index),
                'is-locked': !isMistakeImage(image),
                'is-grouped': owners.has(image.index),
                'is-created': groupOf(image)?.state === 'created',
              }, owners.has(image.index) ? toneClass(owners.get(image.index)! - 1) : '']"
            >
              <button
                type="button"
                class="tile-hit"
                :disabled="!selectable(image)"
                :aria-pressed="picked.includes(image.index)"
                :aria-label="tileLabel(image)"
                @click="toggle(image, $event)"
              >
                <img v-image-state :src="imageUrl(image.path)" :alt="`第 ${image.index + 1} 张`" loading="lazy">
              </button>
              <span class="tile-check" aria-hidden="true">
                <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
              </span>
              <span v-if="owners.has(image.index)" class="tile-badge group-badge">
                <svg v-if="groupOf(image)?.state === 'created'" width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
                第 {{ owners.get(image.index) }} 组
              </span>
              <span v-else-if="!isMistakeImage(image)" class="tile-badge type-badge">非错题图片</span>
              <button type="button" class="tile-zoom" :aria-label="`放大查看第 ${image.index + 1} 张`" title="放大查看" @click="openViewer(position)">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15 4h5v5M9 20H4v-5M20 4l-6 6M4 20l6-6"/></svg>
              </button>
              <div class="tile-foot">
                <span class="tile-no cx-num">第 {{ image.index + 1 }} 张</span>
                <span class="tile-tools">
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
              </div>
            </li>
          </ul>
          <p v-if="pending.length" class="cx-muted rotate-note">旋转或删除图片会改变记录内容，还没提交的分组需要重新建。</p>
        </section>

        <aside class="record-side">
          <section class="side-card who-card">
            <div class="cx-who">
              <span class="cx-avatar" :class="avatarTone(detail.studentId)" aria-hidden="true">{{ (detail.studentName || '?').slice(0, 1) }}</span>
              <span class="cx-who-copy">
                <strong>{{ detail.studentName || '未知学生' }}</strong>
                <small class="cx-mono">{{ detail.studentId.slice(0, 8) }}</small>
              </span>
              <span class="cx-status who-status" :class="uploadStatusTone(detail.status)">{{ uploadStatusLabel(detail.status) }}</span>
            </div>
            <dl class="record-facts">
              <div><dt>上传时间</dt><dd class="cx-num">{{ formatDateTime(detail.createdAt) }}</dd></div>
              <div v-if="detail.comments"><dt>备注</dt><dd>{{ detail.comments }}</dd></div>
              <div v-if="detail.returnReason"><dt>退回原因</dt><dd class="return-reason">{{ detail.returnReason }}</dd></div>
            </dl>
          </section>

          <section class="side-card" aria-labelledby="record-status-title">
            <h3 id="record-status-title" class="side-title">处理状态</h3>
            <div class="status-seg" role="group" aria-label="选择要设置的状态">
              <button
                v-for="s in RESETTABLE_STATUSES"
                :key="s"
                type="button"
                class="seg-btn"
                :aria-pressed="targetStatus === s"
                :disabled="busy"
                @click="targetStatus = s"
              >{{ uploadStatusLabel(s) }}<small v-if="detail.status === s">当前</small></button>
            </div>
            <template v-if="targetStatus !== detail.status">
              <button type="button" class="cx-btn status-apply" :disabled="busy" @click="resetStatus">改为“{{ uploadStatusLabel(targetStatus) }}”</button>
              <p class="side-note">待处理和处理中都会交给错题服务自动处理。</p>
            </template>
          </section>

          <section class="side-card assign" aria-labelledby="record-assign-title">
            <h3 id="record-assign-title" class="side-title">分配为错题<small>每组建成一道错题</small></h3>
            <p class="selection" :class="{ 'is-empty': picked.length === 0 }" aria-live="polite">
              <template v-if="picked.length">已选 <b class="cx-num">{{ picked.length }}</b> 张 · 第 {{ positionRuns(picked.map(i => i + 1)) }} 张</template>
              <template v-else-if="selectableCount">点选左侧图片，按住 Shift 可以连续选择</template>
              <template v-else>没有可以再分配的错题图片</template>
            </p>
            <template v-if="selectableCount || picked.length">
              <div class="assign-fields">
                <select v-model.number="draft.subject" class="cx-select" aria-label="学科">
                  <option :value="0" disabled>学科</option>
                  <option v-for="s in options?.subjects ?? []" :key="s.value" :value="s.value">{{ s.label }}</option>
                </select>
                <select v-model.number="draft.grade" class="cx-select" aria-label="年级">
                  <option :value="0" disabled>年级</option>
                  <option v-for="g in options?.grades ?? []" :key="g.value" :value="g.value">{{ g.label }}</option>
                </select>
                <input v-model="draft.comments" class="cx-input group-comment" maxlength="2000" placeholder="备注（可选）" aria-label="备注" @keydown.enter.prevent="addGroup">
              </div>
              <button type="button" class="cx-btn add-group" :class="{ 'is-ready': !assignHint }" :disabled="busy || assignHint !== ''" @click="addGroup">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>
                加为第 {{ groups.length + 1 }} 组
              </button>
              <p v-if="assignHint && picked.length" class="side-note">{{ assignHint }}</p>
            </template>

            <ol v-if="groups.length" ref="groupList" class="groups">
              <li v-for="(group, i) in groups" :key="group.requestKey" class="group" :class="[toneClass(i), group.state ? `is-${group.state === 'created' ? 'ok' : 'bad'}` : '']">
                <span class="group-no cx-num" aria-hidden="true">
                  <svg v-if="group.state === 'created'" width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
                  <template v-else>{{ i + 1 }}</template>
                </span>
                <div class="group-copy">
                  <strong>{{ optionLabel(options?.subjects ?? [], group.subject) }} · {{ optionLabel(options?.grades ?? [], group.grade) }}</strong>
                  <span class="group-meta">第 {{ positionRuns(group.imageIndices.map(n => n + 1)) }} 张<template v-if="group.comments"> · {{ group.comments }}</template></span>
                  <span v-if="group.state" class="group-state">{{ assignStateMessage(group.state, group.errorKind) }}</span>
                </div>
                <button
                  v-if="group.state !== 'created'"
                  type="button"
                  class="cx-icon-btn group-remove"
                  :disabled="busy"
                  :aria-label="`移除第 ${i + 1} 组`"
                  title="移除这组"
                  @click="removeGroup(i)"
                >
                  <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
                </button>
              </li>
            </ol>
          </section>
        </aside>

        <!-- Enlarged image: ←/→ to move, Esc to go back to the record. -->
        <div
          v-if="viewed"
          ref="viewerEl"
          class="viewer"
          role="dialog"
          aria-modal="true"
          :aria-label="`第 ${viewed.index + 1} 张图片`"
          tabindex="-1"
          @keydown.tab.stop="trapViewer"
        >
          <header class="viewer-bar">
            <span class="viewer-title cx-num">
              第 {{ viewed.index + 1 }} 张<small>/ {{ detail.images.length }}</small>
              <span v-if="owners.has(viewed.index)" class="viewer-tag">第 {{ owners.get(viewed.index) }} 组</span>
              <span v-else-if="!isMistakeImage(viewed)" class="viewer-tag">非错题图片</span>
            </span>
            <span class="viewer-tools">
              <button type="button" class="viewer-btn" :disabled="busy" aria-label="向左转" title="向左转" @click="rotate(viewed, 270)">
                <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 9a8 8 0 1 1 1.6 7.6"/><path d="M4 4v5h5"/></svg>
              </button>
              <button type="button" class="viewer-btn" :disabled="busy" aria-label="向右转" title="向右转" @click="rotate(viewed, 90)">
                <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M20 9a8 8 0 1 0-1.6 7.6"/><path d="M20 4v5h-5"/></svg>
              </button>
              <a class="viewer-btn" :href="imageUrl(viewed.path, true)" target="_blank" rel="noopener noreferrer" aria-label="在新标签页打开原图" title="在新标签页打开原图">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M14 4h6v6"/><path d="M20 4l-8 8"/><path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5"/></svg>
              </a>
              <button type="button" class="viewer-btn" aria-label="返回记录" title="返回记录（Esc）" @click="closeViewer">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
              </button>
            </span>
          </header>
          <div class="viewer-stage">
            <button type="button" class="viewer-step" :disabled="viewing === 0" aria-label="上一张" @click="step(-1)">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
            </button>
            <div class="viewer-frame">
              <img v-image-state :src="imageUrl(viewed.path, true)" :alt="`第 ${viewed.index + 1} 张原图`">
            </div>
            <button type="button" class="viewer-step" :disabled="viewing === detail.images.length - 1" aria-label="下一张" @click="step(1)">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
            </button>
          </div>
          <footer class="viewer-foot">
            <button
              v-if="selectable(viewed)"
              type="button"
              class="cx-btn viewer-pick"
              :class="{ 'is-on': picked.includes(viewed.index) }"
              :aria-pressed="picked.includes(viewed.index)"
              @click="toggle(viewed)"
            >
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>
              {{ picked.includes(viewed.index) ? '已选中' : '选中这张' }}
            </button>
            <span class="viewer-hint">← → 切换 · Esc 返回</span>
          </footer>
        </div>
      </div>
    </template>

    <template #footer>
      <span v-if="pending.length" class="foot-summary"><b class="cx-num">{{ pending.length }}</b> 组待提交 · 共 {{ pendingImageCount }} 张</span>
      <button type="button" class="cx-btn" :disabled="busy" @click="requestClose">关闭</button>
      <button
        ref="submitButton"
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

  <ConsoleDialog :open="confirmingClose" title="放弃未提交的分组？" width="420px" @close="confirmingClose = false">
    <p>还有 {{ pending.length }} 组没有提交。关闭后这些分组会丢失，图片不会建成错题。</p>
    <template #footer>
      <button type="button" class="cx-btn" @click="confirmingClose = false">继续分配</button>
      <button type="button" class="cx-btn cx-btn-danger" @click="discardAndClose">放弃并关闭</button>
    </template>
  </ConsoleDialog>
</template>

<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import { computed, nextTick, onBeforeUnmount, reactive, ref, watch } from 'vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { avatarTone } from '@shared/composables/useConsoleCopy'
import { optionLabel, type ConsoleOption } from './students'
import {
  GROUP_TONES, RESETTABLE_STATUSES, assignStateMessage, formatDateTime, groupOfImages, imageUrl, isMistakeImage,
  positionRuns, positionsBetween, uploadStatusLabel, uploadStatusTone,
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
const confirmingClose = ref(false)
const viewing = ref<number | null>(null)
const viewerEl = ref<HTMLElement | null>(null)
const groupList = ref<HTMLElement | null>(null)
const submitButton = ref<HTMLButtonElement | null>(null)
// The content revision the pending groups were built against; they mean nothing on another revision.
let groupsRevision: string | null = null
// The last image clicked, where a Shift+click run starts.
let anchor: number | null = null
let viewerOpener: HTMLElement | null = null
let sequence = 0

const pending = computed(() => groups.value.filter(g => g.state !== 'created'))
const pendingImageCount = computed(() => pending.value.reduce((sum, g) => sum + g.imageIndices.length, 0))
// Created groups whose positions refer to an earlier content revision; they no longer hold any image.
const staleGroups = ref(new Set<string>())
// An image belongs to one group at most, pending or created on this revision.
const owners = computed(() => groupOfImages(groups.value.map(g => (staleGroups.value.has(g.requestKey) ? { imageIndices: [] } : g))))
const selectable = (image: ConsoleUploadImage) => isMistakeImage(image) && !owners.value.has(image.index)
const selectableCount = computed(() => detail.value?.images.filter(selectable).length ?? 0)
const groupOf = (image: ConsoleUploadImage) => {
  const owner = owners.value.get(image.index)
  return owner ? groups.value[owner - 1] : undefined
}
const toneClass = (i: number) => `tone-${(i % GROUP_TONES) + 1}`
const viewed = computed(() => (viewing.value === null ? null : detail.value?.images[viewing.value] ?? null))
const assignHint = computed(() => {
  if (picked.value.length === 0) return '先选择图片'
  if (!draft.subject || !draft.grade) return '再选好学科和年级'
  return ''
})
const base = () => `/api/console/uploads/${props.record!.studentId}/${props.record!.id}`

watch(() => props.record, (record) => {
  sequence++
  detail.value = null
  loadFailed.value = false
  message.value = ''
  picked.value = []
  groups.value = []
  staleGroups.value = new Set()
  groupsRevision = null
  removing.value = null
  confirmingClose.value = false
  viewing.value = null
  anchor = null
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

function tileLabel(image: ConsoleUploadImage) {
  const owner = owners.value.get(image.index)
  if (owner) return `第 ${image.index + 1} 张，已在第 ${owner} 组`
  if (!isMistakeImage(image)) return `第 ${image.index + 1} 张，不是错题图片，不能分配`
  return `选择第 ${image.index + 1} 张`
}

function toggle(image: ConsoleUploadImage, event?: MouseEvent) {
  if (!selectable(image)) return
  const images = detail.value?.images ?? []
  if (event?.shiftKey && anchor !== null && anchor !== image.index) {
    const run = positionsBetween(anchor, image.index)
      .filter(index => images.some(i => i.index === index && selectable(i)))
    picked.value = [...new Set([...picked.value, ...run])]
  } else if (picked.value.includes(image.index)) {
    picked.value = picked.value.filter(i => i !== image.index)
  } else {
    picked.value = [...picked.value, image.index]
  }
  anchor = image.index
}

function pickAll() {
  picked.value = (detail.value?.images ?? []).filter(selectable).map(i => i.index)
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
    if (viewing.value !== null && viewing.value >= data.images.length) viewing.value = data.images.length ? data.images.length - 1 : null
    if (changed) {
      // Positions may now mean other images: selections and unsent groups are dropped.
      picked.value = []
      anchor = null
      const dropped = groups.value.filter(g => g.state !== 'created').length
      groups.value = groups.value.filter(g => g.state === 'created')
      staleGroups.value = new Set(groups.value.map(g => g.requestKey))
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
  if (picked.value.length === 0) { show('请先选择图片', 'error'); return }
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
  anchor = null
  draft.comments = ''
  message.value = ''
  void nextTick(() => {
    groupList.value?.lastElementChild?.scrollIntoView({ block: 'nearest' })
    // With every image grouped the form folds away; focus goes on to submitting instead of the page.
    if (document.activeElement === document.body) submitButton.value?.focus()
  })
}

function removeGroup(i: number) {
  groups.value.splice(i, 1)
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

// ---------- Closing with unsent groups ----------

function requestClose() {
  if (busy.value) return
  if (pending.value.length > 0) confirmingClose.value = true
  else emit('close')
}

function discardAndClose() {
  confirmingClose.value = false
  emit('close')
}

// ---------- Enlarged image ----------

async function openViewer(position: number) {
  viewerOpener = document.activeElement instanceof HTMLElement ? document.activeElement : null
  viewing.value = position
  await nextTick()
  viewerEl.value?.focus()
}

function closeViewer() {
  viewing.value = null
  viewerOpener?.focus()
  viewerOpener = null
}

// Keys work wherever focus is (a button under it can disappear), and Esc stops here so the
// record stays open.
function onViewerKey(event: KeyboardEvent) {
  if (viewing.value === null || removing.value !== null) return
  if (event.key === 'Escape') closeViewer()
  else if (event.key === 'ArrowLeft') step(-1)
  else if (event.key === 'ArrowRight') step(1)
  else return
  event.preventDefault()
  event.stopPropagation()
  if (!viewerEl.value?.contains(document.activeElement)) viewerEl.value?.focus()
}

watch(viewing, (value, old) => {
  if (value !== null && old === null) window.addEventListener('keydown', onViewerKey, true)
  else if (value === null) window.removeEventListener('keydown', onViewerKey, true)
})

onBeforeUnmount(() => window.removeEventListener('keydown', onViewerKey, true))

function step(delta: number) {
  if (viewing.value === null || !detail.value) return
  viewing.value = Math.min(detail.value.images.length - 1, Math.max(0, viewing.value + delta))
}

/** Keeps Tab inside the enlarged image while it is open. */
function trapViewer(event: KeyboardEvent) {
  const items = [...(viewerEl.value?.querySelectorAll<HTMLElement>('a[href], button:not([disabled])') ?? [])]
  if (items.length === 0) return
  const first = items[0]
  const last = items[items.length - 1]
  const activeElement = document.activeElement
  if (event.shiftKey && (activeElement === first || activeElement === viewerEl.value)) {
    event.preventDefault()
    last.focus()
  } else if (!event.shiftKey && activeElement === last) {
    event.preventDefault()
    first.focus()
  }
}
</script>

<style scoped>
.dialog-alert {
  margin-bottom: 14px;
}

.loading-grid {
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  gap: 12px;
  width: 100%;
}

.loading-grid span {
  aspect-ratio: 3 / 4;
  border-radius: 12px;
  background: linear-gradient(100deg, var(--color-surface-subtle) 30%, var(--paper-high) 50%, var(--color-surface-subtle) 70%);
  background-size: 300% 100%;
  animation: record-shimmer 1.4s ease-in-out infinite;
}

@keyframes record-shimmer {
  from { background-position: 100% 0; }
  to { background-position: 0 0; }
}

/* ---------- Layout ---------- */

.record {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 300px;
  align-items: start;
  gap: 22px;
  /* Steady height, so the dialog does not jump as groups are added. */
  min-height: min(560px, calc(100dvh - 220px));
}

/* The side panel stays in view while a long record scrolls, and scrolls on its own if it is taller. */
.record-side {
  position: sticky;
  top: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;
  max-height: calc(100dvh - 200px);
  margin: -2px -6px -2px 0;
  padding: 2px 6px 2px 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  scrollbar-width: thin;
}

/* ---------- Images ---------- */

.images-head {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 10px;
  margin-bottom: 10px;
}

.images-title {
  margin: 0;
  color: var(--color-text-primary);
  font-size: 14px;
  font-weight: 600;
}

.images-title .cx-num {
  margin-left: 2px;
  color: var(--color-text-muted);
  font-weight: 500;
}

.images-title small {
  margin-left: 10px;
  color: var(--color-text-muted);
  font-size: 12px;
  font-weight: 400;
}

.images-tools .cx-link {
  font-size: 12.5px;
}

.no-images {
  padding: 32px 0;
  text-align: center;
}

.tiles {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(138px, 1fr));
  gap: 12px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.tile {
  --tile-accent: var(--color-brand);
  position: relative;
  display: flex;
  flex-direction: column;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--paper-high);
  overflow: hidden;
  transition: border-color 0.15s ease, box-shadow 0.15s ease, transform 0.15s ease;
}

.tile:hover {
  border-color: var(--color-border-hover);
}

.tile-hit {
  position: relative;
  display: block;
  width: 100%;
  padding: 0;
  border: 0;
  background: var(--color-surface-subtle);
  cursor: pointer;
}

.tile-hit img {
  display: block;
  width: 100%;
  aspect-ratio: 3 / 4;
  object-fit: contain;
  transition: opacity 0.15s ease, transform 0.2s ease;
}

.tile-hit:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: -2px;
}

.tile-hit:disabled {
  cursor: default;
}

.tile.is-locked .tile-hit img {
  opacity: 0.5;
  filter: grayscale(0.6);
}

.tile.is-picked {
  border-color: var(--color-brand);
  box-shadow: 0 0 0 2px color-mix(in srgb, var(--color-brand) 35%, transparent);
}

.tile.is-picked .tile-hit img {
  transform: scale(0.94);
}

.tile.is-grouped {
  border-color: color-mix(in srgb, var(--tile-accent) 60%, var(--color-border));
}

.tile.is-grouped .tile-hit {
  background: color-mix(in srgb, var(--tile-accent) 10%, var(--color-surface-subtle));
}

.tile.is-grouped .tile-hit img {
  opacity: 0.72;
}

.tile-check {
  position: absolute;
  top: 8px;
  left: 8px;
  width: 22px;
  height: 22px;
  display: grid;
  place-items: center;
  border: 1.5px solid color-mix(in srgb, var(--ink) 30%, transparent);
  border-radius: 50%;
  background: color-mix(in srgb, var(--paper-high) 88%, transparent);
  color: transparent;
  pointer-events: none;
  transition: background 0.15s ease, border-color 0.15s ease, color 0.15s ease, opacity 0.15s ease;
}

.tile.is-locked .tile-check,
.tile.is-grouped .tile-check {
  display: none;
}

.tile:not(.is-picked) .tile-check {
  opacity: 0;
}

.tile:hover .tile-check,
.tile:focus-within .tile-check {
  opacity: 1;
}

.tile.is-picked .tile-check {
  border-color: var(--color-brand);
  background: var(--color-brand);
  color: var(--paper-high);
}

.tile-badge {
  position: absolute;
  top: 8px;
  left: 8px;
  display: inline-flex;
  align-items: center;
  gap: 4px;
  height: 22px;
  padding: 0 8px;
  border-radius: var(--radius-full);
  font-size: 11.5px;
  font-weight: 600;
  pointer-events: none;
}

.group-badge {
  background: var(--tile-accent);
  color: var(--paper-high);
}

.type-badge {
  background: rgba(24, 34, 28, 0.66);
  color: #fbf8f0;
  font-weight: 500;
}

.tile-zoom {
  position: absolute;
  top: 8px;
  right: 8px;
  width: 28px;
  height: 28px;
  display: grid;
  place-items: center;
  padding: 0;
  border: 1px solid color-mix(in srgb, var(--ink) 12%, transparent);
  border-radius: 8px;
  background: color-mix(in srgb, var(--paper-high) 92%, transparent);
  color: var(--ink);
  cursor: zoom-in;
  opacity: 0;
  transition: opacity 0.15s ease, background 0.15s ease;
}

.tile:hover .tile-zoom,
.tile-zoom:focus-visible {
  opacity: 1;
}

.tile-zoom:hover {
  background: var(--paper-high);
}

.tile-zoom:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.tile-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 4px;
  padding: 4px 4px 4px 10px;
  border-top: 1px solid var(--color-border-subtle);
}

.tile-no {
  color: var(--color-text-secondary);
  font-size: 12.5px;
  font-weight: 500;
  white-space: nowrap;
}

.tile.is-picked .tile-no {
  color: var(--color-brand);
  font-weight: 600;
}

.tile-tools {
  display: inline-flex;
}

.tile-tools .cx-icon-btn {
  width: 28px;
  height: 28px;
}

.rotate-note {
  margin: 10px 0 0;
  font-size: 12px;
}

/* Group colors, shared by the tile badges and the group list. */
.tone-1 { --tile-accent: var(--color-accent-blue); }
.tone-2 { --tile-accent: var(--color-accent-plum); }
.tone-3 { --tile-accent: var(--color-accent-orange); }
.tone-4 { --tile-accent: var(--color-accent-green); }
.tone-5 { --tile-accent: var(--color-accent-violet); }
.tone-6 { --tile-accent: var(--color-accent-yellow); }

/* ---------- Side panel ---------- */

.side-card {
  padding: 14px;
  border: 1px solid var(--color-border-subtle);
  border-radius: 14px;
  background: color-mix(in srgb, var(--paper) 50%, var(--paper-high));
}

.who-card .cx-who {
  gap: 10px;
}

.who-card .cx-who-copy {
  flex: 1;
  min-width: 0;
}

.who-status {
  flex: none;
  align-self: center;
}

.record-facts {
  display: grid;
  gap: 6px;
  margin: 12px 0 0;
  padding-top: 10px;
  border-top: 1px dashed var(--color-border);
  font-size: 12.5px;
}

.record-facts > div {
  display: grid;
  grid-template-columns: 56px minmax(0, 1fr);
  gap: 8px;
}

.record-facts dt {
  color: var(--color-text-muted);
}

.record-facts dd {
  margin: 0;
  color: var(--color-text-primary);
  overflow-wrap: anywhere;
}

.return-reason {
  color: var(--color-accent-orange);
}

.side-title {
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px;
  margin: 0 0 10px;
  color: var(--color-text-primary);
  font-size: 13.5px;
  font-weight: 600;
}

.side-title small {
  color: var(--color-text-muted);
  font-size: 11.5px;
  font-weight: 400;
}

.side-note {
  margin: 8px 0 0;
  color: var(--color-text-muted);
  font-size: 12px;
  line-height: 1.6;
}

.status-seg {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 2px;
  padding: 3px;
  border-radius: 10px;
  background: color-mix(in srgb, var(--ink) 6%, transparent);
}

.seg-btn {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  min-height: 34px;
  padding: 3px 4px;
  border: 0;
  border-radius: 8px;
  background: transparent;
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 12.5px;
  font-weight: 500;
  line-height: 1.25;
  cursor: pointer;
  transition: background 0.15s ease, color 0.15s ease, box-shadow 0.15s ease;
}

.seg-btn small {
  color: var(--color-text-muted);
  font-size: 10.5px;
  font-weight: 400;
}

.seg-btn:hover:not(:disabled):not([aria-pressed='true']) {
  color: var(--color-text-primary);
}

.seg-btn[aria-pressed='true'] {
  background: var(--paper-high);
  box-shadow: 0 1px 2px rgba(24, 34, 28, 0.12);
  color: var(--color-text-primary);
  font-weight: 600;
}

.seg-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.status-apply {
  width: 100%;
  margin-top: 8px;
}

/* ---------- Assignment ---------- */

.selection {
  margin: 0 0 10px;
  padding: 8px 10px;
  border-radius: 9px;
  background: color-mix(in srgb, var(--color-brand) 8%, var(--paper-high));
  color: var(--color-brand);
  font-size: 12.5px;
  line-height: 1.5;
}

.selection b {
  font-size: 14px;
}

.selection.is-empty {
  background: color-mix(in srgb, var(--ink) 4%, transparent);
  color: var(--color-text-muted);
}

.assign-fields {
  display: grid;
  grid-template-columns: minmax(0, 0.8fr) minmax(0, 1.2fr);
  gap: 8px;
}

.assign-fields .cx-select {
  min-width: 0;
}

.group-comment {
  grid-column: 1 / -1;
}

.add-group {
  width: 100%;
  margin-top: 8px;
}

.add-group.is-ready {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 9%, var(--paper-high));
  color: var(--color-brand);
}

.groups {
  display: flex;
  flex-direction: column;
  gap: 6px;
  margin: 12px 0 0;
  padding: 0;
  list-style: none;
}

.group {
  display: flex;
  align-items: flex-start;
  gap: 10px;
  padding: 8px 6px 8px 8px;
  border: 1px solid var(--color-border-subtle);
  border-left: 3px solid var(--tile-accent);
  border-radius: 10px;
  background: var(--paper-high);
  animation: group-in 0.22s var(--ease-out-quart, ease);
}

@keyframes group-in {
  from { opacity: 0; transform: translateY(-4px); }
}

.group-no {
  width: 22px;
  height: 22px;
  flex: none;
  display: grid;
  place-items: center;
  margin-top: 1px;
  border-radius: 50%;
  background: var(--tile-accent);
  color: var(--paper-high);
  font-size: 11.5px;
  font-weight: 700;
}

.group-copy {
  flex: 1;
  min-width: 0;
  line-height: 1.45;
}

.group-copy strong {
  display: block;
  font-size: 13px;
  font-weight: 600;
}

.group-meta {
  display: block;
  overflow: hidden;
  color: var(--color-text-muted);
  font-size: 12px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.group-state {
  display: block;
  margin-top: 2px;
  font-size: 12px;
}

.group.is-ok .group-state {
  color: var(--color-accent-green);
}

.group.is-bad {
  border-color: color-mix(in srgb, var(--color-accent-red) 35%, transparent);
  background: color-mix(in srgb, var(--color-accent-red-bg) 50%, var(--paper-high));
}

.group.is-bad .group-state {
  color: var(--color-accent-red);
}

.group-remove {
  width: 26px;
  height: 26px;
  flex: none;
}

.foot-summary {
  margin-right: auto;
  align-self: center;
  color: var(--color-text-secondary);
  font-size: 13px;
}

.foot-summary b {
  color: var(--color-text-primary);
}

/* ---------- Enlarged image ---------- */

.viewer {
  position: fixed;
  inset: 0;
  z-index: 10;
  display: flex;
  flex-direction: column;
  background: rgba(16, 20, 18, 0.97);
  color: #f4f1e8;
  outline: none;
  animation: viewer-in 0.18s ease;
}

@keyframes viewer-in {
  from { opacity: 0; }
}

.viewer-bar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  padding: 10px 14px 10px 20px;
}

.viewer-title {
  display: inline-flex;
  align-items: baseline;
  gap: 6px;
  font-size: 15px;
  font-weight: 600;
}

.viewer-title small {
  color: rgba(244, 241, 232, 0.55);
  font-size: 13px;
  font-weight: 400;
}

.viewer-tag {
  margin-left: 6px;
  padding: 1px 8px;
  border-radius: var(--radius-full);
  background: rgba(244, 241, 232, 0.14);
  font-size: 12px;
  font-weight: 500;
}

.viewer-tools {
  display: inline-flex;
  gap: 4px;
}

.viewer-btn,
.viewer-step {
  display: grid;
  place-items: center;
  padding: 0;
  border: 0;
  background: transparent;
  color: inherit;
  cursor: pointer;
  transition: background 0.15s ease;
}

.viewer-btn {
  width: 36px;
  height: 36px;
  border-radius: 9px;
}

.viewer-btn:hover:not(:disabled),
.viewer-step:hover:not(:disabled) {
  background: rgba(244, 241, 232, 0.12);
}

.viewer-btn:disabled,
.viewer-step:disabled {
  opacity: 0.3;
  cursor: default;
}

.viewer-btn:focus-visible,
.viewer-step:focus-visible,
.viewer-pick:focus-visible {
  outline: 2px solid #f4f1e8;
  outline-offset: 1px;
}

.viewer-stage {
  flex: 1;
  min-height: 0;
  display: grid;
  grid-template-columns: 56px minmax(0, 1fr) 56px;
  grid-template-rows: minmax(0, 1fr);
  align-items: center;
  gap: 8px;
  padding: 0 12px;
}

.viewer-step {
  width: 44px;
  height: 44px;
  justify-self: center;
  border-radius: 50%;
}

.viewer-frame {
  position: relative;
  height: 100%;
  min-height: 0;
}

.viewer-frame img {
  position: absolute;
  inset: 0;
  margin: auto;
  max-width: 100%;
  max-height: 100%;
  border-radius: 6px;
  box-shadow: 0 12px 40px rgba(0, 0, 0, 0.35);
  object-fit: contain;
}

.viewer-foot {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 16px;
  min-height: 64px;
  padding: 10px 16px calc(10px + env(safe-area-inset-bottom));
}

.viewer-pick {
  min-width: 128px;
  border-color: rgba(244, 241, 232, 0.35);
  background: transparent;
  color: #f4f1e8;
}

.viewer-pick:hover:not(:disabled) {
  background: rgba(244, 241, 232, 0.1);
}

.viewer-pick svg {
  opacity: 0.35;
}

.viewer-pick.is-on {
  border-color: #f4f1e8;
  background: #f4f1e8;
  color: #18221c;
}

.viewer-pick.is-on svg {
  opacity: 1;
}

.viewer-hint {
  color: rgba(244, 241, 232, 0.5);
  font-size: 12px;
}

/* ---------- Narrow screens ---------- */

@media (max-width: 900px) {
  .record {
    grid-template-columns: minmax(0, 1fr);
  }

  .record {
    min-height: 0;
  }

  .record-side {
    position: static;
    max-height: none;
    overflow: visible;
  }
}

@media (hover: none) {
  .tile-zoom,
  .tile:not(.is-picked) .tile-check {
    opacity: 1;
  }
}

@media (max-width: 640px) {
  .tiles {
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: 8px;
  }

  .tile-foot {
    padding-left: 8px;
  }

  .tile-tools .cx-icon-btn {
    width: 30px;
    height: 30px;
  }

  .viewer-stage {
    grid-template-columns: minmax(0, 1fr);
    padding: 0 8px;
  }

  .viewer-step {
    display: none;
  }

  .viewer-hint {
    display: none;
  }

  .foot-summary {
    display: none;
  }
}

@media (prefers-reduced-motion: reduce) {
  .loading-grid span,
  .group,
  .viewer {
    animation: none;
  }

  .tile.is-picked .tile-hit img {
    transform: none;
  }
}
</style>
