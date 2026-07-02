<template>
  <div class="app-container">
    <el-container>
      <el-aside width="220px" class="sidebar">
        <div class="logo">
          <h1 class="logo-title">题库管理</h1>
        </div>
        <el-menu
          :default-active="currentRoute"
          router
          class="sidebar-menu"
        >
          <el-menu-item index="/questions">
            <el-icon><Document /></el-icon>
            <span>题目管理</span>
          </el-menu-item>
          <el-menu-item index="/knowledges">
            <el-icon><Reading /></el-icon>
            <span>知识点管理</span>
          </el-menu-item>
          <el-menu-item index="/tags">
            <el-icon><CollectionTag /></el-icon>
            <span>标签管理</span>
          </el-menu-item>
        </el-menu>
      </el-aside>
      <el-container>
        <el-main class="main-content">
          <router-view />
        </el-main>
      </el-container>
    </el-container>
  </div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import { useRoute } from 'vue-router'
import { Document, Reading, CollectionTag } from '@element-plus/icons-vue'

const route = useRoute()
const currentRoute = computed(() => route.path)
</script>

<style scoped>
.app-container {
  height: 100vh;
}
.sidebar {
  background-color: #001529;
}
.logo {
  padding: 20px 16px;
  border-bottom: 1px solid #1f3a5a;
}
.logo-title {
  color: #fff;
  font-size: 16px;
  font-weight: 600;
  margin: 0;
}
.sidebar-menu {
  border-right: none;
  background-color: #001529;
}
.sidebar-menu :deep(.el-menu-item) {
  color: #b9c0ce;
}
.sidebar-menu :deep(.el-menu-item.is-active) {
  background-color: #1890ff;
  color: #fff;
}
.sidebar-menu :deep(.el-menu-item:hover) {
  background-color: #1f3a5a;
}
.main-content {
  background-color: #f5f7fa;
  padding: 20px;
}
</style>
