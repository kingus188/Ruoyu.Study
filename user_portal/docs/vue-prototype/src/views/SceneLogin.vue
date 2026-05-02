<template>
  <AppLayout active-tab="upload">
    <div class="tab-panel tab-panel-upload">
      <div class="upload-zone-wrapper">
        <div class="upload-zone">
          <div class="upload-content">
            <svg class="upload-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
              <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
              <polyline points="17 8 12 3 7 8"/>
              <line x1="12" y1="3" x2="12" y2="15"/>
            </svg>
            <div class="upload-text">
              点击上传或拍照
              <span class="upload-hint">最多 9 张</span>
            </div>
          </div>
        </div>
      </div>
    </div>

    <div class="dialog-overlay">
      <div class="dialog-backdrop"></div>
      <div class="dialog-container">
        <div class="login-dialog">
          <div class="dialog-header">
            <h3 class="dialog-title">登录</h3>
            <button class="dialog-close">
              <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="18" y1="6" x2="6" y2="18"/><line x1="6" y1="6" x2="18" y2="18"/></svg>
            </button>
          </div>
          <div class="dialog-body">
            <div class="form-group">
              <label class="form-label">手机号</label>
              <input class="form-input" type="tel" placeholder="请输入手机号" value="138****1234" />
            </div>
            <div class="form-group">
              <label class="form-label">验证码</label>
              <div class="code-input-row">
                <input class="form-input code-input" type="text" placeholder="请输入验证码" />
                <button class="code-btn">获取验证码</button>
              </div>
            </div>
            <button class="login-btn">登录</button>
            <div class="login-footer">
              登录即表示同意 <a href="#">用户协议</a> 和 <a href="#">隐私政策</a>
            </div>
          </div>
        </div>
      </div>
    </div>
  </AppLayout>
</template>

<script setup>
import AppLayout from '../components/AppLayout.vue'
</script>

<style scoped>
.tab-panel {
  display: flex;
  flex-direction: column;
  align-items: center;
  width: 100%;
  padding: 0 16px;
}

.tab-panel-upload {
  margin-top: 24px;
}

.upload-zone-wrapper {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  width: min(360px, 90vw);
}

.upload-zone {
  position: relative;
  width: min(320px, 85vw);
  height: min(420px, 65vh);
  border: 1px dashed #dddad6;
  border-radius: 20px;
  background: linear-gradient(145deg, #ffffff 0%, #fafaf9 60%, #f5f5f4 100%);
  cursor: pointer;
  overflow: hidden;
  user-select: none;
}

.upload-content {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 24px;
  padding: 32px;
}

.upload-icon {
  width: 56px;
  height: 56px;
  stroke: #a8a29e;
  stroke-linecap: round;
  stroke-linejoin: round;
}

.upload-text {
  text-align: center;
  color: #78716c;
  font-size: 14px;
  line-height: 1.8;
}

.upload-hint {
  display: block;
  font-size: 12px;
  color: #a8a29e;
  margin-top: 6px;
}

.dialog-overlay {
  position: absolute;
  inset: 0;
  z-index: 1000;
  display: flex;
  align-items: center;
  justify-content: center;
}

.dialog-backdrop {
  position: absolute;
  inset: 0;
  background: rgba(28, 25, 23, 0.4);
  backdrop-filter: blur(4px);
  -webkit-backdrop-filter: blur(4px);
}

.dialog-container {
  position: relative;
  z-index: 1;
  padding: 16px;
  width: 100%;
  display: flex;
  justify-content: center;
}

.login-dialog {
  width: 100%;
  max-width: 340px;
  background: #ffffff;
  border-radius: 20px;
  box-shadow: 0 25px 50px -12px rgba(0, 0, 0, 0.15);
  overflow: hidden;
}

.dialog-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 20px 24px 0;
}

.dialog-title {
  font-size: 18px;
  font-weight: 600;
  color: #1c1917;
  margin: 0;
}

.dialog-close {
  width: 32px;
  height: 32px;
  border: none;
  background: transparent;
  border-radius: 8px;
  cursor: pointer;
  color: #78716c;
  display: flex;
  align-items: center;
  justify-content: center;
  transition: all 0.2s;
  padding: 0;
}

.dialog-close:hover {
  background: #f5f5f4;
  color: #44403c;
}

.dialog-body {
  padding: 24px;
  display: flex;
  flex-direction: column;
  gap: 20px;
}

.form-group {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.form-label {
  font-size: 13px;
  font-weight: 500;
  color: #44403c;
}

.form-input {
  height: 44px;
  padding: 0 14px;
  border: 1px solid #e7e5e4;
  border-radius: 12px;
  font-size: 14px;
  color: #1c1917;
  background: #fafaf9;
  outline: none;
  transition: all 0.2s;
}

.form-input:focus {
  border-color: #a8a29e;
  background: #ffffff;
  box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.1);
}

.form-input::placeholder {
  color: #a8a29e;
}

.code-input-row {
  display: flex;
  gap: 10px;
}

.code-input {
  flex: 1;
}

.code-btn {
  white-space: nowrap;
  padding: 0 8px;
  height: 44px;
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 12px;
  font-size: 11px;
  color: #44403c;
  cursor: pointer;
  transition: all 0.2s;
  flex-shrink: 0;
}

.code-btn:hover {
  background: #f5f5f4;
}

.login-btn {
  height: 48px;
  background: #44403c;
  color: #ffffff;
  border: none;
  border-radius: 12px;
  font-size: 15px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  letter-spacing: 0.02em;
}

.login-btn:hover {
  background: #57534e;
  transform: translateY(-1px);
  box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2);
}

.login-footer {
  text-align: center;
  font-size: 12px;
  color: #a8a29e;
  line-height: 1.6;
}

.login-footer a {
  color: #78716c;
  text-decoration: underline;
}

@container device (min-width: 768px) {
  .tab-panel-upload {
    margin-top: 0;
  }
}
</style>
