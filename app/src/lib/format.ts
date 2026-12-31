import dayjs from 'dayjs'

export const PLACEHOLDER = '--'

export function formatBytes(bytes?: number | string | null): string {
  const n = Number(bytes)
  if (!Number.isFinite(n) || n <= 0)
    return PLACEHOLDER
  const units = ['B', 'KB', 'MB', 'GB', 'TB']
  let value = n
  let i = 0
  while (value >= 1024 && i < units.length - 1) {
    value /= 1024
    i++
  }
  return `${value >= 100 || i === 0 ? Math.round(value) : value.toFixed(1)} ${units[i]}`
}

export function formatDateTime(value?: string | number | Date | null, fmt = 'YYYY-MM-DD HH:mm'): string {
  if (!value)
    return PLACEHOLDER
  const d = dayjs(value)
  return d.isValid() ? d.format(fmt) : PLACEHOLDER
}

export function formatDuration(ms?: number | null): string {
  const n = Number(ms)
  if (!Number.isFinite(n) || n <= 0)
    return PLACEHOLDER
  const total = Math.floor(n / 1000)
  const h = Math.floor(total / 3600)
  const m = Math.floor((total % 3600) / 60)
  const s = total % 60
  if (h > 0)
    return `${h} 小时 ${m} 分`
  if (m > 0)
    return `${m} 分 ${s} 秒`
  return `${s} 秒`
}

export function formatNumber(value?: number | string | null): string {
  const n = Number(value)
  return Number.isFinite(n) ? n.toLocaleString('zh-CN') : '0'
}

export const VIDEO_TYPE_LABELS: Record<number, string> = {
  1: '喜欢',
  2: '收藏',
  3: '关注',
  4: '图文',
  5: '自定义收藏',
  6: '合集',
  7: '短剧',
  8: '关注同步',
}

export function videoTypeLabel(type?: number | string | null, fallback?: string): string {
  if (fallback)
    return fallback
  return VIDEO_TYPE_LABELS[Number(type)] || '其他'
}

export const TASK_TYPE_LABELS: Record<number, string> = {
  0: '同步',
  1: '重新替换',
  2: '排除恢复',
  3: '数据迁移',
  4: '存储维护',
}

export const TASK_STATUS_LABELS: Record<number, string> = {
  0: '排队中',
  1: '运行中',
  2: '等待存储',
  3: '已完成',
  4: '部分失败',
  5: '失败',
  6: '已中断',
  7: '已暂停',
  8: '已取消',
  9: '清理中',
  10: '已清理',
  11: '已回滚',
  12: '等待来源',
  13: '扫描中',
  14: '等待确认',
}

export function taskStatusTone(status?: number | null): 'blue' | 'green' | 'amber' | 'red' | 'neutral' {
  switch (Number(status)) {
    case 0: return 'neutral'
    case 1: case 13: return 'blue'
    case 2: case 4: case 12: case 14: return 'amber'
    case 3: case 10: return 'green'
    case 5: case 6: return 'red'
    default: return 'neutral'
  }
}

export function formatFileSizeGiBText(size?: string | number | null): string {
  if (size === null || size === undefined || size === '')
    return PLACEHOLDER
  const s = String(size).trim()
  if (!s || s === '0' || s === '0.00' || s === '0.0')
    return PLACEHOLDER
  return /[a-z]/i.test(s) ? s : `${s} GiB`
}
