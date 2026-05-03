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
            <h2 class="login-title">欢迎回来</h2>
            <p class="login-subtitle">{{ loginSubtitle }}</p>
          </div>

          <div class="context-tip">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>
            </svg>
            <span>{{ contextTipText }}</span>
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
                未注册手机号将自动创建账户<br>
                登录即表示同意<a href="#">用户协议</a>和<a href="#">隐私政策</a>
              </p>
            </div>
          </form>
        </div>
      </div>
    </Transition>
  </Teleport>
</template>

<script setup>
import { ref, computed, watch, onMounted, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'

const { showLoginDialog, hideLogin, login, pendingAction } = useAuth()

const drawerRef = ref(null)
const isDragging = ref(false)
const startY = ref(0)
const currentTranslateY = ref(0)
const rafId = ref(null)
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
  return isSubmitting.value ? '登录中...' : '登录并继续'
})

const loginSubtitle = computed(() => {
  if (pendingAction.value === 'view-list') {
    return '登录后查看我的学习记录'
  }
  if (pendingAction.value === 'upload') {
    return '登录后开始上传学习资料'
  }
  return '登录后继续上传学习资料'
})

const contextTipText = computed(() => {
  if (pendingAction.value === 'view-list') {
    return '您正在查看学习记录，登录后自动跳转到我的页面'
  }
  if (pendingAction.value === 'upload') {
    return '您正在上传图片，登录后自动开始上传'
  }
  return '登录后自动保存到个人中心'
})

const handleEscapeKey = (e) => {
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

const handleOverlayClick = (e) => {
  if (e.target === e.currentTarget) {
    hideLogin()
  }
}

const handleTouchStart = (e) => {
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

const handleTouchMove = (e) => {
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
    await fetch('/api/auth/send-sms-code', {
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
  } catch (error) {
    errorMessage.value = error.message || '登录失败'
  } finally {
    isSubmitting.value = false
  }
}
</script>

<style scoped>
.login-overlay {
  position: fixed;
  inset: 0;
  background: rgba(68, 64, 60, 0.35);
  backdrop-filter: blur(12px);
  -webkit-backdrop-filter: blur(12px);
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
  background: #ffffff;
  border-radius: 24px 24px 0 0;
  padding: 24px 24px 40px;
  position: relative;
  box-shadow: 0 -8px 32px rgba(68, 64, 60, 0.08);
}

@media (min-width: 768px) {
  .login-drawer {
    border-radius: 24px;
    box-shadow: 0 20px 48px -10px rgba(68, 64, 60, 0.1);
  }
}

.modal-enter-active .login-overlay {
  animation: overlayFadeIn 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-leave-active .login-overlay {
  animation: overlayFadeOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-enter-active .login-drawer {
  animation: drawerSlideIn 0.5s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

.modal-leave-active .login-drawer {
  animation: drawerSlideOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
}

@media (min-width: 768px) {
  .modal-enter-active .login-drawer {
    animation: drawerScaleIn 0.5s cubic-bezier(0.4, 0, 0.2, 1) forwards;
  }
  .modal-leave-active .login-drawer {
    animation: drawerScaleOut 0.4s cubic-bezier(0.4, 0, 0.2, 1) forwards;
  }
}

@keyframes overlayFadeIn {
  from {
    opacity: 0;
    visibility: hidden;
  }
  to {
    opacity: 1;
    visibility: visible;
  }
}

@keyframes overlayFadeOut {
  from {
    opacity: 1;
    visibility: visible;
  }
  to {
    opacity: 0;
    visibility: hidden;
  }
}

@keyframes drawerSlideIn {
  from {
    transform: translateY(100%);
  }
  to {
    transform: translateY(0);
  }
}

@keyframes drawerSlideOut {
  from {
    transform: translateY(0);
  }
  to {
    transform: translateY(100%);
  }
}

@keyframes drawerScaleIn {
  from {
    transform: scale(0.9) translateY(20px);
    opacity: 0;
  }
  to {
    transform: scale(1) translateY(0);
    opacity: 1;
  }
}

@keyframes drawerScaleOut {
  from {
    transform: scale(1) translateY(0);
    opacity: 1;
  }
  to {
    transform: scale(0.9) translateY(20px);
    opacity: 0;
  }
}

.drawer-handle {
  width: 40px;
  height: 4px;
  background: #e7e5e4;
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
  background: #f5f5f4;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  color: #78716c;
}

.close-btn:hover {
  background: #e7e5e4;
  transform: rotate(90deg) scale(1.1);
}

.login-header {
  text-align: center;
  margin-bottom: 28px;
}

.login-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 22px;
  color: #44403c;
  margin-bottom: 8px;
  font-weight: 600;
}

.login-subtitle {
  font-size: 13px;
  color: #a8a29e;
}

.context-tip {
  background: #f5f5f4;
  border-left: 3px solid #c4bfb9;
  padding: 12px 16px;
  margin-bottom: 24px;
  border-radius: 0 8px 8px 0;
  font-size: 13px;
  color: #78716c;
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
  color: #57534e;
  margin-bottom: 8px;
  font-weight: 500;
}

.input-field {
  width: 100%;
  height: 48px;
  border: 1px solid #e7e5e4;
  border-radius: 12px;
  padding: 0 16px;
  font-size: 15px;
  color: #44403c;
  background: #fafaf9;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  outline: none;
}

.input-field:focus {
  border-color: #d6d3d1;
  background: #ffffff;
  box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.08);
}

.input-field::placeholder {
  color: #a8a29e;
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
  border: 1px solid #d6d3d1;
  background: #ffffff;
  border-radius: 12px;
  font-size: 14px;
  color: #57534e;
  cursor: pointer;
  transition: all 0.2s cubic-bezier(0.4, 0, 0.2, 1);
  white-space: nowrap;
  font-weight: 500;
}

.verify-btn:hover:not(:disabled) {
  border-color: #a8a29e;
  background: #fafaf9;
}

.verify-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.submit-btn {
  width: 100%;
  height: 48px;
  background: #44403c;
  color: #ffffff;
  border: none;
  border-radius: 12px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  margin-top: 8px;
  letter-spacing: 0.05em;
}

.submit-btn:hover:not(:disabled) {
  background: #57534e;
  transform: translateY(-2px);
  box-shadow: 0 10px 24px -5px rgba(68, 64, 60, 0.2);
}

.submit-btn:active:not(:disabled) {
  transform: translateY(0);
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
  background: #fffbeb;
  border: 1px solid #fde68a;
  border-radius: 10px;
}

.login-footer {
  text-align: center;
  margin-top: 24px;
  padding-top: 20px;
  border-top: 1px solid #f5f5f4;
}

.login-footer-text {
  font-size: 12px;
  color: #a8a29e;
  line-height: 1.6;
}

.login-footer-text a {
  color: #78716c;
  text-decoration: none;
  transition: color 0.2s;
}

.login-footer-text a:hover {
  color: #57534e;
  text-decoration: underline;
}
</style>
