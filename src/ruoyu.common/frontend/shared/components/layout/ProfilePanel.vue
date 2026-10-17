<template>
  <div class="profile-panel">
    <section class="profile-hero">
      <span class="profile-avatar">{{ initial }}</span>
      <div class="profile-identity">
        <h2>{{ userName }}</h2>
        <p>{{ roleName }}<span v-if="account && account !== userName"> · {{ account }}</span></p>
        <div class="profile-tags">
          <span class="profile-role">{{ roleLabel }}</span>
          <span v-for="subject in subjects" :key="subject" class="profile-subject">{{ subject }}</span>
        </div>
      </div>
      <span class="profile-watermark">{{ roleLabel.slice(0, 1) }}</span>
    </section>

    <section class="profile-section">
      <div class="profile-section-head">
        <div>
          <h3>关联学生</h3>
          <p>学生名单与账号权限由管理员维护。</p>
        </div>
        <button v-if="students.length" type="button" class="profile-text-btn" @click="$emit('open-students')">
          切换学生
        </button>
      </div>
      <div v-if="students.length" class="student-list">
        <div
          v-for="student in students"
          :key="student.id"
          class="student-row"
          :class="{ current: student.id === currentStudentId }"
        >
          <span class="student-initial">{{ student.name.slice(0, 1) }}</span>
          <span class="student-info">
            <b>{{ student.name }}</b>
            <small>{{ student.gradeName || student.grade || '年级未设置' }}</small>
          </span>
          <span v-if="student.id === currentStudentId" class="student-current">当前</span>
          <span v-if="student.isDefault" class="student-default">默认</span>
          <button
            v-if="student.id !== currentStudentId"
            type="button"
            class="student-switch-btn"
            @click="$emit('select-student', student)"
          >
            切换
          </button>
        </div>
      </div>
      <p v-else class="profile-empty">尚未关联学生，请联系管理员绑定学生账号。</p>
    </section>

    <section class="profile-section">
      <div class="profile-section-head">
        <div>
          <h3>账号设置</h3>
          <p>仅保留真实可用的账号与登录操作。</p>
        </div>
      </div>
      <div class="account-list">
        <button v-if="authMethod === 'Password'" type="button" class="account-row" aria-label="修改密码" @click="$emit('change-password')">
          <span class="account-icon">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3"/></svg>
          </span>
          <span class="account-copy"><b>修改密码</b><small>账号密码登录方式</small></span>
          <svg class="account-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
        </button>
        <button v-if="showTeacherEntry" type="button" class="account-row" @click="$emit('teacher-portal')">
          <span class="account-icon">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M2 4h6a4 4 0 0 1 4 4v13a3 3 0 0 0-3-3H2z"/><path d="M22 4h-6a4 4 0 0 0-4 4v13a3 3 0 0 1 3-3h7z"/></svg>
          </span>
          <span class="account-copy"><b>进入教师端</b><small>使用同一账号进入教师工作台</small></span>
          <svg class="account-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
        </button>
        <button type="button" class="account-row account-row--danger" @click="$emit('logout')">
          <span class="account-icon">
            <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><path d="m16 17 5-5-5-5M21 12H9"/></svg>
          </span>
          <span class="account-copy"><b>退出登录</b><small>退出后需要重新验证身份</small></span>
          <svg class="account-chevron" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 18 6-6-6-6"/></svg>
        </button>
      </div>
    </section>

    <div class="profile-note">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8v.1"/></svg>
      <span>账号与科目权限由管理员维护；这里不提供修改入口。</span>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'

interface ProfileStudent {
  id: string
  name: string
  grade?: string
  gradeName?: string
  isDefault?: boolean
}

const props = withDefaults(defineProps<{
  role: 'student' | 'teacher' | 'assistant'
  roleName: string
  roleLabel: string
  userName: string
  account?: string
  authMethod?: string
  students?: ProfileStudent[]
  subjects?: string[]
  currentStudentId?: string | null
  showTeacherEntry?: boolean
}>(), {
  account: '',
  authMethod: '',
  students: () => [],
  subjects: () => [],
  currentStudentId: null,
  showTeacherEntry: false,
})

defineEmits<{
  'open-students': []
  'select-student': [student: ProfileStudent]
  'change-password': []
  'teacher-portal': []
  logout: []
}>()

const initial = computed(() => {
  const first = (props.userName || '若').trim().slice(0, 1)
  return /[A-Za-z0-9]/.test(first) ? props.roleLabel.slice(0, 1) : first
})
</script>

<style scoped>
.profile-panel {
  display: flex;
  flex-direction: column;
  gap: 16px;
  width: 100%;
  max-width: 880px;
}

.profile-hero {
  position: relative;
  display: flex;
  align-items: center;
  gap: 17px;
  min-height: 132px;
  padding: 24px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-xl);
  background:
    radial-gradient(90% 140% at 100% 0%, color-mix(in srgb, var(--color-brand) 10%, transparent), transparent 58%),
    var(--color-surface-elevated);
}

.profile-avatar {
  width: 64px;
  height: 64px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 15px;
  background: var(--color-brand);
  color: var(--paper-high);
  font-family: var(--font-display);
  font-size: 28px;
  box-shadow: 0 12px 24px -18px color-mix(in srgb, var(--color-brand) 60%, transparent);
}

.profile-identity {
  position: relative;
  z-index: 1;
  min-width: 0;
}

.profile-identity h2 {
  font-family: var(--font-display);
  font-size: 24px;
  font-weight: 600;
  letter-spacing: 0.04em;
  line-height: 1.25;
}

.profile-identity p {
  margin-top: 4px;
  font-size: 11.5px;
  color: var(--color-text-tertiary);
}

.profile-tags {
  display: flex;
  flex-wrap: wrap;
  gap: 5px;
  margin-top: 10px;
}

.profile-role,
.profile-subject {
  display: inline-flex;
  align-items: center;
  height: 21px;
  padding: 0 8px;
  border-radius: 5px;
  font-size: 9.5px;
  font-weight: 500;
}

.profile-role {
  background: color-mix(in srgb, var(--color-brand) 10%, transparent);
  color: var(--color-brand);
}

.profile-subject {
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
  border: 1px solid var(--color-border);
}

.profile-watermark {
  position: absolute;
  right: 18px;
  bottom: -27px;
  font-family: var(--font-display);
  font-size: 126px;
  line-height: 1;
  color: var(--color-brand);
  opacity: 0.055;
  pointer-events: none;
  user-select: none;
}

.profile-section {
  padding: 20px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-lg);
  background: var(--color-surface-elevated);
}

.profile-section-head {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 12px;
  margin-bottom: 13px;
}

.profile-section-head h3 {
  font-family: var(--font-display);
  font-size: 17px;
  font-weight: 600;
  letter-spacing: 0.03em;
}

.profile-section-head p {
  margin-top: 3px;
  font-size: 10.5px;
  line-height: 1.6;
  color: var(--color-text-muted);
}

.profile-text-btn {
  flex: none;
  border: 0;
  background: transparent;
  color: var(--color-brand);
  font-size: 10.5px;
  cursor: pointer;
  padding: 3px 0;
}

.student-list {
  display: flex;
  flex-direction: column;
  border-top: 1px solid var(--color-border-subtle);
}

.student-row {
  display: flex;
  align-items: center;
  gap: 9px;
  min-height: 55px;
  border-bottom: 1px dashed var(--color-border-subtle);
}

.student-row:last-child {
  border-bottom: 0;
}

.student-initial {
  width: 29px;
  height: 29px;
  flex: none;
  border-radius: 50%;
  display: grid;
  place-items: center;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-size: 10.5px;
}

.student-row.current .student-initial {
  background: var(--color-brand);
  color: var(--paper-high);
}

.student-info {
  min-width: 0;
  flex: 1;
  display: flex;
  flex-direction: column;
  line-height: 1.3;
}

.student-info b {
  font-size: 12.5px;
  font-weight: 500;
}

.student-info small {
  margin-top: 2px;
  font-size: 10px;
  color: var(--color-text-muted);
}

.student-current,
.student-default {
  flex: none;
  padding: 1px 5px;
  border-radius: 4px;
  font-size: 8.5px;
  color: var(--color-text-tertiary);
  background: var(--color-surface-subtle);
}

.student-current {
  color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 9%, transparent);
}

.student-switch-btn {
  flex: none;
  border: 0;
  background: transparent;
  color: var(--color-brand);
  font-size: 10.5px;
  cursor: pointer;
  padding: 3px 0 3px 6px;
}

.profile-empty {
  padding: 16px 0;
  font-size: 11.5px;
  color: var(--color-text-muted);
  border-top: 1px solid var(--color-border-subtle);
}

.account-list {
  display: flex;
  flex-direction: column;
  border-top: 1px solid var(--color-border-subtle);
}

.account-row {
  display: flex;
  align-items: center;
  gap: 10px;
  min-height: 56px;
  width: 100%;
  padding: 0;
  border: 0;
  border-bottom: 1px dashed var(--color-border-subtle);
  background: transparent;
  color: var(--color-text-primary);
  text-align: left;
  cursor: pointer;
}

.account-row:last-child {
  border-bottom: 0;
}

.account-row:hover .account-copy b {
  color: var(--color-brand);
}

.account-icon {
  width: 27px;
  height: 27px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 7px;
  background: var(--color-surface-subtle);
  color: var(--color-text-tertiary);
}

.account-icon svg {
  width: 15px;
  height: 15px;
}

.account-copy {
  min-width: 0;
  flex: 1;
  display: flex;
  flex-direction: column;
  line-height: 1.3;
}

.account-copy b {
  font-size: 12.5px;
  font-weight: 500;
  transition: color 0.2s var(--ease-out-quart);
}

.account-copy small {
  margin-top: 2px;
  font-size: 10px;
  color: var(--color-text-muted);
}

.account-chevron {
  flex: none;
  color: var(--color-text-muted);
}

.account-row--danger .account-copy b {
  color: var(--color-accent-red);
}

.account-row--danger .account-icon {
  background: var(--color-accent-red-bg);
  color: var(--color-accent-red);
}

.profile-note {
  display: flex;
  align-items: flex-start;
  gap: 7px;
  padding: 11px 13px;
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-md);
  background: color-mix(in srgb, var(--color-surface-elevated) 60%, transparent);
  color: var(--color-text-muted);
  font-size: 10px;
  line-height: 1.65;
}

.profile-note svg {
  width: 14px;
  height: 14px;
  flex: none;
  margin-top: 1px;
}

@media (max-width: 1023px) {
  .profile-panel {
    max-width: none;
  }

  .profile-hero {
    min-height: 112px;
    padding: 19px;
    gap: 13px;
    border-radius: var(--radius-lg);
  }

  .profile-avatar {
    width: 54px;
    height: 54px;
    border-radius: 13px;
    font-size: 24px;
  }

  .profile-identity h2 {
    font-size: 21px;
  }

  .profile-section {
    padding: 16px;
  }
}
</style>
