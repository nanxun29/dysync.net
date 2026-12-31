<script setup lang="ts">
import { ChevronDownIcon, DownloadIcon, Loader2Icon, MoreHorizontalIcon, MusicIcon, PlayIcon, PlusIcon, RefreshCwIcon, RotateCcwIcon, SlidersHorizontalIcon, XIcon } from '@lucide/vue'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import PaginationBar from '@/components/dysync/pagination-bar.vue'
import SearchInput from '@/components/dysync/search-input.vue'
import SimpleSelect from '@/components/dysync/simple-select.vue'
import StatusBadge from '@/components/dysync/status-badge.vue'
import { BasicPage } from '@/components/global-layout'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { errorMessage } from '@/lib/api-client'
import { getToken } from '@/lib/auth-token'
import { formatBytes, formatDateTime, formatNumber } from '@/lib/format'
import { audioApi } from '@/services/api/dysync'

defineOptions({ name: 'AudioPage' })

const STATUS_META: Record<string, { label: string, tone: 'green' | 'blue' | 'amber' | 'red' | 'neutral' }> = {
  completed: { label: '已完成', tone: 'green' },
  processing: { label: '处理中', tone: 'blue' },
  queued: { label: '排队中', tone: 'amber' },
  failed: { label: '失败', tone: 'red' },
}

const loading = ref(false)
const loadError = ref('')
const mobileFilterOpen = ref(false)
const records = ref<any[]>([])
const total = ref(0)
const page = ref(1)
const pageSize = ref('10')
const keyword = ref('')
const author = ref('')
const status = ref('all')
const format = ref('all')

const playerTitle = ref('')
const playerSub = ref('')
const playing = ref(false)
const audioEl = ref<HTMLAudioElement | null>(null)
const currentUrl = ref('')
const currentId = ref('')

const pageSizeOptions = [
  { label: '每页 10 条', value: '10' },
  { label: '每页 20 条', value: '20' },
  { label: '每页 50 条', value: '50' },
]
const statusOptions = [
  { label: '全部状态', value: 'all' },
  { label: '已完成', value: 'completed' },
  { label: '处理中', value: 'processing' },
  { label: '排队中', value: 'queued' },
  { label: '失败', value: 'failed' },
]
const formatOptions = [
  { label: '全部格式', value: 'all' },
  { label: 'MP3', value: 'mp3' },
  { label: 'M4A', value: 'm4a' },
]
const totalPages = computed(() => Math.max(1, Math.ceil(total.value / Number(pageSize.value))))
const activeSecondaryFilters = computed(() => (author.value.trim() ? 1 : 0) + (status.value !== 'all' ? 1 : 0) + (format.value !== 'all' ? 1 : 0))
const hasFilter = computed(() => !!keyword.value.trim() || activeSecondaryFilters.value > 0)

function hasRowActions(r: any) {
  return r.status !== 'queued' && r.status !== 'processing'
}

const confirm = reactive<{ open: boolean, title: string, description: string, confirmText: string, loading: boolean, action: null | (() => Promise<void>) }>({
  open: false,
  title: '',
  description: '',
  confirmText: '确认',
  loading: false,
  action: null,
})
function askConfirm(opts: { title: string, description: string, confirmText?: string, action: () => Promise<void> }) {
  Object.assign(confirm, { open: true, title: opts.title, description: opts.description, confirmText: opts.confirmText || '确认', action: opts.action })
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
    const res = await audioApi.list({
      page: page.value,
      pageSize: Number(pageSize.value),
      title: keyword.value.trim() || undefined,
      author: author.value.trim() || undefined,
      status: status.value === 'all' ? undefined : status.value,
      format: format.value === 'all' ? undefined : format.value,
    })
    records.value = Array.isArray(res?.records) ? res.records : []
    total.value = Number(res?.total || 0)
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载音频导出记录失败')
    records.value = []
    total.value = 0
  }
  finally {
    loading.value = false
  }
}
function resetFilters() {
  keyword.value = ''
  author.value = ''
  status.value = 'all'
  format.value = 'all'
  page.value = 1
}

async function fetchBlob(url: string) {
  const res = await fetch(url, { headers: { Authorization: `Bearer ${getToken()}` } })
  if (!res.ok)
    throw new Error('文件获取失败，可能尚未导出完成')
  return res.blob()
}
function stopPlayer() {
  if (audioEl.value) {
    audioEl.value.pause()
    audioEl.value = null
  }
  playing.value = false
  currentId.value = ''
  if (currentUrl.value) {
    URL.revokeObjectURL(currentUrl.value)
    currentUrl.value = ''
  }
}
async function preview(record: any) {
  if (record.status !== 'completed') {
    toast.info('音频尚未导出完成')
    return
  }
  stopPlayer()
  try {
    toast.info('正在加载音频…')
    const blob = await fetchBlob(audioApi.downloadUrl(record.id))
    currentUrl.value = URL.createObjectURL(blob)
    const audio = new Audio(currentUrl.value)
    audioEl.value = audio
    playerTitle.value = record.fileName || record.videoTitle || '音频'
    playerSub.value = `${record.author || '未知作者'} · ${String(record.format || '').toUpperCase()}${record.fileSize ? ` · ${formatBytes(record.fileSize)}` : ''}`
    currentId.value = record.id
    audio.onended = () => {
      playing.value = false
    }
    await audio.play()
    playing.value = true
  }
  catch (err) {
    stopPlayer()
    toast.error(errorMessage(err, '试听失败'))
  }
}
async function download(record: any) {
  if (record.status !== 'completed') {
    toast.info('音频尚未导出完成')
    return
  }
  try {
    toast.info('开始下载音频…')
    const blob = await fetchBlob(audioApi.downloadUrl(record.id))
    const url = URL.createObjectURL(blob)
    const a = document.createElement('a')
    a.href = url
    a.download = record.fileName || `${record.videoTitle || '音频'}.${record.format || 'mp3'}`
    document.body.appendChild(a)
    a.click()
    a.remove()
    setTimeout(() => URL.revokeObjectURL(url), 3000)
  }
  catch (err) {
    toast.error(errorMessage(err, '下载失败'))
  }
}
function reExport(record: any) {
  askConfirm({
    title: '重新导出音频',
    description: `将重新从《${record.videoTitle || '原作品'}》提取音频并按原格式导出，完成后覆盖同名文件。`,
    confirmText: '重新导出',
    action: async () => {
      await audioApi.create({ videoId: record.videoId, exportId: record.id, format: record.format || 'mp3', overwrite: true })
      toast.success('已重新提交音频导出任务')
      await load()
    },
  })
}
function statusMeta(s: string) {
  return STATUS_META[s] || { label: s || '未知', tone: 'neutral' as const }
}

let timer: ReturnType<typeof setTimeout> | null = null
function submitSearch() {
  if (timer)
    clearTimeout(timer)
  if (page.value !== 1)
    page.value = 1
  else
    load()
}
watch([keyword, author], () => {
  if (timer)
    clearTimeout(timer)
  timer = setTimeout(submitSearch, 350)
})
watch([status, format, pageSize], () => {
  if (page.value !== 1)
    page.value = 1
  else
    load()
})
watch(page, load)

onMounted(load)
onBeforeUnmount(stopPlayer)
</script>

<template>
  <BasicPage title="音频导出">
    <template #actions>
      <Button variant="outline" size="sm" :disabled="loading" @click="load">
        <RefreshCwIcon :class="loading ? 'animate-spin' : ''" />刷新
      </Button>
      <Button size="sm" as-child>
        <RouterLink to="/records">
          <PlusIcon />从作品创建导出
        </RouterLink>
      </Button>
    </template>

    <div class="space-y-3">
      <PageErrorAlert :message="loadError" @retry="load" />

      <Card class="gap-0 overflow-hidden py-0">
        <div class="space-y-2 border-b p-3">
          <div class="flex flex-wrap items-center gap-2">
            <SearchInput
              v-model="keyword"
              placeholder="搜索视频或音频标题"
              class="min-w-0 flex-1 md:max-w-64"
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
              <Input v-model="author" placeholder="按作者筛选" class="h-9 w-36" aria-label="按作者筛选" />
              <SimpleSelect v-model="status" :options="statusOptions" class="w-30" placeholder="状态" />
              <SimpleSelect v-model="format" :options="formatOptions" class="w-28" placeholder="格式" />
              <SimpleSelect v-model="pageSize" :options="pageSizeOptions" class="hidden w-30 lg:flex" placeholder="每页条数" />
              <Button v-if="hasFilter" variant="ghost" size="sm" @click="resetFilters">
                重置
              </Button>
            </div>
            <div class="ml-auto hidden text-xs text-muted-foreground md:block">
              共 {{ formatNumber(total) }} 条
            </div>
          </div>

          <div v-if="mobileFilterOpen" class="grid grid-cols-2 gap-2 pt-1 md:hidden">
            <Input v-model="author" placeholder="按作者筛选" class="col-span-2 h-9" aria-label="按作者筛选" />
            <SimpleSelect v-model="status" :options="statusOptions" placeholder="状态" />
            <SimpleSelect v-model="format" :options="formatOptions" placeholder="格式" />
            <div class="col-span-2 flex items-center justify-between text-xs text-muted-foreground">
              <span>共 {{ formatNumber(total) }} 条</span>
              <Button v-if="hasFilter" variant="ghost" size="xs" @click="resetFilters">
                重置筛选
              </Button>
            </div>
          </div>
        </div>

        <!-- 桌面端表格 -->
        <div class="hidden md:block">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead>音频名称</TableHead>
                <TableHead class="hidden xl:table-cell">
                  作者
                </TableHead>
                <TableHead class="hidden lg:table-cell">
                  原视频标题
                </TableHead>
                <TableHead>格式</TableHead>
                <TableHead>状态</TableHead>
                <TableHead class="hidden text-right lg:table-cell">
                  大小
                </TableHead>
                <TableHead class="hidden xl:table-cell">
                  创建时间
                </TableHead>
                <TableHead class="w-14 text-right">
                  操作
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              <template v-if="loading">
                <TableRow v-for="i in 4" :key="i">
                  <TableCell><Skeleton class="h-5 w-56" /></TableCell>
                  <TableCell colspan="7">
                    <Skeleton class="h-4 w-full" />
                  </TableCell>
                </TableRow>
              </template>
              <TableRow v-else-if="!records.length">
                <TableCell colspan="8" class="h-36 text-center text-sm text-muted-foreground">
                  {{ hasFilter ? '没有符合条件的音频导出记录' : '暂无音频导出记录，可在同步记录中为作品创建导出' }}
                </TableCell>
              </TableRow>
              <TableRow v-for="r in records" v-else :key="r.id">
                <TableCell class="min-w-0 max-w-90">
                  <div class="flex min-w-0 items-center gap-2.5">
                    <span class="flex size-8 shrink-0 items-center justify-center rounded-lg bg-orange-500/12 text-orange-600 dark:text-orange-300">
                      <MusicIcon class="size-4" />
                    </span>
                    <button type="button" class="min-w-0 truncate text-left text-[13px] font-medium hover:text-primary" @click="preview(r)">
                      {{ r.fileName || r.videoTitle || '未命名音频' }}
                    </button>
                  </div>
                </TableCell>
                <TableCell class="hidden whitespace-nowrap xl:table-cell">
                  {{ r.author || '--' }}
                </TableCell>
                <TableCell class="hidden max-w-48 truncate text-xs text-muted-foreground lg:table-cell">
                  {{ r.videoTitle || '--' }}
                </TableCell>
                <TableCell class="whitespace-nowrap">
                  <StatusBadge tone="outline" class="font-mono uppercase">
                    {{ r.format || '--' }}
                  </StatusBadge>
                </TableCell>
                <TableCell class="whitespace-nowrap">
                  <StatusBadge :tone="statusMeta(r.status).tone" :dot="r.status === 'processing'">
                    {{ statusMeta(r.status).label }}
                  </StatusBadge>
                </TableCell>
                <TableCell class="hidden whitespace-nowrap text-right text-xs tabular-nums text-muted-foreground lg:table-cell">
                  {{ formatBytes(r.fileSize) }}
                </TableCell>
                <TableCell class="hidden whitespace-nowrap text-xs tabular-nums text-muted-foreground xl:table-cell">
                  {{ formatDateTime(r.createdAt) }}
                </TableCell>
                <TableCell class="w-14 text-right">
                  <DropdownMenu v-if="hasRowActions(r)">
                    <DropdownMenuTrigger as-child>
                      <Button variant="ghost" size="icon-sm" aria-label="更多操作">
                        <MoreHorizontalIcon />
                      </Button>
                    </DropdownMenuTrigger>
                    <DropdownMenuContent align="end" class="w-40">
                      <DropdownMenuItem v-if="r.status === 'completed'" @click="preview(r)">
                        <PlayIcon />试听
                      </DropdownMenuItem>
                      <DropdownMenuItem v-if="r.status === 'completed'" @click="download(r)">
                        <DownloadIcon />下载音频
                      </DropdownMenuItem>
                      <DropdownMenuSeparator v-if="r.status === 'completed'" />
                      <DropdownMenuItem @click="reExport(r)">
                        <RotateCcwIcon />重新导出
                      </DropdownMenuItem>
                    </DropdownMenuContent>
                  </DropdownMenu>
                </TableCell>
              </TableRow>
            </TableBody>
          </Table>
        </div>

        <!-- 移动端卡片 -->
        <div class="divide-y md:hidden">
          <div v-if="loading" class="space-y-3 p-4">
            <Skeleton v-for="i in 3" :key="i" class="h-16 w-full" />
          </div>
          <div v-else-if="!records.length" class="flex h-36 items-center justify-center text-sm text-muted-foreground">
            {{ hasFilter ? '没有符合条件的音频导出记录' : '暂无音频导出记录' }}
          </div>
          <div v-for="r in records" v-else :key="r.id" class="flex min-w-0 flex-col gap-2 overflow-hidden p-3.5">
            <div class="flex min-w-0 items-start gap-2.5">
              <span class="flex size-8 shrink-0 items-center justify-center rounded-lg bg-orange-500/12 text-orange-600 dark:text-orange-300">
                <MusicIcon class="size-4" />
              </span>
              <div class="min-w-0 flex-1">
                <div class="line-clamp-2 text-[13px] font-medium break-words">
                  {{ r.fileName || r.videoTitle || '未命名音频' }}
                </div>
                <div class="mt-1 line-clamp-2 text-xs break-words text-muted-foreground">
                  {{ r.author || '未知作者' }} · {{ r.videoTitle || '--' }}
                </div>
              </div>
              <DropdownMenu v-if="hasRowActions(r)">
                <DropdownMenuTrigger as-child>
                  <Button variant="ghost" size="icon-sm" aria-label="更多操作">
                    <MoreHorizontalIcon />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" class="w-40">
                  <DropdownMenuItem v-if="r.status === 'completed'" @click="preview(r)">
                    <PlayIcon />试听
                  </DropdownMenuItem>
                  <DropdownMenuItem v-if="r.status === 'completed'" @click="download(r)">
                    <DownloadIcon />下载音频
                  </DropdownMenuItem>
                  <DropdownMenuItem @click="reExport(r)">
                    <RotateCcwIcon />重新导出
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
            <div class="flex flex-wrap items-center gap-2 pl-10.5 text-xs text-muted-foreground">
              <StatusBadge tone="outline" class="font-mono uppercase">
                {{ r.format || '--' }}
              </StatusBadge>
              <StatusBadge :tone="statusMeta(r.status).tone" :dot="r.status === 'processing'">
                {{ statusMeta(r.status).label }}
              </StatusBadge>
              <span>{{ formatBytes(r.fileSize) }}</span>
              <span class="whitespace-nowrap">{{ formatDateTime(r.createdAt) }}</span>
            </div>
          </div>
        </div>

        <PaginationBar
          v-if="!loading"
          :page="page"
          :total-pages="totalPages"
          :total="total"
          @update:page="page = $event"
        />
      </Card>
    </div>

    <!-- 试听播放条 -->
    <div v-if="currentId" class="fixed bottom-4 left-1/2 z-50 flex w-[min(540px,calc(100vw-24px))] -translate-x-1/2 items-center gap-3 rounded-xl border bg-card p-3 shadow-lg">
      <span class="flex size-10 shrink-0 items-center justify-center rounded-lg bg-orange-500/15 text-orange-600 dark:text-orange-300">
        <MusicIcon class="size-5" />
      </span>
      <div class="min-w-0 flex-1">
        <div class="truncate text-[13px] font-semibold">
          {{ playerTitle }}
        </div>
        <div class="truncate text-xs text-muted-foreground">
          {{ playerSub }} · {{ playing ? '正在播放' : '已暂停' }}
        </div>
      </div>
      <Button variant="ghost" size="icon-sm" aria-label="停止试听" @click="stopPlayer">
        <XIcon />
      </Button>
    </div>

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
          <Button :disabled="confirm.loading" @click="runConfirm">
            <Loader2Icon v-if="confirm.loading" class="animate-spin" />{{ confirm.confirmText }}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  </BasicPage>
</template>
