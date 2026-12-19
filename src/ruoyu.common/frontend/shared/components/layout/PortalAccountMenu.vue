<template>
  <Teleport to="body">
    <div class="account-menu-overlay" @click.self="emit('close')">
      <section
        id="portal-account-menu"
        ref="panel"
        class="account-menu"
        :style="position"
        role="dialog"
        aria-modal="true"
        aria-labelledby="portal-account-title"
        tabindex="-1"
      >
        <div class="menu-handle" aria-hidden="true"></div>
        <header class="menu-header">
          <span class="menu-avatar" aria-hidden="true">{{ avatarText }}</span>
          <div class="menu-identity">
            <div class="identity-line">
              <h2 class="dialog-title" id="portal-account-title">{{ role === 'student' && account ? account : userName }}</h2>
              <span v-if="!canSwitch && !checkingAccess" class="menu-site is-current site-label" aria-current="page">{{ currentSiteLabel }}站</span>
            </div>
            <p v-if="role === 'teacher' && teachingSubjects.length" class="menu-subjects">
              任教
              <span v-for="subject in teachingSubjects" :key="subject" class="subject-tag">{{ subject }}</span>
            </p>
            <p v-else-if="canSwitch">{{ currentSiteLabel }}账号</p>
          </div>
          <CloseButton variant="quiet" aria-label="关闭账号菜单" @click="emit('close')" />
        </header>

        <p v-if="checkingAccess" class="menu-access-status" role="status">正在检查可用站点…</p>
        <nav v-else-if="canSwitch" class="menu-sites" aria-label="切换站点">
          <p class="menu-label">切换站点 <span>WORKSPACE</span></p>
          <template v-for="site in availableSites" :key="site.role">
            <component
              :is="site.role === role ? 'div' : 'button'"
              :type="site.role !== role ? 'button' : undefined"
              class="menu-site"
              :class="{ 'is-current': site.role === role }"
              :aria-current="site.role === role ? 'page' : undefined"
              @click="selectSite(site.role)"
            >
              <span class="site-icon" :class="`site-icon--${site.role}`" aria-hidden="true">{{ site.mark }}</span>
              <span class="site-copy">
                <b>{{ site.label }}</b>
                <small>{{ site.description }}</small>
              </span>
              <span v-if="site.role === role" class="current-site">当前 <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="m5 12 4 4L19 6"/></svg></span>
              <svg v-else class="site-arrow" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="M4 12h16m-6-6 6 6-6 6"/></svg>
            </component>
          </template>
        </nav>

        <div class="menu-skin">
          <p class="menu-label" aria-hidden="true">外观 <span>APPEARANCE</span></p>
          <SkinPicker compact legend="外观" name="portal-skin-menu" />
        </div>

        <div class="menu-actions">
          <button type="button" @click="perform('profile')">
            <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><circle cx="12" cy="8" r="3.5"/><path d="M5 21c0-4 3-6 7-6s7 2 7 6"/></svg>
            <span>个人中心</span>
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>
          </button>
          <button type="button" class="menu-logout" @click="perform('logout')">
            <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true"><path d="M9 21H5V3h4m5 4 5 5-5 5M8 12h12"/></svg>
            <span>退出登录</span>
          </button>
        </div>
      </section>
    </div>
  </Teleport>
</template>

<script setup lang="ts">
import CloseButton from '../common/CloseButton.vue'
import SkinPicker from '../common/SkinPicker.vue'
import { computed, nextTick, onMounted, onUnmounted, ref, watch } from 'vue'
import type { CSSProperties } from 'vue'
import { useModalManager } from '@/composables/useModalManager'
import { readDualPortalAccess } from '../../utils/portalAccess'
import type { PortalRole } from '../../utils/portalAccess'

const props = defineProps<{
  role: PortalRole
  userName: string
  avatarText: string
  teachingSubjects: string[]
  account?: string
  accountId: string
  authToken: string
  anchor: HTMLElement
}>()

const emit = defineEmits<{
  close: []
  profile: []
  logout: []
  'switch-portal': [role: PortalRole]
}>()

const sites = [
  { role: 'student' as const, label: '学生', mark: '学', description: '学习记录、作业与背单词' },
  { role: 'teacher' as const, label: '教师', mark: '教', description: '审核错题、布置学习任务' },
]
const currentSiteLabel = computed(() => ({ student: '学生', teacher: '教师' }[props.role]))
const allowedRoles = ref<PortalRole[]>([props.role])
const availableSites = computed(() => sites.filter(site => allowedRoles.value.includes(site.role)))
const canSwitch = computed(() => availableSites.value.length > 1)
const checkingAccess = ref(false)
const panel = ref<HTMLElement | null>(null)
const position = ref<CSSProperties>({})
const { openModal, closeModal } = useModalManager()
let mounted = false
let accessController: AbortController | null = null
let accessTimer: ReturnType<typeof setTimeout> | null = null

function cancelAccessCheck() {
  accessController?.abort()
  accessController = null
  if (accessTimer !== null) clearTimeout(accessTimer)
  accessTimer = null
}

watch(() => [props.accountId, props.authToken, props.role], async () => {
  cancelAccessCheck()
  allowedRoles.value = [props.role]
  checkingAccess.value = true
  const controller = new AbortController()
  accessController = controller
  accessTimer = setTimeout(() => controller.abort(), 4000)
  try {
    const dual = await readDualPortalAccess(props.accountId, props.authToken, controller.signal)
    if (accessController === controller && !controller.signal.aborted && dual) allowedRoles.value = ['student', 'teacher']
  } catch { /* Aborted checks never publish an obsolete account's destinations. */ }
  finally {
    if (accessController === controller) {
      if (accessTimer !== null) clearTimeout(accessTimer)
      accessTimer = null
      checkingAccess.value = false
      await nextTick()
      if (mounted) updatePosition()
    }
  }
}, { immediate: true })

function selectSite(role: PortalRole) {
  if (role === props.role || !allowedRoles.value.includes(role)) return
  emit('close')
  emit('switch-portal', role)
}

function perform(action: 'profile' | 'logout') {
  emit('close')
  if (action === 'profile') emit('profile')
  else emit('logout')
}

function updatePosition() {
  if (!panel.value) return
  if (!props.anchor.getClientRects().length) { emit('close'); return }
  if (window.innerWidth < 1024) { position.value = {}; return }
  const bounds = props.anchor.getBoundingClientRect()
  const width = panel.value.offsetWidth
  const height = panel.value.offsetHeight
  const inRail = !!props.anchor.closest('.portal-rail')
  // The narrow rail has no room above its avatar, so the menu opens beside it, bottoms aligned.
  const beside = !!props.anchor.closest('.portal-rail.is-collapsed')
  const left = beside ? bounds.right + 12 : inRail ? bounds.left : bounds.right - width
  // From the top bar, open just below its edge, not over it.
  const below = (props.anchor.closest<HTMLElement>('.portal-topbar') ?? props.anchor).getBoundingClientRect().bottom + 8
  const top = beside ? bounds.bottom - height : inRail ? bounds.top - height - 12 : below
  position.value = {
    left: `${Math.max(16, Math.min(left, window.innerWidth - width - 16))}px`,
    top: `${Math.max(16, Math.min(top, window.innerHeight - height - 16))}px`,
  }
}

function handleKeydown(event: KeyboardEvent) {
  if (event.key === 'Escape') {
    event.preventDefault()
    event.stopImmediatePropagation()
    emit('close')
  } else if (event.key === 'Tab' && panel.value) {
    const controls = Array.from(panel.value.querySelectorAll<HTMLElement>('button, a[href]'))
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

onMounted(async () => {
  mounted = true
  openModal()
  document.addEventListener('keydown', handleKeydown, true)
  window.addEventListener('resize', updatePosition)
  await nextTick()
  if (!mounted) return
  updatePosition()
  panel.value?.focus({ preventScroll: true })
})

onUnmounted(() => {
  mounted = false
  cancelAccessCheck()
  document.removeEventListener('keydown', handleKeydown, true)
  window.removeEventListener('resize', updatePosition)
  closeModal()
  const anchor = props.anchor
  void nextTick(() => {
    if (anchor.isConnected && anchor.getClientRects().length) anchor.focus({ preventScroll: true })
  })
})
</script>

<style scoped>
.account-menu-overlay { position: fixed; inset: 0; z-index: 60; background: var(--color-overlay); }
.account-menu { position: absolute; bottom: 0; left: 0; right: 0; width: 100%; max-height: calc(100dvh - 16px); overflow-y: auto; overscroll-behavior: contain; padding: 0 16px max(16px, env(safe-area-inset-bottom)); border-radius: var(--radius-xl) var(--radius-xl) 0 0; background: var(--color-surface-elevated); color: var(--color-text-primary); box-shadow: var(--shadow-elevated); }
.menu-handle { width: 32px; height: 4px; margin: 10px auto 0; border-radius: var(--radius-full); background: var(--color-border-hover); }
.menu-header { display: flex; align-items: center; gap: 12px; padding: 12px 0 16px 10px; }
.menu-avatar { display: grid; place-items: center; width: 46px; height: 46px; flex: none; border-radius: var(--radius-full); background: var(--color-brand); color: var(--paper-high); font-family: var(--font-display); font-size: 21px; }
.menu-identity { min-width: 0; flex: 1; }
.identity-line { display: flex; align-items: center; flex-wrap: wrap; gap: 4px 10px; }
.menu-identity h2 { min-width: 0; overflow-wrap: anywhere; font: 600 18px/1.5 var(--font-display); }
.site-label { display: inline-flex; align-items: center; gap: 5px; padding: 2px 8px; font-size: 11px; color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 10%, transparent); border-radius: var(--radius-full); }
.site-label::before { content: ''; width: 5px; height: 5px; background: currentColor; border-radius: var(--radius-full); }
.menu-subjects { display: flex; flex-wrap: wrap; align-items: center; gap: 6px; }
.subject-tag { padding: 2px 8px; border-radius: 6px; background: var(--color-surface-subtle); color: var(--color-text-primary); }
.menu-identity p { margin-top: 4px; color: var(--color-text-secondary); font-size: 12px; overflow-wrap: anywhere; }
.menu-sites { padding: 16px 0; border-top: 1px solid var(--color-border); }
.menu-label { display: flex; align-items: center; gap: 8px; padding: 0 12px 12px; color: var(--color-text-secondary); font-size: 12px; }
.menu-label span { font-family: var(--font-mono); font-size: 10px; letter-spacing: .06em; }
.menu-access-status { padding: 0 12px 12px; font-size: 12px; color: var(--color-text-secondary); }
.menu-sites .menu-site { display: flex; align-items: center; gap: 12px; width: 100%; min-height: 72px; padding: 12px; border: 0; border-radius: var(--radius-md); background: transparent; text-align: left; text-decoration: none; color: var(--color-text-primary); }
button.menu-site, a.menu-site { cursor: pointer; }
.menu-site + .menu-site { margin-top: 4px; }
.menu-sites .is-current { background: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated)); }
button.menu-site:hover, a.menu-site:hover, .menu-actions button:hover { background: var(--color-surface-subtle); }
.site-icon { display: grid; place-items: center; flex: none; width: 38px; height: 38px; border-radius: var(--radius-md); font-family: var(--font-display); font-size: 17px; }
.site-icon--student { color: var(--color-accent-green); background: var(--color-accent-green-bg); }
.site-icon--teacher { color: var(--color-accent-blue); background: var(--color-accent-blue-bg); }
.site-copy { display: flex; flex-direction: column; gap: 4px; flex: 1; min-width: 0; }
.site-copy b { font-size: 14px; font-weight: 500; }
.site-copy small { font-size: 11px; color: var(--color-text-secondary); }
.current-site { display: flex; align-items: center; gap: 4px; white-space: nowrap; color: var(--color-brand); font-size: 11px; }
.site-arrow { flex: none; color: var(--color-text-secondary); }
.menu-skin { padding: 14px 0 16px; border-top: 1px solid var(--color-border); }
.menu-skin .menu-label { padding-bottom: 10px; }
.menu-skin .skin-picker { margin: 0 4px; }
.menu-actions { border-top: 1px solid var(--color-border); padding-top: 8px; }
.menu-actions button { display: flex; align-items: center; gap: 12px; width: 100%; min-height: 48px; padding: 10px 14px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-primary); text-align: left; font-size: 14px; cursor: pointer; }
.menu-actions button span { flex: 1; }
.menu-actions .menu-logout { color: var(--color-accent-red); }
.account-menu:focus { outline: none; }
.account-menu :focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
@media (min-width: 1024px) {
  .account-menu-overlay { background: transparent; }
  .account-menu { right: auto; bottom: auto; width: 332px; padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); }
  .menu-handle { display: none; }
  .menu-header { padding-top: 4px; }
  .menu-sites .menu-site { min-height: 66px; padding: 10px; }
  .menu-actions button { min-height: 44px; }
}
@media (max-width: 359px) { .menu-sites .menu-site { gap: 9px; padding-inline: 9px; } }
</style>
