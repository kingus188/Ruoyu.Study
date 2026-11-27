<template>
  <Teleport to="body">
    <div v-if="showStudentSelector" class="student-menu-overlay" :class="{ 'is-centered': !anchored }" @click.self="handleCancel">
      <section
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
          <div class="menu-identity">
            <h2 class="dialog-title" id="student-menu-title">切换学生</h2>
            <p>切换后，学习数据将跟随所选学生。</p>
          </div>
          <CloseButton variant="quiet" aria-label="关闭学生选择" @click="handleCancel" />
        </header>

        <div class="menu-students">
          <p class="menu-label">关联学生 <span>STUDENTS</span></p>
          <div class="student-list">
            <button v-if="allowAll" type="button" class="student-card"
              :class="{ active: selectedId === null }" :aria-pressed="selectedId === null" @click="selectedId = null">
              <span class="student-avatar" aria-hidden="true">全</span>
              <span class="student-info"><b class="student-name">全部学生</b><small class="student-meta">查看全部待确认错题</small></span>
            </button>
            <button
              v-for="student in sortedStudents"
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
                  <b class="student-name">{{ student.name }}</b>
                  <span v-if="student.isDefault" class="student-tag">默认</span>
                  <span v-if="!allSelected && student.id === selectedStudent?.id" class="student-tag student-tag--current">当前</span>
                </span>
                <small class="student-meta">{{ formatMeta(student) }}</small>
              </span>
              <span class="check-icon" :class="{ visible: selectedId === student.id }" aria-hidden="true">
                <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"><path d="m5 12 4 4L19 6"/></svg>
              </span>
            </button>
          </div>
        </div>

        <div class="bottom-actions">
          <button
            v-if="showSetDefaultAction"
            type="button"
            class="secondary-btn"
            @click="handleSetDefaultAndConfirm"
          >
            设为默认
          </button>
          <button type="button" class="confirm-btn" :disabled="!selectedId && !allowAll" @click="handleConfirm">
            确认选择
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

const props = defineProps<{ allowAll?: boolean; allSelected?: boolean }>()
const emit = defineEmits<{
  confirm: [student: SharedStudent]
  all: []
  cancel: []
}>()

const { students, selectedStudent, defaultStudentId, showStudentSelector, closeStudentSelector, selectStudent, setDefaultStudent } = useStudentContext()
const { openModal, closeModal } = useModalManager()

const selectedId = ref<string | null>(null)
const panel = ref<HTMLElement | null>(null)
const position = ref<CSSProperties>({})
const anchored = ref(false)
const positioned = ref(false)
let opener: HTMLElement | null = null
let modalOpen = false

// Both portals offer this action when the selected student differs from the default.
const showSetDefaultAction = computed(() => {
  if (!selectedId.value) return false
  return selectedId.value !== defaultStudentId.value
    || !selectedStudent.value?.isDefault
})

const sortedStudents = computed(() => {
  const list = [...students.value]
  list.sort((a, b) => {
    const aDefault = a.isDefault ? 1 : 0
    const bDefault = b.isDefault ? 1 : 0
    return bDefault - aDefault
  })
  return list
})

watch(showStudentSelector, async (newVal) => {
  if (newVal) {
    selectedId.value = props.allSelected ? null : selectedStudent.value?.id || null
    opener = document.activeElement instanceof HTMLElement && document.activeElement !== document.body ? document.activeElement : null
    positioned.value = false
    if (!modalOpen) { openModal(); modalOpen = true }
    document.addEventListener('keydown', handleKeydown, true)
    window.addEventListener('resize', updatePosition)
    await nextTick()
    updatePosition()
    await nextTick()
    panel.value?.focus({ preventScroll: true })
  } else {
    release()
  }
}, { immediate: true })

onUnmounted(release)

function release() {
  document.removeEventListener('keydown', handleKeydown, true)
  window.removeEventListener('resize', updatePosition)
  if (modalOpen) { closeModal(); modalOpen = false }
  const target = opener
  opener = null
  if (target) void nextTick(() => {
    if (target.isConnected && target.getClientRects().length) target.focus({ preventScroll: true })
  })
}

// 桌面端从顶栏学生按钮打开时贴近按钮弹出；其他入口与手机端使用居中弹窗 / 底部面板。
function updatePosition() {
  if (!panel.value) return
  const anchor = opener?.closest<HTMLElement>('.student-switch')
  if (window.innerWidth < 1024 || !anchor || !anchor.getClientRects().length) {
    anchored.value = false
    position.value = {}
    positioned.value = true
    return
  }
  anchored.value = true
  const bounds = anchor.getBoundingClientRect()
  const width = panel.value.offsetWidth
  const height = panel.value.offsetHeight
  position.value = {
    left: `${Math.max(16, Math.min(bounds.left, window.innerWidth - width - 16))}px`,
    top: `${Math.max(16, Math.min(bounds.bottom + 12, window.innerHeight - height - 16))}px`,
  }
  positioned.value = true
}

function handleKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopImmediatePropagation()
    handleCancel()
  } else if (event.key === 'Tab' && panel.value) {
    const controls = Array.from(panel.value.querySelectorAll<HTMLElement>('button:not(:disabled)'))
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
  if (!selectedId.value) return
  setDefaultStudent(selectedId.value)
  handleConfirm()
}

const handleConfirm = () => {
  if (props.allowAll && selectedId.value === null) {
    closeStudentSelector()
    emit('all')
    return
  }
  const student = students.value.find(s => s.id === selectedId.value)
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
  return name.slice(0, 1)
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
.menu-header { display: flex; align-items: center; gap: 12px; padding: 8px; }
.menu-identity { min-width: 0; flex: 1; }
.menu-identity p { margin-top: 4px; color: var(--color-text-secondary); font-size: 12px; }
.menu-students { display: flex; flex-direction: column; min-height: 0; padding: 16px 0; border-block: 1px solid var(--color-border); }
.menu-label { display: flex; align-items: center; gap: 8px; padding: 0 12px 12px; color: var(--color-text-secondary); font-size: 12px; }
.menu-label span { font-family: var(--font-mono); font-size: 10px; letter-spacing: .06em; }
.student-list { display: flex; flex-direction: column; gap: 4px; min-height: 0; max-height: 360px; overflow-y: auto; overscroll-behavior: contain; scrollbar-width: thin; }
.student-card { display: flex; align-items: center; gap: 12px; width: 100%; min-height: 72px; padding: 12px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-primary); font: inherit; text-align: left; cursor: pointer; }
.student-card:hover { background: var(--color-surface-subtle); }
.student-card.active { background: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated)); }
.student-avatar { display: grid; place-items: center; flex: none; width: 38px; height: 38px; border-radius: var(--radius-md); background: var(--color-accent-green-bg); color: var(--color-accent-green); font-family: var(--font-display); font-size: 17px; }
.student-card.active .student-avatar { background: var(--color-brand); color: var(--paper-high); }
.student-info { display: flex; flex-direction: column; gap: 4px; flex: 1; min-width: 0; }
.student-name-row { display: flex; align-items: center; gap: 6px; min-width: 0; }
.student-name { overflow: hidden; font-size: 14px; font-weight: 500; text-overflow: ellipsis; white-space: nowrap; }
.student-tag { flex: none; padding: 1px 6px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-text-secondary); font-size: 10px; line-height: 16px; }
.student-tag--current { background: transparent; color: var(--color-brand); box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 35%, transparent); }
.student-meta { overflow: hidden; color: var(--color-text-secondary); font-size: 11px; text-overflow: ellipsis; white-space: nowrap; }
.check-icon { display: grid; place-items: center; flex: none; width: 22px; height: 22px; border-radius: var(--radius-full); background: var(--color-brand); color: var(--paper-high); opacity: 0; transform: scale(.6); transition: opacity .2s var(--ease-out-quart), transform .2s var(--ease-out-quart); }
.check-icon.visible { opacity: 1; transform: scale(1); }
.bottom-actions { display: flex; gap: 8px; padding-top: 12px; }
.confirm-btn, .secondary-btn { min-height: 44px; padding: 0 16px; border-radius: var(--radius-md); font: inherit; font-size: 13px; font-weight: 500; cursor: pointer; }
.confirm-btn { flex: 1; border: 0; background: var(--color-brand); color: var(--paper-high); }
.confirm-btn:hover:not(:disabled) { background: var(--color-brand-light); }
.confirm-btn:disabled { opacity: .4; cursor: not-allowed; }
.secondary-btn { border: 1px solid var(--color-border); background: transparent; color: var(--color-text-secondary); white-space: nowrap; }
.secondary-btn:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.student-menu:focus { outline: none; }
.student-menu :focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
@media (min-width: 1024px) {
  .student-menu-overlay:not(.is-centered) { background: transparent; }
  .student-menu { right: auto; bottom: auto; width: 360px; max-height: calc(100dvh - 32px); padding: 0 12px 12px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); }
  .is-centered .student-menu { top: 50%; left: 50%; transform: translate(-50%, -50%); }
  .menu-handle { display: none; }
  .menu-header { padding: 8px 10px; }
  .student-card { min-height: 66px; padding: 10px; }
}
@media (max-width: 359px) { .student-card { gap: 9px; padding-inline: 9px; } }
@media (prefers-reduced-motion: reduce) { .check-icon { transition: none; } }
</style>
