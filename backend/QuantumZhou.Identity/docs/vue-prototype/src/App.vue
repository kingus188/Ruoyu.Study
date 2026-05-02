<template>
  <div class="prototype-wrapper">
    <div class="scene-toolbar">
      <div class="toolbar-left">
        <div class="toolbar-logo">QZ</div>
        <span class="toolbar-title">Identity Admin 界面原型</span>
      </div>
      <div class="toolbar-right">
        <span class="toolbar-hint">点击切换场景预览</span>
      </div>
    </div>

    <div class="scene-nav">
      <button
        v-for="scene in scenes"
        :key="scene.id"
        class="scene-btn"
        :class="{ active: currentScene === scene.id }"
        @click="currentScene = scene.id"
      >
        <span class="scene-btn-icon">{{ scene.icon }}</span>
        {{ scene.name }}
      </button>
    </div>

    <div class="preview-area">
      <div class="preview-frame">
        <SceneLogin v-if="currentScene === 'login'" />
        <SceneDashboard v-else-if="currentScene === 'dashboard'" />
        <SceneApps v-else-if="currentScene === 'apps'" />
        <SceneCallbacks v-else-if="currentScene === 'callbacks'" />
        <SceneTokens v-else-if="currentScene === 'tokens'" />
        <SceneDialogs v-else-if="currentScene === 'dialogs'" />
      </div>
    </div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import SceneLogin from './views/SceneLogin.vue'
import SceneDashboard from './views/SceneDashboard.vue'
import SceneApps from './views/SceneApps.vue'
import SceneCallbacks from './views/SceneCallbacks.vue'
import SceneTokens from './views/SceneTokens.vue'
import SceneDialogs from './views/SceneDialogs.vue'

const currentScene = ref('dashboard')

const scenes = [
  { id: 'login', name: '登录页面', icon: '🔐' },
  { id: 'dashboard', name: '用户管理', icon: '👤' },
  { id: 'apps', name: '应用注册', icon: '🧩' },
  { id: 'callbacks', name: '回调管理', icon: '🔗' },
  { id: 'tokens', name: '令牌管理', icon: '🗝️' },
  { id: 'dialogs', name: '弹窗合集', icon: '💬' },
]
</script>

<style scoped>
.prototype-wrapper {
  display: flex;
  flex-direction: column;
  height: 100vh;
  overflow: hidden;
}

.scene-toolbar {
  flex-shrink: 0;
  height: 44px;
  background: #1e1b4b;
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 0 16px;
}

.toolbar-left {
  display: flex;
  align-items: center;
  gap: 10px;
}

.toolbar-logo {
  width: 24px;
  height: 24px;
  background: var(--primary-color);
  border-radius: 5px;
  display: flex;
  align-items: center;
  justify-content: center;
  color: white;
  font-weight: 700;
  font-size: 10px;
}

.toolbar-title {
  font-size: 13px;
  font-weight: 600;
  color: #e0e7ff;
}

.toolbar-hint {
  font-size: 12px;
  color: #818cf8;
}

.scene-nav {
  flex-shrink: 0;
  display: flex;
  gap: 6px;
  padding: 8px 16px;
  background: #fafaf9;
  border-bottom: 1px solid #e7e5e4;
  overflow-x: auto;
  scrollbar-width: none;
}

.scene-nav::-webkit-scrollbar { display: none; }

.scene-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 6px 14px;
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

.scene-btn:hover {
  border-color: #c7d2fe;
  color: #4f46e5;
}

.scene-btn.active {
  background: #4f46e5;
  border-color: #4f46e5;
  color: #ffffff;
}

.scene-btn-icon {
  font-size: 14px;
}

.preview-area {
  flex: 1;
  overflow: auto;
  background: #e7e5e4;
}

.preview-frame {
  width: 100%;
  min-height: 100%;
  background: var(--bg-color);
}
</style>
