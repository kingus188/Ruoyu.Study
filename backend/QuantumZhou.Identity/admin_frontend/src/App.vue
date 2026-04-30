<script setup lang="ts">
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
  saveConnectionConfig,
  loadConnectionConfig,
  clearConnectionConfig,
  type AdminApp,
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
const isConnected = ref(false)
const connectingIdentity = ref(false)
const sidebarOpen = ref(false)
const lastRefreshTime = ref('')

const client = createAdminApiClient()

const connectionForm = reactive({
  serviceUrl: '',
  appId: '',
  appSecret: '',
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

function updateRefreshTime() {
  lastRefreshTime.value = new Date().toLocaleTimeString()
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
    ElMessage.error(`Failed to load users: ${getErrorMessage(error)}`)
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
    ElMessage.error(`Failed to load apps: ${getErrorMessage(error)}`)
  } finally {
    loadingApps.value = false
  }
}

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

function formatDate(timestamp?: number | null) {
  if (!timestamp) return '-'
  return new Date(timestamp * 1000).toLocaleString()
}

async function handleConnect() {
  if (!connectionForm.serviceUrl) {
    ElMessage.warning('Please enter the Identity Service URL.')
    return
  }
  if (!connectionForm.appId) {
    ElMessage.warning('Please enter the AppId.')
    return
  }
  if (!connectionForm.appSecret) {
    ElMessage.warning('Please enter the AppSecret.')
    return
  }

  connectingIdentity.value = true
  try {
    client.configure({
      serviceUrl: connectionForm.serviceUrl,
      appId: connectionForm.appId,
      appSecret: connectionForm.appSecret,
    })
    await client.testConnection()
    isConnected.value = true
    saveConnectionConfig({
      serviceUrl: connectionForm.serviceUrl,
      appId: connectionForm.appId,
      appSecret: connectionForm.appSecret,
    })
    ElMessage.success('Connected to Identity Service successfully.')
    await Promise.all([loadUsers(), loadApps()])
  } catch (error) {
    isConnected.value = false
    ElMessage.error(`Connection failed: ${getErrorMessage(error)}`)
  } finally {
    connectingIdentity.value = false
  }
}

function handleDisconnect() {
  isConnected.value = false
  users.value = []
  apps.value = []
  userTotal.value = 0
  clearConnectionConfig()
  connectionForm.appSecret = ''
  ElMessage.info('Disconnected from Identity Service.')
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
    ElMessage.error(`Failed to create user: ${getErrorMessage(error)}`)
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
    ElMessage.error(`Failed to create phone user: ${getErrorMessage(error)}`)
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
      ElMessage.error(`Failed to update remark: ${getErrorMessage(error)}`)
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
      ElMessage.error(`Failed to update status: ${getErrorMessage(error)}`)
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
    ElMessage.error(`Failed to create app: ${getErrorMessage(error)}`)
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
      ElMessage.error(`Failed to delete app: ${getErrorMessage(error)}`)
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
      ElMessage.error(`Failed to reset secret: ${getErrorMessage(error)}`)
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
    ElMessage.error(`Failed to save callback: ${getErrorMessage(error)}`)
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
    ElMessage.error(`Revocation failed: ${getErrorMessage(error)}`)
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
  const saved = loadConnectionConfig()
  if (saved) {
    connectionForm.serviceUrl = saved.serviceUrl
    connectionForm.appId = saved.appId
    connectionForm.appSecret = saved.appSecret
    void handleConnect()
  }
})
</script>

<template>
  <div class="admin-layout">
    <!-- Sidebar -->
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
        <div>QuantumZhou.Identity</div>
        <div style="margin-top: 4px; opacity: 0.7">v1.0.0</div>
      </div>
    </aside>

    <!-- Main Content -->
    <div class="main-content">
      <!-- Top Header -->
      <header class="top-header">
        <div style="display: flex; align-items: center; gap: 12px">
          <button class="mobile-toggle" @click="sidebarOpen = !sidebarOpen">
            <el-icon size="20"><Menu /></el-icon>
          </button>
          <span class="header-breadcrumb">{{ isConnected ? currentNavLabel : 'Connect to Service' }}</span>
        </div>
        <div class="header-actions">
          <el-button
            v-if="isConnected"
            :icon="RefreshRight"
            circle
            size="small"
            @click="refreshAll"
          />
          <div class="status-badge" :class="isConnected ? 'connected' : 'disconnected'">
            <span class="status-dot" />
            {{ isConnected ? 'Connected' : 'Disconnected' }}
          </div>
          <el-button
            v-if="isConnected"
            :icon="SwitchButton"
            circle
            size="small"
            type="danger"
            @click="handleDisconnect"
          />
        </div>
      </header>

      <!-- Content Area -->
      <main class="content-area">
        <!-- Connection Configuration (shown when not connected) -->
        <div v-if="!isConnected" class="connection-panel-wrapper">
          <el-card shadow="never" class="connection-card">
            <template #header>
              <div class="panel-header">
                <span><el-icon style="margin-right: 6px; vertical-align: middle"><Connection /></el-icon>Connect to Identity Service</span>
              </div>
            </template>

            <el-alert
              type="info"
              :closable="false"
              show-icon
              style="margin-bottom: 20px"
            >
              <template #title>
                Enter the Identity Service URL and an App's credentials (AppId + AppSecret) to connect. The app must be registered and active in the Identity Service.
              </template>
            </el-alert>

            <el-form label-position="top" size="default">
              <el-form-item label="Service URL">
                <el-input
                  v-model="connectionForm.serviceUrl"
                  placeholder="http://localhost:5002"
                  :disabled="connectingIdentity"
                >
                  <template #prefix><el-icon><Link /></el-icon></template>
                </el-input>
              </el-form-item>
              <el-form-item label="AppId">
                <el-input
                  v-model="connectionForm.appId"
                  placeholder="Enter your AppId"
                  :disabled="connectingIdentity"
                >
                  <template #prefix><el-icon><Key /></el-icon></template>
                </el-input>
              </el-form-item>
              <el-form-item label="AppSecret">
                <el-input
                  v-model="connectionForm.appSecret"
                  show-password
                  placeholder="Enter your AppSecret"
                  :disabled="connectingIdentity"
                >
                  <template #prefix><el-icon><Lock /></el-icon></template>
                </el-input>
              </el-form-item>
              <el-button
                type="primary"
                :icon="Connection"
                :loading="connectingIdentity"
                style="width: 100%"
                @click="handleConnect"
              >
                {{ connectingIdentity ? 'Connecting...' : 'Connect' }}
              </el-button>
            </el-form>
          </el-card>
        </div>

        <!-- Connected Content -->
        <template v-if="isConnected">
          <!-- Stats Overview -->
          <div class="stats-grid">
            <div class="stat-card">
              <div class="stat-icon blue">
                <el-icon size="24"><User /></el-icon>
              </div>
              <div class="stat-content">
                <div class="stat-value">{{ users.length }}</div>
                <div class="stat-label">Total Users</div>
              </div>
            </div>
            <div class="stat-card">
              <div class="stat-icon green">
                <el-icon size="24"><Unlock /></el-icon>
              </div>
              <div class="stat-content">
                <div class="stat-value">{{ activeUsersCount }}</div>
                <div class="stat-label">Active Users</div>
              </div>
            </div>
            <div class="stat-card">
              <div class="stat-icon orange">
                <el-icon size="24"><Connection /></el-icon>
              </div>
              <div class="stat-content">
                <div class="stat-value">{{ apps.length }}</div>
                <div class="stat-label">Registered Apps</div>
              </div>
            </div>
            <div class="stat-card">
              <div class="stat-icon purple">
                <el-icon size="24"><Link /></el-icon>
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
                  <el-form label-position="top" size="default">
                    <el-form-item label="Username">
                      <el-input v-model="createUserForm.username" placeholder="Enter username">
                        <template #prefix><el-icon><User /></el-icon></template>
                      </el-input>
                    </el-form-item>
                    <el-form-item label="Password">
                      <el-input v-model="createUserForm.password" show-password placeholder="Enter password">
                        <template #prefix><el-icon><Lock /></el-icon></template>
                      </el-input>
                    </el-form-item>
                    <el-form-item label="Remark">
                      <el-input v-model="createUserForm.remark" type="textarea" :rows="2" placeholder="Optional remark" />
                    </el-form-item>
                    <el-button
                      type="primary"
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
                  <el-form label-position="top" size="default">
                    <el-form-item label="Phone Number">
                      <el-input v-model="createPhoneUserForm.phone" placeholder="Enter phone number">
                        <template #prefix><el-icon><User /></el-icon></template>
                      </el-input>
                    </el-form-item>
                    <el-form-item label="Remark">
                      <el-input v-model="createPhoneUserForm.remark" type="textarea" :rows="2" placeholder="Optional remark" />
                    </el-form-item>
                    <el-button
                      type="primary"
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
                    <el-button :icon="RefreshRight" @click="loadUsers">Refresh</el-button>
                  </div>
                </template>

                <div class="filter-bar">
                  <el-input v-model="userFilters.username" placeholder="Search by username" clearable>
                    <template #prefix><el-icon><Search /></el-icon></template>
                  </el-input>
                  <el-input v-model="userFilters.phone" placeholder="Search by phone" clearable>
                    <template #prefix><el-icon><Search /></el-icon></template>
                  </el-input>
                  <el-button type="primary" :icon="Search" @click="loadUsers">Search</el-button>
                </div>

                <el-table :data="users" v-loading="loadingUsers" empty-text="No users found" style="width: 100%">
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
                  <el-table-column label="Created" min-width="180">
                    <template #default="{ row }">{{ formatDate(row.createdAt) }}</template>
                  </el-table-column>
                  <el-table-column label="Actions" width="200" fixed="right">
                    <template #default="{ row }">
                      <div class="table-actions">
                        <el-button link type="primary" :icon="EditPen" @click="handleUpdateRemark(row)">Remark</el-button>
                        <el-divider direction="vertical" />
                        <el-button link :type="row.isActive ? 'danger' : 'success'" @click="handleToggleUserStatus(row)">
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
              <el-card shadow="never">
                <template #header>
                  <div class="panel-header">
                    <span><el-icon style="margin-right: 6px; vertical-align: middle"><Plus /></el-icon>Create App</span>
                  </div>
                </template>
                <el-form label-position="top">
                  <el-form-item label="App Name">
                    <el-input v-model="createAppForm.appName" placeholder="Enter app name">
                      <template #prefix><el-icon><Connection /></el-icon></template>
                    </el-input>
                  </el-form-item>
                  <el-form-item label="Initial Callback URL">
                    <el-input v-model="createAppForm.callbackUrl" placeholder="Optional">
                      <template #prefix><el-icon><Link /></el-icon></template>
                    </el-input>
                  </el-form-item>
                  <el-form-item label="Callback TTL (seconds)">
                    <el-input-number v-model="createAppForm.ttlSeconds" :min="1" :step="300" style="width: 100%" />
                  </el-form-item>
                  <el-button
                    type="primary"
                    :icon="Plus"
                    :loading="creatingApp"
                    @click="handleCreateApp"
                  >
                    Create App
                  </el-button>
                </el-form>
              </el-card>

              <el-card shadow="never">
                <template #header>
                  <div class="panel-header">
                    <span>App List</span>
                    <el-button :icon="RefreshRight" @click="loadApps">Refresh</el-button>
                  </div>
                </template>

                <el-table :data="apps" v-loading="loadingApps" empty-text="No apps registered" style="width: 100%">
                  <el-table-column prop="appName" label="App Name" min-width="160" />
                  <el-table-column prop="appId" label="AppId" min-width="220" show-overflow-tooltip />
                  <el-table-column prop="callbackUrl" label="Callback URL" min-width="220" show-overflow-tooltip />
                  <el-table-column label="Status" width="100">
                    <template #default="{ row }">
                      <el-tag :type="row.isActive ? 'success' : 'danger'" size="small" effect="light">
                        {{ row.isActive ? 'Active' : 'Disabled' }}
                      </el-tag>
                    </template>
                  </el-table-column>
                  <el-table-column label="Callback Expires" min-width="180">
                    <template #default="{ row }">{{ formatDate(row.callbackExpiresAt) }}</template>
                  </el-table-column>
                  <el-table-column label="Actions" width="260" fixed="right">
                    <template #default="{ row }">
                      <div class="table-actions">
                        <el-button link type="primary" :icon="Setting" @click="fillCallbackForm(row)">Configure</el-button>
                        <el-divider direction="vertical" />
                        <el-button link type="warning" :loading="resettingSecret" @click="handleResetSecret(row)">
                          Reset
                        </el-button>
                        <el-divider direction="vertical" />
                        <el-button link type="danger" :loading="deletingApp" @click="handleDeleteApp(row)">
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
                  <el-button :icon="RefreshRight" @click="loadApps">Refresh Apps</el-button>
                </div>
              </template>

              <el-form label-position="top" class="callback-grid">
                <el-form-item label="Select App">
                  <el-select v-model="callbackForm.appId" placeholder="Select an app" style="width: 100%">
                    <el-option
                      v-for="app in apps"
                      :key="app.appId"
                      :label="`${app.appName} (${app.appId})`"
                      :value="app.appId"
                    />
                  </el-select>
                </el-form-item>
                <el-form-item label="Callback URL">
                  <el-input v-model="callbackForm.callbackUrl" placeholder="Leave empty to clear callback config">
                    <template #prefix><el-icon><Link /></el-icon></template>
                  </el-input>
                </el-form-item>
                <el-form-item label="TTL (seconds)">
                  <el-input-number v-model="callbackForm.ttlSeconds" :min="1" :step="300" style="width: 100%" />
                </el-form-item>
                <el-form-item label="App Status">
                  <el-switch
                    v-model="callbackForm.isActive"
                    active-text="Active"
                    inactive-text="Disabled"
                    inline-prompt
                    style="--el-switch-on-color: #10b981; --el-switch-off-color: #ef4444"
                  />
                </el-form-item>
              </el-form>

              <el-alert v-if="selectedApp" type="info" :closable="false" show-icon>
                <template #title>
                  <strong>Selected: {{ selectedApp.appName }}</strong>
                </template>
                Current callback: {{ selectedApp.callbackUrl || 'Not configured' }}, expires: {{ formatDate(selectedApp.callbackExpiresAt) }}
              </el-alert>

              <div class="callback-actions">
                <el-button
                  type="primary"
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
                style="margin-bottom: 20px"
              >
                Revoking a refresh token will immediately invalidate it. The user will need to re-authenticate.
              </el-alert>
              <el-form label-position="top">
                <el-form-item label="Refresh Token">
                  <el-input
                    v-model="tokenForm.refreshToken"
                    type="textarea"
                    :rows="4"
                    placeholder="Paste the refresh token to revoke"
                  />
                </el-form-item>
                <el-button
                  type="danger"
                  :icon="Delete"
                  :loading="revokingToken"
                  @click="handleRevokeToken"
                >
                  Revoke Token
                </el-button>
              </el-form>
            </el-card>
          </div>
        </template>
      </main>
    </div>

    <!-- Secret Dialog -->
    <el-dialog v-model="showSecretDialog" :title="secretDialogTitle" width="560px" :close-on-click-modal="false">
      <el-alert type="warning" show-icon :closable="false">
        <template #title>
          AppSecret is shown only once. Please copy and save it in a secure location.
        </template>
      </el-alert>
      <div class="secret-dialog-body">
        <code class="secret-text">{{ latestCreatedAppSecret }}</code>
      </div>
      <template #footer>
        <el-button type="primary" :icon="CopyDocument" @click="copySecret(latestCreatedAppSecret)">
          Copy Secret
        </el-button>
        <el-button @click="showSecretDialog = false">Close</el-button>
      </template>
    </el-dialog>
  </div>
</template>
