import type { LoginCredentials, LoginSuccess } from '@shared/types/auth'

const invalidResponse = '服务器响应异常，请稍后重试'

export async function requestLogin<T>(
  credentials: LoginCredentials,
  resolveUrl: (path: string) => string,
  signal?: AbortSignal,
): Promise<LoginSuccess<T>> {
  signal?.throwIfAborted()
  const passwordMode = credentials.method === 'password'
  const failureMessage = passwordMode
    ? '登录失败，请检查账号密码及账号权限后重试'
    : '登录失败，请检查手机号、验证码及账号权限后重试'
  const body = passwordMode
    ? { username: credentials.username, password: credentials.password }
    : { phone: credentials.phone, code: credentials.code }
  if (Object.values(body).some(value => !value.trim())) {
    throw new Error(passwordMode ? '请输入账号和密码' : '请输入手机号和验证码')
  }

  let response: Response
  try {
    response = await fetch(resolveUrl(`api/auth/${passwordMode ? 'password' : 'sms'}-login`), {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
      signal,
    })
  } catch {
    signal?.throwIfAborted()
    throw new Error('网络连接异常，请检查网络后重试')
  }
  signal?.throwIfAborted()
  if (!response.ok) {
    throw new Error(response.status === 400 ? failureMessage : invalidResponse)
  }

  let data: unknown
  try {
    data = await response.json()
  } catch {
    signal?.throwIfAborted()
    throw new Error(invalidResponse)
  }
  signal?.throwIfAborted()
  if (!data || typeof data !== 'object' || !('success' in data)) {
    throw new Error(invalidResponse)
  }
  if (data.success !== true) {
    // Do not display raw downstream messages, which may echo credentials.
    throw new Error(failureMessage)
  }
  const result = data as Record<string, unknown>
  const info = result.userInfo as { userId?: unknown } | null | undefined
  if (typeof result.accessToken !== 'string' || !result.accessToken.trim()
    || !info || typeof info.userId !== 'string' || !info.userId.trim()) {
    throw new Error(invalidResponse)
  }
  const students = result.students
  if (students != null && (!Array.isArray(students) || students.some(student =>
    !student || typeof student.id !== 'string' || typeof student.name !== 'string'))) {
    throw new Error(invalidResponse)
  }
  const subjects = (info as { subjects?: unknown }).subjects
  if (subjects != null && (!Array.isArray(subjects) || subjects.some(subject => typeof subject !== 'number'))) {
    throw new Error(invalidResponse)
  }
  return data as LoginSuccess<T>
}
