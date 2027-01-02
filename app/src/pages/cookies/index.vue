<script setup lang="ts">
import { CheckIcon, CircleAlertIcon, CopyIcon, Loader2Icon, MoreHorizontalIcon, PencilIcon, PlusIcon, PowerIcon, QrCodeIcon, RefreshCwIcon, ShieldCheckIcon, Trash2Icon, XIcon } from '@lucide/vue'
import { computed, onBeforeUnmount, onMounted, reactive, ref } from 'vue'
import { toast } from 'vue-sonner'

import type { QrBrowserStatus } from '@/services/api/dysync'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import StatusBadge from '@/components/dysync/status-badge.vue'
import { BasicPage } from '@/components/global-layout'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { Progress } from '@/components/ui/progress'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import { Textarea } from '@/components/ui/textarea'
import { errorMessage } from '@/lib/api-client'
import { formatBytes, formatNumber } from '@/lib/format'
import { cookieApi } from '@/services/api/dysync'

import type { QrLoginResult } from './components/qr-login.types'

import QrLoginDialog from './components/qr-login-dialog.vue'

defineOptions({ name: 'CookiesPage' })

const FEATURES = [
  { key: 'downCollect', label: '收藏' },
  { key: 'downFavorite', label: '喜欢' },
  { key: 'downFollowd', label: '关注' },
  { key: 'downMix', label: '合集' },
  { key: 'downSeries', label: '短剧' },
] as const

const loading = ref(false)
const loadError = ref('')
const saving = ref(false)
const togglingId = ref('')
const copiedSecId = ref('')
const records = ref<any[]>([])
const total = ref(0)
const expiredRecords = computed(() => records.value.filter(r => Number(r.status) === 1 && (r.sourceRequiresAuthorization || r.statusMsg?.includes('过期') || r.statusMsg?.includes('失效'))))
const expiredCount = computed(() => expiredRecords.value.length)

const formOpen = ref(false)
const editing = ref<any>(null)
const form = reactive({
  userName: '',
  cookies: '',
  secUserId: '',
  savePath: '',
  favSavePath: '',
  upSavePath: '',
  mixPath: '',
  seriesPath: '',
  downCollect: true,
  downFavorite: true,
  downFollowd: true,
  downMix: false,
  downSeries: false,
})

const confirm = reactive<{ open: boolean, title: string, description: string, confirmText: string, destructive: boolean, loading: boolean, action: null | (() => Promise<void>) }>({
  open: false,
  title: '',
  description: '',
  confirmText: '确认',
  destructive: true,
  loading: false,
  action: null,
})
function askConfirm(opts: { title: string, description: string, confirmText?: string, destructive?: boolean, action: () => Promise<void> }) {
  Object.assign(confirm, { open: true, title: opts.title, description: opts.description, confirmText: opts.confirmText || '确认', destructive: opts.destructive ?? true, action: opts.action })
}
async function runConfirm() {
  if (confirm.loading || !confirm.action)
    return
  confirm.loading = true
  try {
    await confirm.action()
    confirm.open = false
  }
  catch (err) {
    toast.error(errorMessage(err))
  }
  finally {
    confirm.loading = false
  }
}

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    const res = await cookieApi.paged(1, 50)
    records.value = Array.isArray(res?.data) ? res.data : []
    total.value = Number(res?.total || records.value.length)
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载授权列表失败')
    records.value = []
  }
  finally {
    loading.value = false
  }
}

function openCreate() {
  editing.value = null
  Object.assign(form, {
    userName: '',
    cookies: '',
    secUserId: '',
    savePath: '/app/collect',
    favSavePath: '/app/favorite',
    upSavePath: '/app/uper',
    mixPath: '',
    seriesPath: '',
    downCollect: true,
    downFavorite: true,
    downFollowd: true,
    downMix: false,
    downSeries: false,
  })
  formOpen.value = true
}
function openEdit(r: any) {
  editing.value = r
  Object.assign(form, {
    userName: r.userName || '',
    cookies: r.cookies || '',
    secUserId: r.secUserId || '',
    savePath: r.savePath || '',
    favSavePath: r.favSavePath || '',
    upSavePath: r.upSavePath || '',
    mixPath: r.mixPath || '',
    seriesPath: r.seriesPath || '',
    downCollect: !!r.downCollect,
    downFavorite: !!r.downFavorite,
    downFollowd: !!r.downFollowd,
    downMix: !!r.downMix,
    downSeries: !!r.downSeries,
  })
  formOpen.value = true
}
async function submitForm() {
  if (saving.value)
    return
  if (!form.userName.trim()) {
    toast.error('请输入授权名称')
    return
  }
  if (!form.cookies.trim()) {
    toast.error('请粘贴完整的 Cookie')
    return
  }
  saving.value = true
  try {
    const base = editing.value ? { ...editing.value } : { id: '', status: 1 }
    await cookieApi.save({
      ...base,
      userName: form.userName.trim(),
      cookies: form.cookies.trim(),
      secUserId: form.secUserId.trim(),
      savePath: form.savePath.trim(),
      favSavePath: form.favSavePath.trim(),
      upSavePath: form.upSavePath.trim(),
      mixPath: form.mixPath.trim(),
      seriesPath: form.seriesPath.trim(),
      downCollect: form.downCollect,
      downFavorite: form.downFavorite,
      downFollowd: form.downFollowd,
      downMix: form.downMix,
      downSeries: form.downSeries,
    })
    toast.success('授权已保存，同步任务将在数秒后重新启动')
    formOpen.value = false
    await load()
  }
  catch (err) {
    toast.error(errorMessage(err, '保存授权失败'))
  }
  finally {
    saving.value = false
  }
}
async function performToggleStatus(r: any, next: number) {
  if (togglingId.value)
    return
  togglingId.value = r.id
  const prev = r.status
  r.status = next
  try {
    await cookieApi.switchStatus({ id: r.id, status: next })
    toast.success(next === 1 ? '已启用该授权' : '已停用该授权')
    await load()
  }
  catch (err) {
    r.status = prev
    toast.error(errorMessage(err, '切换状态失败'))
  }
  finally {
    togglingId.value = ''
  }
}
function toggleStatus(r: any) {
  const next = Number(r.status) === 1 ? 0 : 1
  if (next === 0) {
    askConfirm({
      title: '停用授权',
      description: `停用后账号「${r.userName || '未命名账号'}」将暂停自动同步，已同步的作品不受影响。`,
      confirmText: '确认停用',
      destructive: true,
      action: () => performToggleStatus(r, 0),
    })
    return
  }
  void performToggleStatus(r, 1)
}
function removeCookie(r: any) {
  askConfirm({
    title: '删除授权',
    description: `确定要删除授权「${r.userName || '未命名账号'}」吗？该账号已同步的作品记录会保留，但不再自动同步。`,
    confirmText: '删除授权',
    destructive: true,
    action: async () => {
      await cookieApi.remove(r.id)
      toast.success('已删除授权')
      await load()
    },
  })
}
function copySec(sec: string) {
  navigator.clipboard?.writeText(sec)
  copiedSecId.value = sec
  toast.success('已复制用户标识')
  setTimeout(() => {
    if (copiedSecId.value === sec)
      copiedSecId.value = ''
  }, 1500)
}
const qrOpen = ref(false)
const qrContext = ref<'update' | 'create' | 'fill'>('update')
const qrRecord = ref<any | null>(null)
const qrResult = ref<QrLoginResult | null>(null)
const resetOpen = ref(false)
const resetTarget = ref<any | null>(null)
const resetting = ref(false)

function openQrUpdate(r: any) {
  qrContext.value = 'update'
  qrRecord.value = r
  qrOpen.value = true
}
function openQrCreate() {
  qrContext.value = 'create'
  qrRecord.value = null
  qrOpen.value = true
}
function openQrFill() {
  qrContext.value = 'fill'
  qrRecord.value = null
  qrOpen.value = true
}
function fillFromQr(result: QrLoginResult) {
  form.cookies = result.cookie
  if (result.secUserId && !form.secUserId.trim())
    form.secUserId = result.secUserId
  if (result.nickname && !form.userName.trim())
    form.userName = result.nickname
}
function onQrSuccess(result: QrLoginResult) {
  if (qrContext.value === 'update' && qrRecord.value) {
    resetTarget.value = qrRecord.value
    qrResult.value = result
    resetOpen.value = true
    return
  }
  if (qrContext.value === 'create')
    openCreate()
  fillFromQr(result)
  toast.info('已填入扫码获取的 Cookie，请确认授权信息后保存')
}
function closeReset() {
  if (resetting.value)
    return
  resetOpen.value = false
  resetTarget.value = null
  qrResult.value = null
}
async function confirmFastReset() {
  if (resetting.value)
    return
  const record = resetTarget.value
  const cookie = qrResult.value?.cookie
  if (!record?.id || !cookie) {
    toast.error('扫码结果或账号信息已失效，请重新扫码')
    return
  }
  resetting.value = true
  try {
    await cookieApi.fastResetCookie({ id: record.id, cookie })
    toast.success(`已更新「${record.userName || '该账号'}」的 Cookie`)
    resetOpen.value = false
    resetTarget.value = null
    qrResult.value = null
    await load()
  }
  catch (err) {
    toast.error(errorMessage(err, 'Cookie 更新失败，请稍后重试'))
  }
  finally {
    resetting.value = false
  }
}

function statusInfo(r: any): { text: string, tone: 'green' | 'red' | 'amber' | 'neutral' } {
  if (Number(r.status) !== 1)
    return { text: '已停用', tone: 'neutral' }
  if (r.sourceRequiresAuthorization)
    return { text: '需更新 Cookie', tone: 'red' }
  if (/过期|失效|错误|异常/.test(r.statusMsg || ''))
    return { text: '即将过期', tone: 'amber' }
  if (r.sourceCooldownUntil)
    return { text: '冷却中', tone: 'red' }
  return { text: '正常', tone: 'green' }
}

const qrBrowser = ref<QrBrowserStatus>()
const browserBusy = ref(false)
const browserProgress = computed(() => qrBrowser.value?.progress)
const browserDownloadPercent = computed(() => {
  const progress = browserProgress.value
  if (progress?.stage !== 'downloading' || !progress.totalBytes)
    return null
  return Math.min(100, Math.floor(100 * progress.downloadedBytes / progress.totalBytes))
})
const browserStage = computed(() => {
  switch (browserProgress.value?.stage) {
    case 'connecting': return '正在连接下载源'
    case 'downloading': return '正在下载 Chrome'
    case 'extracting': return '正在解压 Chrome'
    case 'checking': return '正在试启动 Chrome'
    default: return '正在安装 Chrome'
  }
})
let browserPoll: ReturnType<typeof setTimeout> | undefined
let pageActive = true

async function loadQrBrowser() {
  try {
    qrBrowser.value = await cookieApi.qrBrowser()
  }
  catch (err) {
    if (pageActive && !qrBrowser.value?.installing)
      toast.error(errorMessage(err))
  }
  if (pageActive && qrBrowser.value?.installing)
    browserPoll = setTimeout(loadQrBrowser, 2500)
}

async function installQrBrowser(source: 'mirror' | 'official') {
  browserBusy.value = true
  try {
    qrBrowser.value = await cookieApi.installQrBrowser(source)
    if (pageActive && qrBrowser.value.installing)
      browserPoll = setTimeout(loadQrBrowser, 2500)
  }
  catch (err) {
    toast.error(errorMessage(err))
  }
  finally {
    browserBusy.value = false
  }
}

function removeQrBrowser() {
  askConfirm({
    title: '卸载扫码浏览器',
    description: '卸载抖小云下载的 Chrome，释放 NAS 存储空间。已保存的抖音授权会保留。',
    confirmText: '卸载',
    action: async () => {
      qrBrowser.value = await cookieApi.removeQrBrowser()
      toast.success('扫码浏览器已卸载')
    },
  })
}

onMounted(() => {
  void load()
  void loadQrBrowser()
})
onBeforeUnmount(() => {
  pageActive = false
  clearTimeout(browserPoll)
})
</script>

<template>
  <BasicPage title="抖音授权">
    <template #status>
      <Popover v-if="expiredCount > 0">
        <PopoverTrigger as-child>
          <button
            type="button"
            class="inline-flex h-6 items-center gap-1.5 rounded-full border border-amber-500/40 bg-amber-500/10 px-2.5 text-xs font-medium text-amber-700 transition-colors hover:bg-amber-500/20 dark:text-amber-300"
          >
            <CircleAlertIcon class="size-3.5 shrink-0" />
            {{ expiredCount }} 项待处理
          </button>
        </PopoverTrigger>
        <PopoverContent align="start" class="w-72 space-y-2 p-3 text-xs">
          <div class="font-medium text-foreground">
            以下授权凭证需要更新
          </div>
          <ul class="space-y-1.5 text-muted-foreground">
            <li v-for="item in expiredRecords" :key="item.id" class="flex items-start justify-between gap-2">
              <span class="truncate font-medium text-foreground">{{ item.userName || '未命名账号' }}</span>
              <span class="shrink-0 text-amber-600 dark:text-amber-400">{{ statusInfo(item).text }}</span>
            </li>
          </ul>
        </PopoverContent>
      </Popover>
    </template>
    <template #actions>
      <Button variant="outline" size="sm" aria-label="刷新" :disabled="loading" @click="load">
        <RefreshCwIcon :class="loading ? 'animate-spin' : ''" /><span class="hidden sm:inline">刷新</span>
      </Button>
      <Button variant="outline" size="sm" aria-label="扫码登录" @click="openQrCreate">
        <QrCodeIcon /><span class="hidden sm:inline">扫码登录</span><span class="sm:hidden">扫码</span>
      </Button>
      <Button size="sm" @click="openCreate">
        <PlusIcon />新增授权
      </Button>
    </template>

    <div class="space-y-4">
      <Card v-if="qrBrowser?.supported" class="gap-0 p-0">
        <details>
          <summary class="cursor-pointer rounded-xl px-4 py-3 text-sm font-medium focus-visible:outline-ring">
            扫码浏览器
            <span class="ms-2 text-xs font-normal text-muted-foreground">
              {{ qrBrowser.installing ? (browserDownloadPercent !== null ? `下载中 ${browserDownloadPercent}%` : browserStage) : qrBrowser.installed ? '已安装' : qrBrowser.error ? '安装失败' : '未安装' }}
            </span>
          </summary>
          <div class="flex flex-wrap items-center justify-between gap-3 border-t p-4">
            <div class="min-w-0 grow space-y-1">
              <p class="text-sm text-muted-foreground" aria-live="polite">
                {{ qrBrowser.installing ? '安装在后台进行，可离开本页。' : qrBrowser.installed ? '已安装，可以使用抖音 App 扫码。' : '可按需安装独立的 Chrome，用于生成抖音登录二维码。' }}
              </p>
              <p v-if="qrBrowser.error && !qrBrowser.installing" class="text-sm text-destructive" role="alert">
                {{ qrBrowser.error }}
              </p>
            </div>
            <Button v-if="qrBrowser.installed" variant="outline" size="sm" :disabled="qrBrowser.installing" @click="removeQrBrowser">
              卸载浏览器
            </Button>
            <div v-else-if="qrBrowser.installing" class="w-full space-y-2">
              <div class="flex flex-wrap justify-between gap-x-3 gap-y-1 text-xs text-muted-foreground">
                <span role="status">{{ browserStage }}</span>
                <span v-if="browserProgress?.stage === 'downloading'" class="tabular-nums">
                  {{ browserProgress.downloadedBytes ? formatBytes(browserProgress.downloadedBytes) : '0 B' }}
                  <template v-if="browserProgress.totalBytes">
                    / {{ formatBytes(browserProgress.totalBytes) }} · {{ browserDownloadPercent }}%
                  </template>
                </span>
              </div>
              <Progress v-if="browserDownloadPercent !== null" :model-value="browserDownloadPercent" aria-label="Chrome 下载进度" />
              <div v-else role="progressbar" :aria-label="browserStage" class="h-2 overflow-hidden rounded-full bg-primary/20">
                <div class="h-full w-1/3 animate-pulse rounded-full bg-primary motion-reduce:animate-none" />
              </div>
            </div>
            <div v-else class="flex flex-wrap gap-2">
              <Button size="sm" :disabled="browserBusy || qrBrowser.installing" @click="installQrBrowser('mirror')">
                从国内镜像安装（npmmirror）
              </Button>
              <Button size="sm" variant="outline" :disabled="browserBusy || qrBrowser.installing" @click="installQrBrowser('official')">
                从 Google 安装
              </Button>
            </div>
          </div>
        </details>
      </Card>
      <PageErrorAlert :message="loadError" @retry="load" />

      <div v-if="loading && !records.length" class="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
        <Skeleton v-for="i in 3" :key="i" class="h-72 w-full rounded-xl" />
      </div>

      <Card v-else-if="!records.length" class="flex flex-col items-center justify-center gap-3 py-16 text-sm text-muted-foreground">
        <ShieldCheckIcon class="size-8 opacity-50" />
        还没有抖音授权，添加账号后即可开始同步收藏、喜欢与关注内容
        <div class="flex flex-wrap justify-center gap-2">
          <Button size="sm" @click="openCreate">
            <PlusIcon />新增授权
          </Button>
          <Button size="sm" variant="outline" @click="openQrCreate">
            <QrCodeIcon />扫码登录
          </Button>
        </div>
      </Card>

      <div v-else class="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-3">
        <Card v-for="r in records" :key="r.id" class="flex min-w-0 flex-col gap-0 overflow-hidden py-0" :class="Number(r.status) !== 1 ? 'opacity-85' : ''">
          <div class="flex items-start gap-3 p-4 pb-3">
            <span class="flex size-12 shrink-0 items-center justify-center rounded-full bg-primary/10 text-lg font-semibold text-primary">
              {{ (r.userName || '抖').slice(0, 1) }}
            </span>
            <div class="min-w-0 flex-1">
              <div class="flex flex-wrap items-center gap-1.5 text-[15px] font-semibold">
                <span class="truncate">{{ r.userName || '未命名账号' }}</span>
                <StatusBadge :tone="statusInfo(r).tone" :dot="statusInfo(r).tone !== 'neutral'">
                  {{ statusInfo(r).text }}
                </StatusBadge>
              </div>
              <div class="mt-0.5 line-clamp-2 text-xs break-words text-muted-foreground">
                {{ r.statusMsg || (Number(r.status) === 1 ? '授权已启用，等待下次同步' : '授权已停用') }}
              </div>
            </div>
            <Switch :model-value="Number(r.status) === 1" :disabled="togglingId === r.id" :aria-label="`启用授权 ${r.userName}`" @update:model-value="toggleStatus(r)" />
          </div>
          <div class="flex-1 px-4">
            <dl class="text-xs">
              <div class="flex items-center justify-between gap-3 border-t py-2">
                <dt class="shrink-0 text-muted-foreground">
                  用户标识
                </dt>
                <dd class="flex min-w-0 items-center gap-1.5">
                  <span class="truncate font-mono">{{ r.secUserId || '--' }}</span>
                  <button v-if="r.secUserId" type="button" class="shrink-0 text-muted-foreground transition-colors hover:text-foreground" aria-label="复制用户标识" @click="copySec(r.secUserId)">
                    <CheckIcon v-if="copiedSecId === r.secUserId" class="size-3.5 text-emerald-600 dark:text-emerald-400" />
                    <CopyIcon v-else class="size-3.5" />
                  </button>
                </dd>
              </div>
              <div class="flex items-center justify-between gap-3 border-t py-2">
                <dt class="shrink-0 text-muted-foreground">
                  收藏目录
                </dt>
                <dd class="min-w-0 truncate font-mono">
                  {{ r.savePath || r.webDavCollectPath || '--' }}
                </dd>
              </div>
              <div class="flex items-center justify-between gap-3 border-t py-2">
                <dt class="shrink-0 text-muted-foreground">
                  喜欢目录
                </dt>
                <dd class="min-w-0 truncate font-mono">
                  {{ r.favSavePath || r.webDavFavoritePath || '--' }}
                </dd>
              </div>
              <div class="flex items-center justify-between gap-3 border-t py-2">
                <dt class="shrink-0 text-muted-foreground">
                  博主目录
                </dt>
                <dd class="min-w-0 truncate font-mono">
                  {{ r.upSavePath || r.webDavFollowPath || '--' }}
                </dd>
              </div>
            </dl>
            <div class="flex flex-wrap gap-1.5 pt-1 pb-3">
              <StatusBadge
                v-for="feat in FEATURES"
                :key="feat.key"
                tone="outline"
                :class="r[feat.key] ? 'text-foreground' : 'opacity-45 line-through'"
              >
                <CheckIcon v-if="r[feat.key]" class="size-3" />
                <XIcon v-else class="size-3" />
                {{ feat.label }}
              </StatusBadge>
            </div>
          </div>
          <div class="flex items-center gap-2 border-t px-4 py-3">
            <Button variant="outline" size="sm" @click="openEdit(r)">
              <PencilIcon />编辑
            </Button>
            <Button variant="outline" size="sm" @click="openQrUpdate(r)">
              <QrCodeIcon />扫码更新
            </Button>
            <span class="flex-1" />
            <DropdownMenu>
              <DropdownMenuTrigger as-child>
                <Button variant="ghost" size="icon-sm" :aria-label="`更多操作：${r.userName || ''}`">
                  <MoreHorizontalIcon />
                </Button>
              </DropdownMenuTrigger>
              <DropdownMenuContent align="end" class="w-44">
                <DropdownMenuItem @click="openQrUpdate(r)">
                  <QrCodeIcon />扫码更新
                </DropdownMenuItem>
                <DropdownMenuItem @click="openEdit(r)">
                  <PencilIcon />编辑授权
                </DropdownMenuItem>
                <DropdownMenuItem @click="toggleStatus(r)">
                  <PowerIcon />{{ Number(r.status) === 1 ? '停用授权' : '启用授权' }}
                </DropdownMenuItem>
                <DropdownMenuSeparator />
                <DropdownMenuItem variant="destructive" @click="removeCookie(r)">
                  <Trash2Icon />删除授权
                </DropdownMenuItem>
              </DropdownMenuContent>
            </DropdownMenu>
          </div>
        </Card>

        <div class="flex min-h-64 flex-col items-center justify-center gap-2 rounded-xl border-[1.5px] border-dashed p-6 text-center text-muted-foreground">
          <span class="flex size-10 items-center justify-center rounded-full bg-muted text-foreground"><PlusIcon class="size-5" /></span>
          <span class="text-[13px] font-semibold text-foreground">添加授权</span>
          <span class="text-xs leading-relaxed">粘贴浏览器中的完整 Cookie，或使用抖音 App 扫码登录新增账号</span>
          <div class="mt-1 flex flex-wrap justify-center gap-2">
            <Button variant="outline" size="sm" @click="openCreate">
              <PlusIcon />粘贴 Cookie
            </Button>
            <Button size="sm" @click="openQrCreate">
              <QrCodeIcon />扫码登录
            </Button>
          </div>
        </div>
      </div>

      <div v-if="total > records.length" class="text-center text-xs text-muted-foreground">
        共 {{ formatNumber(total) }} 个授权，仅显示前 {{ records.length }} 个
      </div>
    </div>

    <!-- 新增 / 编辑授权 -->
    <Dialog v-model:open="formOpen">
      <DialogContent class="flex max-h-[88vh] flex-col sm:max-w-2xl">
        <DialogHeader class="shrink-0">
          <DialogTitle>{{ editing ? '编辑授权' : '新增授权' }}</DialogTitle>
          <DialogDescription>Cookie 需从已登录的抖音网页版复制完整值，并包含我的用户标识（sec_user_id）用于同步喜欢与关注内容。</DialogDescription>
        </DialogHeader>
        <div class="min-h-0 flex-1 space-y-3.5 overflow-y-auto pr-1">
          <div class="grid gap-1.5">
            <Label for="ck-name">授权名称 <span class="text-destructive">*</span></Label>
            <Input id="ck-name" v-model="form.userName" placeholder="例如：我的抖音账号" maxlength="50" />
          </div>
          <div class="grid gap-1.5">
            <div class="flex items-center justify-between gap-2">
              <Label for="ck-value">Cookie 值 <span class="text-destructive">*</span></Label>
              <button type="button" class="inline-flex items-center gap-1 text-xs font-medium text-primary hover:underline" @click="openQrFill">
                <QrCodeIcon class="size-3.5" />扫码获取
              </button>
            </div>
            <Textarea id="ck-value" v-model="form.cookies" rows="4" class="max-h-40 resize-y font-mono text-xs" placeholder="粘贴完整的 Cookie，不要包含换行符" />
          </div>
          <div class="grid gap-1.5">
            <Label for="ck-sec">我的用户标识（secUserId）</Label>
            <Input id="ck-sec" v-model="form.secUserId" placeholder="同步“我喜欢”与关注博主视频时必填" />
          </div>
          <div class="grid gap-2.5 rounded-lg border p-3">
            <div class="text-[13px] font-medium">
              同步内容
            </div>
            <div class="grid grid-cols-2 gap-x-4 gap-y-2.5 sm:grid-cols-3">
              <label v-for="feat in FEATURES" :key="feat.key" class="flex items-center justify-between gap-2 text-xs">
                <span>下载{{ feat.label }}内容</span>
                <Switch v-model="form[feat.key]" :aria-label="`下载${feat.label}内容`" />
              </label>
            </div>
          </div>
          <div class="grid gap-2.5 sm:grid-cols-2">
            <div class="grid gap-1.5">
              <Label for="ck-collect">收藏保存路径</Label>
              <Input id="ck-collect" v-model="form.savePath" placeholder="/app/collect" />
            </div>
            <div class="grid gap-1.5">
              <Label for="ck-fav">喜欢保存路径</Label>
              <Input id="ck-fav" v-model="form.favSavePath" placeholder="/app/favorite" />
            </div>
            <div class="grid gap-1.5">
              <Label for="ck-up">博主保存路径</Label>
              <Input id="ck-up" v-model="form.upSavePath" placeholder="/app/uper" />
            </div>
            <div class="grid gap-1.5">
              <Label for="ck-mix">合集保存路径</Label>
              <Input id="ck-mix" v-model="form.mixPath" placeholder="默认使用收藏路径" />
            </div>
            <div class="grid gap-1.5 sm:col-span-2">
              <Label for="ck-series">短剧保存路径</Label>
              <Input id="ck-series" v-model="form.seriesPath" placeholder="默认使用收藏路径" />
            </div>
          </div>
          <p class="text-xs leading-relaxed text-muted-foreground">
            保存时后端会校验 Cookie 是否有效；若保存失败请根据提示重新获取完整 Cookie。
          </p>
        </div>
        <DialogFooter class="shrink-0">
          <Button variant="outline" :disabled="saving" @click="formOpen = false">
            取消
          </Button>
          <Button :disabled="saving" @click="submitForm">
            <Loader2Icon v-if="saving" class="animate-spin" />保存授权
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>

    <!-- 扫码登录 -->
    <QrLoginDialog v-model:open="qrOpen" @success="onQrSuccess" />

    <!-- 扫码结果确认 -->
    <Dialog :open="resetOpen" @update:open="(value) => { if (!value) closeReset() }">
      <DialogContent class="flex max-h-[88vh] flex-col sm:max-w-lg">
        <DialogHeader class="shrink-0">
          <DialogTitle class="pr-6">
            确认更新 Cookie
          </DialogTitle>
          <DialogDescription>
            将用扫码获取的 Cookie 覆盖账号「{{ resetTarget?.userName || '未命名' }}」当前的 Cookie。
          </DialogDescription>
        </DialogHeader>
        <div class="min-h-0 flex-1 space-y-3 overflow-y-auto text-sm">
          <Alert variant="warning">
            <CircleAlertIcon />
            <AlertDescription class="text-xs break-words text-foreground/90">
              请确认这是要更新的账号。确认后会先校验 Cookie，再写入该账号。
            </AlertDescription>
          </Alert>
          <div v-if="qrResult?.nickname || qrResult?.secUserId" class="flex flex-wrap gap-x-4 gap-y-1 text-xs text-muted-foreground">
            <span v-if="qrResult?.nickname">扫码账号：<span class="font-medium text-foreground">{{ qrResult.nickname }}</span></span>
            <span v-if="qrResult?.secUserId" class="min-w-0 break-all">用户标识：<span class="font-mono">{{ qrResult.secUserId }}</span></span>
          </div>
          <div class="grid gap-1.5">
            <Label>扫码获取的 Cookie</Label>
            <Textarea :model-value="qrResult?.cookie || ''" readonly rows="6" class="max-h-44 resize-none font-mono text-xs" aria-label="扫码获取的 Cookie" />
          </div>
        </div>
        <DialogFooter class="shrink-0">
          <Button variant="outline" size="sm" :disabled="resetting" @click="closeReset">
            取消
          </Button>
          <Button size="sm" :disabled="resetting" @click="confirmFastReset">
            <Loader2Icon v-if="resetting" class="animate-spin" />确认更新
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>

    <Dialog v-model:open="confirm.open">
      <DialogContent class="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>{{ confirm.title }}</DialogTitle>
          <DialogDescription>{{ confirm.description }}</DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" :disabled="confirm.loading" @click="confirm.open = false">
            取消
          </Button>
          <Button :variant="confirm.destructive ? 'destructive' : 'default'" :disabled="confirm.loading" @click="runConfirm">
            <Loader2Icon v-if="confirm.loading" class="animate-spin" />{{ confirm.confirmText }}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  </BasicPage>
</template>
