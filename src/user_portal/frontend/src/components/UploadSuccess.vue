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
        已提交 <strong>{{ successCount }}</strong> 张图片，正在处理中，稍后请在我的页面查看结果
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
        查看我的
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
  background: linear-gradient(135deg, #86efac 0%, #22c55e 100%);
  display: flex;
  align-items: center;
  justify-content: center;
  box-shadow: 0 8px 32px -8px rgba(34, 197, 94, 0.4);
  animation: successPop 0.5s cubic-bezier(0.34, 1.56, 0.64, 1) forwards;
  position: relative;
}

.success-ring::after {
  content: '';
  position: absolute;
  inset: -4px;
  border-radius: 50%;
  border: 2px solid rgba(34, 197, 94, 0.3);
  animation: successRipple 1.5s ease-out infinite;
}

.success-ring::before {
  content: '';
  position: absolute;
  inset: -8px;
  border-radius: 50%;
  border: 1px solid rgba(34, 197, 94, 0.15);
  animation: successRipple 1.5s ease-out 0.3s infinite;
}

.success-check {
  color: #ffffff;
  stroke-dasharray: 30;
  stroke-dashoffset: 30;
  animation: drawCheck 0.4s ease forwards 0.3s;
}

.success-content {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.success-title {
  font-size: 20px;
  font-weight: 600;
  color: #1c1917;
  margin: 0;
}

.success-desc {
  font-size: 14px;
  color: #78716c;
  margin: 0;
  line-height: 1.6;
}

.success-desc strong {
  color: #22c55e;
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
  border-radius: 12px;
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  border: none;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  letter-spacing: 0.02em;
}

.success-actions .btn-secondary {
  background: #f5f5f4;
  color: #57534e;
  border: 1px solid #e7e5e4;
}

.success-actions .btn-secondary:hover {
  background: #e7e5e4;
}

.success-actions .btn-primary {
  background: #44403c;
  color: #ffffff;
}

.success-actions .btn-primary:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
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
