<template>
  <BaseDrawer :visible="visible" :dismissal-locked="isSubmitting" max-width="420px" @close="closeDialog">
    <template #header>
      <div class="dialog-heading-row">
        <h2 class="dialog-title">修改密码</h2>
        <CloseButton variant="quiet" :disabled="isSubmitting" aria-label="关闭修改密码" @click="closeDialog" />
      </div>
    </template>
    <div id="password-policy-hint" class="password-hint">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><circle cx="12" cy="12" r="9" /><path d="M12 11v6M12 7.5v.1" /></svg>
      <p><strong>密码要求</strong><span>至少 8 位 · 大写与小写字母 · 数字</span></p>
    </div>
    <form @submit.prevent="submit">
      <div class="input-group">
        <label for="change-current-password">当前密码</label>
        <PasswordField id="change-current-password" v-model="currentPassword" autocomplete="current-password" toggle-label="当前密码" :disabled="isSubmitting" />
      </div>
      <div class="input-group">
        <label for="change-new-password">新密码</label>
        <PasswordField id="change-new-password" v-model="newPassword" autocomplete="new-password" toggle-label="新密码" aria-describedby="password-policy-hint" :disabled="isSubmitting" />
      </div>
      <div class="input-group">
        <label for="change-confirm-password">确认新密码</label>
        <PasswordField id="change-confirm-password" v-model="confirmation" autocomplete="new-password" toggle-label="确认新密码" :disabled="isSubmitting" />
      </div>
      <button type="submit" class="submit-btn" :disabled="isSubmitting">{{ isSubmitting ? '修改中…' : '修改密码' }}</button>
      <p v-if="errorMessage" class="error-message" role="alert">{{ errorMessage }}</p>
    </form>
  </BaseDrawer>
</template>

<script setup lang="ts">
import { ref, watch, onUnmounted } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import PasswordField from '@shared/components/common/PasswordField.vue'

const props = defineProps<{ visible: boolean }>()
const emit = defineEmits<{ close: [] }>()
const { isLoggedIn, userInfo, authToken, apiFetch, logout, showLogin } = useAuth()
const { showToast } = useToast()
const currentPassword = ref('')
const newPassword = ref('')
const confirmation = ref('')
const errorMessage = ref('')
const isSubmitting = ref(false)
const unavailableMessage = '暂时无法修改密码，请稍后再试。如果旧密码已无法登录，请使用新密码登录'
const failures: Record<string, { status: number; message: string }> = {
  CURRENT_PASSWORD_INCORRECT: { status: 400, message: '当前密码不正确，多次输错会暂时锁定账号登录' },
  NEW_PASSWORD_WEAK: { status: 400, message: '新密码至少 8 位，且须包含大写字母、小写字母和数字' },
  PASSWORD_REQUIRED: { status: 400, message: '请输入当前密码和新密码' },
  PASSWORD_CHANGE_NOT_ALLOWED: { status: 403, message: '仅账号密码登录的用户可以修改密码，请使用账号密码登录后再试' },
}
let activeRequest: AbortController | null = null
let generation = 0

const clearPasswords = () => {
  currentPassword.value = ''
  newPassword.value = ''
  confirmation.value = ''
}

const reset = () => {
  generation++
  activeRequest?.abort()
  activeRequest = null
  clearPasswords()
  errorMessage.value = ''
  isSubmitting.value = false
}

const closeDialog = () => {
  if (isSubmitting.value) return
  reset()
  emit('close')
}

watch(() => props.visible, visible => {
  reset()
  if (visible && (!isLoggedIn.value || userInfo.value?.authMethod !== 'Password')) emit('close')
}, { immediate: true, flush: 'sync' })

watch([isLoggedIn, authToken, () => userInfo.value?.userId, () => userInfo.value?.authMethod], () => {
  reset()
  if (props.visible) emit('close')
}, { flush: 'sync' })

onUnmounted(reset)

const submit = async () => {
  if (isSubmitting.value || !props.visible || !isLoggedIn.value || userInfo.value?.authMethod !== 'Password') return
  errorMessage.value = ''
  if (!currentPassword.value || !newPassword.value || !confirmation.value) {
    errorMessage.value = '请完整填写'
    return
  }
  if (newPassword.value !== confirmation.value) {
    errorMessage.value = '两次输入的新密码不一致'
    return
  }
  const request = new AbortController()
  const ownGeneration = generation
  const token = authToken.value
  const userId = userInfo.value?.userId
  activeRequest = request
  isSubmitting.value = true
  const ownsRequest = () => activeRequest === request && !request.signal.aborted && generation === ownGeneration
    && props.visible && isLoggedIn.value && authToken.value === token && userInfo.value?.userId === userId
    && userInfo.value?.authMethod === 'Password'
  try {
    // apiFetch adds the site's Bearer and, for staff portals, the deployment prefix.
    const response = await apiFetch(import.meta.env.BASE_URL === '/' ? '/api/auth/change-password' : 'api/auth/change-password', {
      method: 'POST', signal: request.signal,
      body: JSON.stringify({ currentPassword: currentPassword.value, newPassword: newPassword.value }),
    })
    if (!ownsRequest()) return
    const data: unknown = await response.json()
    if (!ownsRequest()) return
    if (data && typeof data === 'object' && !Array.isArray(data)) {
      const result = data as Record<string, unknown>
      if (response.status === 200 && result.code === 'PASSWORD_CHANGED' && result.success === true
        && typeof result.message === 'string') {
        reset()
        emit('close')
        logout()
        showToast('密码已修改，请使用新密码重新登录', 'success')
        showLogin()
        return
      }
      const failure = typeof result.code === 'string' && Object.prototype.hasOwnProperty.call(failures, result.code) ? failures[result.code] : undefined
      if (failure && response.status === failure.status && result.success === false && result.message === failure.message) {
        errorMessage.value = failure.message
        return
      }
    }
    errorMessage.value = unavailableMessage
  } catch {
    if (ownsRequest()) errorMessage.value = unavailableMessage
  } finally {
    if (ownsRequest()) {
      clearPasswords()
      activeRequest = null
      isSubmitting.value = false
    }
  }
}
</script>

<style scoped>
.password-hint { display: flex; align-items: flex-start; gap: 9px; margin: 0 0 20px; padding: 0 2px; color: var(--color-text-secondary); font-size: 13px; line-height: 1.6; }
.password-hint svg { flex: none; width: 16px; height: 16px; margin-top: 2px; color: var(--color-brand-lighter); }
.password-hint p { display: flex; flex-wrap: wrap; gap: 2px 12px; }
.password-hint strong { flex: none; font-weight: 600; color: var(--color-text-primary); }
.password-hint span { min-width: 0; }
.input-group { margin-bottom: 20px; }
.input-group label { display: block; font-size: 13px; color: var(--color-text-secondary); margin-bottom: 8px; font-weight: 500; }
.submit-btn { width: 100%; height: 48px; background: var(--color-brand); color: var(--color-surface-elevated); border: none; border-radius: var(--radius-md); font-size: 15px; cursor: pointer; transition: background 0.3s var(--ease-out-quart); }
.submit-btn:hover:not(:disabled) { background: var(--color-brand-light); }
.submit-btn:disabled { opacity: 0.8; cursor: not-allowed; }
.error-message { color: var(--color-accent-yellow); font-size: 13px; line-height: 1.6; text-align: center; margin-top: 12px; padding: 10px 14px; background: var(--color-accent-yellow-bg); border: 1px solid var(--color-accent-yellow-border); border-radius: var(--radius-sm); overflow-wrap: anywhere; }
</style>
