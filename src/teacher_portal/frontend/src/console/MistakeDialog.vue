<template>
  <ConsoleDialog :open="mistake !== null" title="核对错题" width="1120px" flush :locked="saving" @close="requestClose">
    <template v-if="mistake" #tools>
      <span class="place cx-num">第 <b>{{ position }}</b> / {{ total }} 道</span>
      <button type="button" class="cx-icon-btn" :disabled="busy || !hasPrevious" aria-label="上一道" title="上一道（K）" aria-keyshortcuts="K" @click="requestStep(-1)">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 6-6 6 6 6"/></svg>
      </button>
      <button type="button" class="cx-icon-btn" :disabled="busy || !hasNext" aria-label="下一道" title="下一道（J）" aria-keyshortcuts="J" @click="requestStep(1)">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
      </button>
      <span class="head-rule" aria-hidden="true"></span>
    </template>

    <div v-if="mistake" ref="bench" class="bench" tabindex="-1" :aria-busy="busy">
      <PhotoStage :images="mistake.images" class="bench-stage" />

      <div class="bench-side">
        <div class="who">
          <span class="cx-avatar" :class="avatarTone(mistake.studentId)" aria-hidden="true">{{ studentLabel(mistake).slice(0, 1) }}</span>
          <span class="cx-who-copy">
            <strong>{{ studentLabel(mistake) }}</strong>
            <small>
              <button type="button" class="cx-copy" :class="{ 'is-copied': copied === mistake.studentId, 'is-failed': failed === mistake.studentId }" :aria-label="`复制学生 ID ${mistake.studentId}`" :title="mistake.studentId" @click="copy(mistake.studentId)">
                {{ copied === mistake.studentId ? '已复制' : failed === mistake.studentId ? '复制失败' : mistake.studentId.slice(0, 8) }}
                <svg width="11" height="11" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="9" y="9" width="11" height="11" rx="2"/><path d="M5 15V6a2 2 0 0 1 2-2h9"/></svg>
              </button>
            </small>
          </span>
          <span class="cx-status" :class="statusTone(mistake.reviewStatus)">{{ statusLabel(mistake.reviewStatus) }}</span>
        </div>

        <dl class="facts">
          <div v-if="mistake.rootCause"><dt>错因</dt><dd class="cause">{{ mistake.rootCause }}</dd></div>
          <div><dt>创建</dt><dd class="cx-num">{{ formatTime(mistake.createdAt) }}</dd></div>
        </dl>

        <fieldset class="field" :disabled="busy">
          <legend>学科</legend>
          <div class="subjects">
            <label v-for="s in SUBJECTS" :key="s.value" class="choice subject" :data-subject="subjectKey(s.value)">
              <input v-model="draft.subject" type="radio" name="mistake-subject" :value="s.value">
              <span>{{ s.label }}</span>
              <i v-if="s.value === mistake.subject && draft.subject !== s.value" class="was">原</i>
            </label>
          </div>
        </fieldset>

        <fieldset class="field" :disabled="busy">
          <legend>年级</legend>
          <div v-for="group in GRADE_STAGES" :key="group.stage" class="stage-row">
            <span class="stage-name" aria-hidden="true">{{ group.stage }}</span>
            <label v-for="g in group.grades" :key="g.value" class="choice grade">
              <input v-model="draft.grade" type="radio" name="mistake-grade" :value="g.value" :aria-label="g.label">
              <span aria-hidden="true">{{ g.short }}</span>
              <i v-if="g.value === mistake.grade && draft.grade !== g.value" class="was">原</i>
            </label>
          </div>
        </fieldset>

        <div class="field">
          <p class="legend">改到另一名学生<small>录错了人时使用</small></p>
          <StudentPicker
            v-model="draft.student"
            :api="api"
            label="改到另一名学生"
            placeholder="输入学生姓名"
            :exclude-id="mistake.studentId"
            :disabled="busy"
            inline
          />
        </div>
      </div>
    </div>

    <template v-if="mistake" #footer>
      <div class="foot-note" aria-live="polite">
        <p v-if="formError" class="foot-error" role="alert">{{ formError }}</p>
        <p v-else-if="leaving" class="foot-ask">这道题的修改还没有保存</p>
        <template v-else-if="changes.length">
          <span v-for="c in changes" :key="c.field" class="change"><small>{{ c.field }}</small><s>{{ c.from }}</s><span aria-label="改为">→</span><b>{{ c.to }}</b></span>
          <button type="button" class="cx-link undo" :disabled="busy" @click="reset">还原</button>
        </template>
        <p v-else-if="stepError" class="foot-error" role="alert">{{ stepError }}</p>
        <p v-else-if="savedNote" class="foot-saved">
          <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="m8 12.5 2.7 2.7L16 9.8"/></svg>{{ savedNote }}
        </p>
        <p v-else class="foot-hint"><kbd>J</kbd> 下一道 <kbd>K</kbd> 上一道 <kbd>Esc</kbd> 关闭</p>
      </div>

      <template v-if="leaving">
        <button type="button" class="cx-btn" @click="discard">放弃修改</button>
        <button ref="stay" type="button" class="cx-btn cx-btn-primary" @click="leaving = null">继续编辑</button>
      </template>
      <template v-else>
        <button v-if="hasNext" type="button" class="cx-btn" :disabled="busy || !changes.length" @click="save(false)">保存</button>
        <button v-else type="button" class="cx-btn" :disabled="saving" @click="requestClose">关闭</button>
        <button v-if="hasNext" type="button" class="cx-btn cx-btn-primary" :disabled="busy" title="⌘ / Ctrl + Enter" @click="advance">{{ saving ? '正在保存…' : changes.length ? '保存并看下一道' : '下一道' }}</button>
        <button v-else type="button" class="cx-btn cx-btn-primary" :disabled="busy || !changes.length" title="⌘ / Ctrl + Enter" @click="save(false)">{{ saving ? '正在保存…' : '保存' }}</button>
      </template>
    </template>
  </ConsoleDialog>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { avatarTone, useConsoleCopy } from '@shared/composables/useConsoleCopy'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import PhotoStage from './PhotoStage.vue'
import StudentPicker from './StudentPicker.vue'
import { SUBJECTS, formatTime } from './options'
import { GRADE_STAGES, draftChanges, statusLabel, statusTone, studentLabel, subjectKey, type MistakeDraft, type MistakeRow } from './mistakes'

/** One item beside its photos: check it, correct its subject, grade or student, and go on to the next. */
const props = defineProps<{
  api: ConsoleApi
  mistake: MistakeRow | null
  /** The item's place among everything the filters match, from 1. */
  position: number
  total: number
  /** The list behind the dialog is loading, for example while stepping to another page. */
  loading: boolean
  /** Why the list could not go on to the next page. */
  stepError: string
  /** What the last 保存并看下一道 changed. */
  savedNote: string
}>()

const emit = defineEmits<{
  close: []
  step: [delta: 1 | -1]
  saved: [row: MistakeRow, next: boolean]
}>()

const { copied, failed, copy } = useConsoleCopy()
const bench = ref<HTMLElement | null>(null)
const stay = ref<HTMLButtonElement | null>(null)
const draft = reactive<MistakeDraft>({ subject: 0, grade: 0, student: null })
const saving = ref(false)
const formError = ref('')
// Where the administrator was going when unsaved changes stopped them.
const leaving = ref<'close' | 1 | -1 | null>(null)

const busy = computed(() => saving.value || props.loading)
const hasPrevious = computed(() => props.position > 1)
const hasNext = computed(() => props.position < props.total)
const changes = computed(() => (props.mistake ? draftChanges(props.mistake, draft) : []))

function reset() {
  draft.subject = props.mistake?.subject ?? 0
  draft.grade = props.mistake?.grade ?? 0
  draft.student = null
  formError.value = ''
  leaving.value = null
}

watch(() => props.mistake, reset, { immediate: true })

// A disabled button drops keyboard focus; bring it back so J, K and Esc keep working.
watch(busy, async (value) => {
  if (value || !props.mistake) return
  await nextTick()
  if (!document.activeElement || document.activeElement === document.body) bench.value?.focus()
})

function go(target: 'close' | 1 | -1) {
  if (target === 'close') emit('close')
  else emit('step', target)
}

async function request(target: 'close' | 1 | -1) {
  // Closing does not have to wait for the list behind the dialog.
  if (saving.value || (target !== 'close' && props.loading)) return
  if (!changes.value.length) {
    go(target)
    return
  }
  formError.value = ''
  leaving.value = target
  await nextTick()
  stay.value?.focus()
}

function requestStep(delta: 1 | -1) {
  if (delta === 1 ? hasNext.value : hasPrevious.value) void request(delta)
}

function requestClose() {
  // Esc while the question is showing goes back to editing.
  if (leaving.value) leaving.value = null
  else void request('close')
}

function discard() {
  const target = leaving.value
  reset()
  if (target) go(target)
}

function advance() {
  if (changes.value.length) void save(true)
  else requestStep(1)
}

async function save(next: boolean) {
  const row = props.mistake
  if (!row || busy.value || !changes.value.length) return
  saving.value = true
  formError.value = ''
  try {
    const updated = await props.api.put<MistakeRow>(`/api/console/mistakes/${row.id}`, {
      subject: draft.subject,
      grade: draft.grade,
      ...(draft.student ? { studentId: draft.student.id } : {}),
    })
    emit('saved', updated, next)
  } catch (e) {
    formError.value = consoleErrorMessage(e)
  } finally {
    saving.value = false
  }
}

function onKeydown(event: KeyboardEvent) {
  if (!props.mistake || leaving.value || event.isComposing || event.altKey) return
  if (event.key === 'Enter' && (event.metaKey || event.ctrlKey)) {
    event.preventDefault()
    if (hasNext.value) advance()
    else void save(false)
    return
  }
  if (event.metaKey || event.ctrlKey || (event.target as HTMLElement | null)?.closest('input[type="search"]')) return
  const key = event.key.toLowerCase()
  if (key === 'j') requestStep(1)
  else if (key === 'k') requestStep(-1)
}

onMounted(() => window.addEventListener('keydown', onKeydown))
onBeforeUnmount(() => window.removeEventListener('keydown', onKeydown))
</script>

<style scoped>
.place {
  margin-right: 4px;
  color: var(--color-text-tertiary);
  font-size: 13px;
  white-space: nowrap;
}

.place b {
  color: var(--color-text-primary);
  font-weight: 600;
}

.head-rule {
  width: 1px;
  height: 18px;
  margin: 0 2px 0 6px;
  background: var(--color-border);
}

/* ---------- Photos beside the form ---------- */

.bench {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 372px;
  height: min(690px, calc(100dvh - 160px));
  outline: none;
}

.bench-side {
  display: flex;
  flex-direction: column;
  gap: 20px;
  min-height: 0;
  padding: 18px 20px 22px;
  border-left: 1px solid var(--color-border-subtle);
  overflow-y: auto;
  overscroll-behavior: contain;
  scrollbar-width: thin;
}

.who {
  display: flex;
  align-items: center;
  gap: 11px;
}

.who .cx-avatar {
  width: 36px;
  height: 36px;
  font-size: 14px;
}

.who .cx-who-copy {
  flex: 1;
}

.who strong {
  font-size: 15px;
}

.facts {
  display: grid;
  gap: 7px;
  margin: -4px 0 0;
  padding-bottom: 18px;
  border-bottom: 1px solid var(--color-border-subtle);
  font-size: 13px;
  line-height: 1.65;
}

.facts > div {
  display: grid;
  grid-template-columns: 36px minmax(0, 1fr);
  gap: 10px;
}

.facts dt {
  color: var(--color-text-tertiary);
}

.facts dd {
  margin: 0;
  color: var(--color-text-secondary);
  overflow-wrap: anywhere;
}

.facts .cause {
  color: var(--color-text-primary);
}

/* ---------- Choices ---------- */

.field {
  min-width: 0;
  margin: 0;
  padding: 0;
  border: 0;
}

.field legend,
.legend {
  margin: 0 0 9px;
  padding: 0;
  color: var(--color-text-primary);
  font-size: 13px;
  font-weight: 600;
  line-height: 1.5;
}

.legend small {
  margin-left: 8px;
  color: var(--color-text-tertiary);
  font-size: 12px;
  font-weight: 400;
}

.subjects {
  display: grid;
  grid-template-columns: repeat(5, minmax(0, 1fr));
  gap: 6px;
}

.choice {
  --tone: var(--subject-ink, var(--color-brand));
  position: relative;
  display: grid;
  place-items: center;
  height: 36px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
  background: var(--paper-high);
  color: var(--color-text-secondary);
  font-size: 13.5px;
  cursor: pointer;
  user-select: none;
  transition: background 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.choice input {
  position: absolute;
  opacity: 0;
  pointer-events: none;
}

.choice:hover {
  border-color: var(--color-border-hover);
  color: var(--color-text-primary);
}

.choice:has(input:checked) {
  border-color: var(--tone);
  background: var(--subject-tint, color-mix(in srgb, var(--tone) 12%, var(--paper-high)));
  color: var(--tone);
  font-weight: 600;
}

.choice:has(input:focus-visible) {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.field:disabled .choice {
  cursor: default;
  opacity: 0.6;
}

/* Marks the saved value while another one is chosen. */
.was {
  position: absolute;
  top: -7px;
  right: -5px;
  padding: 0 4px;
  border: 1px solid var(--color-border-hover);
  border-radius: 5px;
  background: var(--color-surface-elevated);
  color: var(--color-text-tertiary);
  font-size: 10.5px;
  font-style: normal;
  font-weight: 500;
  line-height: 15px;
}

.stage-row {
  display: grid;
  grid-template-columns: 36px repeat(6, minmax(0, 1fr));
  align-items: center;
  gap: 6px;
}

.stage-row + .stage-row {
  margin-top: 6px;
}

.stage-name {
  color: var(--color-text-tertiary);
  font-size: 12.5px;
}

/* ---------- Footer ---------- */

.foot-note {
  display: flex;
  flex: 1;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 14px;
  min-width: 0;
  min-height: 36px;
  font-size: 13px;
  line-height: 1.5;
}

.foot-note p {
  margin: 0;
}

.change {
  display: inline-flex;
  align-items: baseline;
  gap: 6px;
  color: var(--color-text-tertiary);
  white-space: nowrap;
}

.change small {
  font-size: 12px;
}

.change b {
  color: var(--color-brand);
  font-weight: 600;
}

.undo {
  margin-left: -6px;
}

.foot-error {
  color: var(--color-accent-red);
}

.foot-ask {
  color: var(--color-text-primary);
  font-weight: 600;
}

.foot-saved {
  display: inline-flex;
  align-items: center;
  gap: 7px;
  color: var(--color-accent-green);
}

.foot-saved svg {
  flex: none;
}

.foot-hint {
  color: var(--color-text-tertiary);
  font-size: 12.5px;
}

.foot-hint kbd {
  display: inline-block;
  min-width: 20px;
  margin: 0 3px 0 10px;
  padding: 0 5px;
  border: 1px solid var(--color-border);
  border-radius: 5px;
  background: var(--paper-high);
  font-family: var(--font-mono);
  font-size: 11px;
  line-height: 18px;
  text-align: center;
}

.foot-hint kbd:first-child {
  margin-left: 0;
}

@media (hover: none) {
  .foot-hint {
    display: none;
  }
}

/* ---------- Narrow screens: photos on top, form below, one scroll ---------- */

@media (max-width: 860px) {
  .bench {
    display: block;
    height: calc(100dvh - 190px);
    overflow-y: auto;
    overscroll-behavior: contain;
  }

  .bench-stage {
    height: min(46dvh, 420px);
    border-bottom: 1px solid var(--color-border-subtle);
  }

  .bench-side {
    padding: 16px 18px 24px;
    border-left: 0;
    overflow: visible;
  }
}

@media (max-width: 640px) {
  .choice {
    height: 42px;
  }

  .foot-note {
    flex: 1 0 100%;
    min-height: 0;
  }

  .foot-note:has(.foot-hint) {
    display: none;
  }
}
</style>
