<template>
  <Teleport to="body">
    <div v-if="showStudentSelector" class="student-menu-overlay" :class="{ 'is-centered': !anchored }" @click.self="handleCancel">
      <section
        id="portal-student-menu"
        ref="panel"
        class="student-menu"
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
            <h2 class="dialog-title" id="student-menu-title">切换学生</h2>
            <span class="student-count" role="status">{{ query ? visibleStudents.length + ' / ' : '' }}{{ students.length }} 人</span>
          </div>
          <CloseButton variant="quiet" aria-label="关闭学生选择" @click="handleCancel" />
        </header>

        <div class="menu-students">
          <div v-if="searchable" class="student-search">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" aria-hidden="true">
              <circle cx="10.5" cy="10.5" r="7"/><path d="m16 16 5 5"/>
            </svg>
            <input ref="searchInput" v-model="search" type="search" placeholder="搜索学生姓名" aria-label="搜索学生姓名" autocomplete="off" />
            <CloseButton v-if="search" variant="quiet" aria-label="清空搜索" @click="clearSearch" />
          </div>
          <div ref="list" class="student-list" :class="{ 'has-search': searchable }">
            <button
              v-for="{ student, match, meta } in visibleStudents"
              :key="student.id"
              type="button"
              class="student-card"
              :class="{ active: selectedId === student.id }"
              :aria-pressed="selectedId === student.id"
              @click="handleSelect(student)"
            >
              <span class="student-avatar" aria-hidden="true">{{ getAvatarText(student.name) }}</span>
              <span class="student-info">
                <span class="student-name-row">
                  <b class="student-name" :title="student.name">
                    <template v-if="match">{{ match.before }}<mark>{{ match.text }}</mark>{{ match.after }}</template>
                    <template v-else>{{ student.name }}</template>
                  </b>
                  <span v-if="student.id === selectedStudent?.id" class="student-tag--current">当前</span>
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
              <p>{{ query ? '未找到匹配的学生' : '暂无关联学生' }}</p>
              <button v-if="query" type="button" @click="clearSearch">查看全部学生</button>
            </div>
          </div>
        </div>

        <div class="bottom-actions">
          <button
            v-if="showSetDefaultAction"
            type="button"
            class="secondary-btn"
            :aria-describedby="pendingName ? 'pending-student' : undefined"
            @click="handleSetDefaultAndConfirm"
          >
            设为默认
          </button>
          <button
            type="button"
            class="confirm-btn"
            aria-label="确认选择"
            :aria-describedby="pendingName ? 'pending-student' : undefined"
            :disabled="!selection"
            @click="handleConfirm"
          >
            确认选择
            <span v-if="pendingName" id="pending-student" :title="pendingName">{{ pendingName }}</span>
          </button>
        </div>
      </section>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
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

const selectedId = ref<string | null>(null)
const search = ref('')
const searchInput = ref<HTMLInputElement | null>(null)
const list = ref<HTMLElement | null>(null)
const panel = ref<HTMLElement | null>(null)
const position = ref<CSSProperties>({})
const anchored = ref(false)
const positioned = ref(false)
let opener: HTMLElement | null = null
let modalOpen = false

const sortedStudents = computed(() => {
  const list = [...students.value]
  list.sort((a, b) => {
    const aDefault = a.isDefault ? 1 : 0
    const bDefault = b.isDefault ? 1 : 0
    return bDefault - aDefault
  })
  return list
})

const searchable = computed(() => students.value.length > 5)
const query = computed(() => searchable.value ? search.value.trim().toLowerCase() : '')
const visibleStudents = computed(() => {
  const term = query.value
  return sortedStudents.value.flatMap(student => {
    const name = student.name || ''
    const start = term ? name.toLowerCase().indexOf(term) : 0
    if (start < 0) return []
    const end = start + term.length
    const match = term ? { before: name.slice(0, start), text: name.slice(start, end), after: name.slice(end) } : null
    return [{ student, match, meta: formatMeta(student) }]
  })
})
const selection = computed(() => visibleStudents.value.find(row => row.student.id === selectedId.value)?.student)
const pendingName = computed(() => selection.value?.id !== selectedStudent.value?.id ? selection.value?.name : '')
const showSetDefaultAction = computed(() => !!selection.value
  && (selection.value.id !== defaultStudentId.value || !selectedStudent.value?.isDefault))

function clearSearch() {
  search.value = ''
  searchInput.value?.focus()
}

function revealSelection() {
  list.value?.querySelector('.active')?.scrollIntoView({ block: 'nearest' })
}

watch(query, () => {
  if (list.value) list.value.scrollTop = 0
  if (!query.value) revealSelection()
}, { flush: 'post' })

watch(showStudentSelector, async (newVal) => {
  if (newVal) {
    search.value = ''
    selectedId.value = selectedStudent.value?.id || null
    opener = document.activeElement instanceof HTMLElement && document.activeElement !== document.body ? document.activeElement : null
    positioned.value = false
    if (!modalOpen) { openModal(); modalOpen = true }
    document.addEventListener('keydown', handleKeydown, true)
    window.addEventListener('resize', updatePosition)
    window.visualViewport?.addEventListener('resize', updatePosition)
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
  document.removeEventListener('keydown', handleKeydown, true)
  window.removeEventListener('resize', updatePosition)
  window.visualViewport?.removeEventListener('resize', updatePosition)
  window.visualViewport?.removeEventListener('scroll', updatePosition)
  if (modalOpen) { closeModal(); modalOpen = false }
  const target = opener
  opener = null
  if (target) void nextTick(() => {
    if (target.isConnected && target.getClientRects().length) target.focus({ preventScroll: true })
  })
}

function updatePosition() {
  if (!panel.value) return
  const anchor = opener?.closest<HTMLElement>('.student-switch')
  const mobile = window.innerWidth < 1024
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
    const controls = Array.from(panel.value.querySelectorAll<HTMLElement>('button:not(:disabled), input'))
    const first = controls[0]
    const last = controls[controls.length - 1]
    if (event.shiftKey && (document.activeElement === first || document.activeElement === panel.value)) {
      event.preventDefault()
      last?.focus()
    } else if (!event.shiftKey && (document.activeElement === last || document.activeElement === panel.value)) {
      event.preventDefault()
      first?.focus()
    }
  }
}

const handleSelect = (student: SharedStudent) => {
  selectedId.value = student.id
}

const handleSetDefaultAndConfirm = () => {
  if (!selection.value) return
  setDefaultStudent(selection.value.id)
  handleConfirm()
}

const handleConfirm = () => {
  const student = selection.value
  if (student) {
    selectStudent(student)
    closeStudentSelector()
    emit('confirm', student)
  }
}

const handleCancel = () => {
  closeStudentSelector()
  emit('cancel')
}

const getAvatarText = (name: string): string => {
  if (!name) return '?'
  return Array.from(name.trim())[0] || '?'
}

const formatMeta = (student: SharedStudent): string => {
  const parts = []
  // 兼容各 Portal Student 扩展字段（gradeName/grade/school），通过 as any 访问
  const ext = student as unknown as { gradeName?: string; grade?: string; school?: string }
  if (ext.gradeName) parts.push(ext.gradeName)
  else if (ext.grade) parts.push(ext.grade)
  if (ext.school) parts.push(ext.school)
  return parts.join(' · ') || '暂无信息'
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
  background: var(--color-surface);
  box-shadow: inset 0 0 0 1px var(--color-border);
  color: var(--color-text-secondary);
}
.student-search:focus-within { box-shadow: inset 0 0 0 1px var(--color-brand), 0 0 0 3px color-mix(in srgb, var(--color-brand) 12%, transparent); }
.student-search input { flex: 1; min-width: 0; height: 44px; border: 0; background: transparent; font-size: 14px; }
.student-search input::-webkit-search-cancel-button { display: none; }
.student-search input::placeholder { color: var(--color-text-tertiary); }
.student-list { display: flex; flex-direction: column; gap: 4px; min-height: 0; max-height: 360px; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; }
.is-centered .student-list.has-search { height: 360px; }
.no-results { margin: auto; padding-top: 12px; text-align: center; color: var(--color-text-secondary); font-size: 14px; }
.no-results button { min-height: 44px; padding: 0 10px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-brand); font-size: 13px; font-weight: 600; cursor: pointer; }
.no-results button:hover { text-decoration: underline; }
.student-card { display: flex; flex: none; align-items: center; gap: 12px; width: 100%; min-height: 72px; padding: 12px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-primary); font: inherit; text-align: left; cursor: pointer; }
@media (hover: hover) {
  .student-card:hover { background: var(--color-surface-subtle); }
}
.student-card.active {
  background: color-mix(in srgb, var(--color-brand) 8%, var(--color-surface-elevated));
  box-shadow: inset 3px 0 var(--color-brand), inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 32%, transparent);
}
.student-avatar { display: grid; place-items: center; flex: none; width: 38px; height: 38px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-brand); font-family: var(--font-display); font-size: 17px; }
.student-card.active .student-avatar { background: var(--color-brand); color: var(--paper-high); }
.student-info { display: flex; flex-direction: column; gap: 4px; flex: 1; min-width: 0; }
.student-name-row { display: flex; align-items: center; gap: 6px; min-width: 0; }
.student-name {
  display: -webkit-box;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
  overflow: hidden;
  overflow-wrap: anywhere;
  font-size: 15px;
  font-weight: 600;
  line-height: 1.4;
}
.student-name mark { background: color-mix(in srgb, var(--gold) 28%, transparent); color: inherit; border-radius: 3px; }
.student-tag--current { flex: none; padding: 1px 7px; border-radius: var(--radius-full); background: color-mix(in srgb, var(--color-brand) 10%, transparent); color: var(--color-brand); font-size: 11px; font-weight: 500; line-height: 16px; }
.student-meta { display: flex; align-items: center; gap: 7px; color: var(--color-text-secondary); font-size: 12px; white-space: nowrap; }
.student-default { flex: none; display: inline-flex; gap: 3px; align-items: center; padding-right: 7px; border-right: 1px solid var(--color-border-hover); color: var(--color-accent-yellow); font-weight: 500; line-height: 1; }
.student-details { overflow: hidden; text-overflow: ellipsis; }
.check-icon { display: grid; place-items: center; flex: none; width: 20px; height: 20px; border-radius: var(--radius-full); box-shadow: inset 0 0 0 1px var(--color-border-hover); color: transparent; transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart); }
.check-icon.visible { background: var(--color-brand); color: var(--paper-high); box-shadow: none; }
.bottom-actions { display: flex; gap: 8px; padding-top: 12px; }
.confirm-btn, .secondary-btn { min-height: 44px; padding: 0 16px; border-radius: var(--radius-md); font: inherit; font-size: 13px; font-weight: 500; cursor: pointer; }
.confirm-btn { flex: 1; min-width: 0; display: flex; align-items: center; justify-content: center; gap: 10px; white-space: nowrap; border: 0; background: var(--color-brand); color: var(--paper-high); }
#pending-student { overflow: hidden; text-overflow: ellipsis; padding-left: 10px; border-left: 1px solid color-mix(in srgb, currentColor 40%, transparent); font-weight: 600; line-height: 1.2; }
.confirm-btn:hover:not(:disabled) { background: var(--color-brand-light); }
.confirm-btn:disabled { opacity: .4; cursor: not-allowed; }
.secondary-btn { border: 1px solid var(--color-border); background: transparent; color: var(--color-text-secondary); white-space: nowrap; }
.secondary-btn:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.student-menu:focus { outline: none; }
.student-menu button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
.student-search input:focus { outline: none; }
@media (min-width: 1024px) {
  .student-menu-overlay:not(.is-centered) { background: transparent; }
  .student-menu { right: auto; bottom: auto; width: 360px; max-height: calc(100dvh - 32px); padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); }
  .is-centered .student-menu { top: 50%; left: 50%; transform: translate(-50%, -50%); }
  .menu-handle { display: none; }
  .menu-header { padding-top: 0; }
  .student-card { min-height: 66px; padding: 10px; }
}
@media (max-width: 359px) {
  .student-card { gap: 9px; padding-inline: 9px; }
  .confirm-btn, .secondary-btn { padding-inline: 10px; }
}
@media (prefers-reduced-motion: reduce) { .check-icon { transition: none; } }
</style>
