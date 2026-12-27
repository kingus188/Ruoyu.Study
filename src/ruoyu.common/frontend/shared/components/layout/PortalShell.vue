<template>
  <div v-portal-touch-focus class="portal-shell" :class="`role-${role}`" :style="{ '--portal-scrollbar-lane': `${scrollbarLane}px` }" :inert="menuOpen || studentMenuOpen || !!switchTarget || immersive">
    <aside v-if="isAuthenticated" class="portal-rail" :class="{ 'is-collapsed': railCollapsed && paper }" aria-label="主导航">
      <div class="rail-head">
        <button class="rail-brand" type="button" :aria-label="railCollapsed || rizhi ? '若愚智库' : undefined" @click="$emit('select', homeTab)">
          <span class="rail-seal">若</span>
          <span class="rail-brand-copy">
            <b>若愚智库</b>
            <small>{{ mingchuang ? `${roleName}端` : 'RUOYU STUDY' }}</small>
          </span>
        </button>
        <button
          v-if="paper"
          class="rail-toggle"
          type="button"
          :aria-label="railCollapsed ? '展开侧栏' : '收起侧栏'"
          :title="railCollapsed ? '展开侧栏' : '收起侧栏'"
          :aria-expanded="!railCollapsed"
          @click="toggleRail"
        >
          <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3.5" y="4.5" width="17" height="15" rx="3"/><path d="M9.5 4.5v15"/><path :d="railCollapsed ? 'm13.5 10 2 2-2 2' : 'm16 10-2 2 2 2'"/></svg>
        </button>
      </div>

      <div class="rail-role" :title="railCollapsed ? roleName : undefined">
        <span class="rail-role-dot"></span>
        <span class="rail-role-name">{{ roleName }}</span>
        <span class="rail-role-en">{{ roleEn }}</span>
      </div>

      <nav class="rail-nav">
        <button
          v-for="tab in tabs"
          :key="tab.id"
          type="button"
          class="rail-nav-item"
          :class="{ active: activeTab === tab.id }"
          :aria-label="tab.badgeDescription ? tab.label : undefined"
          :aria-description="tab.badgeDescription"
          :aria-current="activeTab === tab.id ? 'page' : undefined"
          @click="$emit('select', tab.id)"
        >
          <span class="rail-nav-icon" v-html="icons[tab.icon] || icons.records"></span>
          <span class="rail-nav-label" :class="{ 'rail-tip': railCollapsed && paper }">{{ tab.label }}</span>
          <span v-if="tab.badge" class="nav-badge rail-badge" :aria-label="`${tab.badge} 项待处理`">{{ badgeText(tab.badge) }}</span>
        </button>
      </nav>

      <div class="rail-foot">
        <button class="rail-account" type="button" aria-haspopup="dialog" :aria-expanded="menuOpen" :aria-controls="menuOpen ? 'portal-account-menu' : undefined" :aria-label="accountMenuLabel" @click="openAccountMenu">
          <span class="rail-avatar">{{ avatarText }}</span>
          <span class="rail-account-copy">
            <b>{{ userName }}</b>
            <small>{{ role === 'teacher' ? subjectSummary : roleName }}</small>
          </span>
          <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
        </button>
        <p v-if="rizhi" class="rail-verse" aria-hidden="true">日知其所亡</p>
        <p v-else-if="paper" class="rail-signature">INK &amp; PAPER · 2026</p>
      </div>
    </aside>

    <div class="portal-main">
      <header class="portal-topbar" :class="{ 'portal-topbar--bare': !isAuthenticated }">
        <button class="topbar-brand" type="button" @click="$emit('select', homeTab)" aria-label="若愚智库">
          <span class="topbar-seal">若</span>
          <span class="topbar-brand-name">若愚智库</span>
        </button>

        <button
          v-if="isAuthenticated && !hideStudentSwitch"
          type="button"
          class="student-switch"
          :class="{ disambiguated: String(studentSub).includes(' · ') }"
          aria-haspopup="dialog"
          :aria-description="studentSub ? String(studentSub) : undefined"
          :title="studentName ? [studentName, studentSub, '切换学生'].filter(Boolean).join(' · ') : '选择学生'"
          :aria-expanded="studentMenuOpen"
          :aria-controls="studentMenuOpen ? 'portal-student-menu' : undefined"
          :aria-label="studentName ? `当前学生 ${studentName}` : '选择学生'"
          @click="openStudents"
        >
          <span class="student-avatar">{{ studentInitial }}</span>
          <span class="student-copy">
            <b>{{ studentName || '未选择学生' }}</b>
            <small>{{ studentName ? studentSub || '年级未设置' : '选择学生后开始' }}</small>
          </span>
          <svg v-if="canSwitch" class="menu-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
        </button>

        <!-- 明窗 names the current page in the top bar on a desktop; phones keep the in-page title. -->
        <div v-if="mingchuang && isAuthenticated && currentTab" class="topbar-title">
          <h1>{{ currentTab.label }}</h1>
          <p v-if="currentTab.hint">{{ currentTab.hint }}</p>
        </div>

        <div class="topbar-spacer"></div>

        <div v-if="!isAuthenticated" class="topbar-role">
          <svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <path v-if="role === 'student'" d="m2 9 10-5 10 5-10 5zM6 11v6q6 4 12 0v-6m4-2v7" />
            <path v-else d="M12 6q-4-3-10-1v14q6-2 10 1 4-3 10-1V5q-6-2-10 1v14" />
          </svg>
          {{ roleName }}端
        </div>

        <slot name="quick" />

        <button
          v-if="isAuthenticated"
          type="button"
          class="topbar-account"
          :class="{ 'is-current': mingchuang && compactTabbar && activeTab === 'me' }"
          :aria-label="accountMenuLabel"
          aria-haspopup="dialog"
          :aria-expanded="menuOpen"
          :aria-controls="menuOpen ? 'portal-account-menu' : undefined"
          @click="openAccountMenu"
        >
          <span class="account-avatar">{{ avatarText }}</span>
          <span v-if="role === 'teacher'" class="teacher-identity">
            <strong>{{ userName }}</strong>
            <small>{{ subjectSummary }}</small>
          </span>
          <span v-else class="account-site-label">{{ roleName }}</span>
          <svg class="menu-chevron" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m6 9 6 6 6-6"/></svg>
        </button>
      </header>

      <main ref="view" class="portal-view" :class="{ 'portal-view--bare': !isAuthenticated }">
        <Transition name="pull">
          <div v-if="busy || distance" class="pull-status" :class="{ 'pull-status--busy': busy }" role="status"
            :style="{ '--pull-height': (busy ? 42 : pullHeight) + 'px' }">
            <span class="pull-label">
              <span v-if="busy" class="pull-spinner" aria-hidden="true"></span>
              <span v-else class="pull-arrow" :class="{ ready }" aria-hidden="true">↓</span>
              {{ busy ? '正在刷新…' : ready ? '松手刷新' : '下拉刷新' }}
            </span>
          </div>
        </Transition>
        <PortalUpdateNotice :scroll-area="view" :blocked="updateDeferred || immersive || menuOpen || !!switchTarget || busy || !!distance" />
        <slot :request-portal-switch="requestPortalSwitch" />
      </main>

      <nav v-if="isAuthenticated" class="portal-tabbar" aria-label="底部导航">
        <button
          v-for="tab in tabbarTabs"
          :key="tab.id"
          type="button"
          class="tabbar-item"
          :class="{ active: activeTab === tab.id }"
          :aria-label="tab.badgeDescription ? tab.label : undefined"
          :aria-description="tab.badgeDescription"
          :aria-current="activeTab === tab.id ? 'page' : undefined"
          @click="$emit('select', tab.id)"
        >
          <span class="tabbar-icon" v-html="icons[tab.icon] || icons.records"></span>
          <span v-if="tab.badge" class="nav-badge tabbar-badge" :aria-label="`${tab.badge} 项待处理`">{{ badgeText(tab.badge) }}</span>
          <span class="tabbar-label">{{ tab.label }}</span>
        </button>
      </nav>
    </div>
    <PortalAccountMenu
      v-if="menuOpen && isAuthenticated && menuAnchor"
      :role="role"
      :user-name="userName"
      :teaching-subjects="teachingSubjects"
      :avatar-text="avatarText"
      :account="account"
      :account-id="accountId"
      :auth-token="authToken || ''"
      :anchor="menuAnchor"
      @close="menuOpen = false"
      @profile="$emit('select', 'me')"
      @logout="$emit('logout')"
      @switch-portal="requestPortalSwitch"
    />
    <ConfirmDialog
      :visible="!!switchTarget"
      :title="`切换到${targetLabel}站？`"
      icon="switch"
      description="默认站点仅对当前账号和浏览器生效。"
      :confirm-text="rememberTarget ? '设为默认并切换' : '仅本次切换'"
      confirm-btn-class="primary"
      managed-focus
      @cancel="switchTarget = null"
      @confirm="confirmSwitch"
    >
      <template #extra>
        <label class="default-portal-choice">
          <input v-model="rememberTarget" type="checkbox">
          下次登录时默认进入{{ targetLabel }}站
        </label>
      </template>
    </ConfirmDialog>
  </div>
</template>

<script setup lang="ts">
import { nameInitial } from '../../utils/nameInitial'
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import { usePullRefresh } from '../../composables/usePullRefresh'
import { useRailCollapse } from '../../composables/useRailCollapse'
import { usePortalSkin } from '../../composables/usePortalSkin'
import { switchPortal } from '../../utils/portalSwitch'
import { useToast } from '../../composables/useToast'
import type { PortalRole } from '../../utils/portalAccess'
import { vPortalTouchFocus } from '../../utils/portalTouchFocus'
import ConfirmDialog from '../common/ConfirmDialog.vue'
import PortalAccountMenu from './PortalAccountMenu.vue'
import PortalUpdateNotice from './PortalUpdateNotice.vue'

export interface PortalTab {
  id: string
  label: string
  icon: string
  /** A short line under the page title in the 明窗 top bar. */
  hint?: string
  /** Pending count shown on the navigation item; hidden when absent or zero. */
  badge?: number
  badgeDescription?: string
}

const props = withDefaults(defineProps<{
  role: 'student' | 'teacher'
  roleName: string
  roleEn: string
  userName: string
  teachingSubjects?: string[]
  account?: string
  accountId?: string
  authToken?: string | null
  tabs: PortalTab[]
  activeTab: string
  isAuthenticated: boolean
  studentName?: string
  studentSub?: string
  canSwitch?: boolean
  studentMenuOpen?: boolean
  /** The current page covers every student, so it has no single-student switch. */
  hideStudentSwitch?: boolean
  /** A full-screen page layer is open above the shell. */
  immersive?: boolean
  updateDeferred?: boolean
  refreshPage?: () => Promise<void>
}>(), {
  teachingSubjects: () => [],
  account: '',
  accountId: '',
  authToken: '',
  studentName: '',
  studentSub: '',
  canSwitch: false,
  hideStudentSwitch: false,
  immersive: false,
})

const view = ref<HTMLElement | null>(null)
const { distance, pullHeight, busy, ready } = usePullRefresh(view, () => props.isAuthenticated ? props.refreshPage : undefined)

// The view keeps its scrollbar lane even on short pages (scrollbar-gutter: stable). The top bar
// mirrors that lane so the account button and its rule end where the page column ends. It is 0
// wherever scrollbars overlay the content (phones, macOS by default).
const scrollbarLane = ref(0)
const measureScrollbarLane = () => { scrollbarLane.value = view.value ? Math.max(0, view.value.offsetWidth - view.value.clientWidth) : 0 }
let laneObserver: ResizeObserver | undefined
onMounted(() => {
  measureScrollbarLane()
  if (view.value && typeof ResizeObserver !== 'undefined') {
    laneObserver = new ResizeObserver(measureScrollbarLane)
    laneObserver.observe(view.value)
  }
})
onBeforeUnmount(() => laneObserver?.disconnect())

const emit = defineEmits<{
  select: [tab: string]
  students: []
  logout: []
}>()

const { collapsed: railCollapsed, toggle: toggleRail } = useRailCollapse()
// Only 纸墨 has the collapse toggle: 日知 always shows a narrow rail with each label under its
// icon, and 明窗 always shows its white sidebar in full.
const { skin } = usePortalSkin()
const paper = computed(() => skin.value === 'paper')
const rizhi = computed(() => skin.value === 'rizhi')
const mingchuang = computed(() => skin.value === 'mingchuang')
const currentTab = computed(() => props.tabs.find(tab => tab.id === props.activeTab))
// 明窗 keeps four tabs on a phone: 我的 moves to the account button, whose menu opens it (个人中心).
const compactTabbar = computed(() => mingchuang.value && props.tabs.length > 4 && props.tabs.some(tab => tab.id === 'me'))
const tabbarTabs = computed(() => compactTabbar.value ? props.tabs.filter(tab => tab.id !== 'me') : props.tabs)

function openStudents(event: MouseEvent) {
  // Safari does not focus clicked buttons. The selector uses focus for positioning and return.
  if (event.currentTarget instanceof HTMLElement) event.currentTarget.focus({ preventScroll: true })
  emit('students')
}

const switchTarget = ref<PortalRole | null>(null)
const rememberTarget = ref(false)
const targetLabel = computed(() => switchTarget.value === 'teacher' ? '教师' : '学生')

function requestPortalSwitch(target: PortalRole) {
  if (!props.isAuthenticated || target === props.role) return
  rememberTarget.value = false
  switchTarget.value = target
}

const { showToast } = useToast()
async function confirmSwitch() {
  const target = switchTarget.value
  if (!target) return
  switchTarget.value = null
  try {
    if (!await switchPortal(props.role, target, props.accountId, props.authToken || '', { remember: rememberTarget.value }))
      showToast('请重新登录后再切换站点', 'warning')
  } catch (error) {
    showToast(error instanceof Error ? error.message : '切换失败，请重试', 'warning')
  }
}

const menuOpen = ref(false)
const menuAnchor = shallowRef<HTMLElement | null>(null)
const subjectSummary = computed(() => {
  const subjects = props.teachingSubjects
  if (!subjects.length) return '未分配学科'
  if (subjects.length <= 2) return subjects.join('、')
  return `${subjects.slice(0, 2).join('、')} 等 ${subjects.length} 科`
})
const accountMenuLabel = computed(() => props.role === 'teacher'
  ? `账号菜单，${props.userName}，${subjectSummary.value}` : `账号菜单，当前${props.roleName}`)

const openAccountMenu = (event: MouseEvent) => {
  if (!props.isAuthenticated) return
  menuAnchor.value = event.currentTarget as HTMLElement
  menuOpen.value = true
}

watch(() => [props.isAuthenticated, props.accountId, props.authToken, props.account, props.role, props.activeTab], () => {
  menuOpen.value = false
  switchTarget.value = null
})

const homeTab = computed(() => props.tabs[0]?.id ?? '')
const badgeText = (count: number) => count > 99 ? '99+' : String(count)
const avatarText = computed(() => props.role === 'teacher' ? nameInitial(props.userName, '教') : '学')
const studentInitial = computed(() => Array.from(props.studentName?.trim() || '学')[0])

const icons: Record<string, string> = {
  records: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M6 3h9l4 4v14H6z"/><path d="M14 3v5h5M9 12h6M9 16h6"/></svg>',
  mistakes: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M12 6Q8 3 2 4.5v14Q8 17 12 20q4-3 10-1.5v-14Q16 3 12 6v14"/><path d="M17 4v6"/></svg>',
  homework: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><rect x="8" y="2.5" width="8" height="4" rx="1.5"/><path d="M8 4.5H6a2 2 0 0 0-2 2v13a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2v-13a2 2 0 0 0-2-2h-2M8.5 13.5l2.5 2.5 5-5"/></svg>',
  daily: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="12" r="4"/><path d="M12 2.5v2M12 19.5v2M2.5 12h2M19.5 12h2M5.3 5.3l1.4 1.4M17.3 17.3l1.4 1.4M5.3 18.7l1.4-1.4M17.3 6.7l1.4-1.4"/></svg>',
  tutor: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="m12 3 2.4 6.6L21 12l-6.6 2.4L12 21l-2.4-6.6L3 12l6.6-2.4zM19 3v4M17 5h4"/></svg>',
  me: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><circle cx="12" cy="8" r="3.5"/><path d="M4.5 20c.6-4 3.1-6 7.5-6s6.9 2 7.5 6"/></svg>',
  review: '<svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3 4.5 6v5.5c0 4.4 3 7.3 7.5 9.5 4.5-2.2 7.5-5.1 7.5-9.5V6z"/><path d="m8.5 11.8 2.2 2.2 4.8-4.8"/></svg>',
}
</script>

<style scoped>
.default-portal-choice {
  display: flex;
  align-items: center;
  gap: 10px;
  min-height: 48px;
  margin-top: 14px;
  padding: 10px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  color: var(--color-text-secondary);
  font-size: 14px;
  cursor: pointer;
}
.default-portal-choice input { width: 18px; height: 18px; flex: none; accent-color: var(--color-brand); cursor: inherit; }
.default-portal-choice:has(input:checked) {
  background: var(--role-accent-soft);
  border-color: var(--color-brand-lighter);
  color: var(--color-brand);
}
.default-portal-choice:has(input:focus-visible) { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.default-portal-choice input:focus-visible { outline: none; }

.portal-shell {
  /* One side margin for the top bar and the page, so the brand, the page heading and every card start on one line. */
  --portal-gutter: 16px;
  /* On a wide window the page is a centred column (`.ip-page`); the top bar insets its content to the same edges. */
  --portal-column: 1120px;
  --portal-inset: max(var(--portal-gutter), (100% - var(--portal-scrollbar-lane, 0px) - var(--portal-column)) / 2);
  display: flex;
  width: 100%;
  height: 100dvh;
  overflow: hidden;
  background: transparent;
}

.portal-main {
  flex: 1;
  min-width: 0;
  height: 100dvh;
  display: flex;
  flex-direction: column;
  overflow: hidden;
}

.portal-topbar {
  flex: none;
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 60px;
  padding: max(8px, env(safe-area-inset-top)) var(--portal-gutter) 8px;
  border-bottom: 1px solid color-mix(in srgb, var(--color-border) 75%, transparent);
  background: color-mix(in srgb, var(--color-surface) 84%, transparent);
  backdrop-filter: blur(18px) saturate(1.15);
  -webkit-backdrop-filter: blur(18px) saturate(1.15);
  position: relative;
  z-index: 20;
}

.topbar-brand {
  display: inline-flex;
  align-items: center;
  min-height: 44px;
  gap: 6px;
  flex: none;
  border: 0;
  background: transparent;
  color: var(--color-text-primary);
  cursor: pointer;
  padding: 0;
}

.topbar-seal {
  width: 27px;
  height: 27px;
  border-radius: 7px;
  display: grid;
  place-items: center;
  background: var(--color-text-primary);
  color: var(--paper);
  font-family: var(--font-display);
  font-size: 14px;
  outline: 1px solid color-mix(in srgb, var(--paper-high) 60%, transparent);
  outline-offset: -3px;
}

.topbar-brand-name {
  display: inline;
  font-family: var(--font-display);
  font-size: 14px;
  font-weight: 600;
  letter-spacing: 0.06em;
  /* The brand is always shown in full; the student name gives way first. */
  white-space: nowrap;
}

.student-switch {
  min-width: 0;
  min-height: 44px;
  display: flex;
  align-items: center;
  gap: 7px;
  padding: 4px 0;
  border: 0;
  border-radius: var(--radius-sm);
  background: transparent;
  color: var(--color-text-primary);
  text-align: left;
  cursor: pointer;
}

@media (max-width: 1023px) {
  .topbar-brand:has(+ .student-switch)::after {
    content: "";
    width: 1px;
    height: 22px;
    background: var(--color-border-hover);
    margin-inline: 6px 4px;
  }
}

.student-avatar, .account-avatar {
  width: 32px;
  height: 32px;
  border-radius: var(--radius-full);
  flex: none;
  display: grid;
  place-items: center;
  font: 600 15px/1 var(--font-display);
}

.student-avatar {
  background: var(--role-accent-soft);
  color: var(--color-brand);
  box-shadow: inset 0 0 0 1px color-mix(in srgb, currentColor 20%, transparent);
}

.student-copy {
  min-width: 0;
  display: flex;
  flex-direction: column;
  line-height: 1.2;
}

.student-copy b {
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 14px;
  font-weight: 600;
}

.student-copy small {
  margin-top: 2px;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-size: 11px;
  color: var(--color-text-secondary);
}

.disambiguated .student-copy small {
  white-space: normal;
  text-wrap: balance;
  overflow-wrap: anywhere;
}
@media (max-width: 430px) {
  .disambiguated .student-avatar { display: none; }
}

.menu-chevron {
  flex: none;
  color: var(--color-text-tertiary);
}

.portal-topbar button[aria-expanded="true"] .menu-chevron {
  color: var(--color-brand);
  transform: rotate(180deg);
}

@media (prefers-reduced-motion: no-preference) {
  .menu-chevron { transition: transform .2s var(--ease-out-quart); }
  .student-switch, .topbar-account { transition: color .2s var(--ease-out-quart); }
}

@media (max-width: 374px) {
  .portal-shell { --portal-gutter: 12px; }
  .portal-topbar { gap: 4px; }
  .student-switch, .portal-topbar .topbar-account { gap: 4px; }
}

@media (max-width: 359px) {
  .student-avatar { display: none; }
}

.topbar-spacer {
  flex: 1;
}

.topbar-role {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  font-size: 14px;
  font-weight: 600;
  letter-spacing: 0.08em;
  color: var(--color-brand);
}

.topbar-account {
  display: inline-flex;
  align-items: center;
  gap: 6px;
  height: 44px;
  padding: 0;
  margin-right: var(--portal-scrollbar-lane, 0px);
  flex: none;
  border: 0;
  border-radius: 0;
  background: transparent;
  color: var(--color-text-primary);
  font-family: var(--font-display);
  font-size: 13px;
  cursor: pointer;
}

.account-avatar { background: var(--color-brand); color: var(--paper-high); }
.account-site-label { font: 500 13px var(--font-sans); white-space: nowrap; }
/* The teacher's name and subjects read like the student switch beside them: one sans name over one small line. */
.teacher-identity { display: flex; flex-direction: column; gap: 2px; text-align: left; max-width: min(26vw, 15em); line-height: 1.2; }
.teacher-identity strong, .teacher-identity small { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.teacher-identity strong { font: 600 14px/1.2 var(--font-sans); }
.teacher-identity small { font: 11px/1.2 var(--font-sans); color: var(--color-text-secondary); }
/* On a phone the avatar alone opens the account menu, in both portals: the current student's name gets the room
   that the account's name (教职) or the 学生 label beside the 学 avatar would take. */
@media (max-width: 600px) {
  .portal-topbar:has(.student-switch) :is(.teacher-identity, .account-site-label) { display: none; }
  .topbar-account { min-width: 44px; justify-content: center; }
}
.portal-topbar button[aria-haspopup]:is(:hover, [aria-expanded="true"]) { color: var(--color-brand); }
.student-switch:focus-visible, .topbar-account:focus-visible, .rail-account:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }

.pull-status { height: var(--pull-height); display: grid; place-items: center; overflow: hidden; pointer-events: none; }
.pull-status--busy, .pull-leave-active { transition: height 300ms cubic-bezier(.2, .85, .25, 1.08); }
.pull-leave-to { height: 0; }
.portal-view:has(> .pull-status) { overflow-anchor: none; }
.pull-label { display: inline-flex; align-items: center; gap: 7px; color: var(--color-brand); font-size: 13px; font-weight: 600; }
.pull-arrow { transition: transform .16s ease; }
.pull-arrow.ready { transform: rotate(180deg); }
.pull-spinner { width: 14px; height: 14px; border: 2px solid currentColor; border-right-color: transparent; border-radius: 50%; animation: pull-spin .75s linear infinite; }
@keyframes pull-spin { to { transform: rotate(360deg); } }
@media (prefers-reduced-motion: reduce) {
  .pull-arrow, .pull-status--busy, .pull-leave-active { transition: none; }
  .pull-spinner { animation: none; }
}

.portal-view--bare {
  display: flex;
  flex-direction: column;
}

.portal-view--bare > * {
  margin: auto;
  /* A short viewport must scroll the landing card, not shrink it until overflow: hidden clips its content. */
  flex: none;
}
.portal-view--bare > .release-notice { margin: 4px auto 16px; }
/* The landing art runs to the window edge; an empty scrollbar lane would leave a strip beside it. */
.portal-view.portal-view--bare { scrollbar-gutter: auto; }

.portal-view {
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  -webkit-overflow-scrolling: touch;
  /* A sticky element inside starts below this padding; it subtracts the value to sit at the very top. */
  --portal-pad-top: 18px;
  padding: var(--portal-pad-top) var(--portal-gutter) 26px;
  /* Keep the scrollbar's lane even on short pages, so switching between a short and a long page
     does not shift the whole column sideways where scrollbars take up space (Windows, Linux). */
  scrollbar-gutter: stable;
  scrollbar-width: thin;
  scrollbar-color: color-mix(in srgb, var(--color-border) 75%, transparent) transparent;
}

.portal-tabbar {
  flex: none;
  display: flex;
  align-items: stretch;
  height: calc(62px + env(safe-area-inset-bottom));
  padding-bottom: env(safe-area-inset-bottom);
  border-top: 1px solid color-mix(in srgb, var(--color-border) 80%, transparent);
  background: color-mix(in srgb, var(--color-surface) 92%, transparent);
  backdrop-filter: blur(18px) saturate(1.15);
  -webkit-backdrop-filter: blur(18px) saturate(1.15);
  z-index: 20;
}

.tabbar-item {
  position: relative;
  flex: 1;
  min-width: 0;
  border: 0;
  background: transparent;
  color: color-mix(in srgb, var(--ink-muted) 70%, var(--ink));
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 4px;
  padding-top: 1px;
  cursor: pointer;
  transition: color 0.2s var(--ease-out-quart);
}

.tabbar-item.active {
  color: var(--color-brand);
}

/* The active tab sits on a soft pill behind its icon; the badge rides the pill's corner. */
.tabbar-item:focus-visible {
  outline: none;
}

.tabbar-item:focus-visible .tabbar-icon {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.nav-badge {
  display: inline-grid;
  place-items: center;
  min-width: 17px;
  height: 17px;
  padding: 0 5px;
  border-radius: var(--radius-full);
  background: var(--seal);
  color: var(--color-on-accent);
  font-family: var(--font-mono);
  font-size: 10px;
  font-weight: 600;
  line-height: 1;
}

.tabbar-badge {
  position: absolute;
  top: 4px;
  left: calc(50% + 11px);
  box-shadow: 0 0 0 2px var(--color-surface);
}

.rail-badge {
  margin-left: auto;
}

.tabbar-icon {
  width: 54px;
  height: 28px;
  display: grid;
  place-items: center;
  border-radius: var(--radius-full);
  transition: background-color 0.24s var(--ease-out-quart), transform 0.16s var(--ease-out-quart);
}

.tabbar-icon :deep(svg) {
  width: 22px;
  height: 22px;
}

.tabbar-item.active .tabbar-icon {
  background: color-mix(in srgb, var(--color-brand) 15%, transparent);
}

.tabbar-item.active :deep(svg), .rail-nav-item.active :deep(svg) {
  stroke-width: 2;
}

.tabbar-item:active .tabbar-icon {
  transform: scale(0.94);
}

.tabbar-label {
  font-size: 12px;
  letter-spacing: 0.02em;
  line-height: 1.2;
}

.tabbar-item.active .tabbar-label {
  font-weight: 600;
}

@media (prefers-reduced-motion: reduce) {
  .tabbar-icon { transition: none; }
  .tabbar-item:active .tabbar-icon { transform: none; }
}

.portal-rail { display: none; }

@media (min-width: 480px) {
  .portal-shell { --portal-gutter: 22px; }
  .student-copy small, .teacher-identity small { font-size: 12px; }
}

@media (min-width: 1024px) {
  .portal-rail {
    display: flex;
    flex-direction: column;
    width: 274px;
    flex: none;
    height: 100dvh;
    padding: 25px 18px 18px;
    /* The rail tokens: dark ink under 纸墨, white under 日知. Inside it, "paper" is the rail's own ink. */
    --paper: var(--rail-paper);
    --paper-high: var(--rail-paper-high);
    color: var(--paper);
    background:
      radial-gradient(120% 70% at 110% 0%, color-mix(in srgb, var(--color-brand-deep) 22%, transparent), transparent 55%),
      linear-gradient(168deg, var(--rail-bg-from) 0%, var(--rail-bg-to) 72%);
    border-right: 1px solid var(--rail-edge);
    position: relative;
    overflow: hidden;
  }

  .portal-rail::before {
    content: "";
    position: absolute;
    inset: 0;
    pointer-events: none;
    opacity: 0.32;
    background-image: linear-gradient(rgb(var(--rail-ink-rgb) / 0.035) 1px, transparent 1px);
    background-size: 100% 34px;
    mask-image: linear-gradient(to bottom, transparent, #000 15%, #000 72%, transparent);
  }

  .portal-rail > * { position: relative; z-index: 1; }

  .portal-rail {
    z-index: 30;
    transition: width 0.3s var(--ease-out-quart), padding 0.3s var(--ease-out-quart);
  }

  .rail-head {
    display: flex;
    align-items: center;
    gap: 6px;
  }

  .rail-brand {
    display: flex;
    align-items: center;
    gap: 10px;
    flex: 1;
    min-width: 0;
    border: 0;
    background: transparent;
    color: var(--paper);
    text-align: left;
    cursor: pointer;
    padding: 0 4px;
  }

  .rail-seal {
    width: 34px;
    height: 34px;
    flex: none;
    display: grid;
    place-items: center;
    border-radius: 9px;
    background: color-mix(in srgb, var(--paper) 13%, transparent);
    border: 1px solid rgb(var(--rail-ink-rgb) / 0.17);
    font-family: var(--font-display);
    font-size: 17px;
    color: var(--rail-paper-high);
  }

  .rail-brand-copy {
    min-width: 0;
    display: flex;
    flex-direction: column;
    line-height: 1.2;
  }

  .rail-brand-copy b {
    font-family: var(--font-display);
    font-size: 16px;
    font-weight: 600;
    letter-spacing: 0.11em;
  }

  .rail-brand-copy small {
    margin-top: 4px;
    font-family: var(--font-mono);
    font-size: 8.5px;
    letter-spacing: 0.2em;
    color: rgb(var(--rail-ink-rgb) / 0.46);
  }

  /* The current site reads as a label over the navigation, not as a field. */
  .rail-role {
    display: flex;
    align-items: center;
    gap: 12px;
    margin: 34px 12px 12px;
    color: rgb(var(--rail-ink-rgb) / 0.62);
  }

  .rail-role-dot {
    width: 6px;
    height: 6px;
    flex: none;
    /* Centred in the 20px icon column so the site name lines up with the navigation labels. */
    margin: 0 7px;
    border-radius: 50%;
    background: var(--color-brand-lighter);
    box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand-lighter) 22%, transparent);
  }

  .rail-role-name { font-size: 12px; font-weight: 500; letter-spacing: 0.12em; }
  .rail-role-en {
    margin-left: -4px;
    font-family: var(--font-mono);
    font-size: 9px;
    letter-spacing: 0.16em;
    color: rgb(var(--rail-ink-rgb) / 0.36);
  }

  .rail-nav { display: flex; flex-direction: column; gap: 4px; }

  .rail-nav-item {
    position: relative;
    display: flex;
    align-items: center;
    gap: 12px;
    height: 44px;
    padding: 0 12px;
    border: 0;
    border-radius: 10px;
    background: transparent;
    color: color-mix(in srgb, var(--paper) 76%, transparent);
    font-size: 14px;
    text-align: left;
    cursor: pointer;
    transition: color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart);
  }

  .rail-nav-item::before {
    content: "";
    position: absolute;
    left: 0;
    top: 50%;
    width: 3px;
    height: 20px;
    border-radius: 0 2px 2px 0;
    background: var(--color-brand-lighter);
    transform: translateY(-50%) scaleY(0);
    transition: transform 0.22s var(--ease-out-quart);
  }

  .rail-nav-item:hover {
    color: rgb(var(--rail-ink-rgb) / 0.84);
    background: rgb(var(--rail-wash-rgb) / 0.035);
  }

  .rail-nav-item.active {
    color: var(--paper-high);
    font-weight: 600;
    background: color-mix(in srgb, var(--color-brand-lighter) 25%, transparent);
    box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand-lighter) 24%, transparent);
  }

  .rail-nav-item:focus-visible {
    outline: 2px solid var(--color-brand-lighter);
    outline-offset: 1px;
  }

  .rail-nav-item.active::before { transform: translateY(-50%) scaleY(1); }
  .rail-nav-item.active .rail-nav-icon { opacity: 1; }

  .rail-nav-icon {
    width: 20px;
    height: 20px;
    flex: none;
    display: grid;
    place-items: center;
    opacity: 0.9;
  }

  .rail-nav-icon :deep(svg) { width: 21px; height: 21px; }
  .rail-nav-label { letter-spacing: 0.02em; }

  .rail-foot {
    margin-top: auto;
    padding-top: 16px;
    border-top: 1px solid rgb(var(--rail-ink-rgb) / 0.1);
  }

  .rail-account {
    display: flex;
    align-items: center;
    gap: 10px;
    width: 100%;
    padding: 8px 10px 8px 8px;
    border: 1px solid rgb(var(--rail-ink-rgb) / 0.11);
    border-radius: 10px;
    background: rgb(var(--rail-wash-rgb) / 0.035);
    color: rgb(var(--rail-ink-rgb) / 0.8);
    text-align: left;
    cursor: pointer;
  }

  .rail-account:hover { background: rgb(var(--rail-wash-rgb) / 0.06); }

  .rail-avatar {
    width: 32px;
    height: 32px;
    flex: none;
    border-radius: 8px;
    display: grid;
    place-items: center;
    background: color-mix(in srgb, var(--color-brand-deep) 75%, #183126);
    color: var(--rail-paper-high);
    font-family: var(--font-display);
    font-size: 14px;
  }

  .rail-account-copy {
    min-width: 0;
    flex: 1;
    display: flex;
    flex-direction: column;
    line-height: 1.25;
  }

  .rail-account-copy b {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: 13px;
    font-weight: 500;
    color: rgb(var(--rail-ink-rgb) / 0.9);
  }

  .rail-account-copy small {
    margin-top: 3px;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: 11px;
    color: rgb(var(--rail-ink-rgb) / 0.5);
  }

  .rail-signature {
    margin: 14px 4px 0;
    font-family: var(--font-mono);
    font-size: 8.5px;
    letter-spacing: 0.18em;
    color: rgb(var(--rail-ink-rgb) / 0.26);
  }

  .rail-toggle {
    width: 30px;
    height: 30px;
    flex: none;
    display: grid;
    place-items: center;
    padding: 0;
    border: 0;
    border-radius: 8px;
    background: transparent;
    color: rgb(var(--rail-ink-rgb) / 0.46);
    cursor: pointer;
    transition: color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart);
  }

  .rail-toggle:hover {
    color: rgb(var(--rail-ink-rgb) / 0.9);
    background: rgb(var(--rail-wash-rgb) / 0.06);
  }

  .rail-toggle:focus-visible,
  .rail-brand:focus-visible {
    outline: 2px solid var(--color-brand-lighter);
    outline-offset: 1px;
  }

  /* Narrow rail: icons only. Text that would not fit is removed at once rather than squeezed, so the
     width animation never wraps or spills; labels return as tooltips beside the icons. */
  .portal-rail.is-collapsed {
    width: 76px;
    padding-left: 12px;
    padding-right: 12px;
    overflow: visible;
  }

  .is-collapsed .rail-head {
    flex-direction: column;
    gap: 14px;
  }

  .is-collapsed .rail-brand {
    flex: none;
    padding: 0;
  }

  .is-collapsed .rail-brand-copy,
  .is-collapsed .rail-role-name,
  .is-collapsed .rail-role-en,
  .is-collapsed .rail-account-copy,
  .is-collapsed .rail-account > svg,
  .is-collapsed .rail-signature {
    display: none;
  }

  .is-collapsed .rail-role {
    justify-content: center;
    margin: 22px 0 12px;
  }

  .is-collapsed .rail-nav-item {
    justify-content: center;
    padding: 0;
  }

  .is-collapsed .rail-badge {
    position: absolute;
    top: 4px;
    left: calc(50% + 4px);
    margin: 0;
    min-width: 16px;
    height: 16px;
    padding: 0 4px;
    font-size: 9.5px;
    box-shadow: 0 0 0 2px var(--rail-badge-ring);
  }

  .rail-tip {
    position: absolute;
    left: calc(100% + 14px);
    top: 50%;
    padding: 6px 11px;
    border-radius: 8px;
    background: var(--rail-tip-bg);
    box-shadow: 0 10px 24px -10px rgba(0, 0, 0, 0.45), 0 0 0 1px rgb(var(--rail-ink-rgb) / 0.08);
    color: var(--rail-paper-high);
    font-size: 12.5px;
    font-weight: 500;
    white-space: nowrap;
    opacity: 0;
    transform: translate(-4px, -50%);
    pointer-events: none;
    transition: opacity 0.16s var(--ease-out-quart), transform 0.16s var(--ease-out-quart);
  }

  .rail-nav-item:hover .rail-tip,
  .rail-nav-item:focus-visible .rail-tip {
    opacity: 1;
    transform: translate(0, -50%);
  }

  .is-collapsed .rail-foot {
    display: flex;
    justify-content: center;
  }

  .is-collapsed .rail-account {
    width: auto;
    padding: 5px;
    border-color: transparent;
    background: transparent;
  }

  .is-collapsed .rail-account:hover { background: rgb(var(--rail-wash-rgb) / 0.06); }

  .portal-shell { --portal-gutter: 34px; }
  .portal-topbar { min-height: 69px; padding: 0 var(--portal-inset); }

  .portal-topbar::after {
    content: "";
    position: absolute;
    left: var(--portal-inset);
    right: calc(var(--portal-inset) + var(--portal-scrollbar-lane, 0px));
    bottom: -1px;
    height: 1px;
    background: linear-gradient(90deg, var(--color-border), transparent 72%);
  }

  .topbar-brand { display: none; }
  .portal-topbar--bare .topbar-brand { display: inline-flex; }
  .student-switch { min-height: 56px; }
  .student-switch, .topbar-account { gap: 10px; }
  .student-avatar, .account-avatar { width: 36px; height: 36px; font-size: 17px; }
  .student-copy b, .teacher-identity strong { font-size: 15px; }
  .portal-view { --portal-pad-top: 28px; padding-bottom: 54px; }
  .portal-tabbar { display: none; }
  .tabbar-item, .tabbar-label { display: none; }
}

@media (min-width: 1280px) {
  .portal-rail { width: 286px; padding-left: 22px; padding-right: 22px; }
  .portal-shell { --portal-gutter: 44px; }
}

@media (min-width: 1024px) and (max-height: 700px) {
  .portal-view { --portal-pad-top: 18px; }
}

.portal-topbar--bare,
.portal-view--bare:has(> .login-landing) {
  background: var(--paper-high);
}

.portal-topbar--bare {
  padding-inline: clamp(22px, 5vw, 104px);
  min-height: clamp(72px, 10dvh, 108px);
  border: none;
  backdrop-filter: none;
}

.portal-topbar--bare::after { display: none; }
.portal-topbar--bare .topbar-brand { gap: 12px; min-height: 44px; }
.portal-topbar--bare .topbar-brand-name { font-size: clamp(18px, 1.6vw, 24px); font-weight: 600; }
.portal-topbar--bare .topbar-seal {
  width: 1.9em;
  height: 1.9em;
  background: var(--seal);
  border-radius: 6px;
  outline: 1px solid color-mix(in srgb, var(--paper-high) 80%, transparent);
  outline-offset: -4px;
  font-size: clamp(17px, 1.4vw, 22px);
  font-weight: 600;
}

.portal-view--bare:has(> .login-landing) { padding: 0; }

@media (max-height: 400px) {
  .portal-topbar--bare { min-height: 60px; }
}

/* ---------- 日知 (rizhi) skin ----------
   青绿山水: a rice-paper top bar and tab bar with a cinnabar seal; on a desktop, a narrow 84px rail
   of icons with their labels underneath, the current item on a mineral wash with a bar at its left,
   and the line 「日知其所亡」 set vertically above the account. The rail never collapses. */
:root[data-skin="rizhi"] .portal-topbar {
  border-bottom-color: transparent;
  background: color-mix(in srgb, var(--paper) 86%, transparent);
  box-shadow: 0 1px 0 var(--color-border-subtle);
}

:root[data-skin="rizhi"] .topbar-seal,
:root[data-skin="rizhi"] .portal-topbar--bare .topbar-seal {
  border-radius: 4px;
  outline: 0;
  background: var(--seal);
  color: #fff;
  box-shadow: inset 0 0 0 2px var(--seal), inset 0 0 0 3px var(--rizhi-seal-rule);
  font-family: var(--font-display);
  font-weight: 700;
}

:root[data-skin="rizhi"] .account-avatar {
  background: var(--color-brand);
  color: #fff;
  font-family: var(--font-display);
}

:root[data-skin="rizhi"] .portal-tabbar {
  border-top-color: var(--color-border-subtle);
  background: color-mix(in srgb, var(--paper-high) 94%, transparent);
  box-shadow: 0 -8px 24px -18px rgba(31, 42, 46, 0.2);
}

:root[data-skin="rizhi"] .tabbar-item.active .tabbar-icon {
  background: color-mix(in srgb, var(--color-brand) 13%, transparent);
}

@media (min-width: 1024px) {
  :root[data-skin="rizhi"] .portal-topbar {
    min-height: 64px;
    box-shadow: none;
    background: transparent;
    backdrop-filter: none;
    -webkit-backdrop-filter: none;
  }

  :root[data-skin="rizhi"] .portal-topbar::after { display: none; }

  :root[data-skin="rizhi"] .portal-rail,
  :root[data-skin="rizhi"] .portal-rail.is-collapsed {
    width: 84px;
    align-items: center;
    padding: 18px 0 16px;
    overflow: visible;
    background: var(--rail-bg-from);
    border-right: 1px solid var(--rail-edge);
    box-shadow: none;
  }

  :root[data-skin="rizhi"] .portal-rail::before { display: none; }

  :root[data-skin="rizhi"] .rail-head { flex-direction: column; gap: 0; }
  :root[data-skin="rizhi"] .rail-brand { flex: none; padding: 0; }
  :root[data-skin="rizhi"] .rail-brand-copy { display: none; }

  /* The cinnabar seal: a square stamp with a thin white inner rule. */
  :root[data-skin="rizhi"] .rail-seal {
    width: 44px;
    height: 44px;
    border: 0;
    border-radius: 6px;
    background: var(--seal);
    color: #fff;
    box-shadow: inset 0 0 0 3px var(--seal), inset 0 0 0 4px var(--rizhi-seal-rule);
    font-family: var(--font-display);
    font-size: 21px;
    font-weight: 700;
  }

  :root[data-skin="rizhi"] .rail-role {
    flex-direction: column;
    gap: 0;
    margin: 12px 0 18px;
    color: var(--color-text-muted);
  }

  :root[data-skin="rizhi"] .rail-role-dot,
  :root[data-skin="rizhi"] .rail-role-en { display: none; }

  :root[data-skin="rizhi"] .rail-role-name {
    font-family: var(--font-display);
    font-size: 11px;
    letter-spacing: 0.3em;
    margin-right: -0.3em;
  }

  :root[data-skin="rizhi"] .rail-nav {
    align-items: center;
    gap: 6px;
  }

  :root[data-skin="rizhi"] .rail-nav-item {
    width: 62px;
    height: auto;
    min-height: 58px;
    flex-direction: column;
    justify-content: center;
    gap: 4px;
    padding: 8px 0 7px;
    border-radius: 14px;
    color: var(--color-text-tertiary);
    font-size: 11px;
    text-align: center;
  }

  :root[data-skin="rizhi"] .rail-nav-item::before {
    left: -11px;
    width: 4px;
    height: 26px;
    border-radius: 0 3px 3px 0;
    background: var(--color-brand);
  }

  :root[data-skin="rizhi"] .rail-nav-item:hover {
    color: var(--color-text-primary);
    background: var(--color-surface-subtle);
  }

  :root[data-skin="rizhi"] .rail-nav-item.active {
    color: var(--color-brand);
    font-weight: 600;
    background: color-mix(in srgb, var(--color-brand) 11%, #fff);
    box-shadow: none;
  }

  :root[data-skin="rizhi"] .rail-nav-item:focus-visible { outline-color: var(--color-brand); }
  :root[data-skin="rizhi"] .rail-nav-icon,
  :root[data-skin="rizhi"] .rail-nav-icon :deep(svg) { width: 22px; height: 22px; }
  :root[data-skin="rizhi"] .rail-nav-label { letter-spacing: 0.08em; }

  :root[data-skin="rizhi"] .rail-badge {
    position: absolute;
    top: 3px;
    left: calc(50% + 6px);
    margin: 0;
    min-width: 16px;
    height: 16px;
    padding: 0 4px;
    font-size: 9.5px;
    box-shadow: 0 0 0 2px var(--rail-badge-ring);
  }

  :root[data-skin="rizhi"] .rail-foot {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: 16px;
    padding-top: 12px;
    border-top: 0;
  }

  /* 「日知其所亡」: the line from 论语·子张 that names the skin, read top to bottom. */
  :root[data-skin="rizhi"] .rail-verse {
    order: -1;
    margin: 0;
    writing-mode: vertical-rl;
    font-family: var(--font-display);
    font-size: 13px;
    letter-spacing: 0.42em;
    color: color-mix(in srgb, var(--color-brand) 55%, var(--color-text-muted));
  }

  :root[data-skin="rizhi"] .rail-account {
    width: auto;
    padding: 4px;
    border: 0;
    border-radius: 50%;
    background: transparent;
  }

  :root[data-skin="rizhi"] .rail-account:hover { background: var(--color-surface-subtle); }
  :root[data-skin="rizhi"] .rail-account-copy,
  :root[data-skin="rizhi"] .rail-account > svg { display: none; }

  :root[data-skin="rizhi"] .rail-avatar {
    width: 38px;
    height: 38px;
    border-radius: 50%;
    background: var(--color-brand);
    color: #fff;
    font-family: var(--font-display);
    font-size: 16px;
  }

  :root[data-skin="rizhi"] .portal-view { --portal-pad-top: 8px; }
}

/* ---------- 明窗 (mingchuang) skin ----------
   A white top bar and tab bar; on a desktop, a white 236px sidebar with a gradient
   logo tile, labelled items on a soft indigo wash and the account as a card at the foot, and the
   page title in the top bar with the current student as a pill on the right. On a phone the header
   is the current student and the account button, over four bottom tabs with a bar on the current one. */
.topbar-title { display: none; }

:root[data-skin="mingchuang"] .portal-topbar:not(.portal-topbar--bare) {
  border-bottom-color: var(--color-border);
  background: color-mix(in srgb, #fff 88%, transparent);
}

:root[data-skin="mingchuang"] .topbar-seal,
:root[data-skin="mingchuang"] .portal-topbar--bare .topbar-seal {
  border-radius: 9px;
  outline: 0;
  background: var(--mingchuang-gradient);
  color: #fff;
  font-weight: 800;
  box-shadow: 0 6px 14px -6px color-mix(in srgb, var(--color-brand) 60%, transparent);
}

/* The student's name stands where the brand would: the brand gives way on a phone. */
:root[data-skin="mingchuang"] .topbar-brand:has(+ .student-switch) { display: none; }

:root[data-skin="mingchuang"] .account-avatar {
  background: var(--color-brand);
  color: #fff;
  box-shadow: none;
  font-weight: 700;
}

:root[data-skin="mingchuang"] .student-copy b,
:root[data-skin="mingchuang"] .teacher-identity strong { font-weight: 700; }

:root[data-skin="mingchuang"] .topbar-account { border-radius: var(--radius-full); }
:root[data-skin="mingchuang"] .topbar-account.is-current .account-avatar {
  box-shadow: 0 0 0 2px #fff, 0 0 0 4px var(--color-brand);
}

:root[data-skin="mingchuang"] .portal-tabbar {
  border-top-color: var(--color-border);
  background: color-mix(in srgb, #fff 96%, transparent);
}

:root[data-skin="mingchuang"] .tabbar-item { color: var(--color-text-muted); }
:root[data-skin="mingchuang"] .tabbar-item.active { color: var(--color-brand); }
:root[data-skin="mingchuang"] .tabbar-item.active .tabbar-icon { background: transparent; }
:root[data-skin="mingchuang"] .tabbar-item.active .tabbar-label { font-weight: 700; }

:root[data-skin="mingchuang"] .tabbar-item::before {
  content: "";
  position: absolute;
  top: -1px;
  left: 50%;
  width: 28px;
  height: 3px;
  border-radius: 0 0 3px 3px;
  background: var(--color-brand);
  transform: translateX(-50%) scaleX(0);
  transition: transform 0.22s var(--ease-out-quart);
}

:root[data-skin="mingchuang"] .tabbar-item.active::before { transform: translateX(-50%) scaleX(1); }

@media (min-width: 1024px) {
  :root[data-skin="mingchuang"] .portal-topbar:not(.portal-topbar--bare) {
    min-height: 68px;
    gap: 16px;
  }

  :root[data-skin="mingchuang"] .portal-topbar::after { display: none; }

  :root[data-skin="mingchuang"] .topbar-title {
    order: -1;
    min-width: 0;
    display: flex;
    flex-direction: column;
    line-height: 1.25;
  }

  :root[data-skin="mingchuang"] .topbar-title h1 {
    font-size: 18px;
    font-weight: 700;
    letter-spacing: 0;
  }

  :root[data-skin="mingchuang"] .topbar-title p {
    margin-top: 3px;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: 12.5px;
    color: var(--color-text-tertiary);
  }

  /* The current student: a soft indigo pill at the right of the top bar. */
  :root[data-skin="mingchuang"] .student-switch {
    order: 1;
    min-height: 38px;
    gap: 8px;
    padding: 3px 12px 3px 4px;
    border-radius: var(--radius-full);
    background: var(--role-accent-soft);
    color: var(--color-brand-deep);
  }

  :root[data-skin="mingchuang"] .student-switch:hover { background: color-mix(in srgb, var(--color-brand) 14%, #fff); }
  :root[data-skin="mingchuang"] .student-avatar { width: 30px; height: 30px; font-size: 13px; }
  :root[data-skin="mingchuang"] .student-copy { flex-direction: row; align-items: baseline; gap: 6px; }
  :root[data-skin="mingchuang"] .student-copy b { font-size: 13.5px; }
  :root[data-skin="mingchuang"] .student-copy small { flex: none; margin: 0; font-size: 12.5px; color: inherit; }
  :root[data-skin="mingchuang"] .student-switch .menu-chevron { color: inherit; }

  /* The sidebar's account card opens the account menu on a desktop. */
  :root[data-skin="mingchuang"] .portal-topbar:not(.portal-topbar--bare) .topbar-account { display: none; }

  :root[data-skin="mingchuang"] .portal-rail {
    width: 236px;
    padding: 18px 14px 16px;
    background: var(--rail-bg-from);
    border-right: 1px solid var(--rail-edge);
  }

  :root[data-skin="mingchuang"] .portal-rail::before { display: none; }

  :root[data-skin="mingchuang"] .rail-head {
    padding: 2px 4px 18px;
    border-bottom: 1px solid var(--color-border-subtle);
  }

  :root[data-skin="mingchuang"] .rail-brand { gap: 11px; padding: 0; }

  :root[data-skin="mingchuang"] .rail-seal {
    width: 38px;
    height: 38px;
    border: 0;
    border-radius: 11px;
    background: var(--mingchuang-gradient);
    color: #fff;
    box-shadow: 0 6px 14px -4px color-mix(in srgb, var(--color-brand) 45%, transparent);
    font-size: 17px;
    font-weight: 800;
  }

  :root[data-skin="mingchuang"] .rail-brand-copy b {
    font-size: 15px;
    font-weight: 700;
    letter-spacing: 0.02em;
  }

  :root[data-skin="mingchuang"] .rail-brand-copy small {
    margin-top: 2px;
    font-size: 11.5px;
    letter-spacing: 0;
    color: var(--color-text-muted);
  }

  :root[data-skin="mingchuang"] .rail-role { display: none; }

  :root[data-skin="mingchuang"] .rail-nav { gap: 3px; margin-top: 14px; }

  :root[data-skin="mingchuang"] .rail-nav-item {
    height: 42px;
    gap: 11px;
    border-radius: 11px;
    color: var(--color-text-secondary);
    font-weight: 500;
  }

  :root[data-skin="mingchuang"] .rail-nav-item::before { display: none; }
  :root[data-skin="mingchuang"] .rail-nav-icon { color: var(--color-text-muted); }
  :root[data-skin="mingchuang"] .rail-nav-icon :deep(svg) { width: 19px; height: 19px; }

  :root[data-skin="mingchuang"] .rail-nav-item:hover {
    color: var(--color-text-primary);
    background: var(--color-surface-subtle);
  }

  :root[data-skin="mingchuang"] .rail-nav-item.active {
    color: var(--color-brand);
    font-weight: 650;
    background: var(--role-accent-soft);
    box-shadow: none;
  }

  :root[data-skin="mingchuang"] .rail-nav-item.active .rail-nav-icon { color: var(--color-brand); }
  :root[data-skin="mingchuang"] .rail-nav-item:focus-visible { outline-color: var(--color-brand); }
  :root[data-skin="mingchuang"] .rail-badge { background: var(--color-brand); }

  :root[data-skin="mingchuang"] .rail-foot { padding-top: 12px; border-top: 0; }

  :root[data-skin="mingchuang"] .rail-account {
    padding: 10px;
    border: 1px solid var(--color-border-subtle);
    border-radius: 14px;
    background: var(--color-surface-subtle);
    color: var(--color-text-tertiary);
  }

  :root[data-skin="mingchuang"] .rail-account:hover { background: color-mix(in srgb, var(--color-brand) 6%, #fff); }

  :root[data-skin="mingchuang"] .rail-avatar {
    width: 34px;
    height: 34px;
    border-radius: 50%;
    background: var(--color-brand);
    color: #fff;
    font-weight: 700;
  }

  :root[data-skin="mingchuang"] .rail-account-copy b { font-size: 13.5px; font-weight: 650; color: var(--color-text-primary); }
  :root[data-skin="mingchuang"] .rail-account-copy small { font-size: 11.5px; color: var(--color-text-muted); }
}

@media (prefers-reduced-motion: reduce) {
  :root[data-skin="mingchuang"] .tabbar-item::before { transition: none; }
}

@media (min-width: 1024px) and (prefers-reduced-motion: reduce) {
  .portal-rail, .rail-tip { transition: none; }
}
</style>
