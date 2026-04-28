<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  createAdminApiClient,
  getErrorMessage,
  type AdminApp,
  type AdminCredentials,
  type AdminUser,
} from './services/adminApi'

const STORAGE_KEY = 'quantumzhou-admin-credentials'

function loadSavedCredentials(): AdminCredentials {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    if (saved) {
      const parsed = JSON.parse(saved) as AdminCredentials
      if (parsed.appId && parsed.appSecret) {
        return parsed
      }
    }
  } catch {
    localStorage.removeItem(STORAGE_KEY)
  }
  return { appId: '', appSecret: '' }
}

function saveCredentials(credentials: AdminCredentials) {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(credentials))
  } catch {
    ElMessage.warning('Cannot save credentials to local storage.')
  }
}

function clearSavedCredentials() {
  localStorage.removeItem(STORAGE_KEY)
}

const credentials = reactive<AdminCredentials>(loadSavedCredentials())

const userFilters = reactive({
  username: '',
  phone: '',
})

const createUserForm = reactive({
  username: '',
  password: '',
  displayName: '',
  remark: '',
})

const createPhoneUserForm = reactive({
  phone: '',
  displayName: '',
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

const activeTab = ref('users')
const isConnected = ref(false)
const isConnecting = ref(false)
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
const client = ref<ReturnType<typeof createAdminApiClient> | null>(null)

const selectedApp = computed(() => apps.value.find((item) => item.appId === callbackForm.appId) ?? null)

function formatDate(timestamp?: number | null) {
  if (!timestamp) return '-'
  return new Date(timestamp * 1000).toLocaleString()
}

async function connect() {
  if (!credentials.appId || !credentials.appSecret) {
    ElMessage.warning('Please enter AppId and AppSecret.')
    return
  }

  isConnecting.value = true
  try {
    const nextClient = createAdminApiClient(credentials)
    await nextClient.testConnection()
    client.value = nextClient
    isConnected.value = true
    saveCredentials(credentials)
    ElMessage.success('Connected successfully.')
    await Promise.all([loadUsers(), loadApps()])
  } catch (error) {
    isConnected.value = false
    client.value = null
    ElMessage.error(`Connection failed: ${getErrorMessage(error)}`)
  } finally {
    isConnecting.value = false
  }
}

async function handleClearCredentials() {
  try {
    await ElMessageBox.confirm(
      'Are you sure you want to clear saved credentials?',
      'Confirm Clear',
      { confirmButtonText: 'Confirm', cancelButtonText: 'Cancel', type: 'warning' },
    )
    clearSavedCredentials()
    credentials.appId = ''
    credentials.appSecret = ''
    ElMessage.success('Credentials cleared.')
  } catch {
    // cancelled
  }
}

async function loadUsers() {
  if (!client.value) return

  loadingUsers.value = true
  try {
    const response = await client.value.getUsers({
      username: userFilters.username || undefined,
      phone: userFilters.phone || undefined,
      page: page.value,
      pageSize: pageSize.value,
    })
    users.value = response.items
    userTotal.value = response.total
  } catch (error) {
    ElMessage.error(`Failed to load users: ${getErrorMessage(error)}`)
  } finally {
    loadingUsers.value = false
  }
}

async function loadApps() {
  if (!client.value) return

  loadingApps.value = true
  try {
    apps.value = await client.value.getApps()
  } catch (error) {
    ElMessage.error(`Failed to load apps: ${getErrorMessage(error)}`)
  } finally {
    loadingApps.value = false
  }
}

async function handleCreateUser() {
  if (!client.value) return

  creatingUser.value = true
  try {
    await client.value.createUser(createUserForm)
    ElMessage.success('User created successfully.')
    createUserForm.username = ''
    createUserForm.password = ''
    createUserForm.displayName = ''
    createUserForm.remark = ''
    await loadUsers()
  } catch (error) {
    ElMessage.error(`Failed to create user: ${getErrorMessage(error)}`)
  } finally {
    creatingUser.value = false
  }
}

async function handleCreatePhoneUser() {
  if (!client.value) return

  creatingPhoneUser.value = true
  try {
    await client.value.createPhoneUser(createPhoneUserForm)
    ElMessage.success('Phone account created successfully.')
    createPhoneUserForm.phone = ''
    createPhoneUserForm.displayName = ''
    createPhoneUserForm.remark = ''
    await loadUsers()
  } catch (error) {
    ElMessage.error(`Failed to create phone user: ${getErrorMessage(error)}`)
  } finally {
    creatingPhoneUser.value = false
  }
}

async function handleUpdateRemark(row: AdminUser) {
  if (!client.value) return

  try {
    const result = await ElMessageBox.prompt('Enter new remark', 'Update Remark', {
      inputValue: row.remark,
      confirmButtonText: 'Save',
      cancelButtonText: 'Cancel',
    })
    await client.value.updateUserRemark(row.userId, result.value)
    ElMessage.success('Remark updated.')
    await loadUsers()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(`Failed to update remark: ${getErrorMessage(error)}`)
    }
  }
}

async function handleToggleUserStatus(row: AdminUser) {
  if (!client.value) return

  try {
    await ElMessageBox.confirm(
      `Are you sure you want to ${row.isActive ? 'disable' : 'enable'} user "${row.username}"?`,
      'Confirm Action',
      { confirmButtonText: 'Confirm', cancelButtonText: 'Cancel', type: 'warning' },
    )
    await client.value.updateUserStatus(row.userId, !row.isActive)
    ElMessage.success('User status updated.')
    await loadUsers()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(`Failed to update status: ${getErrorMessage(error)}`)
    }
  }
}

async function handleCreateApp() {
  if (!client.value) return

  creatingApp.value = true
  try {
    const result = await client.value.createApp(createAppForm)
    latestCreatedAppSecret.value = result.appSecret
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

function fillCallbackForm(app: AdminApp) {
  callbackForm.appId = app.appId
  callbackForm.callbackUrl = app.callbackUrl
  callbackForm.ttlSeconds = 3600
  callbackForm.isActive = app.isActive
  activeTab.value = 'callbacks'
}

async function handleSaveCallback() {
  if (!client.value || !callbackForm.appId) {
    ElMessage.warning('Please select an app first.')
    return
  }

  savingCallback.value = true
  try {
    await client.value.updateCallback(callbackForm.appId, callbackForm)
    ElMessage.success('Callback configuration saved.')
    await loadApps()
  } catch (error) {
    ElMessage.error(`Failed to save callback: ${getErrorMessage(error)}`)
  } finally {
    savingCallback.value = false
  }
}

async function handleRevokeToken() {
  if (!client.value || !tokenForm.refreshToken) {
    ElMessage.warning('Please enter a refresh token.')
    return
  }

  revokingToken.value = true
  try {
    await client.value.revokeRefreshToken(tokenForm.refreshToken)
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

onMounted(() => {
  const saved = loadSavedCredentials()
  if (saved.appId && saved.appSecret) {
    connect()
  }
})
</script>

<template>
  <div class="app-shell">
    <header class="hero">
      <div>
        <p class="eyebrow">QuantumZhou.Identity</p>
        <h1>Admin Console</h1>
        <p class="hero-description">
          Manage users, app registrations, callbacks, and revoke refresh tokens.
        </p>
      </div>
      <el-tag :type="isConnected ? 'success' : 'info'" size="large">
        {{ isConnected ? 'Connected' : 'Disconnected' }}
      </el-tag>
    </header>

    <el-card shadow="never" class="panel">
      <template #header>
        <div class="panel-header">
          <span>Authentication</span>
          <div class="header-actions">
            <el-button type="danger" text @click="handleClearCredentials">
              Clear Credentials
            </el-button>
            <el-button type="primary" :loading="isConnecting" @click="connect">
              {{ isConnected ? 'Reconnect' : 'Connect' }}
            </el-button>
          </div>
        </div>
      </template>

      <el-form label-position="top" class="connection-grid">
        <el-form-item label="Admin AppId">
          <el-input v-model="credentials.appId" placeholder="Enter AppId" />
        </el-form-item>
        <el-form-item label="Admin AppSecret">
          <el-input v-model="credentials.appSecret" placeholder="Enter AppSecret" show-password />
        </el-form-item>
      </el-form>
    </el-card>

    <el-tabs v-model="activeTab" class="panel" stretch>
      <el-tab-pane label="User Management" name="users">
        <div class="split-layout">
          <el-card shadow="never">
            <template #header>
              <div class="panel-header"><span>Create User</span></div>
            </template>
            <el-form label-position="top">
              <el-form-item label="Username">
                <el-input v-model="createUserForm.username" />
              </el-form-item>
              <el-form-item label="Password">
                <el-input v-model="createUserForm.password" show-password />
              </el-form-item>
              <el-form-item label="Display Name">
                <el-input v-model="createUserForm.displayName" />
              </el-form-item>
              <el-form-item label="Remark">
                <el-input v-model="createUserForm.remark" type="textarea" :rows="3" />
              </el-form-item>
              <el-button type="primary" :loading="creatingUser" :disabled="!isConnected" @click="handleCreateUser">
                Create User
              </el-button>
            </el-form>
          </el-card>

          <el-card shadow="never">
            <template #header>
              <div class="panel-header"><span>Create Phone Account</span></div>
            </template>
            <el-form label-position="top">
              <el-form-item label="Phone Number">
                <el-input v-model="createPhoneUserForm.phone" placeholder="Enter phone number" />
              </el-form-item>
              <el-form-item label="Display Name">
                <el-input v-model="createPhoneUserForm.displayName" />
              </el-form-item>
              <el-form-item label="Remark">
                <el-input v-model="createPhoneUserForm.remark" type="textarea" :rows="3" />
              </el-form-item>
              <el-button type="primary" :loading="creatingPhoneUser" :disabled="!isConnected" @click="handleCreatePhoneUser">
                Create Phone Account
              </el-button>
            </el-form>
          </el-card>

          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span>User List</span>
                <el-button :disabled="!isConnected" @click="loadUsers">Refresh</el-button>
              </div>
            </template>

            <div class="filter-bar">
              <el-input v-model="userFilters.username" placeholder="Search by username" clearable />
              <el-input v-model="userFilters.phone" placeholder="Search by phone" clearable />
              <el-button type="primary" :disabled="!isConnected" @click="loadUsers">Search</el-button>
            </div>

            <el-table :data="users" v-loading="loadingUsers" empty-text="No data">
              <el-table-column prop="username" label="Username" min-width="140" />
              <el-table-column prop="phone" label="Phone" min-width="140" />
              <el-table-column label="Status" width="100">
                <template #default="{ row }">
                  <el-tag :type="row.isActive ? 'success' : 'danger'" size="small">
                    {{ row.isActive ? 'Active' : 'Disabled' }}
                  </el-tag>
                </template>
              </el-table-column>
              <el-table-column prop="remark" label="Remark" min-width="180" show-overflow-tooltip />
              <el-table-column label="Created" min-width="180">
                <template #default="{ row }">{{ formatDate(row.createdAt) }}</template>
              </el-table-column>
              <el-table-column label="Actions" width="220" fixed="right">
                <template #default="{ row }">
                  <div class="table-actions">
                    <el-button link type="primary" @click="handleUpdateRemark(row)">Remark</el-button>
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
      </el-tab-pane>

      <el-tab-pane label="App Registration" name="apps">
        <div class="split-layout">
          <el-card shadow="never">
            <template #header><div class="panel-header"><span>Create App</span></div></template>
            <el-form label-position="top">
              <el-form-item label="App Name">
                <el-input v-model="createAppForm.appName" />
              </el-form-item>
              <el-form-item label="Initial Callback URL">
                <el-input v-model="createAppForm.callbackUrl" placeholder="Optional" />
              </el-form-item>
              <el-form-item label="Callback TTL (seconds)">
                <el-input-number v-model="createAppForm.ttlSeconds" :min="1" :step="300" />
              </el-form-item>
              <el-button type="primary" :loading="creatingApp" :disabled="!isConnected" @click="handleCreateApp">
                Create App
              </el-button>
            </el-form>

            <el-alert
              v-if="latestCreatedAppSecret"
              class="secret-alert"
              type="warning"
              show-icon
              :closable="false"
              title="AppSecret is shown only once. Please copy and save it immediately."
            >
              <template #default>
                <code>{{ latestCreatedAppSecret }}</code>
              </template>
            </el-alert>
          </el-card>

          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span>App List</span>
                <el-button :disabled="!isConnected" @click="loadApps">Refresh</el-button>
              </div>
            </template>

            <el-table :data="apps" v-loading="loadingApps" empty-text="No apps">
              <el-table-column prop="appName" label="App Name" min-width="160" />
              <el-table-column prop="appId" label="AppId" min-width="220" show-overflow-tooltip />
              <el-table-column prop="callbackUrl" label="Callback URL" min-width="220" show-overflow-tooltip />
              <el-table-column label="Status" width="100">
                <template #default="{ row }">
                  <el-tag :type="row.isActive ? 'success' : 'danger'" size="small">
                    {{ row.isActive ? 'Active' : 'Disabled' }}
                  </el-tag>
                </template>
              </el-table-column>
              <el-table-column label="Callback Expires" min-width="180">
                <template #default="{ row }">{{ formatDate(row.callbackExpiresAt) }}</template>
              </el-table-column>
              <el-table-column label="Actions" width="120" fixed="right">
                <template #default="{ row }">
                  <el-button link type="primary" @click="fillCallbackForm(row)">Configure</el-button>
                </template>
              </el-table-column>
            </el-table>
          </el-card>
        </div>
      </el-tab-pane>

      <el-tab-pane label="Callback Management" name="callbacks">
        <el-card shadow="never">
          <template #header>
            <div class="panel-header">
              <span>Callback Configuration</span>
              <el-button :disabled="!isConnected" @click="loadApps">Refresh Apps</el-button>
            </div>
          </template>

          <el-form label-position="top" class="callback-grid">
            <el-form-item label="Select App">
              <el-select v-model="callbackForm.appId" placeholder="Select an app">
                <el-option
                  v-for="app in apps"
                  :key="app.appId"
                  :label="`${app.appName} (${app.appId})`"
                  :value="app.appId"
                />
              </el-select>
            </el-form-item>
            <el-form-item label="Callback URL">
              <el-input v-model="callbackForm.callbackUrl" placeholder="Leave empty to clear callback config" />
            </el-form-item>
            <el-form-item label="TTL (seconds)">
              <el-input-number v-model="callbackForm.ttlSeconds" :min="1" :step="300" />
            </el-form-item>
            <el-form-item label="App Status">
              <el-switch v-model="callbackForm.isActive" active-text="Active" inactive-text="Disabled" />
            </el-form-item>
          </el-form>

          <el-alert v-if="selectedApp" type="info" :closable="false" show-icon>
            <template #title>Selected: {{ selectedApp.appName }}</template>
            Current callback: {{ selectedApp.callbackUrl || 'Not configured' }}, expires: {{ formatDate(selectedApp.callbackExpiresAt) }}
          </el-alert>

          <div class="callback-actions">
            <el-button type="primary" :loading="savingCallback" :disabled="!isConnected" @click="handleSaveCallback">
              Save Callback Config
            </el-button>
          </div>
        </el-card>
      </el-tab-pane>

      <el-tab-pane label="Token Management" name="tokens">
        <el-card shadow="never" class="token-panel">
          <template #header><div class="panel-header"><span>Revoke Refresh Token</span></div></template>
          <el-form label-position="top">
            <el-form-item label="Refresh Token">
              <el-input v-model="tokenForm.refreshToken" type="textarea" :rows="4" placeholder="Enter refresh token to revoke" />
            </el-form-item>
            <el-button type="danger" :loading="revokingToken" :disabled="!isConnected" @click="handleRevokeToken">
              Revoke Now
            </el-button>
          </el-form>
        </el-card>
      </el-tab-pane>
    </el-tabs>
  </div>
</template>
