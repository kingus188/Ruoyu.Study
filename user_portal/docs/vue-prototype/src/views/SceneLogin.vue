<template>
  <div class="app-container">
    <FloatingParticles />
    <div class="top-header-area">
      <BrandHeader />
      <div class="current-student-bar">
        <div class="student-bar-content">
          <div class="student-bar-info"><span class="student-bar-name">张小明</span></div>
          <div class="student-bar-action">
            <span>切换</span>
            <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5"><polyline points="9 18 15 12 9 6"/></svg>
          </div>
        </div>
      </div>
      <div class="page-tabs">
        <button class="tab-btn active">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/><polyline points="17 8 12 3 7 8"/><line x1="12" y1="3" x2="12" y2="15"/></svg>
          <span>上传</span>
        </button>
        <button class="tab-btn">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><line x1="8" y1="6" x2="21" y2="6"/><line x1="8" y1="12" x2="21" y2="12"/><line x1="8" y1="18" x2="21" y2="18"/><line x1="3" y1="6" x2="3.01" y2="6"/><line x1="3" y1="12" x2="3.01" y2="12"/><line x1="3" y1="18" x2="3.01" y2="18"/></svg>
          <span>错题本</span>
        </button>
      </div>
    </div>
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

    <Teleport to="body">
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
    </Teleport>
  </div>
</template>

<script setup>
import BrandHeader from '../components/BrandHeader.vue'
import FloatingParticles from '../components/FloatingParticles.vue'
</script>

<style scoped>
.app-container {
  display: flex; flex-direction: column; align-items: center; justify-content: flex-start;
  min-height: 100vh; min-height: 100dvh; position: relative;
  padding-top: max(24px, 4vh); padding-bottom: 40px; gap: 0;
  background-color: #fafaf9;
  background-image: radial-gradient(ellipse at 50% 50%, rgba(245, 243, 240, 0.5) 0%, transparent 70%);
}
.top-header-area { display: flex; flex-direction: column; align-items: center; width: 100%; }
.current-student-bar { margin-bottom: 12px; z-index: 10; padding: 0 16px; width: 100%; display: flex; justify-content: center; pointer-events: none; }
.student-bar-content { display: flex; align-items: center; gap: 10px; padding: 8px 16px; background: rgba(255,255,255,0.85); backdrop-filter: blur(12px); -webkit-backdrop-filter: blur(12px); border: 1px solid rgba(231,229,228,0.6); border-radius: 100px; box-shadow: 0 2px 12px rgba(68,64,60,0.06); pointer-events: auto; cursor: default; max-width: min(360px,85vw); }
.student-bar-info { display: flex; align-items: center; min-width: 0; }
.student-bar-name { font-size: 13px; font-weight: 600; color: #44403c; white-space: nowrap; }
.student-bar-action { display: flex; align-items: center; gap: 2px; margin-left: 4px; padding: 3px 10px; background: #f5f5f4; border-radius: 100px; font-size: 11px; color: #78716c; font-weight: 500; white-space: nowrap; }
.page-tabs { position: relative; display: flex; gap: 8px; padding: 4px; background: rgba(255,255,255,0.8); backdrop-filter: blur(12px); -webkit-backdrop-filter: blur(12px); border: 1px solid rgba(231,229,228,0.6); border-radius: 14px; box-shadow: 0 2px 12px rgba(68,64,60,0.04); z-index: 10; }
.tab-btn { display: flex; align-items: center; justify-content: center; gap: 6px; padding: 8px 0; width: 96px; border: none; background: transparent; border-radius: 10px; font-size: 13px; font-weight: 500; color: #78716c; cursor: pointer; transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1); white-space: nowrap; }
.tab-btn:hover { color: #57534e; background: rgba(245,245,244,0.6); }
.tab-btn.active { background: #44403c; color: #ffffff; box-shadow: 0 2px 8px rgba(68,64,60,0.15); }
.tab-btn svg { stroke-linecap: round; stroke-linejoin: round; }
.tab-panel { display: flex; flex-direction: column; align-items: center; width: 100%; padding: 0 16px; }
.tab-panel-upload { margin-top: 24px; }
.upload-zone-wrapper { display: flex; flex-direction: column; align-items: center; gap: 12px; width: min(360px, 90vw); }
.upload-zone { position: relative; width: min(320px, 85vw); height: min(420px, 65vh); border: 1px dashed #dddad6; border-radius: 20px; background: linear-gradient(145deg, #ffffff 0%, #fafaf9 60%, #f5f5f4 100%); cursor: pointer; overflow: hidden; user-select: none; }
.upload-content { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 24px; padding: 32px; }
.upload-icon { width: 56px; height: 56px; stroke: #a8a29e; stroke-linecap: round; stroke-linejoin: round; }
.upload-text { text-align: center; color: #78716c; font-size: 14px; line-height: 1.8; }
.upload-hint { display: block; font-size: 12px; color: #a8a29e; margin-top: 6px; }

.dialog-overlay { position: fixed; inset: 0; z-index: 1000; display: flex; align-items: center; justify-content: center; }
.dialog-backdrop { position: absolute; inset: 0; background: rgba(28, 25, 23, 0.4); backdrop-filter: blur(4px); -webkit-backdrop-filter: blur(4px); }
.dialog-container { position: relative; z-index: 1; padding: 16px; width: 100%; display: flex; justify-content: center; }
.login-dialog {
  width: min(380px, 90vw); background: #ffffff;
  border-radius: 20px; box-shadow: 0 25px 50px -12px rgba(0, 0, 0, 0.15);
  overflow: hidden;
}
.dialog-header { display: flex; align-items: center; justify-content: space-between; padding: 20px 24px 0; }
.dialog-title { font-size: 18px; font-weight: 600; color: #1c1917; margin: 0; }
.dialog-close { width: 32px; height: 32px; border: none; background: transparent; border-radius: 8px; cursor: pointer; color: #78716c; display: flex; align-items: center; justify-content: center; transition: all 0.2s; padding: 0; }
.dialog-close:hover { background: #f5f5f4; color: #44403c; }
.dialog-body { padding: 24px; display: flex; flex-direction: column; gap: 20px; }
.form-group { display: flex; flex-direction: column; gap: 8px; }
.form-label { font-size: 13px; font-weight: 500; color: #44403c; }
.form-input { height: 44px; padding: 0 14px; border: 1px solid #e7e5e4; border-radius: 12px; font-size: 14px; color: #1c1917; background: #fafaf9; outline: none; transition: all 0.2s; }
.form-input:focus { border-color: #a8a29e; background: #ffffff; box-shadow: 0 0 0 3px rgba(168, 162, 158, 0.1); }
.form-input::placeholder { color: #a8a29e; }
.code-input-row { display: flex; gap: 10px; }
.code-input { flex: 1; }
.code-btn { white-space: nowrap; padding: 0 16px; height: 44px; border: 1px solid #e7e5e4; background: #ffffff; border-radius: 12px; font-size: 13px; color: #44403c; cursor: pointer; transition: all 0.2s; }
.code-btn:hover { background: #f5f5f4; }
.login-btn { height: 48px; background: #44403c; color: #ffffff; border: none; border-radius: 12px; font-size: 15px; font-weight: 500; cursor: pointer; transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1); letter-spacing: 0.02em; }
.login-btn:hover { background: #57534e; transform: translateY(-1px); box-shadow: 0 8px 20px -5px rgba(68, 64, 60, 0.2); }
.login-footer { text-align: center; font-size: 12px; color: #a8a29e; line-height: 1.6; }
.login-footer a { color: #78716c; text-decoration: underline; }

@container device (min-width: 768px) {
  .app-container { justify-content: center; padding-top: 0; padding-bottom: 0; gap: 8px; }
  .tab-panel-upload { margin-top: 0; }
  .student-bar-content { padding: 10px 20px; gap: 12px; }
  .student-bar-name { font-size: 14px; }
  .student-bar-action { font-size: 12px; padding: 4px 12px; }
}
</style>
