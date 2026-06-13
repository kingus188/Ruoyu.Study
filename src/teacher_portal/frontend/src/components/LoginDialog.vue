<template>
  <Teleport to="body">
    <Transition name="modal">
      <div v-if="showLoginDialog" class="login-overlay" @click="handleOverlayClick">
        <div ref="drawerRef" class="login-drawer" @click.stop>
          <div
            class="drawer-handle"
            @touchstart.passive="handleTouchStart"
            @touchmove.passive="handleTouchMove"
            @touchend="handleTouchEnd"
            @touchcancel="handleTouchEnd"
          />
          <button class="close-btn" @click="hideLogin">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="18" y1="6" x2="6" y2="18"/>
              <line x1="6" y1="6" x2="18" y2="18"/>
            </svg>
          </button>

          <div class="login-header">
            <h2 class="login-title">教师登录</h2>
            <p class="login-subtitle">登录后访问教师专属功能</p>
          </div>

          <div class="context-tip">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>
            </svg>
            <span>仅限教师账号登录，同一手机号可同时用于学生端和教师端</span>
          </div>

          <form @submit.prevent="handleLogin">
            <div class="input-group">
              <label class="input-label">手机号</label>
              <input
                v-model="phone"
                type="tel"
                class="input-field"
                placeholder="请输入手机号"
                maxlength="11"
              />
            </div>

            <div class="input-group">
              <label class="input-label">验证码</label>
              <div class="verify-row">
                <input
                  v-model="code"
                  type="text"
                  inputmode="numeric"
                  pattern="[0-9]*"
                  class="input-field"
                  placeholder="6位验证码"
                  maxlength="6"
                />
                <button
                  type="button"
                  class="verify-btn"
                  :disabled="isCountingDown"
                  @click="sendCode"
                >
                  {{ countdownText }}
                </button>
              </div>
            </div>

            <button type="submit" class="submit-btn" :disabled="isSubmitting">
              {{ submitText }}
            </button>

            <div v-if="errorMessage" class="error-message">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <circle cx="12" cy="12" r="10"/>
                <line x1="12" y1="8" x2="12" y2="12"/>
                <line x1="12" y1="16" x2="12.01" y2="16"/>
              </svg>
              <span>{{ errorMessage }}</span>
            </div>

            <div class="login-footer">
              <p class="login-footer-text">
                教师账号需由管理员开通权限<br>
                未注册手机号将自动创建账户
              </p>
            </div>
          </form>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup lang="ts">
import { ref, computed, watch, onMounted, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'

const { showLoginDialog, hideLogin, login } = useAuth()

const apiUrlFn = (path: string): string => {
  const base = import.meta.env.BASE_URL
  return `${base}${path}`.replace(/\/\//g, '/')
}

const drawerRef = ref<HTMLElement | null>(null)
const isDragging = ref(false)
const startY = ref(0)
const currentTranslateY = ref(0)
const rafId = ref<number | null>(null)
const DRAG_THRESHOLD = 80

const phone = ref('')
const code = ref('')
const isCountingDown = ref(false)
const countdown = ref(0)
const isSubmitting = ref(false)
const errorMessage = ref('')

const countdownText = computed(() => {
  return isCountingDown.value ? `${countdown.value}s` : '获取验证码'
})

const submitText = computed(() => {
  return isSubmitting.value ? '登录中...' : '教师登录'
})

const handleEscapeKey = (e: KeyboardEvent) => {
  if (e.key === 'Escape' && showLoginDialog.value) {
    hideLogin()
  }
}

watch(showLoginDialog, (newVal) => {
  if (newVal) {
    document.body.style.overflow = 'hidden'
  } else {
    document.body.style.overflow = ''
  }
})

onMounted(() => {
  document.addEventListener('keydown', handleEscapeKey)
})

onUnmounted(() => {
  document.removeEventListener('keydown', handleEscapeKey)
})

const handleOverlayClick = (e: MouseEvent) => {
  if (e.target === e.currentTarget) {
    hideLogin()
  }
}

const handleTouchStart = (e: TouchEvent) => {
  isDragging.value = true
  startY.value = e.touches[0].clientY
  currentTranslateY.value = 0
  if (rafId.value) {
    cancelAnimationFrame(rafId.value)
    rafId.value = null
  }
  if (drawerRef.value) {
    drawerRef.value.style.transition = 'none'
    drawerRef.value.style.willChange = 'transform'
  }
}

const handleTouchMove = (e: TouchEvent) => {
  if (!isDragging.value) return
  const deltaY = e.touches[0].clientY - startY.value
  if (deltaY > 0) {
    const resistance = 0.55
    currentTranslateY.value = deltaY * resistance
    if (rafId.value) cancelAnimationFrame(rafId.value)
    rafId.value = requestAnimationFrame(() => {
      if (drawerRef.value) {
        drawerRef.value.style.transform = `translateY(${currentTranslateY.value}px)`
      }
    })
  }
}

const handleTouchEnd = () => {
  if (!isDragging.value) return
  isDragging.value = false
  if (rafId.value) {
    cancelAnimationFrame(rafId.value)
    rafId.value = null
  }
  if (drawerRef.value) {
    drawerRef.value.style.willChange = ''
    if (currentTranslateY.value > DRAG_THRESHOLD) {
      drawerRef.value.style.transition = 'transform 0.35s cubic-bezier(0.4, 0, 0.2, 1)'
      drawerRef.value.style.transform = `translateY(${window.innerHeight}px)`
      setTimeout(() => hideLogin(), 300)
    } else {
      drawerRef.value.style.transition = 'transform 0.35s cubic-bezier(0.32, 0.72, 0, 1)'
      drawerRef.value.style.transform = 'translateY(0px)'
    }
  }
}

const sendCode = async () => {
  if (!phone.value || phone.value.length !== 11) {
    return
  }

  isCountingDown.value = true
  countdown.value = 60

  const timer = setInterval(() => {
    countdown.value--
    if (countdown.value <= 0) {
      clearInterval(timer)
      isCountingDown.value = false
    }
  }, 1000)

  try {
    await fetch(apiUrlFn('api/auth/send-sms-code'), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ phone: phone.value })
    })
  } catch (error) {
    console.error('发送验证码失败:', error)
  }
}

const handleLogin = async () => {
  if (!phone.value || !code.value) {
    return
  }

  isSubmitting.value = true
  errorMessage.value = ''

  try {
    await login({ phone: phone.value, code: code.value })
    hideLogin()
  } catch (error: unknown) {
    errorMessage.value = (error instanceof Error ? error.message : null) || '登录失败'
  } finally {
    isSubmitting.value = false
  }
}
</script>

<style scoped>
.login-overlay {
  position: fixed;
  inset: 0;
  background: rgba(15, 23, 42, 0.32);
  backdrop-filter: blur(16px) saturate(1.1);
  -webkit-backdrop-filter: blur(16px) saturate(1.1);
  z-index: 50;
  display: flex;
  align-items: flex-end;
  justify-content: center;
}

@media (min-width: 768px) {
  .login-overlay {
    align-items: center;
  }
}

.login-drawer {
  width: 100%;
  max-width: 420px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-xl) var(--radius-xl) 0 0;
  padding: 24px 24px 40px;
  position: relative;
  box-shadow: 0 -8px 32px rgba(15, 23, 42, 0.06);
}

@media (min-width: 768px) {
  .login-drawer {
    border-radius: var(--radius-xl);
    box-shadow: var(--shadow-elevated);
  }
}

.modal-enter-active .login-overlay {
  animation: overlayFadeIn 0.4s var(--ease-out-expo) forwards;
}

.modal-leave-active .login-overlay {
  animation: overlayFadeOut 0.4s var(--ease-out-expo) forwards;
}

.modal-enter-active .login-drawer {
  animation: drawerSlideIn 0.5s var(--ease-out-expo) forwards;
}

.modal-leave-active .login-drawer {
  animation: drawerSlideOut 0.4s var(--ease-out-expo) forwards;
}

@media (min-width: 768px) {
  .modal-enter-active .login-drawer {
    animation: drawerScaleIn 0.5s var(--ease-out-expo) forwards;
  }
  .modal-leave-active .login-drawer {
    animation: drawerScaleOut 0.4s var(--ease-out-expo) forwards;
  }
}

@keyframes overlayFadeIn {
  from { opacity: 0; visibility: hidden; }
  to { opacity: 1; visibility: visible; }
}

@keyframes overlayFadeOut {
  from { opacity: 1; visibility: visible; }
  to { opacity: 0; visibility: hidden; }
}

@keyframes drawerSlideIn {
  from { transform: translateY(100%); }
  to { transform: translateY(0); }
}

@keyframes drawerSlideOut {
  from { transform: translateY(0); }
  to { transform: translateY(100%); }
}

@keyframes drawerScaleIn {
  from { transform: scale(0.92) translateY(20px); opacity: 0; }
  to { transform: scale(1) translateY(0); opacity: 1; }
}

@keyframes drawerScaleOut {
  from { transform: scale(1) translateY(0); opacity: 1; }
  to { transform: scale(0.92) translateY(20px); opacity: 0; }
}

.drawer-handle {
  width: 40px;
  height: 4px;
  background: var(--color-border);
  border-radius: 2px;
  margin: 0 auto 24px;
  touch-action: pan-y;
  cursor: grab;
}

.drawer-handle:active {
  cursor: grabbing;
}

@media (hover: hover) and (pointer: fine) {
  .drawer-handle {
    display: none;
  }
}

.close-btn {
  position: absolute;
  top: 20px;
  right: 20px;
  width: 32px;
  height: 32px;
  border: none;
  background: var(--color-surface-subtle);
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.3s var(--ease-out-expo);
  color: var(--color-text-tertiary);
}

.close-btn:active {
  transform: scale(0.9);
  background: var(--color-border);
}

@media (hover: hover) and (pointer: fine) {
  .close-btn:hover {
    background: var(--color-border);
    transform: rotate(90deg) scale(1.1);
    color: var(--color-text-secondary);
  }
}

.login-header {
  text-align: center;
  margin-bottom: 28px;
}

.login-title {
  font-size: 22px;
  color: var(--color-text-primary);
  margin-bottom: 8px;
  font-weight: 600;
  letter-spacing: -0.02em;
}

.login-subtitle {
  font-size: 13px;
  color: var(--color-text-muted);
}

.context-tip {
  background: var(--color-surface-subtle);
  border-left: 3px solid var(--color-brand-lighter);
  padding: 12px 16px;
  margin-bottom: 24px;
  border-radius: 0 var(--radius-sm) var(--radius-sm) 0;
  font-size: 13px;
  color: var(--color-text-tertiary);
  display: flex;
  align-items: center;
  gap: 10px;
  line-height: 1.5;
}

.input-group {
  margin-bottom: 20px;
}

.input-label {
  display: block;
  font-size: 13px;
  color: var(--color-text-secondary);
  margin-bottom: 8px;
  font-weight: 500;
}

.input-field {
  width: 100%;
  height: 48px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  padding: 0 16px;
  font-size: 15px;
  color: var(--color-text-primary);
  background: var(--color-surface);
  transition: all 0.3s var(--ease-out-expo);
  outline: none;
}

.input-field:focus {
  border-color: var(--color-border-hover);
  background: var(--color-surface-elevated);
  box-shadow: 0 0 0 3px rgba(148, 163, 184, 0.06);
}

.input-field::placeholder {
  color: var(--color-text-muted);
}

.verify-row {
  display: flex;
  gap: 12px;
}

.verify-row .input-field {
  flex: 1;
}

.verify-btn {
  height: 48px;
  padding: 0 20px;
  border: 1px solid var(--color-border-hover);
  background: var(--color-surface-elevated);
  border-radius: var(--radius-md);
  font-size: 14px;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  white-space: nowrap;
  font-weight: 500;
  -webkit-tap-highlight-color: transparent;
}

.verify-btn:active:not(:disabled) {
  transform: scale(0.97);
  background: var(--color-surface-subtle);
}

@media (hover: hover) and (pointer: fine) {
  .verify-btn:hover:not(:disabled) {
    border-color: var(--color-brand-lighter);
    background: var(--color-surface-subtle);
  }
}

.verify-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.submit-btn {
  width: 100%;
  height: 48px;
  background: var(--color-brand);
  color: #ffffff;
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.35s var(--ease-out-expo);
  margin-top: 8px;
  letter-spacing: 0.02em;
  box-shadow: 0 1px 2px rgba(15, 23, 42, 0.08);
  -webkit-tap-highlight-color: transparent;
}

.submit-btn:active:not(:disabled) {
  transform: scale(0.97);
  box-shadow: var(--shadow-active);
}

@media (hover: hover) and (pointer: fine) {
  .submit-btn:hover:not(:disabled) {
    background: var(--color-brand-light);
    transform: translateY(-2px);
    box-shadow: var(--shadow-hover);
  }
}

.submit-btn:disabled {
  opacity: 0.8;
  cursor: not-allowed;
}

.error-message {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  color: #b45309;
  font-size: 13px;
  text-align: center;
  margin-top: 12px;
  padding: 10px 14px;
  background: rgba(255, 251, 235, 0.9);
  border: 1px solid #fde68a;
  border-radius: var(--radius-md);
  backdrop-filter: blur(8px);
}

.login-footer {
  text-align: center;
  margin-top: 24px;
  padding-top: 20px;
  border-top: 1px solid var(--color-border-subtle);
}

.login-footer-text {
  font-size: 12px;
  color: var(--color-text-muted);
  line-height: 1.6;
}
</style>
