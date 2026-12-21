export type LoginMethod = 'password' | 'sms'

export type LoginCredentials =
  | { method: 'password'; username: string; password: string }
  | { method: 'sms'; phone: string; code: string }

export type LoginSuccess<T> = T & {
  success: true
  accessToken: string
  portalSession?: string
  userInfo: { userId: string }
}

export interface LoginOptions {
  passwordEnabled: boolean
  smsLoginEnabled: boolean
}
