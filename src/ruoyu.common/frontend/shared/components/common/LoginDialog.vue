<template>
  <BaseDrawer :visible="showLoginDialog" max-width="420px" @close="closeLogin">
    <template #header>
      <CloseButton @click="closeLogin" />
    </template>

    <div class="login-header">
      <h2 class="login-title">{{ config.title }}</h2>
      <p class="login-subtitle">{{ loginSubtitle }}</p>
    </div>

    <div class="context-tip">
      <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
        <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10z"/>
      </svg>
      <span>{{ contextTipText }}</span>
    </div>

    <form @submit.prevent="handleLogin">
      <div class="login-methods" role="group" aria-label="登录方式">
        <button type="button" :aria-pressed="method === 'password'" :disabled="isSubmitting" @click="switchMethod('password')">账号密码登录</button>
        <button type="button" :aria-pressed="method === 'sms'" :disabled="isSubmitting" @click="switchMethod('sms')">手机号登录</button>
      </div>

      <template v-if="method === 'password'">
        <div class="input-group">
          <label for="login-username" class="input-label">账号</label>
          <input id="login-username" v-model="username" type="text" autocomplete="username" class="input-field" placeholder="请输入账号" :disabled="isSubmitting" />
        </div>
        <div class="input-group">
          <label for="login-password" class="input-label">密码</label>
          <input id="login-password" v-model="password" type="password" autocomplete="current-password" class="input-field" placeholder="请输入密码" :disabled="isSubmitting" />
        </div>
      </template>
      <template v-else>
        <div class="input-group">
          <label for="login-phone" class="input-label">手机号</label>
          <input id="login-phone" v-model="phone" type="tel" autocomplete="tel" class="input-field" placeholder="请输入手机号" maxlength="11" :disabled="isSubmitting" />
        </div>
        <div class="input-group">
          <label for="login-code" class="input-label">验证码</label>
          <div class="verify-row">
            <input id="login-code" v-model="code" type="text" autocomplete="one-time-code" inputmode="numeric" pattern="[0-9]*" class="input-field" placeholder="6位验证码" maxlength="6" :disabled="isSubmitting" />
            <button type="button" class="verify-btn" :disabled="isCountingDown || isSubmitting" @click="sendCode">{{ countdownText }}</button>
          </div>
        </div>
      </template>

      <button type="submit" class="submit-btn" :disabled="isSubmitting">
        {{ submitText }}
      </button>

      <div v-if="errorMessage" class="error-message" role="alert">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <circle cx="12" cy="12" r="10"/>
          <line x1="12" y1="8" x2="12" y2="12"/>
          <line x1="12" y1="16" x2="12.01" y2="16"/>
        </svg>
        <span>{{ errorMessage }}</span>
      </div>

      <div class="login-footer">
        <p v-if="method === 'password'" class="login-footer-text">
          使用已设置的账号和密码登录<span v-if="role !== 'student'"><br>{{ config.footerAccount }}</span>
        </p>
        <p v-else-if="role === 'student'" class="login-footer-text">
          未注册手机号将自动创建账户<br>
          登录即表示同意<a href="#">用户协议</a>和<a href="#">隐私政策</a>
        </p>
        <p v-else class="login-footer-text">
          {{ config.footerAccount }}<br>
          未注册手机号将自动创建账户
        </p>
      </div>
    </form>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import type { LoginCredentials, LoginMethod } from '@shared/types/auth'
import { useAuth } from '@/composables/useAuth'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'

interface Props {
  role?: 'student' | 'teacher' | 'assistant'
}

const props = withDefaults(defineProps<Props>(), {
  role: 'student'
})

const auth = useAuth()
const { showLoginDialog, hideLogin, login } = auth

// pendingAction is only available in user_portal's useAuth (Ref<PendingAction | null>).
// For teacher/assistant roles, it is absent; safe-access via computed avoids TS errors.
const pendingAction = computed(() => {
  if (props.role !== 'student') return null
  const a = auth as unknown as { pendingAction?: { value: string | null } }
  return a.pendingAction?.value ?? null
})

const method = ref<LoginMethod>('password')
const username = ref('')
const password = ref('')
const phone = ref('')
const code = ref('')
const isCountingDown = ref(false)
const countdown = ref(0)
const isSubmitting = ref(false)
const errorMessage = ref('')
let activeRequest: AbortController | null = null
let countdownTimer: ReturnType<typeof setInterval> | null = null

const clearAuthentication = () => {
  activeRequest?.abort()
  activeRequest = null
  isSubmitting.value = false
  password.value = ''
  code.value = ''
  errorMessage.value = ''
}

const closeLogin = () => {
  clearAuthentication()
  hideLogin()
}

watch(showLoginDialog, visible => {
  clearAuthentication()
  if (visible) method.value = 'password'
}, { immediate: true, flush: 'sync' })

const switchMethod = (next: LoginMethod) => {
  if (isSubmitting.value) return
  method.value = next
  password.value = ''
  code.value = ''
  errorMessage.value = ''
}

onUnmounted(() => {
  clearAuthentication()
  if (countdownTimer !== null) clearInterval(countdownTimer)
})

const countdownText = computed(() => {
  return isCountingDown.value ? `${countdown.value}s` : '获取验证码'
})

const roleConfig = {
  student: {
    title: '欢迎回来',
    submitText: '登录并继续',
    subtitle: '登录后继续上传学习资料',
    contextTip: '登录后自动保存到个人中心',
    footerAccount: '',
  },
  teacher: {
    title: '教师登录',
    submitText: '教师登录',
    subtitle: '登录后访问教师专属功能',
    contextTip: '仅限教师账号登录，同一手机号可同时用于学生端和教师端',
    footerAccount: '教师账号需由管理员开通权限',
  },
  assistant: {
    title: '助教登录',
    submitText: '助教登录',
    subtitle: '登录后访问助教专属功能',
    contextTip: '仅限助教账号登录，同一手机号可同时用于学生端和助教端',
    footerAccount: '助教账号需由管理员开通权限',
  },
}

const config = computed(() => roleConfig[props.role])

const submitText = computed(() => {
  return isSubmitting.value ? '登录中...' : config.value.submitText
})

const loginSubtitle = computed(() => {
  if (props.role === 'student') {
    if (pendingAction.value === 'view-list') {
      return '登录后查看我的学习记录'
    }
    if (pendingAction.value === 'upload') {
      return '登录后开始上传学习资料'
    }
    return '登录后继续上传学习资料'
  }
  return config.value.subtitle
})

const contextTipText = computed(() => {
  if (props.role === 'student') {
    if (pendingAction.value === 'view-list') {
      return '您正在查看学习记录，登录后自动跳转到我的页面'
    }
    if (pendingAction.value === 'upload') {
      return '您正在上传图片，登录后自动开始上传'
    }
    return '登录后自动保存到个人中心'
  }
  return method.value === 'password' ? `仅限${props.role === 'teacher' ? '教师' : '助教'}账号登录` : config.value.contextTip
})

const apiUrlFn = (path: string): string => {
  const base = import.meta.env.BASE_URL
  return `${base}${path}`.replace(/\/\//g, '/')
}

const sendCode = async () => {
  if (method.value !== 'sms' || isSubmitting.value || isCountingDown.value || !phone.value || phone.value.length !== 11) {
    return
  }

  isCountingDown.value = true
  countdown.value = 60

  countdownTimer = setInterval(() => {
    countdown.value--
    if (countdown.value <= 0) {
      if (countdownTimer !== null) clearInterval(countdownTimer)
      countdownTimer = null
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
    console.error('Failed to send SMS code:', error)
  }
}

const handleLogin = async () => {
  if (isSubmitting.value || !showLoginDialog.value) return
  errorMessage.value = ''
  if (method.value === 'password' && (!username.value.trim() || !password.value.trim())) {
    errorMessage.value = '请输入账号和密码'
    return
  }
  if (method.value === 'sms' && (!phone.value || phone.value.length !== 11 || !code.value.trim())) {
    errorMessage.value = '请输入11位手机号和验证码'
    return
  }
  const credentials: LoginCredentials = method.value === 'password'
    ? { method: 'password', username: username.value, password: password.value }
    : { method: 'sms', phone: phone.value, code: code.value }
  const request = new AbortController()
  activeRequest = request
  isSubmitting.value = true

  try {
    await login(credentials, request.signal)
    if (activeRequest !== request || request.signal.aborted) return
    closeLogin()
  } catch (error: unknown) {
    if (activeRequest !== request || request.signal.aborted) return
    errorMessage.value = (error instanceof Error ? error.message : null) || '登录失败'
  } finally {
    if (activeRequest === request) {
      activeRequest = null
      isSubmitting.value = false
    }
  }
}

</script>

<style scoped>
.login-methods {
  display: flex;
  gap: 4px;
  padding: 4px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-md);
  margin-bottom: 24px;
}

.login-methods button {
  flex: 1;
  border: none;
  border-radius: var(--radius-sm);
  padding: 10px 8px;
  font-size: 13px;
  background: transparent;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.2s var(--ease-out-quart);
}

.login-methods button[aria-pressed="true"] {
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  box-shadow: var(--shadow-rest);
  font-weight: 600;
}

.login-methods button:disabled {
  cursor: not-allowed;
  opacity: 0.7;
}

.login-header {
  text-align: center;
  margin-bottom: 28px;
}

.login-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 22px;
  color: var(--color-text-primary);
  margin-bottom: 8px;
  font-weight: 600;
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
  transition: all 0.3s var(--ease-out-quart);
  outline: none;
}

.input-field:focus {
  border-color: var(--color-border-hover);
  background: var(--color-surface-elevated);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-text-muted) 8%, transparent);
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
  transition: all 0.2s var(--ease-out-quart);
  white-space: nowrap;
  font-weight: 500;
}

.verify-btn:hover:not(:disabled) {
  border-color: var(--color-brand-lighter);
  background: var(--color-surface-subtle);
}

.verify-btn:disabled {
  opacity: 0.4;
  cursor: not-allowed;
}

.submit-btn {
  width: 100%;
  height: 48px;
  background: var(--color-brand);
  color: var(--color-surface-elevated);
  border: none;
  border-radius: var(--radius-md);
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  margin-top: 8px;
  letter-spacing: 0.05em;
}

.submit-btn:hover:not(:disabled) {
  background: var(--color-brand-light);
  transform: translateY(-2px);
  box-shadow: 0 10px 24px -5px color-mix(in srgb, var(--color-brand) 20%, transparent);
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
  color: var(--color-accent-yellow);
  font-size: 13px;
  text-align: center;
  margin-top: 12px;
  padding: 10px 14px;
  background: var(--color-accent-yellow-bg);
  border: 1px solid var(--color-accent-yellow-border);
  border-radius: var(--radius-sm);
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

.login-footer-text a {
  color: var(--color-text-tertiary);
  text-decoration: none;
  transition: color 0.2s var(--ease-out-quart);
}

.login-footer-text a:hover {
  color: var(--color-text-secondary);
  text-decoration: underline;
}
</style>
