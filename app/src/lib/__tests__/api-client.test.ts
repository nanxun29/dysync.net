// @vitest-environment happy-dom

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

import { apiGet, apiPost, apiText } from '@/lib/api-client'
import { clearToken, setToken } from '@/lib/auth-token'
import { logsApi } from '@/services/api/dysync'

const { fetchMock } = vi.hoisted(() => {
  const fetchMock = vi.fn()
  vi.stubGlobal('fetch', fetchMock)
  return { fetchMock }
})

vi.mock('@/constants/app-config', () => ({ API_BASE_URL: 'http://example.test/api', API_TIMEOUT: 5000 }))

function json(body: unknown, status = 200) {
  return new Response(JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  })
}

describe('api-client', () => {
  beforeEach(() => {
    vi.resetAllMocks()
    localStorage.clear()
  })

  afterEach(() => {
    clearToken()
  })

  it('解包统一响应结构中的 data', async () => {
    fetchMock.mockResolvedValueOnce(json({ code: 0, data: { total: 2 }, message: '操作成功' }))

    await expect(apiGet('/video/statics')).resolves.toEqual({ total: 2 })
  })

  it('业务码非 0 时抛出后端提示信息', async () => {
    fetchMock.mockResolvedValueOnce(json({ code: -1, message: '用户名或密码不正确' }))

    await expect(apiPost('/Auth/Login', { userName: 'a', password: 'b' })).rejects.toThrow('用户名或密码不正确')
  })

  it('请求自动携带 Bearer 凭证', async () => {
    setToken('test-token')
    fetchMock.mockResolvedValueOnce(json({ code: 0, data: true }))

    await apiGet('/tasks/summary')

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit]
    const headers = new Headers(init.headers)
    expect(headers.get('Authorization')).toBe('Bearer test-token')
  })

  it('日志接口按纯文本返回', async () => {
    fetchMock.mockResolvedValueOnce(json({ code: 0, data: 'line1\nline2' }))

    await expect(logsApi.content('info', '2027-01-02')).resolves.toBe('line1\nline2')
    const [url] = fetchMock.mock.calls[0] as [string]
    expect(new URL(url).pathname).toBe('/api/logs/GetLog/info/20270102')
  })

  it('日志接口失败时抛出错误，不把错误提示当作日志内容', async () => {
    fetchMock.mockResolvedValueOnce(json({ code: -1, message: '日期格式错误' }))

    await expect(apiText('/logs/GetLog/info/invalid')).rejects.toThrow('日期格式错误')
  })
})
