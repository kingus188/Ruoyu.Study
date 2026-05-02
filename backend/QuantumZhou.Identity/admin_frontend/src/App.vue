<script setup lang="ts">
import axios from 'axios'
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  User,
  Connection,
  Link,
  Key,
  CopyDocument,
  RefreshRight,
  Search,
  Plus,
  Delete,
  Setting,
  Lock,
  Unlock,
  EditPen,
  Menu,
  SwitchButton,
} from '@element-plus/icons-vue'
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

const client = createAdminApiClient()

const loginForm = reactive({
  username: '',
  password: '',
  rememberMe: true,
})

const navItems = [
  { key: 'users', label: 'User Management', icon: '👤' },
  { key: 'apps', label: 'App Registration', icon: '🧩' },
  { key: 'callbacks', label: 'Callback Management', icon: '🔗' },
  { key: 'tokens', label: 'Token Management', icon: '🗝️' },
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
})

const callbackForm = reactive({
  appId: '',
  callbackUrl: '',
  ttlSeconds: 3600,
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
  callbackForm.isActive = true
  tokenForm.refreshToken = ''
  sidebarOpen.value = false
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
    await client.adminLogin({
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
    await client.adminLogout()
    ElMessage.success('已退出登录')
  } catch {
    // ignore
  }
  resetAdminState()
}

async function loadUsers() {
  loadingUsers.value = true
  try {
    const result = await client.listUsers({
      username: userFilters.username || undefined,
      phone: userFilters.phone || undefined,
      page: page.value,
      pageSize: pageSize.value,
    })
    users.value = result.users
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
    apps.value = await client.listApps()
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
    createUserForm.username = ''
    createUserForm.password = ''
    createUserForm.remark = ''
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
    createPhoneUserForm.phone = ''
    createPhoneUserForm.remark = ''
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
    await client.toggleUserStatus(user.id)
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
    await client.updateUserRemark(user.id, value)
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
      ttlSeconds: createAppForm.ttlSeconds,
    })
    ElMessage.success('应用创建成功')
    createAppForm.appName = ''
    createAppForm.callbackUrl = ''
    createAppForm.ttlSeconds = 3600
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
  callbackForm.ttlSeconds = app.callbackExpiresAt
    ? Math.max(1, Math.floor((new Date(app.callbackExpiresAt).getTime() - Date.now()) / 1000))
    : 3600
  callbackForm.isActive = app.isActive
  activeTab.value = 'callbacks'
}

async function handleSaveCallback() {
  if (!callbackForm.appId) {
    ElMessage.warning('请选择一个应用')
    return
  }

  savingCallback.value = true
  try {
    await client.updateAppCallback({
      appId: callbackForm.appId,
      callbackUrl: callbackForm.callbackUrl || undefined,
      ttlSeconds: callbackForm.ttlSeconds,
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

function handlePageSizeChange(newSize: number) {
  pageSize.value = newSize
  page.value = 1
  loadUsers()
}

function refreshAll() {
  Promise.all([loadUsers(), loadApps()])
}

function formatDate(dateStr: string | null | undefined): string {
  if (!dateStr) return '-'
  try {
    const d = new Date(dateStr)
    return `${d.getFullYear()}/${d.getMonth() + 1}/${d.getDate()} ${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`
  } catch {
    return dateStr
  }
}

function copySecret(secret: string) {
  navigator.clipboard.writeText(secret).then(() => {
    ElMessage.success('已复制到剪贴板')
  })
}

onMounted(() => {
  restoreSession()
})
</script>

<template>
  <div v-if="checkingSession" class="auth-page">
    <div class="auth-card">
      <div class="auth-card-header">Checking session...</div>
      <div class="auth-card-body">
        <div class="auth-loading">Verifying login status, please wait...</div>
      </div>
    </div>
  </div>

  <div v-else-if="!isAuthenticated" class="auth-page">
    <div class="auth-card">
      <div class="auth-card-header">
        <span>🔐 Admin Sign In</span>
      </div>
      <div class="auth-card-body">
        <div class="form-group">
          <label>Username</label>
          <div class="input-wrap">
            <span class="icon">👤</span>
            <input
              v-model="loginForm.username"
              type="text"
              placeholder="Enter admin username"
              :disabled="loggingIn"
              @keyup.enter="handleLogin"
            >
          </div>
        </div>

        <div class="form-group">
          <label>Password</label>
          <div class="input-wrap">
            <span class="icon">🔒</span>
            <input
              v-model="loginForm.password"
              type="password"
              placeholder="Enter password"
              :disabled="loggingIn"
              @keyup.enter="handleLogin"
            >
          </div>
        </div>

        <label class="checkbox-wrap">
          <input v-model="loginForm.rememberMe" type="checkbox" :disabled="loggingIn">
          <span>Remember me for 7 days</span>
        </label>

        <button class="btn btn-primary" :disabled="loggingIn" @click="handleLogin">
          {{ loggingIn ? 'Signing In...' : '🔐 Sign In' }}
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
        <div
          v-for="item in navItems"
          :key="item.key"
          class="nav-item"
          :class="{ active: activeTab === item.key }"
          @click="activeTab = item.key; sidebarOpen = false"
        >
          <span style="font-size:16px;flex-shrink:0;width:18px;text-align:center">{{ item.icon }}</span>
          <span>{{ item.label }}</span>
        </div>
      </nav>
      <div class="sidebar-footer">
        <div>{{ session?.username || 'Admin' }}</div>
        <div style="margin-top: 4px; opacity: 0.7">{{ lastRefreshTime ? `Last sync ${lastRefreshTime}` : 'Session active' }}</div>
      </div>
    </aside>

    <div class="main-content">
      <header class="top-header">
        <div style="display: flex; align-items: center; gap: 10px">
          <button class="mobile-toggle" @click="sidebarOpen = !sidebarOpen">
            <span style="font-size:18px">☰</span>
          </button>
          <span class="header-breadcrumb">{{ currentNavLabel }}</span>
        </div>
        <div class="header-actions">
          <button class="icon-btn" @click="refreshAll">🔄</button>
          <div class="status-badge connected">
            <span class="status-dot" />
            {{ session?.username || 'Authenticated' }}
          </div>
          <button class="icon-btn" style="color:var(--danger-color)" @click="handleLogout">🚪</button>
        </div>
      </header>

      <main class="content-area">
        <div v-if="showWhitelistWarning" class="alert alert-warning" style="margin-bottom:16px">
          当前后端尚未配置 <code>AdminWeb:AdminUsernames</code> 白名单，任何有效的密码账号都可以登录管理后台。建议尽快收紧部署配置。
        </div>

        <!-- Stats Overview -->
        <div class="stats-grid">
          <div class="stat-card">
            <div class="stat-icon blue">👤</div>
            <div class="stat-content">
              <div class="stat-value">{{ users.length }}</div>
              <div class="stat-label">Total Users</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon green">🔓</div>
            <div class="stat-content">
              <div class="stat-value">{{ activeUsersCount }}</div>
              <div class="stat-label">Active Users</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon orange">🧩</div>
            <div class="stat-content">
              <div class="stat-value">{{ apps.length }}</div>
              <div class="stat-label">Registered Apps</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon purple">🔗</div>
            <div class="stat-content">
              <div class="stat-value">{{ activeAppsCount }}</div>
              <div class="stat-label">Active Apps</div>
            </div>
          </div>
        </div>

        <!-- User Management -->
        <div v-if="activeTab === 'users'">
          <div class="split-layout">
            <div class="create-forms-stack">
              <div class="card create-card">
                <div class="card-header">➕ Create User</div>
                <div class="card-body">
                  <div class="form-group">
                    <label>Username</label>
                    <div class="input-wrap">
                      <span class="icon">👤</span>
                      <input v-model="createUserForm.username" type="text" placeholder="Enter username">
                    </div>
                  </div>
                  <div class="form-group">
                    <label>Password</label>
                    <div class="input-wrap">
                      <span class="icon">🔒</span>
                      <input v-model="createUserForm.password" type="password" placeholder="Enter password">
                    </div>
                  </div>
                  <div class="form-group">
                    <label>Remark</label>
                    <textarea v-model="createUserForm.remark" class="input" rows="2" placeholder="Optional remark" />
                  </div>
                  <button class="btn btn-primary btn-small" :disabled="creatingUser" @click="handleCreateUser">
                    {{ creatingUser ? 'Creating...' : '➕ Create User' }}
                  </button>
                </div>
              </div>

              <div class="card create-card">
                <div class="card-header">➕ Create Phone Account</div>
                <div class="card-body">
                  <div class="form-group">
                    <label>Phone Number</label>
                    <div class="input-wrap">
                      <span class="icon">📱</span>
                      <input v-model="createPhoneUserForm.phone" type="text" placeholder="Enter phone number">
                    </div>
                  </div>
                  <div class="form-group">
                    <label>Remark</label>
                    <textarea v-model="createPhoneUserForm.remark" class="input" rows="2" placeholder="Optional remark" />
                  </div>
                  <button class="btn btn-primary btn-small" :disabled="creatingPhoneUser" @click="handleCreatePhoneUser">
                    {{ creatingPhoneUser ? 'Creating...' : '➕ Create Phone Account' }}
                  </button>
                </div>
              </div>
            </div>

            <div class="card table-card">
              <div class="card-header">
                <span>User List</span>
                <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff" @click="loadUsers">🔄 Refresh</button>
              </div>
              <div class="card-body">
                <div class="filter-bar">
                  <div class="input-wrap" style="width:180px">
                    <span class="icon">🔍</span>
                    <input v-model="userFilters.username" type="text" placeholder="Search by username">
                  </div>
                  <div class="input-wrap" style="width:180px">
                    <span class="icon">🔍</span>
                    <input v-model="userFilters.phone" type="text" placeholder="Search by phone">
                  </div>
                  <button class="btn btn-primary btn-small" @click="loadUsers">🔍 Search</button>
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
                    <tr v-for="user in users" :key="user.id">
                      <td>{{ user.username }}</td>
                      <td>{{ user.phone || '-' }}</td>
                      <td>
                        <span class="tag" :class="user.isActive ? 'tag-success' : 'tag-danger'">
                          {{ user.isActive ? '● Active' : '● Disabled' }}
                        </span>
                      </td>
                      <td>{{ user.remark || '-' }}</td>
                      <td>{{ formatDate(user.createdAt) }}</td>
                      <td>
                        <div class="table-actions">
                          <button class="btn btn-link btn-small" @click="handleUpdateRemark(user)">✏️ Remark</button>
                          <button
                            class="btn btn-link btn-small"
                            :class="user.isActive ? 'btn-link-danger' : ''"
                            :style="!user.isActive ? 'color:var(--success-color)' : ''"
                            @click="handleToggleUserStatus(user)"
                          >
                            {{ user.isActive ? 'Disable' : 'Enable' }}
                          </button>
                        </div>
                      </td>
                    </tr>
                    <tr v-if="users.length === 0">
                      <td colspan="6" style="text-align:center;color:var(--text-secondary);padding:24px">No users found</td>
                    </tr>
                  </tbody>
                </table>
                <div v-else style="text-align:center;padding:40px;color:var(--text-secondary)">Loading...</div>

                <div class="pagination-bar">
                  <button class="page-btn" :disabled="page <= 1" @click="handlePageChange(page - 1)">‹</button>
                  <button
                    v-for="p in [1, 2, 3]"
                    :key="p"
                    class="page-btn"
                    :class="{ active: page === p }"
                    @click="handlePageChange(p)"
                  >
                    {{ p }}
                  </button>
                  <button class="page-btn" @click="handlePageChange(page + 1)">›</button>
                </div>
              </div>
            </div>
          </div>
        </div>

        <!-- App Registration -->
        <div v-if="activeTab === 'apps'">
          <div class="split-layout">
            <div class="card create-card">
              <div class="card-header">➕ Create App</div>
              <div class="card-body">
                <div class="form-group">
                  <label>App Name</label>
                  <div class="input-wrap">
                    <span class="icon">🧩</span>
                    <input v-model="createAppForm.appName" type="text" placeholder="Enter app name">
                  </div>
                </div>
                <div class="form-group">
                  <label>Initial Callback URL</label>
                  <div class="input-wrap">
                    <span class="icon">🔗</span>
                    <input v-model="createAppForm.callbackUrl" type="text" placeholder="Optional">
                  </div>
                </div>
                <div class="form-group">
                  <label>Callback TTL (seconds)</label>
                  <div class="input-wrap">
                    <input v-model.number="createAppForm.ttlSeconds" type="number" min="1" step="300" style="padding-left:8px">
                  </div>
                </div>
                <button class="btn btn-primary btn-small" :disabled="creatingApp" @click="handleCreateApp">
                  {{ creatingApp ? 'Creating...' : '➕ Create App' }}
                </button>
              </div>
            </div>

            <div class="card table-card">
              <div class="card-header">
                <span>App List</span>
                <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff" @click="loadApps">🔄 Refresh</button>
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
                      <td>{{ app.appName }}</td>
                      <td>{{ app.appId }}</td>
                      <td>{{ app.callbackUrl || '-' }}</td>
                      <td>
                        <span class="tag" :class="app.isActive ? 'tag-success' : 'tag-danger'">
                          {{ app.isActive ? 'Active' : 'Disabled' }}
                        </span>
                      </td>
                      <td>{{ formatDate(app.callbackExpiresAt) }}</td>
                      <td>
                        <div class="table-actions">
                          <button class="btn btn-link btn-small" @click="fillCallbackForm(app)">⚙️ Configure</button>
                          <button class="btn btn-link btn-link-warning btn-small" :disabled="resettingSecret" @click="handleResetSecret(app)">Reset</button>
                          <button class="btn btn-link btn-link-danger btn-small" :disabled="deletingApp" @click="handleDeleteApp(app)">🗑️</button>
                        </div>
                      </td>
                    </tr>
                    <tr v-if="apps.length === 0">
                      <td colspan="6" style="text-align:center;color:var(--text-secondary);padding:24px">No apps registered</td>
                    </tr>
                  </tbody>
                </table>
                <div v-else style="text-align:center;padding:40px;color:var(--text-secondary)">Loading...</div>
              </div>
            </div>
          </div>
        </div>

        <!-- Callback Management -->
        <div v-if="activeTab === 'callbacks'">
          <div class="card">
            <div class="card-header">
              <span>🔗 Callback Configuration</span>
              <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff" @click="loadApps">🔄 Refresh Apps</button>
            </div>
            <div class="card-body">
              <div class="callback-grid">
                <div class="form-group">
                  <label>Select App</label>
                  <div class="select-wrap">
                    <select v-model="callbackForm.appId">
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
                    <span class="icon">🔗</span>
                    <input v-model="callbackForm.callbackUrl" type="text" placeholder="Leave empty to clear callback config">
                  </div>
                </div>
                <div class="form-group">
                  <label>TTL (seconds)</label>
                  <div class="input-wrap">
                    <input v-model.number="callbackForm.ttlSeconds" type="number" min="1" step="300" style="padding-left:8px">
                  </div>
                </div>
                <div class="form-group">
                  <label>App Status</label>
                  <div class="switch-wrap">
                    <label class="switch">
                      <input v-model="callbackForm.isActive" type="checkbox">
                      <span class="slider" />
                    </label>
                    <span>{{ callbackForm.isActive ? 'Active' : 'Disabled' }}</span>
                  </div>
                </div>
              </div>

              <div v-if="selectedApp" class="alert alert-info" style="margin-top:12px">
                <strong>Selected: {{ selectedApp.appName }}</strong><br>
                Current callback: {{ selectedApp.callbackUrl || 'Not configured' }}, expires: {{ formatDate(selectedApp.callbackExpiresAt) }}
              </div>

              <div class="callback-actions">
                <button class="btn btn-primary btn-small" :disabled="savingCallback" @click="handleSaveCallback">
                  {{ savingCallback ? 'Saving...' : '⚙️ Save Callback Config' }}
                </button>
              </div>
            </div>
          </div>
        </div>

        <!-- Token Management -->
        <div v-if="activeTab === 'tokens'">
          <div class="card token-panel">
            <div class="card-header">🗝️ Revoke Refresh Token</div>
            <div class="card-body">
              <div class="alert alert-warning" style="margin-bottom:16px">
                <strong>Security Warning</strong><br>
                Revoking a refresh token will immediately invalidate it. The user will need to re-authenticate.
              </div>
              <div class="form-group">
                <label>Refresh Token</label>
                <textarea v-model="tokenForm.refreshToken" class="input" rows="4" placeholder="Paste the refresh token to revoke" />
              </div>
              <button class="btn btn-danger btn-small" :disabled="revokingToken" @click="handleRevokeToken">
                {{ revokingToken ? 'Revoking...' : '🗑️ Revoke Token' }}
              </button>
            </div>
          </div>
        </div>
      </main>
    </div>

    <!-- Secret Dialog -->
    <div v-if="showSecretDialog" class="dialog-overlay" @click.self="showSecretDialog = false">
      <div class="dialog">
        <div class="dialog-header">{{ secretDialogTitle }}</div>
        <div class="dialog-body">
          <div class="alert alert-warning" style="margin-bottom:12px">
            AppSecret is shown only once. Please copy and save it in a secure location.
          </div>
          <code class="secret-text">{{ latestCreatedAppSecret }}</code>
        </div>
        <div class="dialog-footer">
          <button class="btn btn-primary btn-small" @click="copySecret(latestCreatedAppSecret)">📋 Copy Secret</button>
          <button class="btn btn-small" style="border:1px solid var(--border-color);background:#fff" @click="showSecretDialog = false">Close</button>
        </div>
      </div>
    </div>
  </div>
</template>
