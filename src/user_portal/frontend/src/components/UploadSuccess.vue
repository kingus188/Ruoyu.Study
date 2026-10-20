<template>
  <div class="upload-success-state">
    <div class="success-illustration">
      <div class="success-ring">
        <svg class="success-check" width="40" height="40" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round">
          <polyline points="20 6 9 17 4 12"/>
        </svg>
      </div>
    </div>
    <div class="success-content">
      <h3 class="success-title">上传完成</h3>
      <p class="success-desc">
        已提交 <strong>{{ successCount }}</strong> 张图片，已进入下方「处理中」，老师确认后会收进错题本
      </p>
    </div>
    <div class="success-actions">
      <button class="btn-secondary" @click="$emit('reset')">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <line x1="12" y1="5" x2="12" y2="19"/>
          <line x1="5" y1="12" x2="19" y2="12"/>
        </svg>
        继续上传
      </button>
      <button class="btn-primary" @click="$emit('view-list')">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
          <line x1="8" y1="6" x2="21" y2="6"/>
          <line x1="8" y1="12" x2="21" y2="12"/>
          <line x1="8" y1="18" x2="21" y2="18"/>
          <line x1="3" y1="6" x2="3.01" y2="6"/>
          <line x1="3" y1="12" x2="3.01" y2="12"/>
          <line x1="3" y1="18" x2="3.01" y2="18"/>
        </svg>
        查看处理进度
      </button>
    </div>
  </div>
</template>

<script setup lang="ts">
defineProps<{
  successCount: number
}>()

defineEmits<{
  reset: []
  'view-list': []
}>()
</script>

<style scoped>
.upload-success-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 24px;
  padding: 40px 24px;
  text-align: center;
}

.success-illustration {
  position: relative;
}

.success-ring {
  width: 80px;
  height: 80px;
  border-radius: 50%;
  background: linear-gradient(135deg, var(--color-accent-green-border) 0%, var(--color-accent-green) 100%);
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 8px 32px -8px color-mix(in srgb, var(--color-accent-green) 40%, transparent);
  animation: successPop 0.5s var(--ease-spring) forwards;
  position: relative;
}

.success-ring::after {
  content: '';
  position: absolute;
  inset: -4px;
  border-radius: 50%;
  border: 2px solid color-mix(in srgb, var(--color-accent-green) 30%, transparent);
  animation: successRipple 1.5s var(--ease-out-quart) infinite;
}

.success-ring::before {
  content: '';
  position: absolute;
  inset: -8px;
  border-radius: 50%;
  border: 1px solid color-mix(in srgb, var(--color-accent-green) 15%, transparent);
  animation: successRipple 1.5s var(--ease-out-quart) 0.3s infinite;
}

.success-check {
  color: var(--color-surface-elevated);
  stroke-dasharray: 30;
  stroke-dashoffset: 30;
  animation: drawCheck 0.4s var(--ease-out-quart) forwards 0.3s;
}

.success-content {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.success-title {
  font-size: 20px;
  font-weight: 600;
  color: var(--color-text-primary);
  margin: 0;
}

.success-desc {
  font-size: 14px;
  color: var(--color-text-tertiary);
  margin: 0;
  line-height: 1.6;
}

.success-desc strong {
  color: var(--color-accent-green);
  font-weight: 600;
}

.success-actions {
  display: flex;
  gap: 10px;
  width: 100%;
  margin-top: 8px;
}

.success-actions .btn-secondary,
.success-actions .btn-primary {
  flex: 1;
  height: 44px;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s var(--ease-out-quart);
  border: none;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  letter-spacing: 0.02em;
}

.success-actions .btn-secondary {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.success-actions .btn-secondary:hover {
  background: var(--color-border);
}

.success-actions .btn-primary {
  background: var(--color-brand);
  color: var(--color-surface-elevated);
}

.success-actions .btn-primary:hover {
  background: var(--color-brand-light);
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px color-mix(in srgb, var(--color-brand) 20%, transparent);
}

@keyframes successPop {
  from {
    transform: scale(0.5);
    opacity: 0;
  }
  to {
    transform: scale(1);
    opacity: 1;
  }
}

@keyframes successRipple {
  0% {
    transform: scale(1);
    opacity: 1;
  }
  100% {
    transform: scale(1.4);
    opacity: 0;
  }
}

@keyframes drawCheck {
  to {
    stroke-dashoffset: 0;
  }
}
</style>
