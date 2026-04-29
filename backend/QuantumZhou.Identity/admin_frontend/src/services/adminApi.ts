import axios, { type AxiosInstance } from 'axios'

export interface AdminPagedResponse<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

export interface AdminUser {
  userId: string
  username: string
  phone: string
  isActive: boolean
  remark: string
  createdAt: number
  displayName: string
}

export interface AdminApp {
  appId: string
  appName: string
  callbackUrl: string
  callbackExpiresAt: number | null
  isActive: boolean
  createdAt: number
}

export interface AdminCreateUserRequest {
  username: string
  password: string
  displayName?: string
  remark?: string
}

export interface AdminCreatePhoneUserRequest {
  phone: string
  displayName?: string
  remark?: string
}

export interface AdminCreateAppRequest {
  appName: string
  callbackUrl?: string
  ttlSeconds: number
}

export interface AdminUpdateCallbackRequest {
  callbackUrl?: string
  ttlSeconds: number
  isActive: boolean
}

export interface ConnectionConfig {
  serviceUrl: string
  appId: string
  appSecret: string
}

const STORAGE_KEY = 'qz_identity_admin_config'

class AdminApiClient {
  private client: AxiosInstance
  private _appId = ''
  private _appSecret = ''

  constructor() {
    this.client = axios.create({
      timeout: 15000,
    })

    this.client.interceptors.request.use((config) => {
      if (this._appId) {
        config.headers['X-Admin-AppId'] = this._appId
      }
      if (this._appSecret) {
        config.headers['X-Admin-AppSecret'] = this._appSecret
      }
      return config
    })
  }

  configure(config: ConnectionConfig) {
    const baseUrl = config.serviceUrl.replace(/\/+$/, '')
    this.client.defaults.baseURL = baseUrl
    this._appId = config.appId
    this._appSecret = config.appSecret
  }

  getConnectionConfig(): ConnectionConfig {
    return {
      serviceUrl: this.client.defaults.baseURL || '',
      appId: this._appId,
      appSecret: this._appSecret,
    }
  }

  async testConnection(): Promise<void> {
    await this.client.get<AdminApp[]>('/api/admin/apps')
  }

  async getUsers(params: { username?: string; phone?: string; page?: number; pageSize?: number }) {
    const response = await this.client.get<AdminPagedResponse<AdminUser>>('/api/admin/users', { params })
    return response.data
  }

  async createUser(payload: AdminCreateUserRequest) {
    const response = await this.client.post<AdminUser>('/api/admin/users', payload)
    return response.data
  }

  async createPhoneUser(payload: AdminCreatePhoneUserRequest) {
    const response = await this.client.post<AdminUser>('/api/admin/users/phone', payload)
    return response.data
  }

  async updateUserRemark(userId: string, remark: string) {
    await this.client.patch(`/api/admin/users/${userId}/remark`, { remark })
  }

  async updateUserStatus(userId: string, isActive: boolean) {
    await this.client.patch(`/api/admin/users/${userId}/status`, { isActive })
  }

  async getApps() {
    const response = await this.client.get<AdminApp[]>('/api/admin/apps')
    return response.data
  }

  async createApp(payload: AdminCreateAppRequest) {
    const response = await this.client.post<{
      appId: string
      appSecret: string
      appName: string
      callbackUrl: string
      callbackExpiresAt: number | null
    }>('/api/admin/apps', payload)
    return response.data
  }

  async updateCallback(appId: string, payload: AdminUpdateCallbackRequest) {
    await this.client.put(`/api/admin/apps/${appId}/callback`, payload)
  }

  async deleteApp(appId: string) {
    await this.client.delete(`/api/admin/apps/${appId}`)
  }

  async resetAppSecret(appId: string) {
    const response = await this.client.post<{
      appId: string
      appSecret: string
      appName: string
      callbackUrl: string
      callbackExpiresAt: number | null
    }>(`/api/admin/apps/${appId}/reset-secret`)
    return response.data
  }

  async revokeRefreshToken(refreshToken: string) {
    await this.client.post('/api/admin/tokens/revoke', { refreshToken })
  }
}

export function createAdminApiClient() {
  return new AdminApiClient()
}

export function getErrorMessage(error: unknown) {
  if (axios.isAxiosError(error)) {
    const data = error.response?.data as { message?: string } | undefined
    if (data?.message) {
      return data.message
    }
    if (error.response?.status === 401) {
      return 'Authentication failed. Please check your AppId and AppSecret.'
    }
    return error.message
  }

  if (error instanceof Error) {
    return error.message
  }

  return 'Unknown error occurred.'
}

export function saveConnectionConfig(config: ConnectionConfig) {
  try {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(config))
  } catch {
    // ignore storage errors
  }
}

export function loadConnectionConfig(): ConnectionConfig | null {
  try {
    const raw = localStorage.getItem(STORAGE_KEY)
    if (!raw) return null
    return JSON.parse(raw) as ConnectionConfig
  } catch {
    return null
  }
}

export function clearConnectionConfig() {
  try {
    localStorage.removeItem(STORAGE_KEY)
  } catch {
    // ignore storage errors
  }
}
