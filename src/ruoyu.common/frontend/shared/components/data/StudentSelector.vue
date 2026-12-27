<template>
  <Teleport to="body">
    <div v-if="showStudentSelector" class="student-menu-overlay" :class="{ 'is-centered': !anchored }" @click.self="handleCancel">
      <section
        id="portal-student-menu"
        ref="panel"
        class="student-menu"
        :class="{ compact, short, searchable }"
        :style="[position, positioned ? {} : { visibility: 'hidden' }]"
        role="dialog"
        aria-modal="true"
        aria-labelledby="student-menu-title"
        tabindex="-1"
      >
        <div class="menu-handle" aria-hidden="true"></div>
        <header class="menu-header">
          <svg class="switch-icon" width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <path d="M3 8h17l-4-4M21 16H4l4 4"/>
          </svg>
          <div class="menu-identity">
            <h2 class="dialog-title" id="student-menu-title">{{ students.length ? '切换学生' : '如何关联学生' }}</h2>
            <span class="student-count" role="status" aria-atomic="true">{{ query ? visibleStudents.length + ' / ' : '' }}{{ students.length }} 人</span>
          </div>
          <button v-if="short && searchable" type="button" class="short-close" :disabled="saving" @click="handleCancel">关闭</button>
          <CloseButton v-else variant="quiet" :disabled="saving" aria-label="关闭学生选择" @click="handleCancel" />
        </header>

        <div class="menu-students">
          <div v-if="searchable" class="student-search">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true">
              <circle cx="10.5" cy="10.5" r="7"/><path d="m16 16 5 5"/>
            </svg>
            <input ref="searchInput" v-model="search" :disabled="saving" @keydown.down="focusRow($event, 0)" type="search" placeholder="搜索学生姓名" aria-label="搜索学生姓名" autocomplete="off" />
            <CloseButton v-if="search" variant="quiet" :disabled="saving" aria-label="清空搜索" @click="clearSearch" />
          </div>
          <div ref="list" class="student-list" :class="{ 'has-search': searchable }">
            <button
              v-for="({ student, match, meta }, index) in visibleStudents"
              :key="student.id"
              type="button"
              class="student-card"
              :class="{ active: selectedId === student.id }"
              :aria-pressed="selectedId === student.id"
              :disabled="saving"
              :tabindex="student.id === (selection?.id ?? visibleStudents[0]?.student.id) ? 0 : -1"
              @keydown.down="focusRow($event, index + 1)"
              @keydown.up="focusRow($event, index - 1)"
              @keydown.home="focusRow($event, 0)"
              @keydown.end="focusRow($event, visibleStudents.length - 1)"
              @click="handleSelect(student)"
            >
              <span class="student-avatar" aria-hidden="true">{{ getAvatarText(student.name) }}</span>
              <span class="student-info">
                <span class="student-name-row">
                  <b class="student-name" :title="student.name">
                    <template v-if="match">{{ match.before }}<mark>{{ match.text }}</mark>{{ match.after }}</template>
                    <template v-else>{{ student.name }}</template>
                  </b>
                  <span v-if="student.id === selectedStudent?.id" class="student-tag--current ip-tag" data-tone="brand">当前</span>
                </span>
                <small class="student-meta">
                  <span v-if="student.isDefault" class="student-default">
                    <svg width="12" height="12" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="m12 2 3 6.3 7 1-5 5 .9 7L12 18l-6 3.3 1-7-5-5 7-1Z"/></svg>
                    默认
                  </span>
                  <span class="student-details" :title="meta">{{ meta }}</span>
                </small>
              </span>
              <span class="check-icon" :class="{ visible: selectedId === student.id }" aria-hidden="true">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"><path d="m5 12 4 4L19 6"/></svg>
              </span>
            </button>
            <div v-if="!visibleStudents.length" class="no-results">
              <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" aria-hidden="true">
                <circle cx="10" cy="10" r="7"/><path d="m15 15 6 6M7.5 10h5"/>
              </svg>
              <p>{{ query ? '未找到匹配的学生' : '暂无可选学生' }}</p>
              <button v-if="query" type="button" @click="clearSearch">查看全部学生</button>
              <template v-else>
                <small>刷新后仍无学生？请联系管理员关联账号。</small>
                <button type="button" :disabled="saving" @click="reloadPage">刷新页面</button>
              </template>
            </div>
          </div>
        </div>

        <footer>
          <div v-if="students.length" id="student-summary" :class="{ multiple: changing && visibleStudents.length > 1 }" role="status" aria-atomic="true">
            <template v-if="selection">
              <span>{{ changing ? '将切换到' : '当前学生' }}</span>
              <b :id="changing ? 'pending-student' : undefined">{{ selection.name }}</b>
              <span>{{ short ? grades.get(selection.id) : formatMeta(selection) }}</span>
            </template>
            <span v-else>{{ visibleStudents.length ? '请选择要切换的学生' : '请更换关键词或清空搜索' }}</span>
          </div>
          <p v-if="removed && students.length" class="save-error" role="alert">名单已更新，所选学生已不在名单中。</p>
          <p v-else-if="failed" class="save-error" role="alert">默认学生保存失败。{{ changing ? '请重试，或仅切换学生。' : '请重试。' }}</p>
          <div v-if="students.length" class="bottom-actions">
            <button
              v-if="showSetDefaultAction || saving"
              type="button"
              class="secondary-btn"
              aria-describedby="student-summary"
              :aria-disabled="saving"
              aria-live="polite"
              @click="handleSetDefaultAndConfirm"
            >
              {{ saving ? '正在保存…' : failed ? '重试保存' : changing ? '设为默认并切换' : '设为默认' }}
            </button>
            <button
              type="button"
              class="confirm-btn"
              aria-describedby="student-summary"
              :disabled="!selection || saving"
              @click="handleConfirm"
            >
              {{ selection && !changing ? '完成' : failed ? '仅切换学生' : '确认选择' }}
            </button>
          </div>
          <button v-else type="button" :disabled="saving" class="confirm-btn" @click="handleCancel">知道了</button>
        </footer>
      </section>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import { announceStudent, dismissStudentFeedback, studentGrades } from '@shared/utils/studentDisplay'
import CloseButton from '../common/CloseButton.vue'
import { ref, watch, computed, nextTick, onUnmounted } from 'vue'
import type { CSSProperties } from 'vue'
import { useStudentContext, type SharedStudent } from '@shared/composables/useStudentContext'
import { useModalManager } from '@/composables/useModalManager'

const emit = defineEmits<{
  confirm: [student: SharedStudent]
  cancel: []
}>()

const { students, selectedStudent, defaultStudentId, showStudentSelector, closeStudentSelector, selectStudent, setDefaultStudent } = useStudentContext()
const { openModal, closeModal } = useModalManager()

const grades = computed(() => studentGrades(students.value))
const saving = ref(false)
const failed = ref(false)
const selectedId = ref<string | null>(null)
let explicitlyChosen = false
const removed = ref(false)
const search = ref('')
const searchInput = ref<HTMLInputElement | null>(null)
const list = ref<HTMLElement | null>(null)
const panel = ref<HTMLElement | null>(null)
const position = ref<CSSProperties>({})
const compact = ref(false)
const short = ref(false)
const anchored = ref(false)
const positioned = ref(false)
let opener: HTMLElement | null = null
let modalOpen = false
let dialogRevision = 0

const sortedStudents = computed(() => {
  const list = [...students.value]
  list.sort((a, b) => {
    const aDefault = a.isDefault ? 1 : 0
    const bDefault = b.isDefault ? 1 : 0
    return bDefault - aDefault
  })
  return list
})

const keepSearch = ref(false)
const searchable = computed(() => students.value.length > 5 || (keepSearch.value && students.value.length > 0))
const query = computed(() => searchable.value ? search.value.trim().toLowerCase() : '')
const visibleStudents = computed(() => {
  const term = query.value
  return sortedStudents.value.flatMap(student => {
    const name = student.name || ''
    const start = term ? name.toLowerCase().indexOf(term) : 0
    // Keep a renamed student visible through the outcome of a pending write.
    if (start < 0) {
      if (student.id === selectedId.value && (saving.value || failed.value)) {
        return [{ student, match: null, meta: formatMeta(student) }]
      }
      return []
    }
    const end = start + term.length
    const match = term ? { before: name.slice(0, start), text: name.slice(start, end), after: name.slice(end) } : null
    return [{ student, match, meta: formatMeta(student) }]
  })
})
const selection = computed(() => visibleStudents.value.find(row => row.student.id === selectedId.value)?.student)
const changing = computed(() => !!selection.value && selection.value.id !== selectedStudent.value?.id)
const showSetDefaultAction = computed(() => !!selection.value && selection.value.id !== defaultStudentId.value)

function focusRow(event: KeyboardEvent, index: number) {
  if (event.isComposing || saving.value) return
  event.preventDefault()
  if (index < 0) searchInput.value?.focus()
  else list.value?.querySelectorAll<HTMLButtonElement>('button.student-card')[index]?.focus()
}

function clearSearch() {
  search.value = ''
  searchInput.value?.focus()
}

function reloadPage() {
  window.location.reload()
}

function revealSelection() {
  const row = list.value?.querySelector('.student-card:focus') ?? list.value?.querySelector('.active')
  row?.scrollIntoView({ block: 'nearest' })
}

// Clear old feedback before a different student or session becomes visible.
watch([
  () => selectedStudent.value?.id,
  () => selectedStudent.value?.name,
  () => grades.value.get(selectedStudent.value?.id ?? ''),
], dismissStudentFeedback, { flush: 'sync' })

// A cached teacher roster can be refreshed while this dialog is open.
watch(students, (roster, previous) => {
  if (!showStudentSelector.value) return
  // Do not discard an active filter when the refreshed list drops below six.
  if (previous.length > 5) keepSearch.value = true
  void nextTick(() => {
    if (!panel.value || !showStudentSelector.value) return
    updatePosition()
    if (document.activeElement === document.body) {
      const control = panel.value.querySelector<HTMLElement>('.student-card[tabindex="0"]:enabled, .confirm-btn:enabled, .secondary-btn')
      const target = control ?? panel.value
      target.focus()
    }
  })
  if (failed.value && selectedId.value === defaultStudentId.value) failed.value = false
  if (!explicitlyChosen && !saving.value) {
    selectedId.value = selectedStudent.value?.id ?? null
    void nextTick(revealSelection)
    return
  }
  if (selectedId.value && !roster.some(student => student.id === selectedId.value)) {
    selectedId.value = null
    removed.value = true
    failed.value = false
  }
})

watch(query, () => {
  failed.value = false
  if (list.value) list.value.scrollTop = 0
  if (!query.value || short.value) revealSelection()
}, { flush: 'post' })

watch(showStudentSelector, async (newVal) => {
  if (newVal) {
    dismissStudentFeedback()
    keepSearch.value = false
    explicitlyChosen = false
    removed.value = false
    failed.value = false
    search.value = ''
    selectedId.value = selectedStudent.value?.id || null
    opener = document.activeElement instanceof HTMLElement && document.activeElement !== document.body ? document.activeElement : null
    positioned.value = false
    if (!modalOpen) { openModal(); modalOpen = true }
    document.addEventListener('keydown', handleKeydown, true)
    window.addEventListener('resize', reposition)
    window.visualViewport?.addEventListener('resize', reposition)
    window.visualViewport?.addEventListener('scroll', updatePosition)
    await nextTick()
    updatePosition()
    await nextTick()
    panel.value?.focus({ preventScroll: true })
    revealSelection()
  } else {
    release()
  }
}, { immediate: true })

onUnmounted(release)

function release() {
  // A forced close (e.g. a different account on restore) invalidates pending callbacks.
  dialogRevision++
  saving.value = false
  document.removeEventListener('keydown', handleKeydown, true)
  window.removeEventListener('resize', reposition)
  window.visualViewport?.removeEventListener('resize', reposition)
  window.visualViewport?.removeEventListener('scroll', updatePosition)
  if (modalOpen) { closeModal(); modalOpen = false }
  const target = opener
  opener = null
  if (target) void nextTick(() => {
    if (target.isConnected && target.getClientRects().length) target.focus({ preventScroll: true })
  })
}

function reposition() {
  updatePosition()
  void nextTick(revealSelection)
}

function updatePosition() {
  if (!panel.value) return
  const anchor = opener?.closest<HTMLElement>('.student-switch')
  const mobile = window.innerWidth < 1024
  const height = window.visualViewport?.height ?? window.innerHeight
  compact.value = height < 480
  short.value = height < 336
  if (mobile || !anchor || !anchor.getClientRects().length) {
    anchored.value = false
    // Keep the search field, results and footer above the on-screen keyboard.
    const viewport = window.visualViewport
    position.value = mobile && searchable.value && viewport && viewport.scale === 1 ? {
      bottom: `${Math.max(0, window.innerHeight - viewport.offsetTop - viewport.height)}px`,
      maxHeight: `${viewport.height - 16}px`,
    } : {}
    positioned.value = true
    return
  }
  anchored.value = true
  const bounds = anchor.getBoundingClientRect()
  const width = panel.value.offsetWidth
  // Open just below the top bar's edge, not over it.
  const below = (anchor.closest<HTMLElement>('.portal-topbar') ?? anchor).getBoundingClientRect().bottom + 8
  const top = Math.max(16, Math.min(below, window.innerHeight - 336))
  position.value = {
    left: `${Math.max(16, Math.min(bounds.left, window.innerWidth - width - 16))}px`,
    top: `${top}px`,
    maxHeight: `${window.innerHeight - top - 16}px`,
  }
  positioned.value = true
}

function handleKeydown(event: KeyboardEvent) {
  if (event.isComposing) return
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopImmediatePropagation()
    handleCancel()
  } else if (event.key === 'Tab' && panel.value) {
    if (saving.value) {
      event.preventDefault()
      const lock = panel.value.querySelector<HTMLButtonElement>('.secondary-btn') ?? panel.value
      lock.focus()
      return
    }
    // Arrow keys can focus a row outside the normal tab order.
    event.preventDefault()
    const active = document.activeElement
    const controls = Array.from(panel.value.querySelectorAll<HTMLElement>('button:enabled, input:enabled'))
      .filter(el => !el.classList.contains('student-card')
        || (active?.classList.contains('student-card') ? el === active : el.tabIndex === 0))
    const index = controls.findIndex(el => el === active)
    const next = index < 0 ? (event.shiftKey ? controls.length - 1 : 0)
      : (index + (event.shiftKey ? -1 : 1) + controls.length) % controls.length
    controls[next]?.focus()
  }
}

const handleSelect = (student: SharedStudent) => {
  if (saving.value) return
  explicitlyChosen = true
  removed.value = false
  if (selectedId.value !== student.id) failed.value = false
  selectedId.value = student.id
  // The summary can wrap and reduce the list height after a choice.
  void nextTick(revealSelection)
}

async function handleSetDefaultAndConfirm() {
  const student = selection.value
  if (saving.value || !student || !showSetDefaultAction.value) return
  failed.value = false
  saving.value = true
  panel.value?.querySelector<HTMLButtonElement>('.secondary-btn')?.focus({ preventScroll: true })
  const revision = dialogRevision
  const saved = await setDefaultStudent(student.id)
  if (revision !== dialogRevision || !showStudentSelector.value) return
  saving.value = false
  const current = students.value.find(s => s.id === student.id)
  if (!current || selectedId.value !== student.id) {
    await nextTick()
    panel.value?.focus({ preventScroll: true })
    return
  }
  if (!saved && defaultStudentId.value === current.id) {
    // A refreshed roster can independently confirm the requested default.
    confirmStudent(current, 'existing')
    return
  }
  if (!saved) {
    failed.value = true
    return
  }
  confirmStudent(current, 'saved')
}

function handleConfirm() {
  if (selection.value && !saving.value) confirmStudent(selection.value)
}

function confirmStudent(student: SharedStudent, result?: 'saved' | 'existing') {
  const switched = student.id !== selectedStudent.value?.id
  selectStudent(student)
  closeStudentSelector()
  emit('confirm', student)
  if (switched || result) {
    const action = result === 'existing' ? '当前默认学生' : result === 'saved'
      ? (switched ? '已切换并设为默认' : '已设为默认') : '已切换到'
    announceStudent(action, student.name, grades.value.get(student.id) || '年级未设置')
  }
}

const handleCancel = () => {
  if (saving.value) return
  closeStudentSelector()
  emit('cancel')
}

const getAvatarText = (name: string): string => {
  if (!name) return '?'
  return Array.from(name.trim())[0] || '?'
}

const formatMeta = (student: SharedStudent): string => {
  return [grades.value.get(student.id), student.school].filter(Boolean).join(' · ') || '年级未设置'
}
</script>

<style scoped>
/* Above full-screen page layers such as AI tutoring, which can open this selector. */
.student-menu-overlay { position: fixed; inset: 0; z-index: 70; background: var(--color-overlay); }
.student-menu { position: absolute; bottom: 0; left: 0; right: 0; width: 100%; max-height: calc(100dvh - 16px); display: flex; flex-direction: column; overscroll-behavior: contain; padding: 0 16px max(16px, env(safe-area-inset-bottom)); border-radius: var(--radius-xl) var(--radius-xl) 0 0; background: var(--color-surface-elevated); color: var(--color-text-primary); box-shadow: var(--shadow-elevated); }
.menu-handle { flex: none; width: 32px; height: 4px; margin: 10px auto 0; border-radius: var(--radius-full); background: var(--color-border-hover); }
.menu-header, .menu-identity { display: flex; align-items: center; gap: 10px; }
.menu-header { padding: 6px 0 10px 4px; }
.menu-identity { flex: 1; }
.switch-icon { color: var(--color-brand); }
.menu-identity h2 { font: 600 18px/1.5 var(--font-display); }
.student-count { font-size: 12px; font-variant-numeric: tabular-nums; padding: 2px 8px; border-radius: var(--radius-full); color: var(--color-text-secondary); background: var(--color-surface-subtle); }
.menu-students { display: flex; flex-direction: column; min-height: 0; gap: 12px; padding-bottom: 12px; border-bottom: 1px solid var(--color-border); }
.student-search {
  display: flex;
  flex: none;
  align-items: center;
  gap: 10px;
  padding-left: 12px;
  border-radius: var(--radius-md);
  background: var(--field-bg);
  box-shadow: inset 0 0 0 1px var(--field-line);
  color: var(--color-text-secondary);
}
.student-search:focus-within { box-shadow: inset 0 0 0 1px var(--color-brand), var(--field-ring); }
.student-search input { flex: 1; min-width: 0; height: 44px; border: 0; background: transparent; font-size: 16px; color: inherit; }
.student-search input::-webkit-search-cancel-button { display: none; }
.student-search input::placeholder { color: var(--color-text-tertiary); }
.student-list { display: flex; flex-direction: column; gap: 4px; min-height: 0; max-height: 360px; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; }
.student-list.has-search { height: 376px; max-height: 376px; }

.no-results { margin: auto; padding: 16px 0; text-align: center; color: var(--color-text-secondary); font-size: 14px; }
.no-results svg { margin: 0 auto 10px; display: block; color: var(--color-brand); }
.no-results p { font-weight: 600; color: var(--color-text-primary); }
.no-results small { display: block; font-size: 14px; margin-top: 6px; }
.no-results button { min-height: 44px; padding: 0 10px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-brand); font-size: 13px; font-weight: 600; cursor: pointer; }
.no-results button:hover { text-decoration: underline; }
.student-card { display: flex; flex: none; align-items: center; gap: 12px; width: 100%; min-height: 72px; padding: 12px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-primary); font: inherit; text-align: left; cursor: pointer; }
@media (hover: hover) {
  .student-card:hover { background: var(--color-surface-subtle); }
}
.student-card.active {
  background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated));
  box-shadow: inset 0 0 0 1.5px var(--color-brand);
}
.student-avatar { display: grid; place-items: center; flex: none; width: 38px; height: 38px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-brand); font-family: var(--font-display); font-size: 17px; }
.student-card.active .student-avatar { background: var(--color-brand); color: var(--paper-high); }
.student-info { display: flex; flex-direction: column; gap: 4px; flex: 1; min-width: 0; }
.student-name-row { display: flex; align-items: center; gap: 6px; min-width: 0; }
.student-name {
  min-width: 0;
  overflow-wrap: anywhere;
  font-size: 15px;
  font-weight: 600;
  line-height: 1.4;
}
.student-name mark { background: color-mix(in srgb, var(--gold) 28%, transparent); color: inherit; border-radius: 3px; }
.student-meta { display: flex; align-items: baseline; gap: 7px; color: var(--color-text-secondary); font-size: 13px; }
.student-default { flex: none; display: inline-flex; gap: 3px; align-items: center; color: var(--color-text-secondary); font-weight: 600; line-height: 1; }
.student-details { min-width: 0; overflow-wrap: anywhere; }
.check-icon { display: grid; place-items: center; flex: none; width: 20px; height: 20px; border-radius: var(--radius-full); box-shadow: inset 0 0 0 1px var(--color-border-hover); color: transparent; transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
.check-icon.visible { background: var(--color-brand); color: var(--paper-high); box-shadow: none; }
.student-default svg { color: var(--color-accent-yellow); }
footer { padding-top: 12px; flex: none; }
#student-summary {
  display: flex;
  align-items: baseline;
  flex-wrap: wrap;
  gap: 2px 8px;
  margin-bottom: 10px;
  font-size: 13px;
  line-height: 1.5;
  min-height: 23px;
  max-height: 6em;
  overflow-y: auto;
  color: var(--color-text-secondary);
  overflow-wrap: anywhere;
}
#student-summary b { font-size: 15px; color: var(--color-text-primary); }
.save-error { color: var(--color-accent-red); font-size: 14px; margin-bottom: 10px; }
.bottom-actions { display: flex; gap: 10px; }
.confirm-btn, .secondary-btn { min-height: 44px; padding: 0 16px; border-radius: var(--radius-md); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; }
.confirm-btn { width: 100%; flex: 1; min-width: 0; display: flex; align-items: center; justify-content: center; gap: 10px; white-space: nowrap; border: 0; background: var(--color-brand); color: var(--paper-high); }
.confirm-btn:hover:not(:disabled) { background: var(--color-brand-light); }
.confirm-btn:disabled { background: var(--color-surface-subtle); color: var(--color-text-secondary); cursor: not-allowed; }
.secondary-btn { min-width: 42%; border: 1px solid var(--color-border-hover); background: transparent; color: var(--color-brand); white-space: nowrap; }
.secondary-btn[aria-disabled="true"] { cursor: progress; }
.secondary-btn:hover:not([aria-disabled="true"]) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.student-menu button.student-card:focus-visible { outline: 2px dashed var(--color-brand); outline-offset: -4px; }
.student-menu:focus { outline: none; }
.student-menu button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.student-menu .confirm-btn:focus-visible { outline-offset: 2px; }
.student-search input:focus { outline: none; }
@media (min-width: 1024px) {
  .student-menu-overlay:not(.is-centered) { background: transparent; }
  .student-menu { right: auto; bottom: auto; width: 408px; max-height: calc(100dvh - 32px); padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); }
  .is-centered .student-menu { top: 50%; left: 50%; transform: translate(-50%, -50%); }
  .menu-handle { display: none; }
  .menu-header { padding-top: 0; }
  .student-card { min-height: 68px; padding: 10px; }
  .student-list.has-search { height: auto; max-height: 356px; }
  .is-centered .student-list.has-search { height: 356px; }
}
@media (max-width: 359px) {
  .student-card { gap: 9px; padding-inline: 9px; }
  .confirm-btn, .secondary-btn { padding-inline: 10px; }
}
.compact { padding-block: 0 8px; }
.compact .menu-header { padding-block: 0; }
.compact .menu-handle, .compact .no-results svg { display: none; }
.compact .menu-students { gap: 6px; padding-bottom: 6px; }
.compact .student-card { padding-block: 6px; min-height: 60px; }
.compact footer { padding-top: 6px; }
.compact #student-summary { max-height: 3.6em; margin-bottom: 4px; }
.compact .save-error { margin-bottom: 4px; }
.compact .no-results { padding: 0; }
/* A landscape keyboard can leave less than 240px. Keep the close control beside
   search and let the whole panel scroll if even one result cannot fit. */
.short { overflow-y: auto; padding-block: 6px; }
.short.searchable .menu-header { position: absolute; top: 6px; right: 8px; }
.short.searchable .menu-identity, .short.searchable .switch-icon, .short #student-summary:not(.multiple) {
  position: absolute;
  width: 1px;
  height: 1px;
  overflow: hidden;
  clip-path: inset(50%);
}
.short #student-summary.multiple { min-height: 0; font-size: 12px; line-height: 1.4; }
.short #student-summary b { font-size: 13px; }
.short-close { width: 48px; height: 44px; padding: 0; background: transparent; border: 0; color: var(--color-brand); font-size: 14px; cursor: pointer; }
.short .student-search { margin-right: 48px; }
.short .student-details { text-wrap: balance; }
.short .student-list { height: auto; min-height: 64px; max-height: 146px; }
.short .menu-students { min-height: 71px; }
.short.searchable .menu-students { min-height: 121px; }
.short .student-avatar { display: none; }
.short .student-info { gap: 2px; }
.short .student-name { font-size: 14px; }
.short .student-meta { font-size: 12px; line-height: 1.35; }
.short .student-card { min-height: 60px; padding-block: 4px; }
.short .save-error { font-size: 13px; }
@media (prefers-reduced-motion: reduce) { .check-icon { transition: none; } }
</style>
