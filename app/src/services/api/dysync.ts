/** 抖小云后端接口封装（统一经 api-client 解包 code/data） */
import { apiGet, apiMediaUrl, apiPost, apiPut, apiText, request } from '@/lib/api-client'

export interface PageResult<T = any> {
  data: T[]
  total: number
  pageIndex: number
  pageSize: number
}

// ---------- 鉴权 ----------
export const authApi = {
  login: (payload: { userName: string, password: string }) => apiPost<any>('/Auth/Login', payload),
  session: () => apiGet<{ userName?: string }>('/Auth/Session'),
  updatePwd: (payload: { oldPwd: string, newPwd: string }) => apiPost<any>('/Auth/UpdatePwd', payload),
  userInfo: () => apiGet<any>('/Auth/GetUserAvatar'),
}

// ---------- 看板 / 视频 ----------
export const videoApi = {
  statics: () => apiGet<any>('/video/statics'),
  staticsAuthors: (pageIndex = 1, pageSize = 30, descending = true) =>
    apiGet<any>('/video/statics/authors', { pageIndex, pageSize, descending }),
  chart: (day: number) => apiGet<any[]>(`/video/chart/${day}`),
  tagBubbles: (days = 0) => apiGet<any[]>('/video/tag-bubbles', { days }),
  statisticsStatus: () => apiGet<{ ready: boolean }>('/video/statistics/status'),
  rebuildStatistics: () => apiPost<boolean>('/video/statistics/rebuild'),
  paged: (payload: Record<string, any>) => apiPost<PageResult<any>>('/video/paged', {
    pageIndex: 1,
    pageSize: 20,
    ...payload,
  }),
  feedSummary: (cookieId?: string, authorId?: string) =>
    apiGet<any>('/video/feed/summary', { cookieId, authorId }),
  feedAuthors: (params: Record<string, any>) => apiGet<any>('/video/feed/authors', params),
  feed: (params: Record<string, any>) => apiGet<PageResult<any>>('/video/feed', params),
  redown: (ids: string[]) => apiPost<any>('/video/redown', { ids }),
  batchDelete: (ids: string[]) => apiPost<any>('/video/vdelete/batch', { ids }),
  deleteOne: (id: string) => apiGet<any>(`/video/vdelete/${encodeURIComponent(id)}`),
  exclusions: (params: Record<string, any> = {}) => apiGet<any>('/video/exclusions', params),
  unexclude: (ids: string[], createDownloadTask: boolean) =>
    apiPost<any>('/video/exclusions/unexclude', { ids, createDownloadTask }),
  cover: (vid: string) => apiMediaUrl(`/video/cover/${encodeURIComponent(vid)}`),
  avatar: (vid: string) => apiMediaUrl(`/video/avatar/${encodeURIComponent(vid)}`),
  play: (vid: string) => apiMediaUrl(`/video/play/${encodeURIComponent(vid)}`),
  authorVideos: (params: Record<string, any>) => apiGet<PageResult<any>>('/video/author-videos', params),
}

// ---------- 关注 ----------
export const followApi = {
  groups: () => apiGet<any[]>('/config/list'),
  paged: (payload: Record<string, any>) => apiPost<PageResult<any>>('/follow/paged', {
    pageIndex: 1,
    pageSize: 10,
    ...payload,
  }),
  sync: () => apiGet<any>('/follow/sync'),
  updateSync: (payload: Record<string, any>) => apiPost<any>('/follow/openOrCloseSync', payload),
  updateFullSync: (payload: Record<string, any>) => apiPost<any>('/follow/openOrCloseFullSync', payload),
  updateLiveMonitor: (id: string, enabled: boolean) => apiPost<any>('/follow/live-monitor', { id, enabled }),
  updateLiveEmail: (id: string, enabled: boolean) => apiPost<any>('/follow/live-email', { id, enabled }),
  refreshLive: (id: string) => apiPost<any>('/follow/live-status/refresh', { id }),
  delete: (dto: Record<string, any>) => apiPost<any>('/follow/delete', dto),
  add: (payload: Record<string, any>) => apiPost<any>('/follow/add', payload),
}

export interface QrBrowserStatus {
  supported: boolean
  installed: boolean
  installing: boolean
  error?: string | null
  progress?: {
    stage: 'connecting' | 'downloading' | 'extracting' | 'checking'
    downloadedBytes: number
    totalBytes: number | null
  } | null
}

// ---------- 授权 ----------
export const cookieApi = {
  paged: (pageIndex = 1, pageSize = 20) => apiPost<PageResult<any>>('/config/paged', { pageIndex, pageSize }),
  save: (payload: Record<string, any>) => apiPost<any>('/config/update', payload),
  remove: (id: string) => apiGet<any>('/config/delete', { id }),
  switchStatus: (payload: Record<string, any>) => apiPost<any>('/config/switch', payload),
  qrAvailable: () => apiGet<{ available: boolean }>('/config/qr/available'),
  qrBrowser: () => apiGet<QrBrowserStatus>('/config/qr/browser'),
  installQrBrowser: (source: 'mirror' | 'official') =>
    request<QrBrowserStatus>('/config/qr/browser/install', { method: 'POST', query: { source } }),
  removeQrBrowser: () => apiPost<QrBrowserStatus>('/config/qr/browser/remove'),
  qrStart: () => apiPost<any>('/config/qr/start'),
  qrStatus: (id: string, v = 0) => apiGet<any>('/config/qr/status', { id, v }),
  qrCancel: (id: string) => apiPost<any>(`/config/qr/cancel?id=${encodeURIComponent(id)}`, {}),
  qrScreenshot: (id: string) => apiGet<{ image: string }>('/config/qr/screenshot', { id }),
  qrAction: (id: string, action: Record<string, any>) =>
    apiPost<any>(`/config/qr/action?id=${encodeURIComponent(id)}`, action),
  fastResetCookie: (payload: { id: string, cookie: string }) => apiPost<any>('/config/FastResetCookie', payload),
}

// ---------- 任务中心 ----------
export const taskApi = {
  summary: () => apiGet<any>('/tasks/summary'),
  list: (params: Record<string, any> = {}) => apiGet<{ totalCount: number, items: any[] }>('/tasks', params),
  detail: (type: number, id: string) => apiGet<any>(`/tasks/${type}/${encodeURIComponent(id)}`),
  items: (type: number, id: string, params: Record<string, any> = {}) =>
    apiGet<{ totalCount: number, items: any[] }>(`/tasks/${type}/${encodeURIComponent(id)}/items`, params),
  action: (type: number, id: string, action: string) =>
    apiPost<any>(`/tasks/${type}/${encodeURIComponent(id)}/actions/${action}`, {}),
  retryFailed: (type: number, id: string) => apiPost<any>(`/tasks/${type}/${encodeURIComponent(id)}/retry-failed`, {}),
  retryItem: (type: number, id: string, itemId: string) =>
    apiPost<any>(`/tasks/${type}/${encodeURIComponent(id)}/items/${encodeURIComponent(itemId)}/retry`, {}),
  startSync: () => apiPost<any>('/tasks/sync', {}),
  probeStorage: () => apiPost<any>('/tasks/storage-health/probe', {}),
}

// ---------- 音频导出 ----------
export const audioApi = {
  list: (params: Record<string, any> = {}) => apiGet<{ records: any[], total: number }>('/audio-exports', params),
  create: (payload: Record<string, any>) => apiPost<any>('/audio-exports', payload),
  history: (videoId: string) => apiGet<any[]>(`/audio-exports/video/${encodeURIComponent(videoId)}`),
  downloadUrl: (id: string) => apiMediaUrl(`/audio-exports/${encodeURIComponent(id)}/download`),
}

// ---------- 系统配置 ----------
export const configApi = {
  get: () => apiGet<any>('/config/GetConfig'),
  update: (payload: Record<string, any>) => apiPost<any>('/config/UpdateConfig', payload),
  runJobNow: () => apiGet<any>('/config/ExecuteJobNow'),
  storageConfig: () => apiGet<any>('/storage/config'),
  updateStorageConfig: (payload: Record<string, any>) => apiPut<any>('/storage/config', payload),
  testStorage: (payload: Record<string, any>) => apiPost<any>('/storage/test', payload),
  emailConfig: () => apiGet<any>('/email/config'),
  updateEmailConfig: (payload: Record<string, any>) => apiPut<any>('/email/config', payload),
  testEmailConfig: (payload: Record<string, any>) => apiPost<any>('/email/test', payload),
  mp3List: () => apiGet<any[]>('/config/mp3List'),
  isInit: () => apiGet<boolean>('/config/isInit'),
  // 数据库
  databaseStatus: () => apiGet<any>('/config/database/status'),
  prepareMigration: () => apiPost<any>('/config/database/prepare-migration', {}),
  migrateDatabase: (payload: Record<string, any>) => apiPost<any>('/config/database/migrate', payload),
  selectSqlite: () => apiPost<any>('/config/database/select-sqlite', {}),
  migrationStatus: () => apiGet<any>('/config/database/migration/status'),
}

// ---------- 日志 ----------
export const logsApi = {
  files: () => apiGet<any>('/logs/list'),
  content: (type: string, date: string) =>
    apiText(`/logs/GetLog/${encodeURIComponent(type)}/${encodeURIComponent(date.replaceAll('-', ''))}`),
}

export { request }
