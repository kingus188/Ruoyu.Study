<template>
  <BaseDrawer :visible="showLoginDialog" max-width="420px" :dialog-label="config.title" @close="closeLogin">
    <template #header>
      <div class="dialog-heading-row">
        <h2 class="dialog-title"><span class="login-seal" aria-hidden="true">若</span>{{ config.title }}</h2>
        <CloseButton variant="quiet" aria-label="关闭登录" @click="closeLogin" />
      </div>
    </template>

    <p class="login-subtitle">{{ loginSubtitle }}</p>

    <form @submit.prevent="handleLogin">
      <div v-if="smsLoginEnabled" v-glide class="login-methods" role="group" aria-label="登录方式">
        <button type="button" :aria-pressed="method === 'password'" :disabled="isSubmitting" @click="switchMethod('password')">账号密码登录</button>
        <button type="button" :aria-pressed="method === 'sms'" :disabled="isSubmitting" @click="switchMethod('sms')">手机号登录</button>
      </div>

      <template v-if="method === 'password'">
        <div class="input-group">
          <label for="login-username" class="input-label">账号</label>
          <input id="login-username" v-model="username" data-initial-focus type="text" autocomplete="username" class="input-field" placeholder="请输入账号" :disabled="isSubmitting" />
        </div>
        <div class="input-group">
          <label for="login-password" class="input-label">密码</label>
          <PasswordField id="login-password" v-model="password" autocomplete="current-password" placeholder="请输入密码" :disabled="isSubmitting" />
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
            <button type="button" class="verify-btn" :disabled="isCountingDown || isSending || isSubmitting" @click="sendCode">{{ countdownText }}</button>
          </div>
        </div>
      </template>

      <button type="submit" class="submit-btn" :disabled="isSubmitting || (method === 'sms' && isSending)">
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

      <p class="context-tip">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" aria-hidden="true">
          <path d="M12 22s8-4 8-10V5l-8-3-8 3v7c0 6 8 10 8 10zM8 12l3 3 5-6"/>
        </svg>
        {{ contextTipText }}
      </p>
      <div v-if="method === 'sms'" class="login-footer">
        <p v-if="role === 'student'" class="login-footer-text">
          使用手机号和验证码登录<br>
          登录即表示同意<a href="#">用户协议</a>和<a href="#">隐私政策</a>
        </p>
        <p v-else class="login-footer-text">
          {{ config.footerAccount }}<br>
          使用手机号和验证码登录
        </p>
      </div>
    </form>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, computed, watch, onUnmounted } from 'vue'
import type { LoginCredentials, LoginMethod } from '@shared/types/auth'
import { requestLoginOptions, requestSmsCode, SmsLoginDisabledError } from '@shared/utils/login'
import { useAuth } from '@/composables/useAuth'
import { hasDualPortalAccess, readDualPortalAccess } from '@shared/utils/portalAccess'
import { preferredPortal, switchPortal } from '@shared/utils/portalSwitch'
import { useToast } from '@shared/composables/useToast'
import { vGlide } from '@shared/utils/glide'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import PasswordField from '@shared/components/common/PasswordField.vue'

interface Props {
  role?: 'student' | 'teacher'
  stayOnSite?: boolean
  loginCopy?: { subtitle: string; contextTip: string }
}

const props = withDefaults(defineProps<Props>(), {
  role: 'student'
})

const auth = useAuth()
const { showToast } = useToast()
const { showLoginDialog, hideLogin, login } = auth

// pendingAction is only available in user_portal's useAuth (Ref<PendingAction | null>).
// For teacher roles, it is absent; safe-access via computed avoids TS errors.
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
const smsLoginEnabled = ref(false)
const isSending = ref(false)
let generation = 0
let disposed = false
let capabilityRequest: AbortController | null = null
let sendRequest: AbortController | null = null
let loginRequest: AbortController | null = null
let countdownTimer: ReturnType<typeof setInterval> | null = null

const apiUrlFn = (path: string): string => {
  const base = import.meta.env.BASE_URL
  return `${base}${path}`.replace(/\/\//g, '/')
}

const clearCountdown = () => {
  if (countdownTimer !== null) clearInterval(countdownTimer)
  countdownTimer = null
  isCountingDown.value = false
  countdown.value = 0
}

const cancelSend = () => {
  const old = sendRequest
  sendRequest = null
  isSending.value = false
  clearCountdown()
  old?.abort()
}

const resetDialog = () => {
  // Invalidate every owner before abort callbacks can run.
  generation++
  const pending = [capabilityRequest, sendRequest, loginRequest]
  capabilityRequest = sendRequest = loginRequest = null
  isSubmitting.value = false
  isSending.value = false
  smsLoginEnabled.value = false
  password.value = ''
  code.value = ''
  errorMessage.value = ''
  clearCountdown()
  method.value = 'password'
  pending.forEach(request => request?.abort())
}

const isCurrent = (request: AbortController, owner: AbortController | null, opened: number) =>
  !disposed && showLoginDialog.value && generation === opened && owner === request && !request.signal.aborted

const closeLogin = () => {
  resetDialog()
  hideLogin()
}

const loadOptions = async () => {
  const request = new AbortController()
  const opened = generation
  capabilityRequest = request
  try {
    const options = await requestLoginOptions(apiUrlFn, request.signal)
    if (isCurrent(request, capabilityRequest, opened)) smsLoginEnabled.value = options.smsLoginEnabled
  } catch {
    // Password remains usable. A later open retries with a new request.
  } finally {
    if (capabilityRequest === request) capabilityRequest = null
  }
}

watch(showLoginDialog, visible => {
  resetDialog()
  if (visible && !disposed) void loadOptions()
}, { immediate: true, flush: 'sync' })

// A session created outside this request must invalidate an older dialog login
// before its deferred fetch/JSON resumes. Own successful initialization also
// closes the dialog; each Portal keeps its existing single initialization block.
watch([auth.authToken, () => auth.userInfo.value?.userId, auth.isLoggedIn], () => {
  if (showLoginDialog.value) closeLogin()
}, { flush: 'sync' })

watch(phone, () => {
  cancelSend()
  code.value = ''
  errorMessage.value = ''
}, { flush: 'sync' })

const switchMethod = (next: LoginMethod) => {
  if (isSubmitting.value || (next === 'sms' && !smsLoginEnabled.value) || next === method.value) return
  cancelSend()
  method.value = next
  password.value = ''
  code.value = ''
  errorMessage.value = ''
}

const disableSms = () => {
  cancelSend()
  smsLoginEnabled.value = false
  method.value = 'password'
  code.value = ''
  errorMessage.value = new SmsLoginDisabledError().message
}

onUnmounted(() => {
  disposed = true
  resetDialog()
})

const countdownText = computed(() => {
  return isSending.value ? '发送中…' : isCountingDown.value ? `${countdown.value}s` : '获取验证码'
})

const roleConfig = {
  student: {
    title: '欢迎回来',
    submitText: '登录',
    subtitle: '登录后查看错题、作业和单词',
    contextTip: '登录后直接进入错题页',
    footerAccount: '',
  },
  teacher: {
    title: '教师登录',
    submitText: '教师登录',
    subtitle: '登录后访问教师专属功能',
    contextTip: '仅限教师账号登录，同一手机号可同时用于学生端和教师端',
    footerAccount: '教师账号需由管理员开通权限',
  },
}

const config = computed(() => roleConfig[props.role])

const submitText = computed(() => {
  return isSubmitting.value ? '登录中…' : config.value.submitText
})

const loginSubtitle = computed(() => {
  if (props.loginCopy) return props.loginCopy.subtitle
  if (props.role === 'student') {
    if (pendingAction.value === 'view-list') {
      return '登录后查看错题与处理进度'
    }
    if (pendingAction.value === 'upload') {
      return '登录后开始上传错题'
    }
  }
  return config.value.subtitle
})

const contextTipText = computed(() => {
  if (props.loginCopy) return props.loginCopy.contextTip
  if (props.role === 'student') {
    if (pendingAction.value === 'view-list') {
      return '登录后自动进入错题页'
    }
    if (pendingAction.value === 'upload') {
      return '您正在上传错题图片，登录后自动开始上传'
    }
    return config.value.contextTip
  }
  return method.value === 'password' ? '仅限教师账号登录' : config.value.contextTip
})

const sendCode = async () => {
  if (!showLoginDialog.value || !smsLoginEnabled.value || method.value !== 'sms'
    || isSubmitting.value || isSending.value || isCountingDown.value || phone.value.length !== 11) return
  const request = new AbortController()
  const opened = generation
  const sentPhone = phone.value
  sendRequest = request
  isSending.value = true
  errorMessage.value = ''
  const current = () => isCurrent(request, sendRequest, opened) && method.value === 'sms' && phone.value === sentPhone
  try {
    await requestSmsCode(sentPhone, apiUrlFn, request.signal)
    if (!current()) return
    clearCountdown()
    isCountingDown.value = true
    countdown.value = 60
    const timer = setInterval(() => {
      if (countdownTimer !== timer) return
      if (disposed || !showLoginDialog.value || generation !== opened || method.value !== 'sms' || phone.value !== sentPhone) {
        clearCountdown()
        return
      }
      countdown.value--
      if (countdown.value <= 0) clearCountdown()
    }, 1000)
    countdownTimer = timer
  } catch (error: unknown) {
    if (!current()) return
    if (error instanceof SmsLoginDisabledError) disableSms()
    else errorMessage.value = '验证码发送失败，请稍后重试'
  } finally {
    if (sendRequest === request) {
      sendRequest = null
      isSending.value = false
    }
  }
}

const handleLogin = async () => {
  if (disposed || isSubmitting.value || !showLoginDialog.value || (method.value === 'sms' && (!smsLoginEnabled.value || isSending.value))) return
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
  const opened = generation
  loginRequest = request
  isSubmitting.value = true

  try {
    const stayOnSite = props.stayOnSite || !!pendingAction.value
    const data = await login(credentials, request.signal)
    const accountId = data?.userInfo?.userId
    const token = data?.accessToken
    if (!stayOnSite && accountId && token && data.isTeacher === true) {
      const sameSession = () => !disposed && auth.isLoggedIn.value && auth.userInfo.value?.userId === accountId && auth.authToken.value === token
      try {
        const target = preferredPortal(accountId)
        if (target && target !== props.role && sameSession()) {
          const allowed = props.role === 'student'
            ? hasDualPortalAccess(data, accountId)
            : await readDualPortalAccess(accountId, token, AbortSignal.timeout(4000))
          if (allowed && sameSession() && !await switchPortal(props.role, target, accountId, token))
            showToast('暂时无法进入默认站点，已留在本站', 'warning')
        }
      } catch {
        if (sameSession()) showToast('暂时无法进入默认站点，已留在本站', 'warning')
      }
    }
    if (!isCurrent(request, loginRequest, opened)) return
    closeLogin()
  } catch (error: unknown) {
    if (!isCurrent(request, loginRequest, opened)) return
    if (credentials.method === 'sms' && error instanceof SmsLoginDisabledError) disableSms()
    else errorMessage.value = (error instanceof Error ? error.message : null) || '登录失败'
  } finally {
    if (loginRequest === request) {
      loginRequest = null
      isSubmitting.value = false
    }
  }
}

</script>

<style scoped>
.dialog-title {
  display: flex;
  align-items: center;
  gap: 10px;
}

.login-seal {
  display: grid;
  place-items: center;
  width: 26px;
  height: 26px;
  border-radius: 5px;
  background: var(--seal);
  color: var(--paper-high);
  font: 600 15px var(--font-display);
}

.login-methods {
  display: flex;
  gap: 4px;
  padding: 4px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-md);
  margin-bottom: 18px;
  --glide-radius: var(--radius-sm);
  --glide-shadow: var(--shadow-rest);
}

.login-methods button {
  flex: 1;
  border: none;
  border-radius: var(--radius-sm);
  padding: 10px 8px;
  font-size: 14px;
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

/* The raised paper glides between the two methods (ink-paper.css). */
.login-methods[data-glide] button[aria-pressed="true"] { background: transparent; box-shadow: none; }

.login-methods button:disabled {
  cursor: not-allowed;
  opacity: 0.7;
}

.login-subtitle {
  margin-bottom: 16px;
  font-size: 14px;
  line-height: 1.6;
  color: var(--color-text-secondary);
  text-wrap: pretty;
}

.context-tip {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  margin-top: 14px;
  font-size: 13px;
  line-height: 1.5;
  color: var(--color-text-secondary);
}

.context-tip svg {
  flex: none;
  color: var(--color-brand);
}

.input-group {
  margin-bottom: 16px;
}

.input-label {
  display: block;
  font-size: 14px;
  color: var(--color-text-secondary);
  margin-bottom: 6px;
  font-weight: 600;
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
  transition: border-color 0.2s var(--ease-out-quart), background-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
  outline: none;
}

.input-field:focus {
  border-color: var(--color-brand);
  background: var(--color-surface-elevated);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent);
}

.input-field::placeholder {
  color: var(--color-text-tertiary);
}

form button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 1px; }

.verify-row {
  display: flex;
  gap: 12px;
}

.verify-row .input-field {
  flex: 1;
  min-width: 0;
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
  margin-top: 12px;
}

.login-footer-text {
  font-size: 12px;
  color: var(--color-text-secondary);
  line-height: 1.6;
}

.login-footer-text a {
  color: var(--color-brand);
  text-underline-offset: 3px;
  transition: color 0.2s var(--ease-out-quart);
}

.login-footer-text a:hover {
  color: var(--color-text-secondary);
  text-decoration: underline;
}
</style>
