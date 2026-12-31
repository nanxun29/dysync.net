<script setup lang="ts">
import { ChevronDownIcon, DownloadIcon, FilmIcon, ListFilterIcon, Loader2Icon, MoreHorizontalIcon, PlayIcon, RefreshCwIcon, RotateCcwIcon, Share2Icon, SlidersHorizontalIcon, Trash2Icon } from '@lucide/vue'
import { computed, onMounted, reactive, ref, watch } from 'vue'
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
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuLabel, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Skeleton } from '@/components/ui/skeleton'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { errorMessage } from '@/lib/api-client'
import { formatBytes, formatDateTime, formatNumber, videoTypeLabel } from '@/lib/format'
import { audioApi, followApi, videoApi } from '@/services/api/dysync'

import ExclusionsDialog from './components/exclusions-dialog.vue'

defineOptions({ name: 'RecordsPage' })

const loading = ref(false)
const loadError = ref('')
const mobileFilterOpen = ref(false)
const exclusionsOpen = ref(false)
const rows = ref<any[]>([])
const total = ref(0)
const pageIndex = ref(1)
const pageSize = ref('20')
const keyword = ref('')
const account = ref('all')
const type = ref('*')
const accounts = ref<any[]>([])
const selected = ref<Set<string>>(new Set())
const detailVideo = ref<any>(null)

const typeOptions = [
  { label: '全部类型', value: '*' },
  { label: '喜欢的', value: '1' },
  { label: '收藏的', value: '2' },
  { label: '关注的', value: '3' },
  { label: '图文视频', value: '4' },
  { label: '自定义收藏', value: '5' },
  { label: '合集', value: '6' },
  { label: '短剧', value: '7' },
]
const pageSizeOptions = [
  { label: '每页 10 条', value: '10' },
  { label: '每页 20 条', value: '20' },
  { label: '每页 50 条', value: '50' },
]
const accountOptions = computed(() => [
  { label: '全部账号', value: 'all' },
  ...accounts.value.map(a => ({ label: a.name || a.key || '未命名账号', value: String(a.key ?? a.cookieId ?? '') })).filter(o => o.value),
])

const totalPages = computed(() => Math.max(1, Math.ceil(total.value / Number(pageSize.value))))
const activeSecondaryFilters = computed(() => (account.value !== 'all' ? 1 : 0) + (type.value !== '*' ? 1 : 0))
const hasFilter = computed(() => !!keyword.value.trim() || activeSecondaryFilters.value > 0)
const selectedIds = computed(() => rows.value.filter(r => selected.value.has(r.id)).map(r => r.id))
const allChecked = computed(() => rows.value.length > 0 && rows.value.every(r => selected.value.has(r.id)))
const someChecked = computed(() => rows.value.some(r => selected.value.has(r.id)))

const confirm = reactive<{
  open: boolean
  title: string
  description: string
  confirmText: string
  destructive: boolean
  loading: boolean
  action: null | (() => Promise<void>)
}>({ open: false, title: '', description: '', confirmText: '确认', destructive: false, loading: false, action: null })

function askConfirm(opts: { title: string, description: string, confirmText?: string, destructive?: boolean, action: () => Promise<void> }) {
  confirm.open = true
  confirm.title = opts.title
  confirm.description = opts.description
  confirm.confirmText = opts.confirmText || '确认'
  confirm.destructive = !!opts.destructive
  confirm.action = opts.action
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

async function loadAccounts() {
  try {
    const res = await followApi.groups()
    accounts.value = Array.isArray(res) ? res : []
  }
  catch {
    accounts.value = []
  }
}

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    const res = await videoApi.paged({
      pageIndex: pageIndex.value,
      pageSize: Number(pageSize.value),
      title: keyword.value.trim() || undefined,
      cookieId: account.value === 'all' ? undefined : account.value,
      viedoType: type.value,
    })
    rows.value = Array.isArray(res?.data) ? res.data : []
    total.value = Number(res?.total || 0)
    const maxPage = Math.max(1, Math.ceil(total.value / Number(pageSize.value)))
    if (pageIndex.value > maxPage) {
      pageIndex.value = maxPage
      await load()
    }
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载同步记录失败')
    rows.value = []
    total.value = 0
  }
  finally {
    loading.value = false
  }
}

function resetFilters() {
  keyword.value = ''
  account.value = 'all'
  type.value = '*'
  pageIndex.value = 1
}

function toggleRow(id: string) {
  const next = new Set(selected.value)
  if (next.has(id))
    next.delete(id)
  else
    next.add(id)
  selected.value = next
}
function toggleAll(checked: boolean | 'indeterminate') {
  const next = new Set(selected.value)
  rows.value.forEach((r) => {
    if (checked === true)
      next.add(r.id)
    else
      next.delete(r.id)
  })
  selected.value = next
}

function coverUrl(v: any) {
  return videoApi.cover(v.id)
}

async function redownload(ids: string[]) {
  if (!ids.length)
    return
  askConfirm({
    title: ids.length > 1 ? `重新替换 ${ids.length} 个作品` : '重新替换作品',
    description: '将重新读取完整线上作品、下载并校验全部片段，成功后才会切换记录；失败时保留原记录与文件。',
    confirmText: '开始替换',
    action: async () => {
      await videoApi.redown(ids)
      toast.success('替换任务已提交，可在任务中心查看进度')
      selected.value = new Set()
      await load()
    },
  })
}
function audioExport(ids: string[]) {
  if (!ids.length)
    return
  askConfirm({
    title: ids.length > 1 ? `导出 ${ids.length} 个作品的音频` : '导出音频',
    description: '将按默认 MP3 格式创建音频导出任务，可在音频导出页查看进度与下载。',
    confirmText: '创建任务',
    action: async () => {
      const results = await Promise.allSettled(ids.map(id => audioApi.create({ videoId: id, format: 'mp3', overwrite: true })))
      const ok = results.filter(r => r.status === 'fulfilled').length
      const fail = results.length - ok
      if (fail === 0)
        toast.success(ids.length > 1 ? `已创建 ${ok} 个音频导出任务` : '已创建音频导出任务')
      else if (ok > 0)
        toast.warning(`已创建 ${ok} 个音频导出任务，${fail} 个提交失败`)
      else
        toast.error(errorMessage((results[0] as PromiseRejectedResult).reason, '音频导出提交失败'))
      selected.value = new Set()
    },
  })
}
function deleteVideos(ids: string[]) {
  if (!ids.length)
    return
  askConfirm({
    title: ids.length > 1 ? `永久删除 ${ids.length} 个作品` : '永久删除作品',
    description: '将永久删除所选作品及其本地与远程文件，此操作不可恢复，已生成的分享链接也会失效。',
    confirmText: '永久删除',
    destructive: true,
    action: async () => {
      if (ids.length === 1) {
        await videoApi.deleteOne(ids[0])
        toast.success('已永久删除作品')
      }
      else {
        await videoApi.batchDelete(ids)
        toast.success(`已提交 ${ids.length} 个作品的永久删除`)
      }
      selected.value = new Set()
      if (detailVideo.value && ids.includes(detailVideo.value.id))
        detailVideo.value = null
      await load()
    },
  })
}
async function shareVideo(v: any) {
  const url = `${window.location.origin}/share/${v.id}/${v.shareKey || ''}`
  try {
    await navigator.clipboard.writeText(url)
    toast.success('分享链接已复制')
  }
  catch {
    toast.info(url)
  }
}

watch(pageIndex, () => {
  selected.value = new Set()
  load()
})
watch([pageSize, account, type], () => {
  selected.value = new Set()
  if (pageIndex.value !== 1)
    pageIndex.value = 1
  else
    load()
})
let searchTimer: ReturnType<typeof setTimeout> | null = null
function submitSearch() {
  if (searchTimer)
    clearTimeout(searchTimer)
  selected.value = new Set()
  if (pageIndex.value !== 1)
    pageIndex.value = 1
  else
    load()
}
watch(keyword, () => {
  if (searchTimer)
    clearTimeout(searchTimer)
  searchTimer = setTimeout(submitSearch, 350)
})

onMounted(async () => {
  await loadAccounts()
  await load()
})
</script>

<template>
  <BasicPage title="同步记录">
    <template #actions>
      <Button variant="outline" size="sm" @click="exclusionsOpen = true">
        <ListFilterIcon />
        永久排除
      </Button>
      <Button size="sm" :disabled="loading" @click="load">
        <RefreshCwIcon :class="loading ? 'animate-spin' : ''" />
        刷新
      </Button>
    </template>

    <div class="space-y-3">
      <PageErrorAlert :message="loadError" @retry="load" />

      <Card class="gap-0 overflow-hidden py-0">
        <div class="space-y-2 border-b p-3">
          <div class="flex flex-wrap items-center gap-2">
            <SearchInput
              v-model="keyword"
              placeholder="搜索作品标题"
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
              <SimpleSelect v-model="account" :options="accountOptions" class="w-36" placeholder="账号" />
              <SimpleSelect v-model="type" :options="typeOptions" class="w-32" placeholder="类型" />
              <SimpleSelect v-model="pageSize" :options="pageSizeOptions" class="w-32" placeholder="每页条数" />
              <Button v-if="hasFilter" variant="ghost" size="sm" @click="resetFilters">
                重置
              </Button>
            </div>
            <div class="ml-auto hidden text-xs text-muted-foreground md:block">
              共 {{ formatNumber(total) }} 条
            </div>
          </div>

          <div v-if="mobileFilterOpen" class="grid grid-cols-2 gap-2 pt-1 md:hidden">
            <SimpleSelect v-model="account" :options="accountOptions" placeholder="账号" />
            <SimpleSelect v-model="type" :options="typeOptions" placeholder="类型" />
            <div class="col-span-2 flex items-center justify-between text-xs text-muted-foreground">
              <span>共 {{ formatNumber(total) }} 条</span>
              <Button v-if="hasFilter" variant="ghost" size="xs" @click="resetFilters">
                重置筛选
              </Button>
            </div>
          </div>
        </div>

        <div v-if="selectedIds.length" class="flex flex-wrap items-center gap-2 border-b bg-muted/40 px-3 py-2 text-xs">
          <span class="font-medium">已选择 {{ selectedIds.length }} 项</span>
          <span class="text-muted-foreground">仅作用于当前已选中的作品</span>
          <div class="ml-auto flex flex-wrap gap-1.5">
            <Button variant="outline" size="xs" @click="redownload(selectedIds)">
              <RotateCcwIcon />重新替换
            </Button>
            <Button variant="outline" size="xs" @click="audioExport(selectedIds)">
              <DownloadIcon />导出音频
            </Button>
            <Button variant="destructive" size="xs" @click="deleteVideos(selectedIds)">
              <Trash2Icon />永久删除
            </Button>
          </div>
        </div>

        <!-- 桌面端表格 -->
        <div class="hidden md:block">
          <Table>
            <TableHeader>
              <TableRow>
                <TableHead class="w-10 pr-0">
                  <Checkbox
                    :model-value="allChecked ? true : (someChecked ? 'indeterminate' : false)"
                    aria-label="全选当前页"
                    @update:model-value="toggleAll"
                  />
                </TableHead>
                <TableHead>作品</TableHead>
                <TableHead class="hidden xl:table-cell">
                  授权账号
                </TableHead>
                <TableHead>类型</TableHead>
                <TableHead class="whitespace-nowrap">
                  同步时间
                </TableHead>
                <TableHead class="hidden text-right lg:table-cell">
                  大小
                </TableHead>
                <TableHead class="w-14 text-right">
                  操作
                </TableHead>
              </TableRow>
            </TableHeader>
            <TableBody>
              <template v-if="loading">
                <TableRow v-for="i in 5" :key="i">
                  <TableCell><Skeleton class="size-4" /></TableCell>
                  <TableCell>
                    <div class="flex items-center gap-3">
                      <Skeleton class="h-11 w-18 rounded-md" /><Skeleton class="h-4 w-56" />
                    </div>
                  </TableCell>
                  <TableCell colspan="5">
                    <Skeleton class="h-4 w-full" />
                  </TableCell>
                </TableRow>
              </template>
              <TableRow v-else-if="!rows.length">
                <TableCell colspan="7" class="h-40 text-center">
                  <div class="flex flex-col items-center gap-2 text-sm text-muted-foreground">
                    <FilmIcon class="size-7 opacity-50" />
                    {{ hasFilter ? '没有符合筛选条件的作品' : '暂无同步记录' }}
                  </div>
                </TableCell>
              </TableRow>
              <TableRow v-for="v in rows" v-else :key="v.id" :data-state="selected.has(v.id) ? 'selected' : undefined">
                <TableCell class="w-10 pr-0">
                  <Checkbox :model-value="selected.has(v.id)" :aria-label="`选择 ${v.videoTitle || '作品'}`" @update:model-value="toggleRow(v.id)" />
                </TableCell>
                <TableCell class="min-w-0 max-w-115">
                  <div class="flex min-w-0 items-center gap-3">
                    <button type="button" class="relative flex h-11 w-18 shrink-0 items-center justify-center overflow-hidden rounded-md bg-zinc-900 text-white/80" :aria-label="`查看 ${v.videoTitle}`" @click="detailVideo = v">
                      <img :src="coverUrl(v)" alt="" class="absolute inset-0 size-full object-cover" loading="lazy" @error="($event.target as HTMLImageElement).style.display = 'none'">
                      <FilmIcon class="relative size-4" />
                    </button>
                    <div class="min-w-0">
                      <button type="button" class="line-clamp-2 text-left text-[13px] font-medium leading-snug hover:text-primary" @click="detailVideo = v">
                        {{ v.videoTitle || '未命名作品' }}
                      </button>
                      <div class="mt-0.5 truncate text-xs text-muted-foreground">
                        {{ v.author || '未知作者' }}<span v-if="v.resolution"> · {{ v.resolution }}</span>
                      </div>
                    </div>
                  </div>
                </TableCell>
                <TableCell class="hidden whitespace-nowrap xl:table-cell">
                  <Badge variant="outline">
                    {{ v.dyUser || '--' }}
                  </Badge>
                </TableCell>
                <TableCell class="whitespace-nowrap">
                  <StatusBadge tone="neutral">
                    {{ videoTypeLabel(v.viedoType, v.viedoTypeStr) }}
                  </StatusBadge>
                </TableCell>
                <TableCell class="whitespace-nowrap text-xs tabular-nums text-muted-foreground">
                  {{ v.syncTimeStr || formatDateTime(v.syncTime) }}
                </TableCell>
                <TableCell class="hidden whitespace-nowrap text-right text-xs tabular-nums text-muted-foreground lg:table-cell">
                  {{ formatBytes(v.fileSize) }}
                </TableCell>
                <TableCell class="w-14 text-right">
                  <DropdownMenu>
                    <DropdownMenuTrigger as-child>
                      <Button variant="ghost" size="icon-sm" :aria-label="`更多操作：${v.videoTitle || ''}`">
                        <MoreHorizontalIcon />
                      </Button>
                    </DropdownMenuTrigger>
                    <DropdownMenuContent align="end" class="w-44">
                      <DropdownMenuLabel class="text-xs text-muted-foreground">
                        作品操作
                      </DropdownMenuLabel>
                      <DropdownMenuItem @click="redownload([v.id])">
                        <RotateCcwIcon />重新替换
                      </DropdownMenuItem>
                      <DropdownMenuItem @click="audioExport([v.id])">
                        <DownloadIcon />导出音频
                      </DropdownMenuItem>
                      <DropdownMenuItem @click="shareVideo(v)">
                        <Share2Icon />复制分享链接
                      </DropdownMenuItem>
                      <DropdownMenuSeparator />
                      <DropdownMenuItem variant="destructive" @click="deleteVideos([v.id])">
                        <Trash2Icon />永久删除
                      </DropdownMenuItem>
                    </DropdownMenuContent>
                  </DropdownMenu>
                </TableCell>
              </TableRow>
            </TableBody>
          </Table>
        </div>

        <!-- 移动端卡片列表 -->
        <div class="divide-y md:hidden">
          <template v-if="loading">
            <div v-for="i in 3" :key="i" class="flex gap-3 p-3.5">
              <Skeleton class="h-11 w-18 rounded-md" />
              <div class="flex-1 space-y-2">
                <Skeleton class="h-4 w-4/5" /><Skeleton class="h-3 w-1/2" />
              </div>
            </div>
          </template>
          <div v-else-if="!rows.length" class="flex h-36 items-center justify-center text-sm text-muted-foreground">
            {{ hasFilter ? '没有符合筛选条件的作品' : '暂无同步记录' }}
          </div>
          <div v-for="v in rows" v-else :key="v.id" class="flex min-w-0 flex-col gap-2 overflow-hidden p-3.5">
            <div class="flex min-w-0 items-start gap-2.5">
              <Checkbox :model-value="selected.has(v.id)" class="mt-0.5" :aria-label="`选择 ${v.videoTitle || '作品'}`" @update:model-value="toggleRow(v.id)" />
              <div class="relative flex h-11 w-18 shrink-0 items-center justify-center overflow-hidden rounded-md bg-zinc-900 text-white/80">
                <img :src="coverUrl(v)" alt="" class="absolute inset-0 size-full object-cover" loading="lazy" @error="($event.target as HTMLImageElement).style.display = 'none'">
                <FilmIcon class="relative size-4" />
              </div>
              <div class="min-w-0 flex-1">
                <button type="button" class="line-clamp-2 break-words text-left text-[13px] font-medium leading-snug" @click="detailVideo = v">
                  {{ v.videoTitle || '未命名作品' }}
                </button>
                <div class="mt-1 truncate text-xs text-muted-foreground">
                  {{ v.author || '未知作者' }}
                </div>
              </div>
              <DropdownMenu>
                <DropdownMenuTrigger as-child>
                  <Button variant="ghost" size="icon-sm" aria-label="更多操作">
                    <MoreHorizontalIcon />
                  </Button>
                </DropdownMenuTrigger>
                <DropdownMenuContent align="end" class="w-44">
                  <DropdownMenuItem @click="redownload([v.id])">
                    <RotateCcwIcon />重新替换
                  </DropdownMenuItem>
                  <DropdownMenuItem @click="audioExport([v.id])">
                    <DownloadIcon />导出音频
                  </DropdownMenuItem>
                  <DropdownMenuItem @click="shareVideo(v)">
                    <Share2Icon />复制分享链接
                  </DropdownMenuItem>
                  <DropdownMenuSeparator />
                  <DropdownMenuItem variant="destructive" @click="deleteVideos([v.id])">
                    <Trash2Icon />永久删除
                  </DropdownMenuItem>
                </DropdownMenuContent>
              </DropdownMenu>
            </div>
            <div class="flex flex-wrap items-center gap-2 pl-[26px] text-xs text-muted-foreground">
              <StatusBadge tone="neutral">
                {{ videoTypeLabel(v.viedoType, v.viedoTypeStr) }}
              </StatusBadge>
              <span class="whitespace-nowrap">{{ v.syncTimeStr || formatDateTime(v.syncTime) }}</span>
              <span class="whitespace-nowrap">{{ formatBytes(v.fileSize) }}</span>
              <Badge variant="outline">
                {{ v.dyUser || '--' }}
              </Badge>
            </div>
          </div>
        </div>

        <PaginationBar
          v-if="!loading"
          :page="pageIndex"
          :total-pages="totalPages"
          :total="total"
          @update:page="pageIndex = $event"
        />
      </Card>
    </div>

    <!-- 作品详情 -->
    <Dialog :open="!!detailVideo" @update:open="(v) => { if (!v) detailVideo = null }">
      <DialogContent class="flex max-h-[85vh] flex-col sm:max-w-lg">
        <DialogHeader class="shrink-0">
          <DialogTitle class="pr-6 text-base leading-snug">
            {{ detailVideo?.videoTitle || '作品详情' }}
          </DialogTitle>
          <DialogDescription>
            {{ detailVideo?.author || '未知作者' }} · {{ formatDateTime(detailVideo?.syncTime) }}
          </DialogDescription>
        </DialogHeader>
        <div v-if="detailVideo" class="min-h-0 flex-1 space-y-3 overflow-y-auto text-sm">
          <div class="relative flex aspect-video w-full items-center justify-center overflow-hidden rounded-lg bg-zinc-950 text-white/70">
            <img :src="coverUrl(detailVideo)" alt="" class="absolute inset-0 size-full object-cover" @error="($event.target as HTMLImageElement).style.display = 'none'">
            <Button size="sm" variant="secondary" as-child class="relative">
              <a :href="videoApi.play(detailVideo.id)" target="_blank" rel="noopener noreferrer">
                <PlayIcon class="fill-current" />播放作品
              </a>
            </Button>
          </div>
          <dl class="grid gap-1 text-[13px]">
            <div class="flex justify-between gap-3 border-b py-1.5">
              <dt class="shrink-0 text-muted-foreground">
                同步类型
              </dt>
              <dd>{{ videoTypeLabel(detailVideo.viedoType, detailVideo.viedoTypeStr) }}</dd>
            </div>
            <div class="flex justify-between gap-3 border-b py-1.5">
              <dt class="shrink-0 text-muted-foreground">
                授权账号
              </dt>
              <dd>{{ detailVideo.dyUser || '--' }}</dd>
            </div>
            <div class="flex justify-between gap-3 border-b py-1.5">
              <dt class="shrink-0 text-muted-foreground">
                文件大小
              </dt>
              <dd class="tabular-nums">
                {{ formatBytes(detailVideo.fileSize) }}
              </dd>
            </div>
            <div class="flex justify-between gap-3 border-b py-1.5">
              <dt class="shrink-0 text-muted-foreground">
                发布时间
              </dt>
              <dd class="tabular-nums">
                {{ detailVideo.createTimeStr || formatDateTime(detailVideo.createTime) }}
              </dd>
            </div>
            <div class="flex flex-col gap-1 py-1.5">
              <dt class="text-muted-foreground">
                保存路径
              </dt>
              <dd class="break-all rounded-md bg-muted px-2 py-1.5 font-mono text-xs">
                {{ detailVideo.videoSavePath || '--' }}
              </dd>
            </div>
          </dl>
        </div>
        <DialogFooter class="shrink-0 gap-2">
          <Button variant="outline" size="sm" @click="detailVideo && shareVideo(detailVideo)">
            <Share2Icon />复制分享链接
          </Button>
          <Button size="sm" @click="detailVideo && redownload([detailVideo.id])">
            <RotateCcwIcon />重新替换
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>

    <!-- 确认弹窗 -->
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
            <Loader2Icon v-if="confirm.loading" class="animate-spin" />
            {{ confirm.confirmText }}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
    <ExclusionsDialog v-model:open="exclusionsOpen" @restored="load" />
  </BasicPage>
</template>
