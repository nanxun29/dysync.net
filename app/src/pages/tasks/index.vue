<script setup lang="ts">
import type { Component } from 'vue'

import { AlertTriangleIcon, ArchiveIcon, CheckCircle2Icon, ChevronDownIcon, ClockIcon, Loader2Icon, MoreHorizontalIcon, PauseIcon, PlayIcon, RefreshCwIcon, RotateCcwIcon, SlidersHorizontalIcon, Trash2Icon, Undo2Icon, XCircleIcon } from '@lucide/vue'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import PaginationBar from '@/components/dysync/pagination-bar.vue'
import SearchInput from '@/components/dysync/search-input.vue'
import SimpleSelect from '@/components/dysync/simple-select.vue'
import StatusBadge from '@/components/dysync/status-badge.vue'
import { BasicPage } from '@/components/global-layout'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { Progress } from '@/components/ui/progress'
import { Skeleton } from '@/components/ui/skeleton'
import { errorMessage } from '@/lib/api-client'
import { formatDateTime, formatNumber, TASK_STATUS_LABELS, TASK_TYPE_LABELS, taskStatusTone } from '@/lib/format'
import { taskApi } from '@/services/api/dysync'

defineOptions({ name: 'TasksPage' })

const ACTION_LABELS: Record<string, string> = {
  'pause': '暂停',
  'resume': '恢复',
  'cancel': '取消任务',
  'cleanup': '清理旧文件',
  'rollback': '整批回滚',
  'archive': '隐藏历史',
  'retry-failed': '重试失败项',
  'confirm-cleanup': '确认清理空目录',
}
const ACTION_ICONS: Record<string, Component> = {
  'pause': PauseIcon,
  'resume': PlayIcon,
  'cancel': XCircleIcon,
  'cleanup': Trash2Icon,
  'rollback': Undo2Icon,
  'archive': ArchiveIcon,
  'retry-failed': RotateCcwIcon,
  'confirm-cleanup': Trash2Icon,
}
const STAGE_LABELS: Record<number, string> = {
  0: '等待中',
  1: '下载中',
  2: '校验中',
  3: '提交中',
  4: '已完成',
  5: '完成但有警告',
  6: '失败',
  7: '已跳过',
  8: '等待存储',
  9: '已清理',
  10: '已回滚',
  11: '已取消',
  12: '等待来源',
  13: '记录已移除',
  14: '检查中',
}

const loading = ref(false)
const loadError = ref('')
const mobileFilterOpen = ref(false)
const actingKey = ref('')
const summary = ref<any>({})
const tasks = ref<any[]>([])
const totalCount = ref(0)
const pageIndex = ref(1)
const pageSize = 20
const keyword = ref('')
const typeFilter = ref('all')
const statusFilter = ref('all')
const starting = ref(false)
const probing = ref(false)

const typeOptions = [
  { label: '全部任务类型', value: 'all' },
  ...Object.entries(TASK_TYPE_LABELS).map(([value, label]) => ({ label, value })),
]
const statusOptions = [
  { label: '全部状态', value: 'all' },
  { label: '排队中', value: '0' },
  { label: '运行中', value: '1' },
  { label: '等待存储', value: '2' },
  { label: '等待来源', value: '12' },
  { label: '失败 / 部分失败', value: 'failed' },
  { label: '已完成', value: '3' },
  { label: '已暂停', value: '7' },
]
const totalPages = computed(() => Math.max(1, Math.ceil(totalCount.value / pageSize)))
const activeSecondaryFilters = computed(() => (typeFilter.value !== 'all' ? 1 : 0) + (statusFilter.value !== 'all' ? 1 : 0))
const hasFilter = computed(() => !!keyword.value.trim() || activeSecondaryFilters.value > 0)

const summaryItems = computed(() => [
  { label: '排队', value: formatNumber(summary.value.queued ?? 0), tone: 'text-muted-foreground' },
  { label: '运行中', value: formatNumber(summary.value.running ?? 0), tone: 'text-blue-600 dark:text-blue-400' },
  { label: '等待存储', value: formatNumber(summary.value.waitingForStorage ?? 0), tone: 'text-amber-600 dark:text-amber-400' },
  { label: '等待来源', value: formatNumber(summary.value.waitingForSource ?? 0), tone: 'text-amber-600 dark:text-amber-400' },
  { label: '失败', value: formatNumber(summary.value.failed ?? 0), tone: 'text-destructive' },
  { label: '已完成', value: formatNumber(summary.value.completed ?? 0), tone: 'text-emerald-600 dark:text-emerald-400' },
])
const storageHealthy = computed(() => {
  const health = summary.value.storageHealth
  if (!health)
    return true
  return Number(health.status) === 0
})
const globalStorageReason = computed(() => String(summary.value.storageHealth?.message || '').trim())

function isDuplicateGlobalError(t: any): boolean {
  if (storageHealthy.value || !t.errorMessage)
    return false
  const msg = String(t.errorMessage).trim()
  return Number(t.status) === 2 && (!!globalStorageReason.value && msg === globalStorageReason.value)
}

const detailOpen = ref(false)
const detailTask = ref<any>(null)
const detailItems = ref<any[]>([])
const detailLoading = ref(false)
const itemRetrying = ref('')

const confirm = reactive<{ open: boolean, title: string, description: string, confirmText: string, destructive: boolean, loading: boolean, action: null | (() => Promise<void>) }>({
  open: false,
  title: '',
  description: '',
  confirmText: '确认',
  destructive: false,
  loading: false,
  action: null,
})
function askConfirm(opts: { title: string, description: string, confirmText?: string, destructive?: boolean, action: () => Promise<void> }) {
  Object.assign(confirm, { open: true, title: opts.title, description: opts.description, confirmText: opts.confirmText || '确认', destructive: !!opts.destructive, action: opts.action })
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

function taskProgress(t: any) {
  const total = Number(t.totalCount || 0)
  if (!total)
    return 0
  const done = Number(t.successCount || 0) + Number(t.warningCount || 0) + Number(t.failedCount || 0) + Number(t.skippedCount || 0) + Number(t.removedCount || 0)
  return Math.min(100, Math.round((done / total) * 100))
}
function progressClass(t: any) {
  const st = Number(t.status)
  if (st === 5 || st === 4)
    return '[&>[data-slot=progress-indicator]]:bg-destructive'
  if (st === 3)
    return '[&>[data-slot=progress-indicator]]:bg-emerald-500'
  if (st === 12 || st === 2)
    return '[&>[data-slot=progress-indicator]]:bg-amber-500'
  return ''
}
function isDangerAction(action: string) {
  return ['cancel', 'cleanup', 'rollback', 'archive', 'confirm-cleanup'].includes(action)
}
function actionsOf(t: any) {
  const list: string[] = Array.isArray(t.availableActions) ? t.availableActions : []
  return list.filter(a => a !== 'retry-failed')
}

async function loadSummary() {
  try {
    summary.value = (await taskApi.summary()) || {}
  }
  catch {
    summary.value = {}
  }
}
async function loadList(silent = false) {
  if (!silent) {
    loading.value = true
    loadError.value = ''
  }
  try {
    const params: Record<string, any> = { pageIndex: pageIndex.value, pageSize, keyword: keyword.value.trim() || undefined }
    if (typeFilter.value !== 'all')
      params.type = Number(typeFilter.value)
    if (statusFilter.value === 'failed')
      params.status = 5
    else if (statusFilter.value !== 'all')
      params.status = Number(statusFilter.value)
    const res = await taskApi.list(params)
    tasks.value = Array.isArray(res?.items) ? res.items : []
    totalCount.value = Number(res?.totalCount || tasks.value.length)
    loadError.value = ''
    const maxPage = Math.max(1, Math.ceil(totalCount.value / pageSize))
    if (!silent && pageIndex.value > maxPage) {
      pageIndex.value = maxPage
      await loadList(false)
    }
  }
  catch (err) {
    if (!silent) {
      loadError.value = errorMessage(err, '加载任务列表失败')
      tasks.value = []
    }
  }
  finally {
    if (!silent)
      loading.value = false
  }
}
async function refreshAll(silent = false) {
  await Promise.all([loadSummary(), loadList(silent)])
}

async function startSync() {
  if (starting.value)
    return
  starting.value = true
  try {
    const res = await taskApi.startSync()
    toast.success(`已创建 ${res?.count ?? 0} 个同步任务`)
    await refreshAll()
  }
  catch (err) {
    toast.error(errorMessage(err, '创建同步任务失败'))
  }
  finally {
    starting.value = false
  }
}
async function probeStorage() {
  if (probing.value)
    return
  probing.value = true
  try {
    await taskApi.probeStorage()
    toast.success('存储探测完成，连接正常')
    await loadSummary()
  }
  catch (err) {
    toast.error(errorMessage(err, '存储探测失败'))
  }
  finally {
    probing.value = false
  }
}

async function runAction(t: any, action: string) {
  const key = `${t.id}:${action}`
  const label = ACTION_LABELS[action] || action
  const doAction = async () => {
    actingKey.value = key
    try {
      await taskApi.action(Number(t.type), t.id, action)
      toast.success(`${label}操作已提交`)
      await refreshAll(true)
      if (detailOpen.value && detailTask.value?.id === t.id)
        await openDetail(t)
    }
    finally {
      actingKey.value = ''
    }
  }
  if (isDangerAction(action)) {
    askConfirm({
      title: `确认${label}？`,
      description: action === 'cancel'
        ? `将取消任务「${t.title}」，未完成的作品会保留原记录，已成功的部分不会自动回滚。`
        : `将对任务「${t.title}」执行「${label}」，请确认已了解该操作的影响。`,
      confirmText: label,
      destructive: action !== 'archive',
      action: doAction,
    })
    return
  }
  if (actingKey.value)
    return
  try {
    await doAction()
  }
  catch (err) {
    toast.error(errorMessage(err, `${label}失败`))
  }
}
async function retryFailed(t: any) {
  const key = `${t.id}:retry-failed`
  if (actingKey.value)
    return
  actingKey.value = key
  try {
    await taskApi.retryFailed(Number(t.type), t.id)
    toast.success('重试任务已提交')
    await refreshAll(true)
  }
  catch (err) {
    toast.error(errorMessage(err, '重试失败'))
  }
  finally {
    actingKey.value = ''
  }
}
async function openDetail(t: any) {
  detailTask.value = t
  detailOpen.value = true
  detailItems.value = []
  detailLoading.value = true
  try {
    const res = await taskApi.items(Number(t.type), t.id, { pageIndex: 1, pageSize: 20 })
    detailItems.value = Array.isArray(res?.items) ? res.items : []
  }
  catch {
    detailItems.value = []
  }
  finally {
    detailLoading.value = false
  }
}
async function retryItem(item: any) {
  if (!detailTask.value || itemRetrying.value)
    return
  itemRetrying.value = item.id
  try {
    await taskApi.retryItem(Number(detailTask.value.type), detailTask.value.id, item.id)
    toast.success('已提交条目重试')
    const res = await taskApi.items(Number(detailTask.value.type), detailTask.value.id, { pageIndex: 1, pageSize: 20 })
    detailItems.value = Array.isArray(res?.items) ? res.items : []
  }
  catch (err) {
    toast.error(errorMessage(err, '重试失败'))
  }
  finally {
    itemRetrying.value = ''
  }
}
function resetFilters() {
  keyword.value = ''
  typeFilter.value = 'all'
  statusFilter.value = 'all'
}

let searchTimer: ReturnType<typeof setTimeout> | null = null
function submitSearch() {
  if (searchTimer)
    clearTimeout(searchTimer)
  if (pageIndex.value !== 1)
    pageIndex.value = 1
  else
    void loadList()
}
watch(keyword, () => {
  if (searchTimer)
    clearTimeout(searchTimer)
  searchTimer = setTimeout(submitSearch, 350)
})
watch([typeFilter, statusFilter], () => {
  if (pageIndex.value !== 1)
    pageIndex.value = 1
  else
    void loadList()
})
watch(pageIndex, () => {
  void loadList()
})

let timer: ReturnType<typeof setInterval> | null = null
onMounted(async () => {
  await refreshAll()
  timer = setInterval(() => {
    if (!document.hidden && !confirm.open && !detailOpen.value)
      void refreshAll(true)
  }, 8000)
})
onBeforeUnmount(() => {
  if (timer)
    clearInterval(timer)
})
</script>

<template>
  <BasicPage title="任务中心">
    <template #status>
      <Popover v-if="!storageHealthy">
        <PopoverTrigger as-child>
          <button
            type="button"
            class="inline-flex h-6 items-center gap-1.5 rounded-full border border-destructive/40 bg-destructive/10 px-2.5 text-xs font-medium text-destructive transition-colors hover:bg-destructive/20"
          >
            <AlertTriangleIcon class="size-3.5 shrink-0" />
            存储异常
          </button>
        </PopoverTrigger>
        <PopoverContent align="start" class="w-80 space-y-2 p-3 text-xs">
          <div class="font-medium text-destructive">
            存储节点暂不可用
          </div>
          <p class="break-words leading-relaxed text-muted-foreground">
            {{ globalStorageReason || '存储连接异常，相关同步任务已暂停等待恢复' }}
          </p>
          <div v-if="summary.storageHealth?.nextRetryAt" class="text-[11px] text-muted-foreground">
            预计下次自动探测：{{ formatDateTime(summary.storageHealth.nextRetryAt) }}
          </div>
        </PopoverContent>
      </Popover>
    </template>
    <template #actions>
      <Button v-if="!storageHealthy" variant="outline" size="sm" :disabled="probing" @click="probeStorage">
        <Loader2Icon v-if="probing" class="animate-spin" />
        <CheckCircle2Icon v-else />
        存储探测
      </Button>
      <Button size="sm" :disabled="starting" @click="startSync">
        <Loader2Icon v-if="starting" class="animate-spin" />
        <RefreshCwIcon v-else />
        立即同步
      </Button>
      <DropdownMenu>
        <DropdownMenuTrigger as-child>
          <Button variant="outline" size="icon-sm" aria-label="更多操作">
            <MoreHorizontalIcon />
          </Button>
        </DropdownMenuTrigger>
        <DropdownMenuContent align="end" class="w-44">
          <DropdownMenuItem :disabled="probing" @click="probeStorage">
            <CheckCircle2Icon />存储探测
          </DropdownMenuItem>
          <DropdownMenuItem @click="refreshAll()">
            <RefreshCwIcon />刷新列表
          </DropdownMenuItem>
        </DropdownMenuContent>
      </DropdownMenu>
    </template>

    <div class="space-y-4">
      <PageErrorAlert :message="loadError" @retry="refreshAll()" />

      <Card class="gap-0 overflow-hidden py-0">
        <div class="no-scrollbar flex items-stretch overflow-x-auto">
          <div v-for="item in summaryItems" :key="item.label" class="flex min-w-24 flex-1 shrink-0 items-center justify-between gap-2 border-r px-4 py-3 last:border-r-0">
            <span class="text-xs whitespace-nowrap text-muted-foreground">{{ item.label }}</span>
            <span class="text-base font-bold tabular-nums" :class="item.tone">{{ item.value }}</span>
          </div>
        </div>
      </Card>

      <Card class="gap-0 overflow-hidden py-0">
        <div class="space-y-2 border-b p-3">
          <div class="flex flex-wrap items-center gap-2">
            <SearchInput
              v-model="keyword"
              placeholder="搜索任务名称或错误原因"
              class="min-w-0 flex-1 md:max-w-72"
              @submit="submitSearch"
            />
            <Button
              variant="outline"
              size="sm"
              class="shrink-0 md:hidden"
              @click="mobileFilterOpen = !mobileFilterOpen"
            >
              <SlidersHorizontalIcon class="size-3.5" />
              筛选
              <Badge v-if="activeSecondaryFilters" variant="secondary" class="ml-0.5 h-4 px-1 text-[10px]">
                {{ activeSecondaryFilters }}
              </Badge>
              <ChevronDownIcon class="size-3.5 transition-transform" :class="mobileFilterOpen ? 'rotate-180' : ''" />
            </Button>
            <div class="hidden items-center gap-2 md:flex">
              <SimpleSelect v-model="typeFilter" :options="typeOptions" class="w-36" placeholder="任务类型" />
              <SimpleSelect v-model="statusFilter" :options="statusOptions" class="w-36" placeholder="任务状态" />
              <Button v-if="hasFilter" variant="ghost" size="sm" @click="resetFilters">
                重置
              </Button>
            </div>
            <div class="ml-auto hidden text-xs text-muted-foreground md:block">
              共 {{ formatNumber(totalCount) }} 个任务 · 每 8 秒自动刷新
            </div>
          </div>

          <div v-if="mobileFilterOpen" class="grid grid-cols-2 gap-2 pt-1 md:hidden">
            <SimpleSelect v-model="typeFilter" :options="typeOptions" placeholder="任务类型" />
            <SimpleSelect v-model="statusFilter" :options="statusOptions" placeholder="任务状态" />
            <div class="col-span-2 flex items-center justify-between text-xs text-muted-foreground">
              <span>共 {{ formatNumber(totalCount) }} 个任务</span>
              <Button v-if="hasFilter" variant="ghost" size="xs" @click="resetFilters">
                重置筛选
              </Button>
            </div>
          </div>
        </div>

        <div v-if="loading && !tasks.length" class="space-y-3 p-4">
          <Skeleton v-for="i in 3" :key="i" class="h-24 w-full" />
        </div>
        <div v-else-if="!tasks.length" class="flex h-44 flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
          <CheckCircle2Icon class="size-7 opacity-50" />
          {{ hasFilter ? '没有符合条件的任务' : '当前没有任务，点击右上角立即同步开始' }}
        </div>
        <div v-else class="divide-y">
          <div
            v-for="t in tasks"
            :key="`${t.type}-${t.id}`"
            class="flex min-w-0 cursor-pointer flex-col gap-3 overflow-hidden p-4 transition-colors hover:bg-muted/40 md:flex-row md:items-start"
            @click="openDetail(t)"
          >
            <div class="flex min-w-0 flex-1 gap-3">
              <span
                class="flex size-9 shrink-0 items-center justify-center rounded-lg"
                :class="taskStatusTone(t.status) === 'red' ? 'bg-destructive/10 text-destructive' : taskStatusTone(t.status) === 'green' ? 'bg-emerald-500/12 text-emerald-600 dark:text-emerald-400' : taskStatusTone(t.status) === 'blue' ? 'bg-blue-500/12 text-blue-600 dark:text-blue-400' : 'bg-muted text-muted-foreground'"
              >
                <Loader2Icon v-if="Number(t.status) === 1 || Number(t.status) === 13" class="size-4 animate-spin" />
                <AlertTriangleIcon v-else-if="taskStatusTone(t.status) === 'red'" class="size-4" />
                <CheckCircle2Icon v-else-if="taskStatusTone(t.status) === 'green'" class="size-4" />
                <ClockIcon v-else class="size-4" />
              </span>
              <div class="min-w-0 flex-1 space-y-1.5">
                <div class="flex flex-wrap items-center gap-2">
                  <span class="break-words text-sm font-semibold">{{ t.title || '未命名任务' }}</span>
                  <StatusBadge :tone="taskStatusTone(t.status)" :dot="Number(t.status) === 1">
                    {{ TASK_STATUS_LABELS[Number(t.status)] || '未知状态' }}
                  </StatusBadge>
                </div>
                <div class="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-muted-foreground">
                  <span>{{ TASK_TYPE_LABELS[Number(t.type)] || '任务' }}</span>
                  <span class="tabular-nums">已完成 {{ t.successCount ?? 0 }} / {{ t.totalCount ?? 0 }} 项</span>
                  <span v-if="t.failedCount">失败 {{ t.failedCount }} 项</span>
                  <span class="whitespace-nowrap">{{ formatDateTime(t.createdAt) }} 创建</span>
                </div>
                <div class="flex items-center gap-2.5 pt-0.5">
                  <Progress :model-value="taskProgress(t)" class="h-1.5 flex-1" :class="progressClass(t)" />
                  <span class="w-9 text-right text-xs font-semibold tabular-nums">{{ taskProgress(t) }}%</span>
                </div>
                <div v-if="t.currentFile" class="truncate text-xs text-muted-foreground">
                  当前：{{ t.currentFile }}
                </div>
                <Alert v-if="t.errorMessage && !isDuplicateGlobalError(t)" variant="destructive" class="py-2">
                  <AlertTriangleIcon />
                  <AlertDescription class="min-w-0 break-all text-xs text-foreground/90">
                    {{ t.errorMessage }}
                  </AlertDescription>
                </Alert>
              </div>
            </div>
            <div v-if="(t.availableActions || []).length" class="flex shrink-0 flex-wrap items-center gap-1.5 pl-12 md:justify-end md:pl-0" @click.stop>
              <Button v-if="(t.availableActions || []).includes('retry-failed')" variant="outline" size="sm" :disabled="actingKey === `${t.id}:retry-failed`" @click="retryFailed(t)">
                <Loader2Icon v-if="actingKey === `${t.id}:retry-failed`" class="animate-spin" />
                <RotateCcwIcon v-else />
                重试失败项
              </Button>
              <Button
                v-for="action in actionsOf(t).slice(0, 2)"
                :key="action"
                variant="outline"
                size="sm"
                :disabled="actingKey === `${t.id}:${action}`"
                @click="runAction(t, action)"
              >
                <Loader2Icon v-if="actingKey === `${t.id}:${action}`" class="animate-spin" />
                {{ ACTION_LABELS[action] || action }}
              </Button>
              <DropdownMenu v-if="actionsOf(t).length > 2">
                <DropdownMenuTrigger as-child>
                  <Button variant="ghost" size="icon-sm" aria-label="更多操作">
                    <MoreHorizontalIcon />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" class="w-40">
                  <DropdownMenuItem
                    v-for="action in actionsOf(t).slice(2)"
                    :key="action"
                    :variant="isDangerAction(action) ? 'destructive' : 'default'"
                    @click="runAction(t, action)"
                  >
                    <component :is="ACTION_ICONS[action]" v-if="ACTION_ICONS[action]" />
                    {{ ACTION_LABELS[action] || action }}
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
          </div>
        </div>
        <PaginationBar
          v-model:page="pageIndex"
          :total="totalCount"
          :total-pages="totalPages"
          :loading="loading"
        />
      </Card>
    </div>

    <!-- 任务详情 -->
    <Dialog v-model:open="detailOpen">
      <DialogContent class="flex max-h-[85vh] flex-col sm:max-w-xl">
        <DialogHeader class="shrink-0">
          <DialogTitle class="pr-6 text-base">
            {{ detailTask?.title || '任务详情' }}
          </DialogTitle>
          <DialogDescription>
            {{ TASK_TYPE_LABELS[Number(detailTask?.type)] || '任务' }} · {{ formatDateTime(detailTask?.createdAt) }} 创建
          </DialogDescription>
        </DialogHeader>
        <div v-if="detailTask" class="min-h-0 flex-1 space-y-4 overflow-y-auto text-sm">
          <div class="grid grid-cols-3 gap-2">
            <div class="rounded-lg border px-3 py-2">
              <div class="text-xs text-muted-foreground">
                进度
              </div>
              <div class="mt-0.5 text-base font-bold tabular-nums">
                {{ taskProgress(detailTask) }}%
              </div>
            </div>
            <div class="rounded-lg border px-3 py-2">
              <div class="text-xs text-muted-foreground">
                成功 / 总数
              </div>
              <div class="mt-0.5 text-base font-bold tabular-nums">
                {{ detailTask.successCount ?? 0 }} / {{ detailTask.totalCount ?? 0 }}
              </div>
            </div>
            <div class="rounded-lg border px-3 py-2">
              <div class="text-xs text-muted-foreground">
                失败 / 跳过
              </div>
              <div class="mt-0.5 text-base font-bold tabular-nums">
                {{ detailTask.failedCount ?? 0 }} / {{ detailTask.skippedCount ?? 0 }}
              </div>
            </div>
          </div>
          <Alert v-if="detailTask.errorMessage" variant="destructive">
            <AlertTriangleIcon />
            <AlertDescription class="break-words">
              {{ detailTask.errorMessage }}
            </AlertDescription>
          </Alert>
          <div>
            <div class="mb-1.5 text-xs font-semibold text-muted-foreground">
              任务条目
            </div>
            <div v-if="detailLoading" class="space-y-2">
              <Skeleton v-for="i in 3" :key="i" class="h-12 w-full" />
            </div>
            <div v-else-if="!detailItems.length" class="rounded-lg border py-8 text-center text-xs text-muted-foreground">
              暂无条目明细
            </div>
            <div v-else class="divide-y rounded-lg border">
              <div v-for="item in detailItems" :key="item.id" class="flex min-w-0 items-start gap-2.5 px-3 py-2.5">
                <div class="min-w-0 flex-1">
                  <div class="line-clamp-2 text-[13px] font-medium break-words">
                    {{ item.videoTitle || item.videoId || '未命名条目' }}
                  </div>
                  <div class="mt-0.5 text-xs break-all text-muted-foreground">
                    {{ item.author || '未知作者' }}
                    <span v-if="item.errorMessage" class="text-destructive"> · {{ item.errorMessage }}</span>
                  </div>
                </div>
                <StatusBadge :tone="Number(item.stage) === 6 ? 'red' : Number(item.stage) === 4 || Number(item.stage) === 5 ? 'green' : Number(item.stage) === 7 ? 'neutral' : 'blue'">
                  {{ STAGE_LABELS[Number(item.stage)] || '处理中' }}
                </StatusBadge>
                <Button v-if="Number(item.stage) === 6" variant="outline" size="xs" :disabled="itemRetrying === item.id" @click="retryItem(item)">
                  <Loader2Icon v-if="itemRetrying === item.id" class="animate-spin" />重试
                </Button>
              </div>
            </div>
          </div>
        </div>
        <DialogFooter class="shrink-0">
          <Button variant="outline" size="sm" @click="detailOpen = false">
            关闭
          </Button>
          <Button
            v-if="detailTask && (detailTask.availableActions || []).includes('retry-failed')"
            size="sm"
            :disabled="actingKey === `${detailTask.id}:retry-failed`"
            @click="detailTask && retryFailed(detailTask)"
          >
            <Loader2Icon v-if="actingKey === `${detailTask.id}:retry-failed`" class="animate-spin" />
            <RotateCcwIcon v-else />
            重试失败项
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
