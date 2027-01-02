/**
 * 统一 API 客户端：基于 ofetch，自动携带 JWT、解包后端 { code, data, message } 结构。
 */
import { ofetch } from 'ofetch'
import { toast } from 'vue-sonner'

import { API_BASE_URL, API_TIMEOUT } from '@/constants/app-config'
import { clearToken, getToken } from '@/lib/auth-token'

let redirecting = false

async function handleUnauthorized() {
  clearToken()
  const [{ default: router }, { useAuthStore }, { default: pinia }] = await Promise.all([
    import('@/router'),
    import('@/stores/auth'),
    import('@/plugins/pinia/setup'),
  ])
  const authStore = useAuthStore(pinia)
  authStore.markLoggedOut()
  if (redirecting || router.currentRoute.value.path === '/auth/sign-in')
    return
  redirecting = true
  toast.error('登录已过期，请重新登录')
  const redirect = router.currentRoute.value.fullPath
  try {
    await router.replace({ path: '/auth/sign-in', query: redirect && redirect !== '/' ? { redirect } : {} })
  }
  finally {
    setTimeout(() => {
      redirecting = false
    }, 500)
  }
}

export const apiFetch = ofetch.create({
  baseURL: API_BASE_URL,
  timeout: API_TIMEOUT ?? 60000,
  onRequest({ options }) {
    const token = getToken()
    if (token) {
      const headers = new Headers(options.headers as HeadersInit)
      headers.set('Authorization', token.startsWith('Bearer ') ? token : `Bearer ${token}`)
      options.headers = headers
    }
  },
  onResponseError: async ({ response }) => {
    if (response.status === 401)
      await handleUnauthorized()
  },
})

interface ApiEnvelope<T = unknown> {
  code: number
  data: T
  message?: string
  msg?: string
  error?: string
}

export async function request<T = any>(url: string, options: Record<string, any> = {}): Promise<T> {
  const res = await apiFetch<any>(url, options as any)
  if (res && typeof res === 'object' && 'code' in res) {
    const env = res as ApiEnvelope<T>
    if (env.code === 0) {
      if (typeof env.data === 'string' && env.data === '' && env.message && env.message !== '操作成功')
        return env.message as unknown as T
      return env.data as T
    }
    throw new Error(env.message || env.msg || env.error || '请求失败')
  }
  return res as T
}

export function apiGet<T = any>(url: string, query?: Record<string, any>): Promise<T> {
  return request<T>(url, { method: 'GET', query })
}

export function apiPost<T = any>(url: string, body?: unknown): Promise<T> {
  return request<T>(url, { method: 'POST', body: body ?? {} })
}

export function apiPut<T = any>(url: string, body?: unknown): Promise<T> {
  return request<T>(url, { method: 'PUT', body: body ?? {} })
}

/** 获取纯文本响应（日志等） */
export async function apiText(url: string, query?: Record<string, any>): Promise<string> {
  const res = await apiFetch<any>(url, { method: 'GET', query: { ...query, _ts: Date.now() } } as any)
  if (typeof res === 'string')
    return res
  if (res && typeof res === 'object') {
    if ('code' in res && res.code !== 0)
      throw new Error(res.message || res.msg || res.error || '读取日志失败')
    const data = res.data ?? res.message ?? ''
    return String(data)
  }
  return String(res ?? '')
}

/** 拼接后端文件 / 媒体地址（cover、play、download 等） */
export function apiMediaUrl(path: string): string {
  return `${API_BASE_URL}${path.startsWith('/') ? path : `/${path}`}`
}

export function errorMessage(err: unknown, fallback = '操作失败'): string {
  if (err instanceof Error && err.message)
    return err.message
  return fallback
}
