export interface Student {
  id: string
  name: string
  grade?: string
  gradeName?: string
  school?: string
  isDefault: boolean
}

export interface TeacherUserInfo {
  id: string
  phone: string
  username?: string
  [key: string]: unknown
}

export interface LoginCredentials {
  phone: string
  code: string
}

export interface LoginResponse {
  success: boolean
  message?: string
  accessToken: string
  refreshToken?: string
  userInfo: TeacherUserInfo
  isTeacher: boolean
  students: Student[]
  hasStudent: boolean
}

export interface JwtPayload {
  exp?: number
  [key: string]: unknown
}
