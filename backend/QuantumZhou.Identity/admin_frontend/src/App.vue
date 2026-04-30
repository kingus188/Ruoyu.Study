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
  { key: 'users', label: 'User Management', icon: User },
  { key: 'apps', label: 'App Registration', icon: Connection },
  { key: 'callbacks', label: 'Callback Management', icon: Link },
  { key: 'tokens', label: 'Token Management', icon: Key },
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
    ElMessage.warning('请输入用户名和密码。')
    return
  }

  loggingIn.value = true
  try {
    session.value = await client.login(loginForm)
    isAuthenticated.value = true
    ElMessage.success('登录成功。')
    await Promise.all([loadUsers(), loadApps()])
  } catch (error) {
    resetAdminState()
    ElMessage.error(`登录失败: ${getErrorMessage(error)}`)
  } finally {
    loggingIn.value = false
  }
}

async function handleLogout() {
  try {
    await client.logout()
  } catch {
    // ignore logout errors and clear local state
  } finally {
    resetAdminState()
    loginForm.password = ''
    ElMessage.info('已退出登录。')
  }
}

async function loadUsers() {
  loadingUsers.value = true
  try {
    const response = await client.getUsers({
      username: userFilters.username || undefined,
      phone: userFilters.phone || undefined,
      page: page.value,
      pageSize: pageSize.value,
    })
    users.value = response.items
    userTotal.value = response.total
    updateRefreshTime()
  } catch (error) {
    handleApiError('Failed to load users', error)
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
    handleApiError('Failed to load apps', error)
  } finally {
    loadingApps.value = false
  }
}

function formatDate(timestamp?: number | null) {
  if (!timestamp) return '-'
  return new Date(timestamp * 1000).toLocaleString()
}

async function handleCreateUser() {
  if (!createUserForm.username || !createUserForm.password) {
    ElMessage.warning('Please enter username and password.')
    return
  }
  creatingUser.value = true
  try {
    await client.createUser(createUserForm)
    ElMessage.success('User created successfully.')
    createUserForm.username = ''
    createUserForm.password = ''
    createUserForm.remark = ''
    await loadUsers()
  } catch (error) {
    handleApiError('Failed to create user', error)
  } finally {
    creatingUser.value = false
  }
}

async function handleCreatePhoneUser() {
  if (!createPhoneUserForm.phone) {
    ElMessage.warning('Please enter phone number.')
    return
  }
  creatingPhoneUser.value = true
  try {
    await client.createPhoneUser(createPhoneUserForm)
    ElMessage.success('Phone account created successfully.')
    createPhoneUserForm.phone = ''
    createPhoneUserForm.remark = ''
    await loadUsers()
  } catch (error) {
    handleApiError('Failed to create phone user', error)
  } finally {
    creatingPhoneUser.value = false
  }
}

async function handleUpdateRemark(row: AdminUser) {
  try {
    const result = await ElMessageBox.prompt('Enter new remark', 'Update Remark', {
      inputValue: row.remark,
      confirmButtonText: 'Save',
      cancelButtonText: 'Cancel',
    })
    await client.updateUserRemark(row.userId, result.value)
    ElMessage.success('Remark updated.')
    await loadUsers()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      handleApiError('Failed to update remark', error)
    }
  }
}

async function handleToggleUserStatus(row: AdminUser) {
  try {
    await ElMessageBox.confirm(
      `Are you sure you want to ${row.isActive ? 'disable' : 'enable'} user "${row.username}"?`,
      'Confirm Action',
      { confirmButtonText: 'Confirm', cancelButtonText: 'Cancel', type: 'warning' },
    )
    await client.updateUserStatus(row.userId, !row.isActive)
    ElMessage.success('User status updated.')
    await loadUsers()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      handleApiError('Failed to update status', error)
    }
  }
}

async function handleCreateApp() {
  if (!createAppForm.appName) {
    ElMessage.warning('Please enter app name.')
    return
  }
  creatingApp.value = true
  try {
    const result = await client.createApp(createAppForm)
    latestCreatedAppSecret.value = result.appSecret
    secretDialogTitle.value = 'App Created Successfully'
    showSecretDialog.value = true
    ElMessage.success('App created. Please save the AppSecret immediately.')
    createAppForm.appName = ''
    createAppForm.callbackUrl = ''
    createAppForm.ttlSeconds = 3600
    await loadApps()
  } catch (error) {
    handleApiError('Failed to create app', error)
  } finally {
    creatingApp.value = false
  }
}

async function handleDeleteApp(row: AdminApp) {
  try {
    await ElMessageBox.confirm(
      `Are you sure you want to delete app "${row.appName}" (${row.appId})? This action cannot be undone.`,
      'Delete App',
      { confirmButtonText: 'Delete', cancelButtonText: 'Cancel', type: 'warning' },
    )
    deletingApp.value = true
    await client.deleteApp(row.appId)
    ElMessage.success('App deleted.')
    await loadApps()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      handleApiError('Failed to delete app', error)
    }
  } finally {
    deletingApp.value = false
  }
}

async function handleResetSecret(row: AdminApp) {
  try {
    await ElMessageBox.confirm(
      `Are you sure you want to reset the secret for "${row.appName}" (${row.appId})? The current secret will become invalid immediately.`,
      'Reset AppSecret',
      { confirmButtonText: 'Reset', cancelButtonText: 'Cancel', type: 'warning' },
    )
    resettingSecret.value = true
    const result = await client.resetAppSecret(row.appId)
    latestCreatedAppSecret.value = result.appSecret
    secretDialogTitle.value = 'AppSecret Reset Successfully'
    showSecretDialog.value = true
    ElMessage.success('AppSecret reset successfully.')
    await loadApps()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      handleApiError('Failed to reset secret', error)
    }
  } finally {
    resettingSecret.value = false
  }
}

async function copySecret(text: string) {
  try {
    await navigator.clipboard.writeText(text)
    ElMessage.success('Secret copied to clipboard.')
  } catch {
    const textarea = document.createElement('textarea')
    textarea.value = text
    textarea.style.position = 'fixed'
    textarea.style.opacity = '0'
    document.body.appendChild(textarea)
    textarea.select()
    document.execCommand('copy')
    document.body.removeChild(textarea)
    ElMessage.success('Secret copied to clipboard.')
  }
}

function fillCallbackForm(app: AdminApp) {
  callbackForm.appId = app.appId
  callbackForm.callbackUrl = app.callbackUrl
  callbackForm.ttlSeconds = 3600
  callbackForm.isActive = app.isActive
  activeTab.value = 'callbacks'
}

async function handleSaveCallback() {
  if (!callbackForm.appId) {
    ElMessage.warning('Please select an app first.')
    return
  }

  savingCallback.value = true
  try {
    await client.updateCallback(callbackForm.appId, callbackForm)
    ElMessage.success('Callback configuration saved.')
    await loadApps()
  } catch (error) {
    handleApiError('Failed to save callback', error)
  } finally {
    savingCallback.value = false
  }
}

async function handleRevokeToken() {
  if (!tokenForm.refreshToken) {
    ElMessage.warning('Please enter a refresh token.')
    return
  }

  revokingToken.value = true
  try {
    await client.revokeRefreshToken(tokenForm.refreshToken)
    ElMessage.success('Refresh token revoked.')
    tokenForm.refreshToken = ''
  } catch (error) {
    handleApiError('Revocation failed', error)
  } finally {
    revokingToken.value = false
  }
}

function handlePageChange(nextPage: number) {
  page.value = nextPage
  void loadUsers()
}

function handlePageSizeChange(nextPageSize: number) {
  pageSize.value = nextPageSize
  page.value = 1
  void loadUsers()
}

async function refreshAll() {
  await Promise.all([loadUsers(), loadApps()])
  ElMessage.success('Data refreshed.')
}

onMounted(() => {
  document.title = appTitle.value
  void restoreSession()
})
</script>

<template>
  <div v-if="checkingSession" class="auth-page">
    <el-card shadow="never" class="auth-card">
      <div class="auth-loading">Checking admin session...</div>
    </el-card>
  </div>

  <div v-else-if="!isAuthenticated" class="auth-page">
    <el-card shadow="never" class="auth-card">
      <template #header>
        <div class="panel-header">
          <span><el-icon style="margin-right: 6px; vertical-align: middle"><Lock /></el-icon>Admin Sign In</span>
        </div>
      </template>

      <el-alert type="info" :closable="false" show-icon style="margin-bottom: 16px">
        <template #title>
          管理后台已切换为同源登录态模式。请直接使用后台账号登录，不再需要填写 AppId 或 AppSecret。
        </template>
      </el-alert>

      <el-form label-position="top" size="small" @submit.prevent="handleLogin">
        <el-form-item label="Username">
          <el-input v-model="loginForm.username" placeholder="Enter admin username" :disabled="loggingIn" size="small">
            <template #prefix><el-icon><User /></el-icon></template>
          </el-input>
        </el-form-item>
        <el-form-item label="Password">
          <el-input
            v-model="loginForm.password"
            show-password
            placeholder="Enter password"
            :disabled="loggingIn"
            size="small"
            @keyup.enter="handleLogin"
          >
            <template #prefix><el-icon><Lock /></el-icon></template>
          </el-input>
        </el-form-item>
        <el-checkbox v-model="loginForm.rememberMe" :disabled="loggingIn" size="small" style="margin-bottom: 16px">
          Remember me for 7 days
        </el-checkbox>
        <el-button type="primary" :icon="Lock" :loading="loggingIn" size="small" style="width: 100%" @click="handleLogin">
          {{ loggingIn ? 'Signing In...' : 'Sign In' }}
        </el-button>
      </el-form>
    </el-card>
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
          <el-icon><component :is="item.icon" /></el-icon>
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
            <el-icon size="18"><Menu /></el-icon>
          </button>
          <span class="header-breadcrumb">{{ currentNavLabel }}</span>
        </div>
        <div class="header-actions">
          <el-button :icon="RefreshRight" circle size="small" @click="refreshAll" />
          <div class="status-badge connected">
            <span class="status-dot" />
            {{ session?.username || 'Authenticated' }}
          </div>
          <el-button :icon="SwitchButton" circle size="small" type="danger" @click="handleLogout" />
        </div>
      </header>

      <main class="content-area">
        <el-alert v-if="showWhitelistWarning" type="warning" :closable="false" show-icon style="margin-bottom: 16px">
          <template #title>
            当前后端尚未配置 `AdminWeb:AdminUsernames` 白名单，任何有效的密码账号都可以登录管理后台。建议尽快收紧部署配置。
          </template>
        </el-alert>

        <!-- Stats Overview -->
        <div class="stats-grid">
          <div class="stat-card">
            <div class="stat-icon blue">
              <el-icon size="20"><User /></el-icon>
            </div>
            <div class="stat-content">
              <div class="stat-value">{{ users.length }}</div>
              <div class="stat-label">Total Users</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon green">
              <el-icon size="20"><Unlock /></el-icon>
            </div>
            <div class="stat-content">
              <div class="stat-value">{{ activeUsersCount }}</div>
              <div class="stat-label">Active Users</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon orange">
              <el-icon size="20"><Connection /></el-icon>
            </div>
            <div class="stat-content">
              <div class="stat-value">{{ apps.length }}</div>
              <div class="stat-label">Registered Apps</div>
            </div>
          </div>
          <div class="stat-card">
            <div class="stat-icon purple">
              <el-icon size="20"><Link /></el-icon>
            </div>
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
              <el-card shadow="never" class="create-card">
                <template #header>
                  <div class="panel-header">
                    <span><el-icon style="margin-right: 6px; vertical-align: middle"><Plus /></el-icon>Create User</span>
                  </div>
                </template>
                <el-form class="compact-form" label-position="top" size="small">
                  <el-form-item label="Username">
                    <el-input v-model="createUserForm.username" placeholder="Enter username" size="small">
                      <template #prefix><el-icon><User /></el-icon></template>
                    </el-input>
                  </el-form-item>
                  <el-form-item label="Password">
                    <el-input v-model="createUserForm.password" show-password placeholder="Enter password" size="small">
                      <template #prefix><el-icon><Lock /></el-icon></template>
                    </el-input>
                  </el-form-item>
                  <el-form-item label="Remark">
                    <el-input v-model="createUserForm.remark" type="textarea" :rows="2" placeholder="Optional remark" size="small" />
                  </el-form-item>
                  <el-button
                    type="primary"
                    size="small"
                    :icon="Plus"
                    :loading="creatingUser"
                    @click="handleCreateUser"
                  >
                    Create User
                  </el-button>
                </el-form>
              </el-card>

              <el-card shadow="never" class="create-card">
                <template #header>
                  <div class="panel-header">
                    <span><el-icon style="margin-right: 6px; vertical-align: middle"><Plus /></el-icon>Create Phone Account</span>
                  </div>
                </template>
                <el-form class="compact-form" label-position="top" size="small">
                  <el-form-item label="Phone Number">
                    <el-input v-model="createPhoneUserForm.phone" placeholder="Enter phone number" size="small">
                      <template #prefix><el-icon><User /></el-icon></template>
                    </el-input>
                  </el-form-item>
                  <el-form-item label="Remark">
                    <el-input v-model="createPhoneUserForm.remark" type="textarea" :rows="2" placeholder="Optional remark" size="small" />
                  </el-form-item>
                  <el-button
                    type="primary"
                    size="small"
                    :icon="Plus"
                    :loading="creatingPhoneUser"
                    @click="handleCreatePhoneUser"
                  >
                    Create Phone Account
                  </el-button>
                </el-form>
              </el-card>
            </div>

            <el-card shadow="never" class="table-card">
              <template #header>
                <div class="panel-header">
                  <span>User List</span>
                  <el-button size="small" :icon="RefreshRight" @click="loadUsers">Refresh</el-button>
                </div>
              </template>

              <div class="filter-bar">
                <el-input v-model="userFilters.username" placeholder="Search by username" clearable size="small">
                  <template #prefix><el-icon><Search /></el-icon></template>
                </el-input>
                <el-input v-model="userFilters.phone" placeholder="Search by phone" clearable size="small">
                  <template #prefix><el-icon><Search /></el-icon></template>
                </el-input>
                <el-button type="primary" size="small" :icon="Search" @click="loadUsers">Search</el-button>
              </div>

              <el-table :data="users" v-loading="loadingUsers" empty-text="No users found" class="data-table" size="small" style="width: 100%">
                <el-table-column prop="username" label="Username" min-width="140" />
                <el-table-column prop="phone" label="Phone" min-width="140" />
                <el-table-column label="Status" width="100">
                  <template #default="{ row }">
                    <el-tag :type="row.isActive ? 'success' : 'danger'" size="small" effect="light">
                      <el-icon style="margin-right: 4px; vertical-align: middle"><component :is="row.isActive ? Unlock : Lock" /></el-icon>
                      {{ row.isActive ? 'Active' : 'Disabled' }}
                    </el-tag>
                  </template>
                </el-table-column>
                <el-table-column prop="remark" label="Remark" min-width="180" show-overflow-tooltip />
                <el-table-column label="Created" min-width="160">
                  <template #default="{ row }">{{ formatDate(row.createdAt) }}</template>
                </el-table-column>
                <el-table-column label="Actions" width="180" fixed="right">
                  <template #default="{ row }">
                    <div class="table-actions">
                      <el-button link type="primary" size="small" :icon="EditPen" @click="handleUpdateRemark(row)">Remark</el-button>
                      <el-button link :type="row.isActive ? 'danger' : 'success'" size="small" @click="handleToggleUserStatus(row)">
                        {{ row.isActive ? 'Disable' : 'Enable' }}
                      </el-button>
                    </div>
                  </template>
                </el-table-column>
              </el-table>

              <div class="pagination-bar">
                <el-pagination
                  background
                  layout="total, sizes, prev, pager, next"
                  :total="userTotal"
                  :page-size="pageSize"
                  :current-page="page"
                  :page-sizes="[10, 20, 50, 100]"
                  size="small"
                  @current-change="handlePageChange"
                  @size-change="handlePageSizeChange"
                />
              </div>
            </el-card>
          </div>
        </div>

        <!-- App Registration -->
        <div v-if="activeTab === 'apps'">
          <div class="split-layout">
            <el-card shadow="never" class="create-card">
              <template #header>
                <div class="panel-header">
                  <span><el-icon style="margin-right: 6px; vertical-align: middle"><Plus /></el-icon>Create App</span>
                </div>
              </template>
              <el-form class="compact-form" label-position="top" size="small">
                <el-form-item label="App Name">
                  <el-input v-model="createAppForm.appName" placeholder="Enter app name" size="small">
                    <template #prefix><el-icon><Connection /></el-icon></template>
                  </el-input>
                </el-form-item>
                <el-form-item label="Initial Callback URL">
                  <el-input v-model="createAppForm.callbackUrl" placeholder="Optional" size="small">
                    <template #prefix><el-icon><Link /></el-icon></template>
                  </el-input>
                </el-form-item>
                <el-form-item label="Callback TTL (seconds)">
                  <el-input-number v-model="createAppForm.ttlSeconds" :min="1" :step="300" size="small" style="width: 100%" />
                </el-form-item>
                <el-button
                  type="primary"
                  size="small"
                  :icon="Plus"
                  :loading="creatingApp"
                  @click="handleCreateApp"
                >
                  Create App
                </el-button>
              </el-form>
            </el-card>

            <el-card shadow="never" class="table-card">
              <template #header>
                <div class="panel-header">
                  <span>App List</span>
                  <el-button size="small" :icon="RefreshRight" @click="loadApps">Refresh</el-button>
                </div>
              </template>

              <el-table :data="apps" v-loading="loadingApps" empty-text="No apps registered" class="data-table" size="small" style="width: 100%">
                <el-table-column prop="appName" label="App Name" min-width="160" />
                <el-table-column prop="appId" label="AppId" min-width="200" show-overflow-tooltip />
                <el-table-column prop="callbackUrl" label="Callback URL" min-width="200" show-overflow-tooltip />
                <el-table-column label="Status" width="90">
                  <template #default="{ row }">
                    <el-tag :type="row.isActive ? 'success' : 'danger'" size="small" effect="light">
                      {{ row.isActive ? 'Active' : 'Disabled' }}
                    </el-tag>
                  </template>
                </el-table-column>
                <el-table-column label="Callback Expires" min-width="160">
                  <template #default="{ row }">{{ formatDate(row.callbackExpiresAt) }}</template>
                </el-table-column>
                <el-table-column label="Actions" width="220" fixed="right">
                  <template #default="{ row }">
                    <div class="table-actions">
                      <el-button link type="primary" size="small" :icon="Setting" @click="fillCallbackForm(row)">Configure</el-button>
                      <el-button link type="warning" size="small" :loading="resettingSecret" @click="handleResetSecret(row)">
                        Reset
                      </el-button>
                      <el-button link type="danger" size="small" :loading="deletingApp" @click="handleDeleteApp(row)">
                        <el-icon><Delete /></el-icon>
                      </el-button>
                    </div>
                  </template>
                </el-table-column>
              </el-table>
            </el-card>
          </div>
        </div>

        <!-- Callback Management -->
        <div v-if="activeTab === 'callbacks'">
          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span><el-icon style="margin-right: 6px; vertical-align: middle"><Link /></el-icon>Callback Configuration</span>
                <el-button size="small" :icon="RefreshRight" @click="loadApps">Refresh Apps</el-button>
              </div>
            </template>

            <el-form label-position="top" class="callback-grid compact-form" size="small">
              <el-form-item label="Select App">
                <el-select v-model="callbackForm.appId" placeholder="Select an app" size="small" style="width: 100%">
                  <el-option
                    v-for="app in apps"
                    :key="app.appId"
                    :label="`${app.appName} (${app.appId})`"
                    :value="app.appId"
                  />
                </el-select>
              </el-form-item>
              <el-form-item label="Callback URL">
                <el-input v-model="callbackForm.callbackUrl" placeholder="Leave empty to clear callback config" size="small">
                  <template #prefix><el-icon><Link /></el-icon></template>
                </el-input>
              </el-form-item>
              <el-form-item label="TTL (seconds)">
                <el-input-number v-model="callbackForm.ttlSeconds" :min="1" :step="300" size="small" style="width: 100%" />
              </el-form-item>
              <el-form-item label="App Status">
                <el-switch
                  v-model="callbackForm.isActive"
                  active-text="Active"
                  inactive-text="Disabled"
                  inline-prompt
                  size="small"
                  style="--el-switch-on-color: #10b981; --el-switch-off-color: #ef4444"
                />
              </el-form-item>
            </el-form>

            <el-alert v-if="selectedApp" type="info" :closable="false" show-icon style="margin-top: 12px">
              <template #title>
                <strong>Selected: {{ selectedApp.appName }}</strong>
              </template>
              Current callback: {{ selectedApp.callbackUrl || 'Not configured' }}, expires: {{ formatDate(selectedApp.callbackExpiresAt) }}
            </el-alert>

            <div class="callback-actions">
              <el-button
                type="primary"
                size="small"
                :icon="Setting"
                :loading="savingCallback"
                @click="handleSaveCallback"
              >
                Save Callback Config
              </el-button>
            </div>
          </el-card>
        </div>

        <!-- Token Management -->
        <div v-if="activeTab === 'tokens'">
          <el-card shadow="never" class="token-panel">
            <template #header>
              <div class="panel-header">
                <span><el-icon style="margin-right: 6px; vertical-align: middle"><Key /></el-icon>Revoke Refresh Token</span>
              </div>
            </template>
            <el-alert
              title="Security Warning"
              type="warning"
              :closable="false"
              show-icon
              style="margin-bottom: 16px"
            >
              Revoking a refresh token will immediately invalidate it. The user will need to re-authenticate.
            </el-alert>
            <el-form class="compact-form" label-position="top" size="small">
              <el-form-item label="Refresh Token">
                <el-input
                  v-model="tokenForm.refreshToken"
                  type="textarea"
                  :rows="4"
                  placeholder="Paste the refresh token to revoke"
                  size="small"
                />
              </el-form-item>
              <el-button
                type="danger"
                size="small"
                :icon="Delete"
                :loading="revokingToken"
                @click="handleRevokeToken"
              >
                Revoke Token
              </el-button>
            </el-form>
          </el-card>
        </div>
      </main>
    </div>

    <!-- Secret Dialog -->
    <el-dialog v-model="showSecretDialog" :title="secretDialogTitle" width="520px" :close-on-click-modal="false" class="compact-dialog">
      <el-alert type="warning" show-icon :closable="false">
        <template #title>
          AppSecret is shown only once. Please copy and save it in a secure location.
        </template>
      </el-alert>
      <div class="secret-dialog-body">
        <code class="secret-text">{{ latestCreatedAppSecret }}</code>
      </div>
      <template #footer>
        <el-button type="primary" size="small" :icon="CopyDocument" @click="copySecret(latestCreatedAppSecret)">
          Copy Secret
        </el-button>
        <el-button size="small" @click="showSecretDialog = false">Close</el-button>
      </template>
    </el-dialog>
  </div>
</template>
