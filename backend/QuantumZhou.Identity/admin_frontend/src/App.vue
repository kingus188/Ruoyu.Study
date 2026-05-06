<script setup lang="ts">
import axios from 'axios'
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  createAdminApiClient,
  getErrorMessage,
  type AdminApp,
  type AdminSession,
  type AdminUser,
} from './services/adminApi'

const appTitle = ref((window as any).__APP_TITLE__ || 'Identity Admin')
const activeTab = ref('users')
const loadingUsers = ref(false)
const loadingApps = ref(false)
const creatingUser = ref(false)
const creatingPhoneUser = ref(false)
const creatingApp = ref(false)
const savingCallback = ref(false)
const revokingToken = ref(false)
const users = ref<AdminUser[]>([])
const apps = ref<AdminApp[]>([])
const userTotal = ref(0)
const page = ref(1)
const pageSize = ref(20)
const latestCreatedAppSecret = ref('')
const showSecretDialog = ref(false)
const secretDialogTitle = ref('')
const resettingSecret = ref(false)
const deletingApp = ref(false)
const isAuthenticated = ref(false)
const checkingSession = ref(true)
const loggingIn = ref(false)
const sidebarOpen = ref(false)
const session = ref<AdminSession | null>(null)
const lastRefreshTime = ref('')

const showCreateUserDialog = ref(false)
const showCreatePhoneUserDialog = ref(false)
const showCreateAppDialog = ref(false)

const client = createAdminApiClient()

const loginForm = reactive({
  username: '',
  password: '',
  rememberMe: true,
})

const navItems = [
  {
    key: 'users',
    label: 'User Management',
    icon: 'M12 12c2.21 0 4-1.79 4-4s-1.79-4-4-4-4 1.79-4 4 1.79 4 4 4zm0 2c-2.67 0-8 1.34-8 4v2h16v-2c0-2.66-5.33-4-8-4z',
  },
  {
    key: 'apps',
    label: 'App Registration',
    icon: 'M19 3H5c-1.1 0-2 .9-2 2v14c0 1.1.9 2 2 2h14c1.1 0 2-.9 2-2V5c0-1.1-.9-2-2-2zm-5 14H7v-2h7v2zm3-4H7v-2h10v2zm0-4H7V7h10v2z',
  },
  {
    key: 'callbacks',
    label: 'Callback Management',
    icon: 'M3.9 12c0-1.71 1.39-3.1 3.1-3.1h4V7H7c-2.76 0-5 2.24-5 5s2.24 5 5 5h4v-1.9H7c-1.71 0-3.1-1.39-3.1-3.1zM8 13h8v-2H8v2zm9-6h-4v1.9h4c1.71 0 3.1 1.39 3.1 3.1s-1.39 3.1-3.1 3.1h-4V17h4c2.76 0 5-2.24 5-5s-2.24-5-5-5z',
  },
  {
    key: 'tokens',
    label: 'Token Management',
    icon: 'M12.65 10C11.83 7.67 9.61 6 7 6c-3.31 0-6 2.69-6 6s2.69 6 6 6c2.61 0 4.83-1.67 5.65-4H17v4h4v-4h2v-4H12.65zM7 14c-1.1 0-2-.9-2-2s.9-2 2-2 2 .9 2 2-.9 2-2 2z',
  },
]

const currentNavLabel = computed(() => navItems.find((n) => n.key === activeTab.value)?.label ?? '')
const activeUsersCount = computed(() => users.value.filter((u) => u.isActive).length)
const activeAppsCount = computed(() => apps.value.filter((a) => a.isActive).length)
const showWhitelistWarning = computed(() => session.value?.adminUsernamesConfigured === false)

const userFilters = reactive({
  username: '',
  phone: '',
})

const createUserForm = reactive({
  username: '',
  password: '',
  remark: '',
})

const createPhoneUserForm = reactive({
  phone: '',
  remark: '',
})

const createAppForm = reactive({
  appName: '',
  callbackUrl: '',
  ttlSeconds: 3600,
  neverExpire: false,
})

const callbackForm = reactive({
  appId: '',
  callbackUrl: '',
  ttlSeconds: 3600,
  neverExpire: false,
  isActive: true,
})

const tokenForm = reactive({
  refreshToken: '',
})

const selectedApp = computed(() => apps.value.find((item) => item.appId === callbackForm.appId) ?? null)

function updateRefreshTime() {
  lastRefreshTime.value = new Date().toLocaleTimeString()
}

function resetAdminState() {
  isAuthenticated.value = false
  session.value = null
  users.value = []
  apps.value = []
  userTotal.value = 0
  page.value = 1
  activeTab.value = 'users'
  callbackForm.appId = ''
  callbackForm.callbackUrl = ''
  callbackForm.ttlSeconds = 3600
  callbackForm.neverExpire = false
  callbackForm.isActive = true
  tokenForm.refreshToken = ''
  sidebarOpen.value = false
}

function resetCreateUserForm() {
  createUserForm.username = ''
  createUserForm.password = ''
  createUserForm.remark = ''
}

function resetCreatePhoneUserForm() {
  createPhoneUserForm.phone = ''
  createPhoneUserForm.remark = ''
}

function resetCreateAppForm() {
  createAppForm.appName = ''
  createAppForm.callbackUrl = ''
  createAppForm.ttlSeconds = 3600
  createAppForm.neverExpire = false
}

function openCreateUserDialog() {
  resetCreateUserForm()
  showCreateUserDialog.value = true
}

function openCreatePhoneUserDialog() {
  resetCreatePhoneUserForm()
  showCreatePhoneUserDialog.value = true
}

function openCreateAppDialog() {
  resetCreateAppForm()
  showCreateAppDialog.value = true
}

function isUnauthorized(error: unknown) {
  return axios.isAxiosError(error) && error.response?.status === 401
}

function handleApiError(prefix: string, error: unknown) {
  if (isUnauthorized(error)) {
    resetAdminState()
    ElMessage.error('登录状态已失效，请重新登录。')
    return
  }

  ElMessage.error(`${prefix}: ${getErrorMessage(error)}`)
}

async function restoreSession() {
  checkingSession.value = true
  try {
    session.value = await client.getCurrentSession()
    isAuthenticated.value = true
    await Promise.all([loadUsers(), loadApps()])
  } catch (error) {
    if (!isUnauthorized(error)) {
      ElMessage.error(`会话检查失败: ${getErrorMessage(error)}`)
    }
    resetAdminState()
  } finally {
    checkingSession.value = false
  }
}

async function handleLogin() {
  if (!loginForm.username || !loginForm.password) {
    ElMessage.warning('请输入用户名和密码')
    return
  }

  loggingIn.value = true
  try {
    await client.login({
      username: loginForm.username,
      password: loginForm.password,
      rememberMe: loginForm.rememberMe,
    })
    session.value = await client.getCurrentSession()
    isAuthenticated.value = true
    loginForm.username = ''
    loginForm.password = ''
    ElMessage.success('登录成功')
    await Promise.all([loadUsers(), loadApps()])
  } catch (error) {
    ElMessage.error(`登录失败: ${getErrorMessage(error)}`)
  } finally {
    loggingIn.value = false
  }
}

async function handleLogout() {
  try {
    await client.logout()
    ElMessage.success('已退出登录')
  } catch {
    // ignore
  }
  resetAdminState()
}

async function loadUsers() {
  loadingUsers.value = true
  try {
    const result = await client.getUsers({
      username: userFilters.username || undefined,
      phone: userFilters.phone || undefined,
      page: page.value,
      pageSize: pageSize.value,
    })
    users.value = result.items
    userTotal.value = result.total
    updateRefreshTime()
  } catch (error) {
    handleApiError('加载用户列表失败', error)
  } finally {
    loadingUsers.value = false
  }
}

async function loadApps() {
  loadingApps.value = true
  try {
    apps.value = await client.getApps()
    updateRefreshTime()
  } catch (error) {
    handleApiError('加载应用列表失败', error)
  } finally {
    loadingApps.value = false
  }
}

async function handleCreateUser() {
  if (!createUserForm.username || !createUserForm.password) {
    ElMessage.warning('请输入用户名和密码')
    return
  }

  creatingUser.value = true
  try {
    await client.createUser({
      username: createUserForm.username,
      password: createUserForm.password,
      remark: createUserForm.remark || undefined,
    })
    ElMessage.success('用户创建成功')
    showCreateUserDialog.value = false
    resetCreateUserForm()
    await loadUsers()
  } catch (error) {
    handleApiError('创建用户失败', error)
  } finally {
    creatingUser.value = false
  }
}

async function handleCreatePhoneUser() {
  if (!createPhoneUserForm.phone) {
    ElMessage.warning('请输入手机号')
    return
  }

  creatingPhoneUser.value = true
  try {
    await client.createPhoneUser({
      phone: createPhoneUserForm.phone,
      remark: createPhoneUserForm.remark || undefined,
    })
    ElMessage.success('手机账号创建成功')
    showCreatePhoneUserDialog.value = false
    resetCreatePhoneUserForm()
    await loadUsers()
  } catch (error) {
    handleApiError('创建手机账号失败', error)
  } finally {
    creatingPhoneUser.value = false
  }
}

async function handleToggleUserStatus(user: AdminUser) {
  const action = user.isActive ? '禁用' : '启用'
  try {
    await ElMessageBox.confirm(
      `确定要${action}用户 "${user.username}" 吗？`,
      'Confirm Action',
      { confirmButtonText: '确认', cancelButtonText: '取消', type: 'warning' }
    )
  } catch {
    return
  }

  try {
    await client.updateUserStatus(user.userId, !user.isActive)
    ElMessage.success(`用户已${action}`)
    await loadUsers()
  } catch (error) {
    handleApiError(`${action}用户失败`, error)
  }
}

async function handleUpdateRemark(user: AdminUser) {
  try {
    const { value } = await ElMessageBox.prompt(
      'Enter new remark',
      'Update Remark',
      {
        confirmButtonText: 'Save',
        cancelButtonText: 'Cancel',
        inputValue: user.remark || '',
        inputValidator: (val) => val.length <= 200 || 'Remark must be less than 200 characters',
      }
    )
    await client.updateUserRemark(user.userId, value)
    ElMessage.success('备注更新成功')
    await loadUsers()
  } catch (e: any) {
    if (e !== 'cancel') handleApiError('更新备注失败', e)
  }
}

async function handleCreateApp() {
  if (!createAppForm.appName) {
    ElMessage.warning('请输入应用名称')
    return
  }

  creatingApp.value = true
  try {
    const result = await client.createApp({
      appName: createAppForm.appName,
      callbackUrl: createAppForm.callbackUrl || undefined,
      ttlSeconds: createAppForm.neverExpire ? -1 : createAppForm.ttlSeconds,
    })
    ElMessage.success('应用创建成功')
    showCreateAppDialog.value = false
    resetCreateAppForm()
    latestCreatedAppSecret.value = result.appSecret
    secretDialogTitle.value = 'App Created Successfully'
    showSecretDialog.value = true
    await loadApps()
  } catch (error) {
    handleApiError('创建应用失败', error)
  } finally {
    creatingApp.value = false
  }
}

async function handleResetSecret(app: AdminApp) {
  try {
    await ElMessageBox.confirm(
      `确定要重置应用 "${app.appName}" (${app.appId}) 的 Secret 吗？当前 Secret 将立即失效。`,
      'Reset AppSecret',
      { confirmButtonText: 'Reset', cancelButtonText: 'Cancel', type: 'warning' }
    )
  } catch {
    return
  }

  resettingSecret.value = true
  try {
    const result = await client.resetAppSecret(app.appId)
    latestCreatedAppSecret.value = result.appSecret
    secretDialogTitle.value = 'AppSecret Reset Successfully'
    showSecretDialog.value = true
    ElMessage.success('Secret 重置成功')
    await loadApps()
  } catch (error) {
    handleApiError('重置 Secret 失败', error)
  } finally {
    resettingSecret.value = false
  }
}

async function handleDeleteApp(app: AdminApp) {
  try {
    await ElMessageBox.confirm(
      `确定要删除应用 "${app.appName}" (${app.appId}) 吗？此操作不可撤销。`,
      'Delete App',
      { confirmButtonText: 'Delete', cancelButtonText: 'Cancel', type: 'warning' }
    )
  } catch {
    return
  }

  deletingApp.value = true
  try {
    await client.deleteApp(app.appId)
    ElMessage.success('应用已删除')
    await loadApps()
  } catch (error) {
    handleApiError('删除应用失败', error)
  } finally {
    deletingApp.value = false
  }
}

function fillCallbackForm(app: AdminApp) {
  callbackForm.appId = app.appId
  callbackForm.callbackUrl = app.callbackUrl || ''
  if (!app.callbackExpiresAt) {
    callbackForm.neverExpire = !!app.callbackUrl
    callbackForm.ttlSeconds = 3600
  } else {
    callbackForm.neverExpire = false
    callbackForm.ttlSeconds = Math.max(1, Math.floor(app.callbackExpiresAt - Date.now() / 1000))
  }
  callbackForm.isActive = app.isActive
  activeTab.value = 'callbacks'
}

function onAppSelected() {
  if (!callbackForm.appId) return
  const app = apps.value.find(a => a.appId === callbackForm.appId)
  if (app) {
    fillCallbackForm(app)
  }
}

async function handleSaveCallback() {
  if (!callbackForm.appId) {
    ElMessage.warning('请选择一个应用')
    return
  }

  savingCallback.value = true
  try {
    await client.updateCallback(callbackForm.appId, {
      callbackUrl: callbackForm.callbackUrl || undefined,
      ttlSeconds: callbackForm.neverExpire ? -1 : callbackForm.ttlSeconds,
      isActive: callbackForm.isActive,
    })
    ElMessage.success('回调配置保存成功')
    await loadApps()
  } catch (error) {
    handleApiError('保存回调配置失败', error)
  } finally {
    savingCallback.value = false
  }
}

async function handleRevokeToken() {
  if (!tokenForm.refreshToken) {
    ElMessage.warning('请输入要吊销的 Refresh Token')
    return
  }

  revokingToken.value = true
  try {
    await client.revokeRefreshToken(tokenForm.refreshToken)
    ElMessage.success('Token 吊销成功')
    tokenForm.refreshToken = ''
  } catch (error) {
    handleApiError('吊销 Token 失败', error)
  } finally {
    revokingToken.value = false
  }
}

function handlePageChange(newPage: number) {
  page.value = newPage
  loadUsers()
}

function refreshAll() {
  Promise.all([loadUsers(), loadApps()])
}

function formatDate(dateVal: string | number | null | undefined): string {
  if (!dateVal && dateVal !== 0) return '-'
  try {
    let ts: number
    if (typeof dateVal === 'number') {
      ts = dateVal
    } else {
      const parsed = Number(dateVal)
      ts = isNaN(parsed) ? new Date(dateVal).getTime() / 1000 : parsed
    }
    if (ts < 10000000000) ts *= 1000
    const d = new Date(ts)
    return `${d.getFullYear()}/${d.getMonth() + 1}/${d.getDate()} ${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`
  } catch {
    return String(dateVal)
  }
}

function copySecret(secret: string) {
  if (navigator.clipboard && window.isSecureContext) {
    navigator.clipboard.writeText(secret).then(() => {
      ElMessage.success('已复制到剪贴板')
    }).catch(() => {
      fallbackCopy(secret)
    })
  } else {
    fallbackCopy(secret)
  }
}

function fallbackCopy(text: string) {
  const textarea = document.createElement('textarea')
  textarea.value = text
  textarea.style.position = 'fixed'
  textarea.style.opacity = '0'
  document.body.appendChild(textarea)
  textarea.select()
  try {
    document.execCommand('copy')
    ElMessage.success('已复制到剪贴板')
  } catch {
    ElMessage.error('复制失败，请手动选择文本复制')
  } finally {
    document.body.removeChild(textarea)
  }
}

function getInitials(name: string): string {
  return name ? name.substring(0, 2).toUpperCase() : 'A'
}

onMounted(() => {
  restoreSession()
})
</script>

<template>
  <div v-if="checkingSession" class="auth-page">
    <div class="auth-card">
      <div class="auth-card-header">
        <div class="sidebar-logo" style="width:36px;height:36px;font-size:14px">QZ</div>
        {{ appTitle }}
      </div>
      <div class="auth-card-body">
        <div class="auth-loading">
          <svg class="spinner" viewBox="0 0 50 50" style="width:32px;height:32px;margin-bottom:12px">
            <circle cx="25" cy="25" r="20" fill="none" stroke="var(--primary-color)" stroke-width="4" stroke-linecap="round" stroke-dasharray="80" stroke-dashoffset="60">
              <animateTransform attributeName="transform" type="rotate" from="0 25 25" to="360 25 25" dur="1s" repeatCount="indefinite" />
            </circle>
          </svg>
          <div>Verifying login status, please wait...</div>
        </div>
      </div>
    </div>
  </div>

  <div v-else-if="!isAuthenticated" class="auth-page">
    <div class="auth-card">
      <div class="auth-card-header">
        <div class="sidebar-logo" style="width:36px;height:36px;font-size:14px">QZ</div>
        Welcome Back
      </div>
      <div class="auth-card-body">
        <div class="auth-subtitle">Sign in to your admin account to continue</div>

        <div class="form-group">
          <label>Username</label>
          <div class="input-wrap">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="color:var(--text-muted);margin-right:8px;flex-shrink:0">
              <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
              <circle cx="12" cy="7" r="4" />
            </svg>
            <input v-model="loginForm.username" type="text" placeholder="Enter admin username" :disabled="loggingIn" @keyup.enter="handleLogin">
          </div>
        </div>

        <div class="form-group">
          <label>Password</label>
          <div class="input-wrap">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="color:var(--text-muted);margin-right:8px;flex-shrink:0">
              <rect x="3" y="11" width="18" height="11" rx="2" ry="2" />
              <path d="M7 11V7a5 5 0 0 1 10 0v4" />
            </svg>
            <input v-model="loginForm.password" type="password" placeholder="Enter password" :disabled="loggingIn" @keyup.enter="handleLogin">
          </div>
        </div>

        <label class="checkbox-wrap">
          <input v-model="loginForm.rememberMe" type="checkbox" :disabled="loggingIn">
          <span>Remember me for 7 days</span>
        </label>

        <button class="btn btn-primary" :disabled="loggingIn" @click="handleLogin">
          <svg v-if="loggingIn" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="animation:spin 1s linear infinite">
            <path d="M21 12a9 9 0 1 1-6.219-8.56" />
          </svg>
          {{ loggingIn ? 'Signing In...' : 'Sign In' }}
        </button>
      </div>
    </div>
  </div>

  <div v-else class="admin-layout">
    <aside class="sidebar" :class="{ open: sidebarOpen }">
      <div class="sidebar-header">
        <div class="sidebar-logo">QZ</div>
        <span class="sidebar-title">{{ appTitle }}</span>
      </div>
      <nav class="sidebar-nav">
        <div class="nav-section">Main</div>
        <div v-for="item in navItems" :key="item.key" class="nav-item" :class="{ active: activeTab === item.key }" @click="activeTab = item.key; sidebarOpen = false">
          <span class="nav-icon">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="currentColor">
              <path :d="item.icon" />
            </svg>
          </span>
          <span>{{ item.label }}</span>
        </div>
      </nav>
      <div class="sidebar-footer">
        <div class="sidebar-footer-user">
          <div class="sidebar-footer-avatar">{{ getInitials(session?.username || 'A') }}</div>
          <div class="sidebar-footer-info">
            <div class="sidebar-footer-name">{{ session?.username || 'Admin' }}</div>
            <div class="sidebar-footer-status">{{ lastRefreshTime ? `Last sync ${lastRefreshTime}` : 'Session active' }}</div>
          </div>
        </div>
      </div>
    </aside>

    <div class="main-content">
      <header class="top-header">
        <div class="header-left">
          <button class="mobile-toggle" @click="sidebarOpen = !sidebarOpen">
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <line x1="3" y1="12" x2="21" y2="12" />
              <line x1="3" y1="6" x2="21" y2="6" />
              <line x1="3" y1="18" x2="21" y2="18" />
            </svg>
          </button>
          <span class="header-breadcrumb">{{ currentNavLabel }}</span>
        </div>
        <div class="header-actions">
          <button class="icon-btn" @click="refreshAll">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <polyline points="23 4 23 10 17 10" />
              <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10" />
            </svg>
            Refresh
          </button>
          <div class="status-badge connected">
            <span class="status-dot" />
            {{ session?.username || 'Authenticated' }}
          </div>
          <button class="icon-btn" style="color:var(--danger-color)" @click="handleLogout">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4" />
              <polyline points="16 17 21 12 16 7" />
              <line x1="21" y1="12" x2="9" y2="12" />
            </svg>
            Logout
          </button>
        </div>
      </header>

      <main class="content-area">
        <div v-if="showWhitelistWarning" class="alert alert-warning" style="margin-bottom:20px">
          <svg class="alert-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
            <path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z" />
            <line x1="12" y1="9" x2="12" y2="13" />
            <line x1="12" y1="17" x2="12.01" y2="17" />
          </svg>
          <div>
            <strong>Security Warning</strong><br>
            当前后端尚未配置 <code>AdminWeb:AdminUsernames</code> 白名单，任何有效的密码账号都可以登录管理后台。建议尽快收紧部署配置。
          </div>
        </div>

        <!-- Stats Overview -->
        <div class="stats-grid">
          <div class="stat-card primary">
            <div class="stat-icon primary">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" />
                <circle cx="9" cy="7" r="4" />
                <path d="M23 21v-2a4 4 0 0 0-3-3.87" />
                <path d="M16 3.13a4 4 0 0 1 0 7.75" />
              </svg>
            </div>
            <div class="stat-content">
              <div class="stat-value">{{ users.length }}</div>
              <div class="stat-label">Total Users</div>
            </div>
          </div>
          <div class="stat-card success">
            <div class="stat-icon success">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M22 11.08V12a10 10 0 1 1-5.93-9.14" />
                <polyline points="22 4 12 14.01 9 11.01" />
              </svg>
            </div>
            <div class="stat-content">
              <div class="stat-value">{{ activeUsersCount }}</div>
              <div class="stat-label">Active Users</div>
            </div>
          </div>
          <div class="stat-card warning">
            <div class="stat-icon warning">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <rect x="2" y="3" width="20" height="14" rx="2" ry="2" />
                <line x1="8" y1="21" x2="16" y2="21" />
                <line x1="12" y1="17" x2="12" y2="21" />
              </svg>
            </div>
            <div class="stat-content">
              <div class="stat-value">{{ apps.length }}</div>
              <div class="stat-label">Registered Apps</div>
            </div>
          </div>
          <div class="stat-card info">
            <div class="stat-icon info">
              <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <polyline points="22 12 18 12 15 21 9 3 6 12 2 12" />
              </svg>
            </div>
            <div class="stat-content">
              <div class="stat-value">{{ activeAppsCount }}</div>
              <div class="stat-label">Active Apps</div>
            </div>
          </div>
        </div>

        <!-- User Management -->
        <div v-if="activeTab === 'users'">
          <div class="page-header">
            <h1 class="page-title">User Management</h1>
            <p class="page-subtitle">Manage system users and phone accounts</p>
          </div>
          <div class="card table-card">
            <div class="card-header">
              <span>User List</span>
              <div class="card-header-actions">
                <button class="btn btn-primary btn-small" @click="openCreateUserDialog">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <line x1="12" y1="5" x2="12" y2="19" />
                    <line x1="5" y1="12" x2="19" y2="12" />
                  </svg>
                  Add User
                </button>
                <button class="btn btn-secondary btn-small" @click="openCreatePhoneUserDialog">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <line x1="12" y1="5" x2="12" y2="19" />
                    <line x1="5" y1="12" x2="19" y2="12" />
                  </svg>
                  Add Phone
                </button>
                <button class="btn btn-secondary btn-small" @click="loadUsers">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <polyline points="23 4 23 10 17 10" />
                    <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10" />
                  </svg>
                  Refresh
                </button>
              </div>
            </div>
            <div class="card-body">
              <div class="filter-bar">
                <div class="input-wrap" style="width:200px">
                  <input v-model="userFilters.username" type="text" placeholder="Search by username">
                </div>
                <div class="input-wrap" style="width:200px">
                  <input v-model="userFilters.phone" type="text" placeholder="Search by phone">
                </div>
                <button class="btn btn-primary btn-small" @click="loadUsers">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <circle cx="11" cy="11" r="8" />
                    <line x1="21" y1="21" x2="16.65" y2="16.65" />
                  </svg>
                  Search
                </button>
              </div>

              <table v-if="!loadingUsers" class="data-table" style="width:100%">
                <thead>
                  <tr>
                    <th>Username</th>
                    <th>Phone</th>
                    <th>Status</th>
                    <th>Remark</th>
                    <th>Created</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="user in users" :key="user.userId">
                    <td>
                      <div style="display:flex;align-items:center;gap:8px">
                        <div class="sidebar-footer-avatar" style="width:28px;height:28px;font-size:10px">{{ getInitials(user.username) }}</div>
                        <span style="font-weight:500">{{ user.username }}</span>
                      </div>
                    </td>
                    <td>{{ user.phone || '-' }}</td>
                    <td>
                      <span class="tag" :class="user.isActive ? 'tag-success' : 'tag-danger'">
                        {{ user.isActive ? 'Active' : 'Disabled' }}
                      </span>
                    </td>
                    <td>{{ user.remark || '-' }}</td>
                    <td>{{ formatDate(user.createdAt) }}</td>
                    <td>
                      <div class="table-actions">
                        <button class="btn btn-link btn-small" @click="handleUpdateRemark(user)">Remark</button>
                        <button class="btn btn-link btn-small" :class="user.isActive ? 'btn-link-danger' : ''" :style="!user.isActive ? 'color:var(--success-color)' : ''" @click="handleToggleUserStatus(user)">
                          {{ user.isActive ? 'Disable' : 'Enable' }}
                        </button>
                      </div>
                    </td>
                  </tr>
                  <tr v-if="users.length === 0">
                    <td colspan="6">
                      <div class="empty-state">
                        <div class="empty-state-icon">
                          <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
                            <path d="M17 21v-2a4 4 0 0 0-4-4H5a4 4 0 0 0-4 4v2" />
                            <circle cx="9" cy="7" r="4" />
                            <path d="M23 21v-2a4 4 0 0 0-3-3.87" />
                            <path d="M16 3.13a4 4 0 0 1 0 7.75" />
                          </svg>
                        </div>
                        <div class="empty-state-text">No users found</div>
                      </div>
                    </td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="empty-state">
                <svg class="spinner" viewBox="0 0 50 50" style="width:40px;height:40px;margin-bottom:12px">
                  <circle cx="25" cy="25" r="20" fill="none" stroke="var(--primary-color)" stroke-width="4" stroke-linecap="round" stroke-dasharray="80" stroke-dashoffset="60">
                    <animateTransform attributeName="transform" type="rotate" from="0 25 25" to="360 25 25" dur="1s" repeatCount="indefinite" />
                  </circle>
                </svg>
                <div class="empty-state-text">Loading users...</div>
              </div>

              <div class="pagination-bar">
                <button class="page-btn" :disabled="page <= 1" @click="handlePageChange(page - 1)">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <polyline points="15 18 9 12 15 6" />
                  </svg>
                </button>
                <button v-for="p in [1, 2, 3]" :key="p" class="page-btn" :class="{ active: page === p }" @click="handlePageChange(p)">
                  {{ p }}
                </button>
                <button class="page-btn" @click="handlePageChange(page + 1)">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <polyline points="9 18 15 12 9 6" />
                  </svg>
                </button>
              </div>
            </div>
          </div>
        </div>

        <!-- App Registration -->
        <div v-if="activeTab === 'apps'">
          <div class="page-header">
            <h1 class="page-title">App Registration</h1>
            <p class="page-subtitle">Register and manage OAuth applications</p>
          </div>
          <div class="card table-card">
            <div class="card-header">
              <span>App List</span>
              <div class="card-header-actions">
                <button class="btn btn-primary btn-small" @click="openCreateAppDialog">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <line x1="12" y1="5" x2="12" y2="19" />
                    <line x1="5" y1="12" x2="19" y2="12" />
                  </svg>
                  Add App
                </button>
                <button class="btn btn-secondary btn-small" @click="loadApps">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <polyline points="23 4 23 10 17 10" />
                    <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10" />
                  </svg>
                  Refresh
                </button>
              </div>
            </div>
            <div class="card-body">
              <table v-if="!loadingApps" class="data-table" style="width:100%">
                <thead>
                  <tr>
                    <th>App Name</th>
                    <th>AppId</th>
                    <th>Callback URL</th>
                    <th>Status</th>
                    <th>Callback Expires</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  <tr v-for="app in apps" :key="app.appId">
                    <td>
                      <div style="display:flex;align-items:center;gap:8px">
                        <div class="stat-icon primary" style="width:28px;height:28px">
                          <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                            <rect x="2" y="3" width="20" height="14" rx="2" ry="2" />
                            <line x1="8" y1="21" x2="16" y2="21" />
                            <line x1="12" y1="17" x2="12" y2="21" />
                          </svg>
                        </div>
                        <span style="font-weight:500">{{ app.appName }}</span>
                      </div>
                    </td>
                    <td><code style="font-size:12px;background:#f8fafc;padding:2px 6px;border-radius:4px">{{ app.appId }}</code></td>
                    <td>{{ app.callbackUrl || '-' }}</td>
                    <td>
                      <span class="tag" :class="app.isActive ? 'tag-success' : 'tag-danger'">
                        {{ app.isActive ? 'Active' : 'Disabled' }}
                      </span>
                    </td>
                    <td>{{ app.callbackExpiresAt ? formatDate(app.callbackExpiresAt) : (app.callbackUrl ? '永不过期' : '-') }}</td>
                    <td>
                      <div class="table-actions">
                        <button class="btn btn-link btn-small" @click="fillCallbackForm(app)">Configure</button>
                        <button class="btn btn-link btn-link-warning btn-small" :disabled="resettingSecret" @click="handleResetSecret(app)">Reset</button>
                        <button class="btn btn-link btn-link-danger btn-small" :disabled="deletingApp" @click="handleDeleteApp(app)">Delete</button>
                      </div>
                    </td>
                  </tr>
                  <tr v-if="apps.length === 0">
                    <td colspan="6">
                      <div class="empty-state">
                        <div class="empty-state-icon">
                          <svg width="48" height="48" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.5">
                            <rect x="2" y="3" width="20" height="14" rx="2" ry="2" />
                            <line x1="8" y1="21" x2="16" y2="21" />
                            <line x1="12" y1="17" x2="12" y2="21" />
                          </svg>
                        </div>
                        <div class="empty-state-text">No apps registered</div>
                      </div>
                    </td>
                  </tr>
                </tbody>
              </table>
              <div v-else class="empty-state">
                <svg class="spinner" viewBox="0 0 50 50" style="width:40px;height:40px;margin-bottom:12px">
                  <circle cx="25" cy="25" r="20" fill="none" stroke="var(--primary-color)" stroke-width="4" stroke-linecap="round" stroke-dasharray="80" stroke-dashoffset="60">
                    <animateTransform attributeName="transform" type="rotate" from="0 25 25" to="360 25 25" dur="1s" repeatCount="indefinite" />
                  </circle>
                </svg>
                <div class="empty-state-text">Loading apps...</div>
              </div>
            </div>
          </div>
        </div>

        <!-- Callback Management -->
        <div v-if="activeTab === 'callbacks'">
          <div class="page-header">
            <h1 class="page-title">Callback Management</h1>
            <p class="page-subtitle">Configure OAuth callback URLs and expiration settings</p>
          </div>
          <div class="card">
            <div class="card-header">
              <span>Callback Configuration</span>
              <div class="card-header-actions">
                <button class="btn btn-secondary btn-small" @click="loadApps">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                    <polyline points="23 4 23 10 17 10" />
                    <path d="M20.49 15a9 9 0 1 1-2.12-9.36L23 10" />
                  </svg>
                  Refresh Apps
                </button>
              </div>
            </div>
            <div class="card-body">
              <div class="callback-grid">
                <div class="form-group">
                  <label>Select App</label>
                  <div class="select-wrap">
                    <select v-model="callbackForm.appId" @change="onAppSelected">
                      <option value="">Select an app</option>
                      <option v-for="app in apps" :key="app.appId" :value="app.appId">
                        {{ app.appName }} ({{ app.appId }})
                      </option>
                    </select>
                  </div>
                </div>
                <div class="form-group">
                  <label>Callback URL</label>
                  <div class="input-wrap">
                    <input v-model="callbackForm.callbackUrl" type="text" placeholder="Leave empty to clear callback config">
                  </div>
                </div>
                <div class="form-group">
                  <label>TTL (seconds)</label>
                  <div class="input-wrap">
                    <input v-model.number="callbackForm.ttlSeconds" type="number" min="1" step="300" :disabled="callbackForm.neverExpire" style="padding-left:8px">
                  </div>
                </div>
                <div class="form-group">
                  <label>永不过期</label>
                  <div class="switch-wrap">
                    <label class="switch">
                      <input v-model="callbackForm.neverExpire" type="checkbox">
                      <span class="slider" />
                    </label>
                    <span style="font-size:13px;font-weight:500">{{ callbackForm.neverExpire ? '永不过期' : '定时过期' }}</span>
                  </div>
                </div>
                <div class="form-group">
                  <label>App Status</label>
                  <div class="switch-wrap">
                    <label class="switch">
                      <input v-model="callbackForm.isActive" type="checkbox">
                      <span class="slider" />
                    </label>
                    <span style="font-size:13px;font-weight:500">{{ callbackForm.isActive ? 'Active' : 'Disabled' }}</span>
                  </div>
                </div>
              </div>

              <div v-if="selectedApp" class="alert alert-info" style="margin-top:16px">
                <svg class="alert-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <circle cx="12" cy="12" r="10" />
                  <line x1="12" y1="16" x2="12" y2="12" />
                  <line x1="12" y1="8" x2="12.01" y2="8" />
                </svg>
                <div>
                  <strong>Selected: {{ selectedApp.appName }}</strong><br>
                  Current callback: {{ selectedApp.callbackUrl || 'Not configured' }}, expires: {{ selectedApp.callbackExpiresAt ? formatDate(selectedApp.callbackExpiresAt) : '永不过期' }}
                </div>
              </div>

              <div class="callback-actions">
                <button class="btn btn-primary btn-small" :disabled="savingCallback" @click="handleSaveCallback">
                  <svg v-if="savingCallback" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="animation:spin 1s linear infinite">
                    <path d="M21 12a9 9 0 1 1-6.219-8.56" />
                  </svg>
                  {{ savingCallback ? 'Saving...' : 'Save Callback Config' }}
                </button>
              </div>
            </div>
          </div>
        </div>

        <!-- Token Management -->
        <div v-if="activeTab === 'tokens'">
          <div class="page-header">
            <h1 class="page-title">Token Management</h1>
            <p class="page-subtitle">Manage and revoke refresh tokens</p>
          </div>
          <div class="card token-panel">
            <div class="card-header">Revoke Refresh Token</div>
            <div class="card-body">
              <div class="alert alert-warning" style="margin-bottom:16px">
                <svg class="alert-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                  <path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z" />
                  <line x1="12" y1="9" x2="12" y2="13" />
                  <line x1="12" y1="17" x2="12.01" y2="17" />
                </svg>
                <div>
                  <strong>Security Warning</strong><br>
                  Revoking a refresh token will immediately invalidate it. The user will need to re-authenticate.
                </div>
              </div>
              <div class="form-group">
                <label>Refresh Token</label>
                <textarea v-model="tokenForm.refreshToken" class="input" rows="4" placeholder="Paste the refresh token to revoke" />
              </div>
              <button class="btn btn-danger btn-small" :disabled="revokingToken" @click="handleRevokeToken">
                <svg v-if="revokingToken" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="animation:spin 1s linear infinite">
                  <path d="M21 12a9 9 0 1 1-6.219-8.56" />
                </svg>
                {{ revokingToken ? 'Revoking...' : 'Revoke Token' }}
              </button>
            </div>
          </div>
        </div>
      </main>
    </div>

    <!-- Create User Dialog -->
    <div v-if="showCreateUserDialog" class="dialog-overlay" @click.self="showCreateUserDialog = false">
      <div class="dialog" style="width:440px">
        <div class="dialog-header">
          <div style="display:flex;align-items:center;gap:10px">
            <div class="stat-icon primary" style="width:32px;height:32px">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M20 21v-2a4 4 0 0 0-4-4H8a4 4 0 0 0-4 4v2" />
                <circle cx="12" cy="7" r="4" />
              </svg>
            </div>
            Create New User
          </div>
        </div>
        <div class="dialog-body">
          <div class="form-group">
            <label>Username</label>
            <div class="input-wrap">
              <input v-model="createUserForm.username" type="text" placeholder="Enter username" @keyup.enter="handleCreateUser">
            </div>
          </div>
          <div class="form-group">
            <label>Password</label>
            <div class="input-wrap">
              <input v-model="createUserForm.password" type="password" placeholder="Enter password" @keyup.enter="handleCreateUser">
            </div>
          </div>
          <div class="form-group">
            <label>Remark</label>
            <textarea v-model="createUserForm.remark" class="input" rows="2" placeholder="Optional remark" />
          </div>
        </div>
        <div class="dialog-footer">
          <button class="btn btn-primary btn-small" :disabled="creatingUser" @click="handleCreateUser">
            <svg v-if="creatingUser" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="animation:spin 1s linear infinite">
              <path d="M21 12a9 9 0 1 1-6.219-8.56" />
            </svg>
            {{ creatingUser ? 'Creating...' : 'Create User' }}
          </button>
          <button class="btn btn-secondary btn-small" @click="showCreateUserDialog = false">Cancel</button>
        </div>
      </div>
    </div>

    <!-- Create Phone User Dialog -->
    <div v-if="showCreatePhoneUserDialog" class="dialog-overlay" @click.self="showCreatePhoneUserDialog = false">
      <div class="dialog" style="width:440px">
        <div class="dialog-header">
          <div style="display:flex;align-items:center;gap:10px">
            <div class="stat-icon success" style="width:32px;height:32px">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <path d="M22 16.92v3a2 2 0 0 1-2.18 2 19.79 19.79 0 0 1-8.63-3.07 19.5 19.5 0 0 1-6-6 19.79 19.79 0 0 1-3.07-8.67A2 2 0 0 1 4.11 2h3a2 2 0 0 1 2 1.72 12.84 12.84 0 0 0 .7 2.81 2 2 0 0 1-.45 2.11L8.09 9.91a16 16 0 0 0 6 6l1.27-1.27a2 2 0 0 1 2.11-.45 12.84 12.84 0 0 0 2.81.7A2 2 0 0 1 22 16.92z" />
              </svg>
            </div>
            Create Phone Account
          </div>
        </div>
        <div class="dialog-body">
          <div class="form-group">
            <label>Phone Number</label>
            <div class="input-wrap">
              <input v-model="createPhoneUserForm.phone" type="text" placeholder="Enter phone number" @keyup.enter="handleCreatePhoneUser">
            </div>
          </div>
          <div class="form-group">
            <label>Remark</label>
            <textarea v-model="createPhoneUserForm.remark" class="input" rows="2" placeholder="Optional remark" />
          </div>
        </div>
        <div class="dialog-footer">
          <button class="btn btn-primary btn-small" :disabled="creatingPhoneUser" @click="handleCreatePhoneUser">
            <svg v-if="creatingPhoneUser" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="animation:spin 1s linear infinite">
              <path d="M21 12a9 9 0 1 1-6.219-8.56" />
            </svg>
            {{ creatingPhoneUser ? 'Creating...' : 'Create Phone Account' }}
          </button>
          <button class="btn btn-secondary btn-small" @click="showCreatePhoneUserDialog = false">Cancel</button>
        </div>
      </div>
    </div>

    <!-- Create App Dialog -->
    <div v-if="showCreateAppDialog" class="dialog-overlay" @click.self="showCreateAppDialog = false">
      <div class="dialog" style="width:440px">
        <div class="dialog-header">
          <div style="display:flex;align-items:center;gap:10px">
            <div class="stat-icon warning" style="width:32px;height:32px">
              <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
                <rect x="2" y="3" width="20" height="14" rx="2" ry="2" />
                <line x1="8" y1="21" x2="16" y2="21" />
                <line x1="12" y1="17" x2="12" y2="21" />
              </svg>
            </div>
            Create New App
          </div>
        </div>
        <div class="dialog-body">
          <div class="form-group">
            <label>App Name</label>
            <div class="input-wrap">
              <input v-model="createAppForm.appName" type="text" placeholder="Enter app name" @keyup.enter="handleCreateApp">
            </div>
          </div>
          <div class="form-group">
            <label>Initial Callback URL</label>
            <div class="input-wrap">
              <input v-model="createAppForm.callbackUrl" type="text" placeholder="Optional">
            </div>
          </div>
          <div class="form-group">
            <label>Callback TTL (seconds)</label>
            <div class="input-wrap">
              <input v-model.number="createAppForm.ttlSeconds" type="number" min="1" step="300" :disabled="createAppForm.neverExpire" style="padding-left:8px">
            </div>
          </div>
          <div class="form-group">
            <label class="checkbox-wrap">
              <input v-model="createAppForm.neverExpire" type="checkbox">
              <span>永不过期</span>
            </label>
          </div>
        </div>
        <div class="dialog-footer">
          <button class="btn btn-primary btn-small" :disabled="creatingApp" @click="handleCreateApp">
            <svg v-if="creatingApp" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" style="animation:spin 1s linear infinite">
              <path d="M21 12a9 9 0 1 1-6.219-8.56" />
            </svg>
            {{ creatingApp ? 'Creating...' : 'Create App' }}
          </button>
          <button class="btn btn-secondary btn-small" @click="showCreateAppDialog = false">Cancel</button>
        </div>
      </div>
    </div>

    <!-- Secret Dialog -->
    <div v-if="showSecretDialog" class="dialog-overlay" @click.self="showSecretDialog = false">
      <div class="dialog">
        <div class="dialog-header">{{ secretDialogTitle }}</div>
        <div class="dialog-body">
          <div class="alert alert-warning" style="margin-bottom:12px">
            <svg class="alert-icon" width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M10.29 3.86L1.82 18a2 2 0 0 0 1.71 3h16.94a2 2 0 0 0 1.71-3L13.71 3.86a2 2 0 0 0-3.42 0z" />
              <line x1="12" y1="9" x2="12" y2="13" />
              <line x1="12" y1="17" x2="12.01" y2="17" />
            </svg>
            <div>AppSecret is shown only once. Please copy and save it in a secure location.</div>
          </div>
          <code class="secret-text">{{ latestCreatedAppSecret }}</code>
        </div>
        <div class="dialog-footer">
          <button class="btn btn-primary btn-small" @click="copySecret(latestCreatedAppSecret)">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <rect x="9" y="9" width="13" height="13" rx="2" ry="2" />
              <path d="M5 15H4a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h9a2 2 0 0 1 2 2v1" />
            </svg>
            Copy Secret
          </button>
          <button class="btn btn-secondary btn-small" @click="showSecretDialog = false">Close</button>
        </div>
      </div>
    </div>
  </div>
</template>

<style>
@keyframes spin {
  from { transform: rotate(0deg); }
  to { transform: rotate(360deg); }
}
</style>
