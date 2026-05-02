<template>
  <div class="prototype-wrapper">
    <div class="device-switcher">
      <button
        class="device-btn"
        :class="{ active: deviceMode === 'mobile' }"
        @click="deviceMode = 'mobile'"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <rect x="5" y="2" width="14" height="20" rx="2" ry="2"/>
          <line x1="12" y1="18" x2="12.01" y2="18"/>
        </svg>
        手机
      </button>
      <button
        class="device-btn"
        :class="{ active: deviceMode === 'desktop' }"
        @click="deviceMode = 'desktop'"
      >
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <rect x="2" y="3" width="20" height="14" rx="2" ry="2"/>
          <line x1="8" y1="21" x2="16" y2="21"/>
          <line x1="12" y1="17" x2="12" y2="21"/>
        </svg>
        PC
      </button>
      <span class="device-label">点击切换预览设备</span>
    </div>

    <div class="scene-nav">
      <button
        v-for="scene in scenes"
        :key="scene.id"
        class="scene-btn"
        :class="{ active: currentScene === scene.id }"
        @click="currentScene = scene.id"
      >
        {{ scene.name }}
      </button>
    </div>

    <div class="preview-area">
      <div class="device-frame" :class="deviceMode">
        <div class="device-content">
          <SceneUploadEmpty v-if="currentScene === 'upload-empty'" />
          <SceneUploadPreview v-else-if="currentScene === 'upload-preview'" />
          <SceneUploadSuccess v-else-if="currentScene === 'upload-success'" />
          <SceneMistakeList v-else-if="currentScene === 'mistake-list'" />
          <SceneMistakeEmpty v-else-if="currentScene === 'mistake-empty'" />
          <SceneLogin v-else-if="currentScene === 'login'" />
          <SceneDetail v-else-if="currentScene === 'detail'" />
          <SceneStudentSelector v-else-if="currentScene === 'student-selector'" />
          <SceneImagePreview v-else-if="currentScene === 'image-preview'" />
          <SceneDeleteConfirm v-else-if="currentScene === 'delete-confirm'" />
        </div>
      </div>
    </div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import SceneUploadEmpty from './views/SceneUploadEmpty.vue'
import SceneUploadPreview from './views/SceneUploadPreview.vue'
import SceneUploadSuccess from './views/SceneUploadSuccess.vue'
import SceneMistakeList from './views/SceneMistakeList.vue'
import SceneMistakeEmpty from './views/SceneMistakeEmpty.vue'
import SceneLogin from './views/SceneLogin.vue'
import SceneDetail from './views/SceneDetail.vue'
import SceneStudentSelector from './views/SceneStudentSelector.vue'
import SceneImagePreview from './views/SceneImagePreview.vue'
import SceneDeleteConfirm from './views/SceneDeleteConfirm.vue'

const deviceMode = ref('mobile')
const currentScene = ref('upload-empty')

const scenes = [
  { id: 'upload-empty', name: '上传-空状态' },
  { id: 'upload-preview', name: '上传-预览' },
  { id: 'upload-success', name: '上传-成功' },
  { id: 'mistake-list', name: '错题本-列表' },
  { id: 'mistake-empty', name: '错题本-空状态' },
  { id: 'login', name: '登录弹窗' },
  { id: 'detail', name: '错题详情' },
  { id: 'student-selector', name: '学生选择器' },
  { id: 'image-preview', name: '图片预览' },
  { id: 'delete-confirm', name: '删除确认' },
]
</script>

<style>
* { margin: 0; padding: 0; box-sizing: border-box; -webkit-tap-highlight-color: transparent; }

html, body {
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', 'PingFang SC', 'Microsoft YaHei', 'Helvetica Neue', Arial, 'Noto Sans SC', sans-serif;
  background: #e7e5e4;
  height: 100vh;
  overflow: hidden;
}

.prototype-wrapper {
  display: flex;
  flex-direction: column;
  height: 100vh;
}

.device-switcher {
  flex-shrink: 0;
  height: 48px;
  background: #292524;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  padding: 0 16px;
}
.device-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 6px 14px;
  border: 1px solid #57534e;
  background: transparent;
  border-radius: 8px;
  color: #a8a29e;
  font-size: 13px;
  cursor: pointer;
  transition: all 0.2s;
}
.device-btn:hover { border-color: #78716c; color: #d6d3d1; }
.device-btn.active { background: #44403c; border-color: #44403c; color: #ffffff; }
.device-label { font-size: 12px; color: #78716c; margin-left: 8px; }

.scene-nav {
  flex-shrink: 0;
  display: flex;
  gap: 6px;
  padding: 10px 16px;
  background: #fafaf9;
  border-bottom: 1px solid #e7e5e4;
  overflow-x: auto;
  scrollbar-width: none;
}
.scene-nav::-webkit-scrollbar { display: none; }
.scene-btn {
  padding: 6px 12px;
  border: 1px solid #e7e5e4;
  background: #ffffff;
  border-radius: 8px;
  font-size: 12px;
  color: #57534e;
  cursor: pointer;
  white-space: nowrap;
  transition: all 0.2s;
  flex-shrink: 0;
}
.scene-btn:hover { border-color: #d6d3d1; }
.scene-btn.active { background: #44403c; border-color: #44403c; color: #ffffff; }

.preview-area {
  flex: 1;
  display: flex;
  align-items: flex-start;
  justify-content: center;
  padding: 24px;
  overflow: auto;
}

.device-frame {
  background: #fafaf9;
  position: relative;
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
  overflow: hidden;
}

.device-frame.mobile {
  width: 375px;
  height: 812px;
  border-radius: 40px;
  border: 12px solid #1c1917;
  box-shadow: 0 25px 50px -12px rgba(0, 0, 0, 0.25);
}
.device-frame.mobile::before {
  content: '';
  position: absolute;
  top: 0; left: 50%; transform: translateX(-50%);
  width: 150px; height: 28px;
  background: #1c1917;
  border-radius: 0 0 20px 20px;
  z-index: 10;
}

.device-frame.desktop {
  width: 100%;
  height: 100%;
  border-radius: 0;
  border: none;
  box-shadow: none;
  max-width: 1280px;
}
.device-frame.desktop::before { display: none; }

.device-content {
  width: 100%; height: 100%;
  overflow-y: auto;
  overflow-x: hidden;
  position: relative;
  container-type: inline-size;
  container-name: device;
}
.device-frame.mobile .device-content {
  border-radius: 28px;
}
.device-frame.mobile .device-content::-webkit-scrollbar { width: 0; }
</style>
