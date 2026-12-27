<template>
  <!-- Wide panels: an identity banner over linked students and a narrower account column.
       Narrow panels (phones, tablets, small desktops): one column in the same order. -->
  <div class="profile-panel">
    <div class="profile-grid">
      <section class="profile-card profile-hero" aria-labelledby="profile-name">
        <RizhiLandscape v-if="skin === 'rizhi'" class="profile-scene" :tone="roleName === '教师' ? 'dai' : 'qing'" :width="900" :height="200" :sun-x="560" :sun-y="54" />
        <span class="profile-avatar" aria-hidden="true">{{ initial }}</span>
        <div class="profile-identity">
          <h2 id="profile-name">{{ userName }}</h2>
          <p v-if="account && account !== userName">{{ account }}</p>
          <div v-if="showRole || subjects.length" class="profile-tags">
            <span v-if="showRole" class="profile-role ip-tag" data-tone="brand">{{ roleLabel }}</span>
            <span v-for="subject in subjects" :key="subject" class="profile-subject ip-tag">{{ subject }}</span>
          </div>
        </div>
        <dl class="profile-facts">
          <div class="profile-current">
            <dt>当前学生</dt>
            <dd>
              <span class="profile-current-name">
                <b>{{ currentStudent?.name || '未选择学生' }}</b>
                <small>{{ currentStudent ? grades.get(currentStudent.id) : students.length ? '选择学生后开始学习' : '暂无可选学生' }}</small>
              </span>
              <button type="button" class="profile-current-switch" :aria-label="currentStudent ? '更换当前学生' : students.length ? '选择学生' : '如何关联'" @click="$emit('open-students')">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 4 3 8l4 4M3 8h13M17 20l4-4-4-4M21 16H8"/></svg>
                {{ currentStudent ? '更换' : students.length ? '选择' : '如何关联' }}
              </button>
            </dd>
          </div>
        </dl>
      </section>

      <section class="profile-card profile-students" aria-labelledby="profile-students-title">
        <div class="profile-section-head">
          <h3 id="profile-students-title">关联学生<span v-if="students.length" class="profile-count">{{ students.length }}</span></h3>
          <button
            v-if="students.length > previewSize"
            type="button"
            class="profile-expand"
            aria-controls="profile-roster"
            :aria-expanded="expanded"
            @click="expanded = !expanded"
          >
            {{ expanded ? '收起' : '展开全部' }}
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
          </button>
        </div>
        <ul v-if="students.length" id="profile-roster" class="student-grid">
          <li
            v-for="student in visibleStudents"
            :key="student.id"
            class="student-card"
            :tabindex="student.id === currentStudentId ? -1 : undefined"
            :class="{ current: student.id === currentStudentId }"
            :aria-current="student.id === currentStudentId ? 'true' : undefined"
          >
            <span class="student-initial" aria-hidden="true">{{ nameInitial(student.name, '学') }}</span>
            <span class="student-info">
              <b>{{ student.name }}</b>
              <small>{{ grades.get(student.id) }}<span v-if="student.isDefault" class="student-default">默认</span></small>
            </span>
            <span class="student-meta">
              <span v-if="student.id === currentStudentId" class="student-badge ip-tag" data-tone="brand">
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5"/></svg>当前
              </span>
              <button
                v-if="student.id !== currentStudentId"
                type="button"
                class="student-switch-btn"
                :aria-label="`切换到${student.name}，${grades.get(student.id)}`"
                @click="switchStudent(student, $event)"
              >
                切换
                <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
              </button>
            </span>
          </li>
        </ul>
        <div v-else class="profile-empty">
          <span class="profile-empty-icon" aria-hidden="true">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20a6.5 6.5 0 0 1 13 0M16 4.5a3.5 3.5 0 0 1 0 7M18 14.5a6.5 6.5 0 0 1 3.5 5.5"/></svg>
          </span>
          <p>刷新后仍无学生？请联系管理员关联账号。</p>
        </div>
        <p class="profile-note">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8v.1"/></svg>
          <span>名单、账号和科目权限由管理员维护。</span>
        </p>
      </section>

      <section class="profile-card profile-account" aria-labelledby="profile-account-title">
        <div class="profile-section-head">
          <h3 id="profile-account-title">账号设置</h3>
        </div>
        <div class="account-list">
          <button v-if="authMethod === 'Password'" type="button" class="account-row" aria-label="修改密码" @click="$emit('change-password')">
            <span class="account-icon">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3"/></svg>
            </span>
            <span class="account-copy"><b>修改密码</b><small>账号密码登录方式</small></span>
            <svg class="account-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
          </button>
          <button v-if="showTeacherEntry" type="button" class="account-row" @click="$emit('teacher-portal')">
            <span class="account-icon">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M2 4h6a4 4 0 0 1 4 4v13a3 3 0 0 0-3-3H2z"/><path d="M22 4h-6a4 4 0 0 0-4 4v13a3 3 0 0 1 3-3h7z"/></svg>
            </span>
            <span class="account-copy"><b>进入教师端</b><small>使用同一账号进入教师工作台</small></span>
            <svg class="account-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
          </button>
          <a v-if="guideUrl" class="account-row" :href="guideUrl" target="_blank" rel="noopener" aria-label="使用指南">
            <span class="account-icon">
              <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M9.6 9.3a2.5 2.5 0 0 1 4.8.9c0 1.7-2.4 2.2-2.4 3.6M12 17h.01"/></svg>
            </span>
            <span class="account-copy"><b>使用指南</b><small>上传错题、筛书等功能的图文说明</small></span>
            <svg class="account-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 17 17 7M8 7h9v9"/></svg>
          </a>
        </div>
        <SkinPicker class="profile-skin" legend="外观" />
        <button type="button" class="profile-logout" @click="$emit('logout')">
          <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><path d="m16 17 5-5-5-5M21 12H9"/></svg>
          <span><b>退出登录</b></span>
        </button>
      </section>
    </div>
  </div>
</template>

<script setup lang="ts">
import { nameInitial } from '../../utils/nameInitial'
import { announceStudent, studentGrades } from '@shared/utils/studentDisplay'
import { computed, nextTick, ref } from 'vue'
import SkinPicker from '../common/SkinPicker.vue'
import RizhiLandscape from './RizhiLandscape.vue'
import { usePortalSkin } from '../../composables/usePortalSkin'

const { skin } = usePortalSkin()

interface ProfileStudent {
  id: string
  name: string
  grade?: string
  gradeName?: string
  isDefault?: boolean
}

const props = withDefaults(defineProps<{
  roleName: string
  roleLabel: string
  userName: string
  account?: string
  authMethod?: string
  students?: ProfileStudent[]
  subjects?: string[]
  currentStudentId?: string | null
  showTeacherEntry?: boolean
  guideUrl?: string
}>(), {
  account: '',
  authMethod: '',
  students: () => [],
  subjects: () => [],
  currentStudentId: null,
  showTeacherEntry: false,
  guideUrl: '',
})

const emit = defineEmits<{
  'open-students': []
  'select-student': [student: ProfileStudent]
  'change-password': []
  'teacher-portal': []
  logout: []
}>()

const grades = computed(() => studentGrades(props.students))
function switchStudent(student: ProfileStudent, event?: MouseEvent) {
  const card = (event?.currentTarget as HTMLElement | null)?.closest('li')
  emit('select-student', student)
  // The activated button is replaced by the current badge.
  if (card) void nextTick(() => {
    if (props.currentStudentId !== student.id) return
    card.focus({ preventScroll: true })
    announceStudent('已切换到', student.name, grades.value.get(student.id) || '年级未设置')
  })
}

const showRole = computed(() => props.userName !== props.roleName + '账号')
const initial = computed(() => nameInitial(props.userName, props.roleLabel.slice(0, 1)))
const currentStudent = computed(() => props.students.find(student => student.id === props.currentStudentId))
const previewSize = 4
const expanded = ref(false)
const visibleStudents = computed(() => {
  if (expanded.value || props.students.length <= previewSize) return props.students
  const preview = props.students.slice(0, previewSize)
  const current = currentStudent.value
  if (current && !preview.includes(current)) preview[previewSize - 1] = current
  return preview
})
</script>

<style scoped>
/* The layout follows the panel's own width, so the side rail and the content padding
   at each breakpoint never squeeze linked students into one narrow column. */
.profile-panel {
  width: 100%;
  container: profile / inline-size;
}

.profile-grid {
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(300px, 340px);
  grid-template-areas:
    "hero hero"
    "students account";
  align-items: start;
  gap: 18px;
}

@container profile (max-width: 819px) {
  .profile-grid {
    grid-template-columns: minmax(0, 1fr);
    grid-template-areas:
      "hero"
      "students"
      "account";
    gap: 14px;
  }
}

.profile-hero { grid-area: hero; }
.profile-students { grid-area: students; }
.profile-account { grid-area: account; }

.profile-card {
  min-width: 0;
  padding: 22px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-rest);
}

/* Identity */
.profile-hero {
  position: relative;
  display: flex;
  align-items: center;
  gap: 20px;
  padding: 22px 26px;
  overflow: hidden;
  background:
    radial-gradient(60% 160% at 100% 0%, color-mix(in srgb, var(--color-brand) 12%, transparent), transparent 64%),
    var(--color-surface-elevated);
}

.profile-hero::after {
  content: "";
  position: absolute;
  inset: 0 0 auto;
  height: 3px;
  background: linear-gradient(90deg, var(--color-brand), color-mix(in srgb, var(--color-brand) 10%, transparent) 70%);
}

.profile-avatar {
  width: 72px;
  height: 72px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 20px;
  background: linear-gradient(145deg, var(--color-brand-light, var(--color-brand)), var(--color-brand));
  color: var(--paper-high);
  font-family: var(--font-display);
  font-size: 32px;
  box-shadow: 0 14px 28px -16px color-mix(in srgb, var(--color-brand) 75%, transparent), inset 0 1px 0 rgba(255, 255, 255, 0.16);
}

.profile-identity {
  flex: 1;
  min-width: 0;
}

.profile-identity h2 {
  overflow: hidden;
  font-family: var(--font-display);
  font-size: 26px;
  font-weight: 600;
  letter-spacing: 0.04em;
  line-height: 1.3;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.profile-identity p {
  margin-top: 3px;
  overflow: hidden;
  color: var(--color-text-tertiary);
  font-size: 13px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.profile-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 7px;
}

.profile-facts {
  position: relative;
  flex: none;
  width: min(42%, 340px);
  padding: 12px 16px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  background: color-mix(in srgb, var(--color-surface) 72%, transparent);
}

.profile-current,
.profile-current-name {
  min-width: 0;
}

.profile-current dt {
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.profile-current dd {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-top: 5px;
}

.profile-current-name {
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
}

.profile-current-name b {
  overflow-wrap: anywhere;
  font-size: 15px;
  font-weight: 600;
  line-height: 1.4;
}

.profile-current-name small {
  color: var(--color-text-secondary);
  font-size: 12px;
  line-height: 1.4;
  text-wrap: balance;
  overflow-wrap: anywhere;
}

.profile-current-switch {
  display: inline-flex;
  flex: none;
  align-items: center;
  justify-content: center;
  gap: 4px;
  min-height: 34px;
  padding: 0 10px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  font: inherit;
  font-size: 12.5px;
  font-weight: 500;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}

.profile-current-switch svg {
  width: 14px;
  height: 14px;
}

.profile-current-switch:hover {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--color-surface-elevated));
}

/* Section headings */
.profile-section-head {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  min-height: 36px;
  margin-bottom: 14px;
}

.profile-section-head h3 {
  display: flex;
  align-items: center;
  gap: 8px;
  font-family: var(--font-display);
  font-size: 18px;
  font-weight: 600;
  letter-spacing: 0.03em;
}

.profile-count {
  display: inline-grid;
  place-items: center;
  min-width: 22px;
  height: 22px;
  padding: 0 7px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-family: var(--font-sans);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: 0;
  font-variant-numeric: tabular-nums;
}

.profile-expand {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  min-height: 36px;
  padding: 0 8px;
  margin-right: -8px;
  border: none;
  border-radius: var(--radius-md);
  background: transparent;
  color: var(--color-brand);
  font: inherit;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart);
}

.profile-expand svg,
.student-switch-btn svg {
  width: 14px;
  height: 14px;
}

.profile-expand[aria-expanded="true"] svg {
  transform: rotate(180deg);
}

.profile-expand:hover {
  background: color-mix(in srgb, var(--color-brand) 7%, transparent);
}

/* Linked students */
.student-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 216px), 1fr));
  gap: 10px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.student-card {
  position: relative;
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;
  min-height: 64px;
  padding: 9px 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-elevated);
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
}

.student-card:not(.current):hover {
  border-color: var(--color-border-hover);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-hover);
  transform: translateY(-1px);
}

.student-card.current {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 6%, var(--color-surface-elevated));
  box-shadow: inset 0 0 0 0.5px var(--color-brand);
}

.student-initial {
  width: 36px;
  height: 36px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-family: var(--font-display);
  font-size: 16px;
}

.student-card.current .student-initial {
  background: var(--color-brand);
  color: var(--paper-high);
}

.student-info {
  min-width: 0;
  flex: 1;
  display: flex;
  flex-direction: column;
  line-height: 1.35;
}

.student-info b {
  overflow-wrap: anywhere;
  font-size: 15px;
  font-weight: 600;
}

.student-info small {
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 6px;
  margin-top: 3px;
  color: var(--color-text-secondary);
  font-size: 12px;
  overflow-wrap: anywhere;
}

.student-default {
  border-left: 1px solid var(--color-border-hover);
  padding-left: 6px;
  color: var(--color-brand);
  line-height: 1;
}

.student-meta {
  display: flex;
  flex: none;
  align-items: center;
  gap: 6px;
}

.student-badge svg {
  width: 12px;
  height: 12px;
}

.student-switch-btn {
  display: inline-flex;
  align-items: center;
  gap: 3px;
  min-height: 32px;
  padding: 0;
  border: 0;
  background: transparent;
  color: var(--color-brand);
  font: inherit;
  font-size: 13px;
  font-weight: 500;
  cursor: pointer;
}

/* The whole card is the switch target; the button keeps the accessible name. */
.student-switch-btn::after {
  content: "";
  position: absolute;
  inset: 0;
  border-radius: var(--radius-md);
}

.profile-empty {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 10px;
  padding: 28px 16px;
  border: 1px dashed var(--color-border-hover);
  border-radius: var(--radius-lg);
  color: var(--color-text-tertiary);
  font-size: 13.5px;
  text-align: center;
}

.profile-empty-icon {
  display: grid;
  place-items: center;
  width: 44px;
  height: 44px;
  border-radius: 50%;
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
}

.profile-empty-icon svg {
  width: 22px;
  height: 22px;
}

.profile-note {
  display: flex;
  align-items: flex-start;
  gap: 8px;
  margin-top: 16px;
  padding-top: 14px;
  border-top: 1px solid var(--color-border-subtle);
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  line-height: 1.6;
}

.profile-note svg {
  width: 15px;
  height: 15px;
  flex: none;
  margin-top: 2px;
}

/* Account actions */
.account-list {
  display: flex;
  flex-direction: column;
  gap: 2px;
  margin: 0 -10px;
}

.account-row {
  display: flex;
  align-items: center;
  gap: 12px;
  width: 100%;
  min-height: 56px;
  padding: 8px 10px;
  border: 0;
  border-radius: var(--radius-md);
  background: transparent;
  color: var(--color-text-primary);
  font: inherit;
  text-align: left;
  text-decoration: none;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart);
}

.account-row:hover {
  background: var(--color-surface-subtle);
}

.account-icon {
  width: 34px;
  height: 34px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 10px;
  background: color-mix(in srgb, var(--color-brand) 9%, transparent);
  color: var(--color-brand);
}

.account-icon svg {
  width: 17px;
  height: 17px;
}

.account-copy {
  min-width: 0;
  flex: 1;
  display: flex;
  flex-direction: column;
  line-height: 1.35;
}

.account-copy b,
.profile-logout b {
  font-size: 14px;
  font-weight: 600;
}

.account-copy small {
  margin-top: 2px;
  color: var(--color-text-tertiary);
  font-size: 12px;
}

.account-chevron {
  flex: none;
  color: var(--color-text-muted);
  transition: transform 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.account-row:hover .account-chevron {
  color: var(--color-brand);
  transform: translateX(2px);
}

.profile-skin {
  margin-top: 16px;
  padding-top: 14px;
  border-top: 1px solid var(--color-border-subtle);
}

/* An account without a password, a guide or a second site has no rows, so the skins come first. */
.account-list:empty { display: none; }
.account-list:empty + .profile-skin { margin-top: 0; padding-top: 0; border-top: 0; }

.profile-logout {
  display: flex;
  align-items: center;
  gap: 12px;
  width: 100%;
  min-height: 48px;
  margin-top: 12px;
  padding: 8px 12px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-md);
  background: transparent;
  color: var(--color-accent-red);
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: background-color 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart);
}

.profile-logout svg {
  width: 18px;
  height: 18px;
  flex: none;
}

.profile-logout span {
  display: flex;
  flex-direction: column;
  line-height: 1.35;
}

.profile-logout:hover {
  border-color: color-mix(in srgb, var(--color-accent-red) 45%, transparent);
  background: var(--color-accent-red-bg);
}

.profile-panel :is(button, a):focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.student-card:focus-visible,
.student-card:has(.student-switch-btn:focus-visible) {
  outline: 2px solid var(--color-brand);
  outline-offset: 2px;
}

.profile-panel .student-card .student-switch-btn:focus-visible {
  outline: none;
}

@media (max-width: 1023px) {
  .profile-card {
    padding: 18px;
    border-radius: var(--radius-lg);
  }

  .profile-hero {
    flex-wrap: wrap;
    gap: 14px 16px;
    padding: 20px 18px 18px;
  }

  .profile-avatar {
    width: 58px;
    height: 58px;
    border-radius: 17px;
    font-size: 26px;
  }

  .profile-identity h2 {
    font-size: 22px;
  }

  .profile-facts {
    width: 100%;
    padding: 12px 0 0;
    border: none;
    border-top: 1px solid var(--color-border);
    border-radius: 0;
    background: transparent;
  }

  .profile-current {
    display: flex;
    gap: 14px;
    align-items: center;
  }

  .profile-current dt {
    flex: none;
  }

  .profile-current dd {
    flex: 1;
    min-width: 0;
    margin: 0;
  }

  .profile-current-name {
    flex-flow: row wrap;
    align-items: baseline;
    gap: 2px 8px;
  }

  .student-grid {
    gap: 8px;
    grid-template-columns: repeat(auto-fill, minmax(min(100%, 250px), 1fr));
  }
}

@media (pointer: coarse) {
  .profile-expand,
  .profile-current-switch {
    min-height: 44px;
  }
}

@media (prefers-reduced-motion: reduce) {
  .student-card,
  .account-row,
  .account-chevron,
  .profile-expand,
  .profile-current-switch,
  .profile-logout {
    transition: none;
  }

  .student-card:not(.current):hover {
    transform: none;
  }
}

/* 日知: the identity banner sits on a 青绿山水 scene, washed white on the left. */
:root[data-skin="rizhi"] .profile-hero { isolation: isolate; min-height: 128px; background: #f3f6f0; }
:root[data-skin="rizhi"] .profile-scene { z-index: -2; }
:root[data-skin="rizhi"] .profile-hero::after { inset: 0; height: auto; z-index: -1; background: linear-gradient(90deg, rgba(255, 255, 255, .94) 0, rgba(255, 255, 255, .8) 40%, rgba(255, 255, 255, .2) 100%); }
:root[data-skin="rizhi"] .profile-avatar { border-radius: 50%; background: var(--color-brand); box-shadow: 0 0 0 4px rgba(255, 255, 255, .8); }
:root[data-skin="rizhi"] .profile-facts { background: rgba(255, 255, 255, .82); backdrop-filter: blur(6px); -webkit-backdrop-filter: blur(6px); }
</style>
