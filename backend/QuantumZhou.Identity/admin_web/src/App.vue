<script setup lang="ts">
import { computed, onMounted, reactive, ref } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import {
  createAdminApiClient,
  getErrorMessage,
  type AdminApp,
  type AdminConnectionSettings,
  type AdminUser,
} from './services/adminApi'

const STORAGE_KEY = 'quantumzhou-admin-credentials'

function loadSavedCredentials(): AdminConnectionSettings {
  try {
    const saved = localStorage.getItem(STORAGE_KEY)
    if (saved) {
      const parsed = JSON.parse(saved) as AdminConnectionSettings
      if (parsed.baseUrl && parsed.appId && parsed.appSecret) {
        return parsed
      }
    }
  } catch {
    localStorage.removeItem(STORAGE_KEY)
  }
  return {
    baseUrl: window.location.origin.replace(/:\d+$/, ':5010'),
    appId: '',
    appSecret: '',
  }
}

function saveCredentials(settings: AdminConnectionSettings) {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(settings))
  } catch {
    ElMessage.warning('无法保存凭据到本地存储。')
  }
}

function clearSavedCredentials() {
  localStorage.removeItem(STORAGE_KEY)
}

const connectionForm = reactive<AdminConnectionSettings>(loadSavedCredentials())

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
  if (!timestamp) {
    return '-'
  }

  return new Date(timestamp * 1000).toLocaleString()
}

async function connect() {
  if (!connectionForm.baseUrl || !connectionForm.appId || !connectionForm.appSecret) {
    ElMessage.warning('请先填写管理 API 地址、AppId 和 AppSecret。')
    return
  }

  isConnecting.value = true
  try {
    const nextClient = createAdminApiClient(connectionForm)
    await nextClient.testConnection()
    client.value = nextClient
    isConnected.value = true
    saveCredentials(connectionForm)
    ElMessage.success('连接成功，凭据已保存。')
    await Promise.all([loadUsers(), loadApps()])
  } catch (error) {
    isConnected.value = false
    client.value = null
    ElMessage.error(`连接失败：${getErrorMessage(error)}`)
  } finally {
    isConnecting.value = false
  }
}

async function handleClearCredentials() {
  try {
    await ElMessageBox.confirm(
      '确定要清除已保存的凭据吗？清除后需要重新输入。',
      '确认清除',
      {
        confirmButtonText: '确认',
        cancelButtonText: '取消',
        type: 'warning',
      },
    )
    clearSavedCredentials()
    connectionForm.appId = ''
    connectionForm.appSecret = ''
    ElMessage.success('已清除保存的凭据。')
  } catch {
    // 用户取消
  }
}

async function loadUsers() {
  if (!client.value) {
    return
  }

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
    ElMessage.error(`加载用户失败：${getErrorMessage(error)}`)
  } finally {
    loadingUsers.value = false
  }
}

async function loadApps() {
  if (!client.value) {
    return
  }

  loadingApps.value = true
  try {
    apps.value = await client.value.getApps()
  } catch (error) {
    ElMessage.error(`加载应用失败：${getErrorMessage(error)}`)
  } finally {
    loadingApps.value = false
  }
}

async function handleCreateUser() {
  if (!client.value) {
    return
  }

  creatingUser.value = true
  try {
    await client.value.createUser(createUserForm)
    ElMessage.success('用户创建成功。')
    createUserForm.username = ''
    createUserForm.password = ''
    createUserForm.displayName = ''
    createUserForm.remark = ''
    await loadUsers()
  } catch (error) {
    ElMessage.error(`创建用户失败：${getErrorMessage(error)}`)
  } finally {
    creatingUser.value = false
  }
}

async function handleCreatePhoneUser() {
  if (!client.value) {
    return
  }

  creatingPhoneUser.value = true
  try {
    await client.value.createPhoneUser(createPhoneUserForm)
    ElMessage.success('手机号账号创建成功。')
    createPhoneUserForm.phone = ''
    createPhoneUserForm.displayName = ''
    createPhoneUserForm.remark = ''
    await loadUsers()
  } catch (error) {
    ElMessage.error(`创建手机号账号失败：${getErrorMessage(error)}`)
  } finally {
    creatingPhoneUser.value = false
  }
}

async function handleUpdateRemark(row: AdminUser) {
  if (!client.value) {
    return
  }

  try {
    const result = await ElMessageBox.prompt('请输入新的备注', '更新备注', {
      inputValue: row.remark,
      confirmButtonText: '保存',
      cancelButtonText: '取消',
    })

    await client.value.updateUserRemark(row.userId, result.value)
    ElMessage.success('备注已更新。')
    await loadUsers()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(`更新备注失败：${getErrorMessage(error)}`)
    }
  }
}

async function handleToggleUserStatus(row: AdminUser) {
  if (!client.value) {
    return
  }

  try {
    await ElMessageBox.confirm(
      `确定要${row.isActive ? '禁用' : '启用'}用户"${row.username}"吗？`,
      '确认操作',
      {
        confirmButtonText: '确认',
        cancelButtonText: '取消',
        type: 'warning',
      },
    )

    await client.value.updateUserStatus(row.userId, !row.isActive)
    ElMessage.success('用户状态已更新。')
    await loadUsers()
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(`更新状态失败：${getErrorMessage(error)}`)
    }
  }
}

async function handleCreateApp() {
  if (!client.value) {
    return
  }

  creatingApp.value = true
  try {
    const result = await client.value.createApp(createAppForm)
    latestCreatedAppSecret.value = result.appSecret
    ElMessage.success('应用已创建，请立即保存 AppSecret。')
    createAppForm.appName = ''
    createAppForm.callbackUrl = ''
    createAppForm.ttlSeconds = 3600
    await loadApps()
  } catch (error) {
    ElMessage.error(`创建应用失败：${getErrorMessage(error)}`)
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
    ElMessage.warning('请先选择应用。')
    return
  }

  savingCallback.value = true
  try {
    await client.value.updateCallback(callbackForm.appId, callbackForm)
    ElMessage.success('回调配置已保存。')
    await loadApps()
  } catch (error) {
    ElMessage.error(`保存回调失败：${getErrorMessage(error)}`)
  } finally {
    savingCallback.value = false
  }
}

async function handleRevokeToken() {
  if (!client.value || !tokenForm.refreshToken) {
    ElMessage.warning('请输入刷新令牌。')
    return
  }

  revokingToken.value = true
  try {
    await client.value.revokeRefreshToken(tokenForm.refreshToken)
    ElMessage.success('刷新令牌已吊销。')
    tokenForm.refreshToken = ''
  } catch (error) {
    ElMessage.error(`吊销失败：${getErrorMessage(error)}`)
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
        <h1>管理员 Web 控制台</h1>
        <p class="hero-description">
          用浏览器完成用户管理、应用注册、回调地址管理与刷新令牌吊销。
        </p>
      </div>
      <el-tag :type="isConnected ? 'success' : 'info'" size="large">
        {{ isConnected ? '已连接管理 API' : '未连接' }}
      </el-tag>
    </header>

    <el-card shadow="never" class="panel">
      <template #header>
        <div class="panel-header">
          <span>连接配置</span>
          <div class="header-actions">
            <el-button type="danger" text @click="handleClearCredentials">
              清除凭据
            </el-button>
            <el-button type="primary" :loading="isConnecting" @click="connect">
              {{ isConnected ? '重新连接' : '连接' }}
            </el-button>
          </div>
        </div>
      </template>

      <el-form label-position="top" class="connection-grid">
        <el-form-item label="管理 API 地址">
          <el-input v-model="connectionForm.baseUrl" placeholder="http://localhost:5010" />
        </el-form-item>
        <el-form-item label="管理员 AppId">
          <el-input v-model="connectionForm.appId" placeholder="请输入 AppId" />
        </el-form-item>
        <el-form-item label="管理员 AppSecret">
          <el-input
            v-model="connectionForm.appSecret"
            placeholder="请输入 AppSecret"
            show-password
          />
        </el-form-item>
      </el-form>
    </el-card>

    <el-tabs v-model="activeTab" class="panel" stretch>
      <el-tab-pane label="用户管理" name="users">
        <div class="split-layout">
          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span>创建用户</span>
              </div>
            </template>
            <el-form label-position="top">
              <el-form-item label="用户名">
                <el-input v-model="createUserForm.username" />
              </el-form-item>
              <el-form-item label="密码">
                <el-input v-model="createUserForm.password" show-password />
              </el-form-item>
              <el-form-item label="显示名称">
                <el-input v-model="createUserForm.displayName" />
              </el-form-item>
              <el-form-item label="备注">
                <el-input v-model="createUserForm.remark" type="textarea" :rows="3" />
              </el-form-item>
              <el-button type="primary" :loading="creatingUser" :disabled="!isConnected" @click="handleCreateUser">
                创建用户
              </el-button>
            </el-form>
          </el-card>

          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span>创建手机号账号</span>
              </div>
            </template>
            <el-form label-position="top">
              <el-form-item label="手机号">
                <el-input v-model="createPhoneUserForm.phone" placeholder="请输入手机号" />
              </el-form-item>
              <el-form-item label="显示名称">
                <el-input v-model="createPhoneUserForm.displayName" />
              </el-form-item>
              <el-form-item label="备注">
                <el-input v-model="createPhoneUserForm.remark" type="textarea" :rows="3" />
              </el-form-item>
              <el-button type="primary" :loading="creatingPhoneUser" :disabled="!isConnected" @click="handleCreatePhoneUser">
                创建手机号账号
              </el-button>
            </el-form>
          </el-card>

          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span>用户列表</span>
                <el-button :disabled="!isConnected" @click="loadUsers">刷新</el-button>
              </div>
            </template>

            <div class="filter-bar">
              <el-input v-model="userFilters.username" placeholder="按用户名查询" clearable />
              <el-input v-model="userFilters.phone" placeholder="按手机号查询" clearable />
              <el-button type="primary" :disabled="!isConnected" @click="loadUsers">查询</el-button>
            </div>

            <el-table :data="users" v-loading="loadingUsers" empty-text="暂无数据">
              <el-table-column prop="username" label="用户名" min-width="140" />
              <el-table-column prop="phone" label="手机号" min-width="140" />
              <el-table-column label="状态" width="100">
                <template #default="{ row }">
                  <el-tag :type="row.isActive ? 'success' : 'danger'">
                    {{ row.isActive ? '启用' : '禁用' }}
                  </el-tag>
                </template>
              </el-table-column>
              <el-table-column prop="remark" label="备注" min-width="180" show-overflow-tooltip />
              <el-table-column label="创建时间" min-width="180">
                <template #default="{ row }">
                  {{ formatDate(row.createdAt) }}
                </template>
              </el-table-column>
              <el-table-column label="操作" width="220" fixed="right">
                <template #default="{ row }">
                  <div class="table-actions">
                    <el-button link type="primary" @click="handleUpdateRemark(row)">备注</el-button>
                    <el-button link :type="row.isActive ? 'danger' : 'success'" @click="handleToggleUserStatus(row)">
                      {{ row.isActive ? '禁用' : '启用' }}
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

      <el-tab-pane label="应用注册" name="apps">
        <div class="split-layout">
          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span>创建应用</span>
              </div>
            </template>
            <el-form label-position="top">
              <el-form-item label="应用名称">
                <el-input v-model="createAppForm.appName" />
              </el-form-item>
              <el-form-item label="初始回调地址">
                <el-input v-model="createAppForm.callbackUrl" placeholder="可选" />
              </el-form-item>
              <el-form-item label="回调有效期（秒）">
                <el-input-number v-model="createAppForm.ttlSeconds" :min="1" :step="300" />
              </el-form-item>
              <el-button type="primary" :loading="creatingApp" :disabled="!isConnected" @click="handleCreateApp">
                创建应用
              </el-button>
            </el-form>

            <el-alert
              v-if="latestCreatedAppSecret"
              class="secret-alert"
              type="warning"
              show-icon
              :closable="false"
              title="AppSecret 仅显示一次，请立即复制保存"
            >
              <template #default>
                <code>{{ latestCreatedAppSecret }}</code>
              </template>
            </el-alert>
          </el-card>

          <el-card shadow="never">
            <template #header>
              <div class="panel-header">
                <span>应用列表</span>
                <el-button :disabled="!isConnected" @click="loadApps">刷新</el-button>
              </div>
            </template>

            <el-table :data="apps" v-loading="loadingApps" empty-text="暂无应用">
              <el-table-column prop="appName" label="应用名称" min-width="160" />
              <el-table-column prop="appId" label="AppId" min-width="220" show-overflow-tooltip />
              <el-table-column prop="callbackUrl" label="回调地址" min-width="220" show-overflow-tooltip />
              <el-table-column label="状态" width="100">
                <template #default="{ row }">
                  <el-tag :type="row.isActive ? 'success' : 'danger'">
                    {{ row.isActive ? '启用' : '禁用' }}
                  </el-tag>
                </template>
              </el-table-column>
              <el-table-column label="回调到期" min-width="180">
                <template #default="{ row }">
                  {{ formatDate(row.callbackExpiresAt) }}
                </template>
              </el-table-column>
              <el-table-column label="操作" width="120" fixed="right">
                <template #default="{ row }">
                  <el-button link type="primary" @click="fillCallbackForm(row)">配置回调</el-button>
                </template>
              </el-table-column>
            </el-table>
          </el-card>
        </div>
      </el-tab-pane>

      <el-tab-pane label="回调管理" name="callbacks">
        <el-card shadow="never">
          <template #header>
            <div class="panel-header">
              <span>回调配置</span>
              <el-button :disabled="!isConnected" @click="loadApps">刷新应用列表</el-button>
            </div>
          </template>

          <el-form label-position="top" class="callback-grid">
            <el-form-item label="选择应用">
              <el-select v-model="callbackForm.appId" placeholder="请选择应用">
                <el-option
                  v-for="app in apps"
                  :key="app.appId"
                  :label="`${app.appName} (${app.appId})`"
                  :value="app.appId"
                />
              </el-select>
            </el-form-item>
            <el-form-item label="回调地址">
              <el-input v-model="callbackForm.callbackUrl" placeholder="留空表示清空回调配置" />
            </el-form-item>
            <el-form-item label="有效期（秒）">
              <el-input-number v-model="callbackForm.ttlSeconds" :min="1" :step="300" />
            </el-form-item>
            <el-form-item label="应用状态">
              <el-switch
                v-model="callbackForm.isActive"
                active-text="启用"
                inactive-text="禁用"
              />
            </el-form-item>
          </el-form>

          <el-alert v-if="selectedApp" type="info" :closable="false" show-icon>
            <template #title>
              当前选中应用：{{ selectedApp.appName }}
            </template>
            当前回调：{{ selectedApp.callbackUrl || '未配置' }}，到期时间：{{ formatDate(selectedApp.callbackExpiresAt) }}
          </el-alert>

          <div class="callback-actions">
            <el-button type="primary" :loading="savingCallback" :disabled="!isConnected" @click="handleSaveCallback">
              保存回调配置
            </el-button>
          </div>
        </el-card>
      </el-tab-pane>

      <el-tab-pane label="令牌管理" name="tokens">
        <el-card shadow="never" class="token-panel">
          <template #header>
            <div class="panel-header">
              <span>吊销刷新令牌</span>
            </div>
          </template>
          <el-form label-position="top">
            <el-form-item label="Refresh Token">
              <el-input
                v-model="tokenForm.refreshToken"
                type="textarea"
                :rows="4"
                placeholder="请输入待吊销的刷新令牌"
              />
            </el-form-item>
            <el-button type="danger" :loading="revokingToken" :disabled="!isConnected" @click="handleRevokeToken">
              立即吊销
            </el-button>
          </el-form>
        </el-card>
      </el-tab-pane>
    </el-tabs>
  </div>
</template>
