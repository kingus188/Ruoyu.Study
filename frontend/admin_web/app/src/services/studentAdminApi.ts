import axios, { type AxiosInstance } from 'axios'

export interface StudentCredentials {
  appId: string
  appSecret: string
}

export interface StudentPagedResponse<T> {
  items: T[]
  total: number
  page: number
  pageSize: number
}

export interface StudentDto {
  id: string
  name: string
  grade: number
  identityAccountIds: string[]
  createdAt: number
  updatedAt: number
}

export interface CreateStudentRequest {
  name: string
  grade: number
  identityAccountIds: string[]
}

export interface UpdateStudentRequest {
  name: string
  grade: number
  identityAccountIds?: string[]
}

export interface OperationResponse {
  success: boolean
  message: string
}

class StudentAdminApiClient {
  private client: AxiosInstance

  constructor(credentials: StudentCredentials) {
    this.client = axios.create({
      timeout: 15000,
      headers: {
        'X-Admin-AppId': credentials.appId,
        'X-Admin-AppSecret': credentials.appSecret,
      },
    })
  }

  async testConnection(): Promise<void> {
    await this.client.get('/api/student/admin/students?page=1&pageSize=1')
  }

  async getStudents(params: { name?: string; grade?: number; page?: number; pageSize?: number }) {
    const response = await this.client.get<StudentPagedResponse<StudentDto>>('/api/student/admin/students', { params })
    return response.data
  }

  async getStudent(studentId: string) {
    const response = await this.client.get<StudentDto>(`/api/student/admin/students/${studentId}`)
    return response.data
  }

  async createStudent(payload: CreateStudentRequest) {
    const response = await this.client.post<StudentDto>('/api/student/admin/students', payload)
    return response.data
  }

  async updateStudent(studentId: string, payload: UpdateStudentRequest) {
    const response = await this.client.put<OperationResponse>(`/api/student/admin/students/${studentId}`, payload)
    return response.data
  }

  async deleteStudent(studentId: string) {
    const response = await this.client.delete<OperationResponse>(`/api/student/admin/students/${studentId}`)
    return response.data
  }

  async getIdentityAccountsByStudentId(studentId: string) {
    const response = await this.client.get<string[]>(`/api/student/admin/students/${studentId}/accounts`)
    return response.data
  }

  async linkIdentityAccount(studentId: string, accountId: string) {
    const response = await this.client.post<OperationResponse>(`/api/student/admin/students/${studentId}/accounts`, { identityAccountId: accountId })
    return response.data
  }

  async unlinkIdentityAccount(studentId: string, accountId: string) {
    const response = await this.client.delete<OperationResponse>(`/api/student/admin/students/${studentId}/accounts/${accountId}`)
    return response.data
  }

  async getStudentsByAccountId(accountId: string) {
    const response = await this.client.get<StudentDto[]>(`/api/student/admin/accounts/${accountId}/students`)
    return response.data
  }
}

export function createStudentAdminApiClient(credentials: StudentCredentials) {
  return new StudentAdminApiClient(credentials)
}

export function getStudentErrorMessage(error: unknown) {
  if (axios.isAxiosError(error)) {
    return (error.response?.data as { message?: string } | undefined)?.message ?? error.message
  }
  if (error instanceof Error) return error.message
  return 'Unknown error occurred.'
}
