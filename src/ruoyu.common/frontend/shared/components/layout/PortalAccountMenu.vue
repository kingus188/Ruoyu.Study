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
            <h2 class="dialog-title" id="portal-account-title">{{ userName }}</h2>
            <p>{{ account || currentSiteLabel }}</p>
          </div>
          <CloseButton variant="quiet" aria-label="关闭账号菜单" @click="emit('close')" />
        </header>

        <div class="menu-actions">
          <label v-if="canSwitch" class="default-site-choice">
            <input v-model="remember" type="checkbox" :disabled="switching">
            下次登录时默认进入{{ role === 'teacher' ? '学生站' : '教师站' }}
          </label>
          <button v-if="canSwitch" type="button" :disabled="switching" @click="enterOtherPortal">
            {{ switching ? '正在切换…' : role === 'teacher' ? '进入学生端' : '进入教师端' }}
          </button>
          <p v-if="switchError" role="alert">{{ switchError }}</p>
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
import { computed, nextTick, onMounted, onUnmounted, ref } from 'vue'
import type { CSSProperties } from 'vue'
import { useModalManager } from '@/composables/useModalManager'
import { switchPortal } from '../../utils/portalSwitch'
import { readDualPortalAccess, type PortalRole } from '../../utils/portalAccess'

const props = defineProps<{
  role: PortalRole
  userName: string
  account?: string
  accountId: string
  authToken: string
  anchor: HTMLElement
}>()

const emit = defineEmits<{
  close: []
  profile: []
  logout: []
}>()

const currentSiteLabel = computed(() => ({ student: '学生', teacher: '教师' }[props.role]))
const avatarText = computed(() => ({ student: '学', teacher: '教' }[props.role]))
const panel = ref<HTMLElement | null>(null)
const position = ref<CSSProperties>({})
const { openModal, closeModal } = useModalManager()
let mounted = false
function perform(action: 'profile' | 'logout') {
  emit('close')
  if (action === 'profile') emit('profile')
  else emit('logout')
}

const canSwitch = ref(false)
const remember = ref(false)
const switching = ref(false)
const switchError = ref('')
const accessCheck = new AbortController()

async function checkAccess() {
  if (!props.accountId || !props.authToken) return
  try {
    const allowed = await readDualPortalAccess(props.accountId, props.authToken, accessCheck.signal)
    canSwitch.value = mounted && allowed
    await nextTick()
    if (mounted) updatePosition()
  } catch { /* Keep profile and sign-out available if admission cannot be confirmed. */ }
}

async function enterOtherPortal() {
  if (switching.value || !canSwitch.value) return
  switching.value = true
  switchError.value = ''
  try {
    const target = props.role === 'teacher' ? 'student' : 'teacher'
    if (!await switchPortal(props.role, target, props.accountId, props.authToken, { remember: remember.value }))
      switchError.value = '请重新登录后再切换站点'
  } catch (error) {
    switchError.value = error instanceof Error ? error.message : '切换失败，请重试'
  } finally { switching.value = false }
}

function updatePosition() {
  if (!panel.value) return
  if (!props.anchor.getClientRects().length) { emit('close'); return }
  if (window.innerWidth < 1024) { position.value = {}; return }
  const bounds = props.anchor.getBoundingClientRect()
  const width = panel.value.offsetWidth
  const height = panel.value.offsetHeight
  const inRail = !!props.anchor.closest('.portal-rail')
  const left = inRail ? bounds.left : bounds.right - width
  const top = inRail ? bounds.top - height - 12 : bounds.bottom + 12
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
  void checkAccess()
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
  accessCheck.abort()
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
.menu-header { display: flex; align-items: center; gap: 12px; padding: 8px; }
.menu-avatar { display: grid; place-items: center; width: 46px; height: 46px; flex: none; border-radius: var(--radius-full); background: var(--color-brand); color: var(--paper-high); font-family: var(--font-display); font-size: 21px; }
.menu-identity { min-width: 0; flex: 1; }
.menu-identity p { margin-top: 4px; color: var(--color-text-secondary); font-size: 12px; overflow-wrap: anywhere; }
.menu-actions button:hover { background: var(--color-surface-subtle); }
.default-site-choice { display: flex; align-items: center; gap: 8px; padding: 10px 14px; font-size: 13px; }
.menu-actions { padding-top: 10px; }
.menu-actions button { display: flex; align-items: center; gap: 12px; width: 100%; min-height: 48px; padding: 10px 14px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-secondary); text-align: left; font-size: 13px; cursor: pointer; }
.menu-actions button span { flex: 1; }
.menu-actions .menu-logout { color: var(--color-accent-red); }
.account-menu:focus { outline: none; }
.account-menu :focus-visible { outline: 2px solid var(--color-brand); outline-offset: -2px; }
@media (min-width: 1024px) {
  .account-menu-overlay { background: transparent; }
  .account-menu { right: auto; bottom: auto; width: 332px; padding: 0 12px 10px; border: 1px solid var(--color-border); border-radius: var(--radius-lg); }
  .menu-handle { display: none; }
  .menu-header { padding: 8px 10px; }
  .menu-actions button { min-height: 44px; }
}
</style>
