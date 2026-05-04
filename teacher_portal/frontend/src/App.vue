<template>
  <div class="app-container">
    <div class="top-header-area">
      <BrandHeader />
    </div>

    <div v-if="isLoggedIn" class="teacher-content">
      <div class="welcome-card">
        <div class="welcome-icon">
          <svg width="32" height="32" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
            <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
            <circle cx="12" cy="7" r="4"/>
          </svg>
        </div>
        <div class="welcome-text">
          <h2 class="welcome-title">{{ greetingText }}，{{ userInfo?.username || '老师' }}</h2>
          <p class="welcome-subtitle">教师端功能开发中，敬请期待</p>
        </div>
      </div>

      <button class="logout-btn" @click="logout">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/>
          <polyline points="16 17 21 12 16 7"/>
          <line x1="21" y1="12" x2="9" y2="12"/>
        </svg>
        <span>退出登录</span>
      </button>
    </div>

    <div v-else class="login-prompt">
      <div class="prompt-icon">
        <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.2">
          <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2"/>
          <circle cx="12" cy="7" r="4"/>
        </svg>
      </div>
      <h2 class="prompt-title">教师登录</h2>
      <p class="prompt-desc">请登录以访问教师功能</p>
      <button class="login-prompt-btn" @click="showLogin()">
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <rect x="3" y="11" width="18" height="11" rx="2" ry="2"/>
          <path d="M7 11V7a5 5 0 0 1 10 0v4"/>
        </svg>
        <span>登录</span>
      </button>
    </div>

    <LoginDialog />
  </div>
</template>

<script setup>
import { computed } from 'vue'
import BrandHeader from './components/BrandHeader.vue'
import LoginDialog from './components/LoginDialog.vue'
import { useAuth } from './composables/useAuth'

const { isLoggedIn, userInfo, showLogin, logout, restoreSession } = useAuth()

restoreSession()

const greetingText = computed(() => {
  const hour = new Date().getHours()
  if (hour < 6) return '夜深了'
  if (hour < 12) return '早上好'
  if (hour < 14) return '中午好'
  if (hour < 18) return '下午好'
  return '晚上好'
})
</script>

<style>
@import './styles/global.css';
</style>

<style scoped>
.top-header-area {
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
}

.teacher-content {
  width: 100%;
  max-width: 420px;
  padding: 0 16px;
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.welcome-card {
  background: #ffffff;
  border: 1px solid rgba(231, 229, 228, 0.6);
  border-radius: 16px;
  padding: 24px;
  display: flex;
  align-items: center;
  gap: 16px;
  box-shadow: 0 2px 12px rgba(68, 64, 60, 0.04);
}

.welcome-icon {
  width: 56px;
  height: 56px;
  border-radius: 14px;
  background: #f5f5f4;
  display: flex;
  align-items: center;
  justify-content: center;
  color: #57534e;
  flex-shrink: 0;
}

.welcome-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 17px;
  color: #44403c;
  font-weight: 600;
  margin-bottom: 4px;
}

.welcome-subtitle {
  font-size: 13px;
  color: #a8a29e;
}

.logout-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  width: 100%;
  height: 44px;
  background: #ffffff;
  border: 1px solid #e7e5e4;
  border-radius: 12px;
  font-size: 14px;
  color: #78716c;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.logout-btn:hover {
  background: #fafaf9;
  border-color: #d6d3d1;
  color: #57534e;
}

.login-prompt {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  padding: 48px 24px;
  text-align: center;
}

.prompt-icon {
  color: #a8a29e;
  margin-bottom: 8px;
}

.prompt-title {
  font-family: 'Noto Serif SC', 'Songti SC', 'STSong', 'SimSun', serif;
  font-size: 20px;
  color: #44403c;
  font-weight: 600;
}

.prompt-desc {
  font-size: 13px;
  color: #a8a29e;
  margin-bottom: 8px;
}

.login-prompt-btn {
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  height: 48px;
  padding: 0 32px;
  background: #44403c;
  color: #ffffff;
  border: none;
  border-radius: 12px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: 0.05em;
}

.login-prompt-btn:hover {
  background: #57534e;
  transform: translateY(-2px);
  box-shadow: 0 10px 24px -5px rgba(68, 64, 60, 0.2);
}

.login-prompt-btn:active {
  transform: translateY(0);
}
</style>
