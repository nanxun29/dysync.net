<script setup lang="ts">
import { BellIcon, BellOffIcon, ChevronDownIcon, FolderIcon, HeartIcon, Loader2Icon, MoreHorizontalIcon, PencilIcon, PlusIcon, RefreshCwIcon, SlidersHorizontalIcon, Trash2Icon, UserPlusIcon } from '@lucide/vue'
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
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { DropdownMenu, DropdownMenuContent, DropdownMenuItem, DropdownMenuSeparator, DropdownMenuTrigger } from '@/components/ui/dropdown-menu'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import { Table, TableBody, TableCell, TableHead, TableHeader, TableRow } from '@/components/ui/table'
import { errorMessage } from '@/lib/api-client'
import { formatNumber } from '@/lib/format'
import { followApi } from '@/services/api/dysync'

defineOptions({ name: 'FollowsPage' })

const groups = ref<any[]>([])
const activeKey = ref('')
const loading = ref(false)
const loadError = ref('')
const mobileFilterOpen = ref(false)
const syncing = ref(false)
const follows = ref<any[]>([])
const total = ref(0)
const pageIndex = ref(1)
const pageSize = ref('20')
const keyword = ref('')
const stateFilter = ref('all')
const savingId = ref('')
const refreshingLiveId = ref('')

const pageSizeOptions = [
  { label: '每页 20 位', value: '20' },
  { label: '每页 50 位', value: '50' },
  { label: '每页 100 位', value: '100' },
]
const stateOptions = [
  { label: '全部状态', value: 'all' },
  { label: '同步中', value: 'sync' },
  { label: '已暂停', value: 'paused' },
  { label: '直播中', value: 'live' },
]
const totalPages = computed(() => Math.max(1, Math.ceil(total.value / Number(pageSize.value))))
const hasFilter = computed(() => !!keyword.value.trim() || stateFilter.value !== 'all')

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

async function loadGroups() {
  try {
    const res = await followApi.groups()
    groups.value = Array.isArray(res) ? res : []
    if (!groups.value.some(g => String(g.key) === activeKey.value))
      activeKey.value = groups.value.length ? String(groups.value[0].key) : ''
  }
  catch (err) {
    toast.error(errorMessage(err, '加载授权账号失败'))
    groups.value = []
  }
}
async function loadList() {
  if (!activeKey.value) {
    follows.value = []
    total.value = 0
    return
  }
  loading.value = true
  loadError.value = ''
  try {
    const res = await followApi.paged({
      pageIndex: pageIndex.value,
      pageSize: Number(pageSize.value),
      mySelfId: activeKey.value,
      followUserName: keyword.value.trim() || undefined,
    })
    follows.value = Array.isArray(res?.data) ? res.data.map((x: any) => ({ ...x })) : []
    total.value = Number(res?.total || 0)
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载关注列表失败')
    follows.value = []
    total.value = 0
  }
  finally {
    loading.value = false
  }
}

const displayRows = computed(() => follows.value.filter((f) => {
  if (stateFilter.value === 'sync')
    return !!f.openSync
  if (stateFilter.value === 'paused')
    return !f.openSync
  if (stateFilter.value === 'live')
    return Number(f.liveStatus) === 2
  return true
}))

function payloadOf(f: any) {
  return {
    id: f.id,
    openSync: !!f.openSync,
    fullSync: !!f.fullSync,
    savePath: f.savePath || '',
    downloadOriginalQuality: !!f.downloadOriginalQuality,
    uperId: f.uperId || f.id,
  }
}
async function saveFollow(f: any, patch?: Partial<any>) {
  const before = { ...f }
  if (patch)
    Object.assign(f, patch)
  if (savingId.value)
    return
  savingId.value = f.id
  try {
    await followApi.updateSync(payloadOf(f))
    toast.success('已保存，将在下次任务执行时生效')
  }
  catch (err) {
    Object.assign(f, before)
    toast.error(errorMessage(err, '保存失败'))
  }
  finally {
    savingId.value = ''
  }
}

async function syncFollows() {
  if (syncing.value)
    return
  syncing.value = true
  try {
    await followApi.sync()
    toast.success('关注列表同步任务已提交')
    setTimeout(async () => {
      await loadGroups()
      await loadList()
    }, 1500)
  }
  catch (err) {
    toast.error(errorMessage(err, '同步关注失败'))
  }
  finally {
    syncing.value = false
  }
}

async function toggleLiveEmail(f: any) {
  const next = !f.liveEmailNotificationEnabled
  try {
    await followApi.updateLiveEmail(f.id, next)
    f.liveEmailNotificationEnabled = next
    toast.success(next ? '已开启开播邮件提醒' : '已关闭开播邮件提醒')
  }
  catch (err) {
    toast.error(errorMessage(err, '设置开播提醒失败'))
  }
}
async function refreshLive(f: any) {
  if (refreshingLiveId.value)
    return
  refreshingLiveId.value = f.id
  try {
    await followApi.refreshLive(f.id)
    toast.success('已提交直播状态刷新')
    setTimeout(loadList, 1200)
  }
  catch (err) {
    toast.error(errorMessage(err, '刷新直播状态失败'))
  }
  finally {
    refreshingLiveId.value = ''
  }
}
async function toggleLiveMonitor(f: any) {
  const next = !f.liveMonitorEnabled
  try {
    await followApi.updateLiveMonitor(f.id, next)
    f.liveMonitorEnabled = next
    toast.success(next ? '已开启直播监测' : '已关闭直播监测')
  }
  catch (err) {
    toast.error(errorMessage(err, '设置直播监测失败'))
  }
}
function deleteFollow(f: any) {
  askConfirm({
    title: '删除博主',
    description: `将从关注列表移除「${f.uperName || '该博主'}」，不再同步其新作品，已下载的作品不受影响。`,
    confirmText: '删除博主',
    destructive: true,
    action: async () => {
      await followApi.delete({ id: f.id, uperId: f.uperId || f.id })
      toast.success('已删除博主')
      await loadList()
    },
  })
}

// 重命名保存文件夹
const renameOpen = ref(false)
const renameItem = ref<any>(null)
const renameValue = ref('')
const renameSaving = ref(false)
function openRename(f: any) {
  renameItem.value = f
  renameValue.value = f.savePath || ''
  renameOpen.value = true
}
async function submitRename() {
  if (!renameItem.value || renameSaving.value)
    return
  const value = renameValue.value.trim()
  if (!value) {
    toast.error('请输入文件夹名称')
    return
  }
  renameSaving.value = true
  try {
    const f = renameItem.value
    await followApi.updateSync({ ...payloadOf(f), savePath: value })
    f.savePath = value
    toast.success('保存文件夹已更新')
    renameOpen.value = false
  }
  catch (err) {
    toast.error(errorMessage(err, '保存失败'))
  }
  finally {
    renameSaving.value = false
  }
}

// 新增博主
const addOpen = ref(false)
const addSaving = ref(false)
const addForm = reactive({ uperName: '', uperId: '', secUid: '', douyinNo: '', savePath: '', openSync: true, fullSync: false, downloadOriginalQuality: true })
async function submitAdd() {
  if (addSaving.value)
    return
  if (!activeKey.value) {
    toast.error('请先添加抖音授权账号')
    return
  }
  if (!addForm.uperName.trim() || !addForm.uperId.trim() || !addForm.secUid.trim()) {
    toast.error('请填写博主姓名、UID 与 SecUid')
    return
  }
  addSaving.value = true
  try {
    await followApi.add({
      mySelfId: activeKey.value,
      uperName: addForm.uperName.trim(),
      uperId: addForm.uperId.trim(),
      secUid: addForm.secUid.trim(),
      douyinNo: addForm.douyinNo.trim(),
      savePath: addForm.savePath.trim(),
      openSync: addForm.openSync,
      fullSync: addForm.fullSync,
      downloadOriginalQuality: addForm.downloadOriginalQuality,
      isNoFollowed: true,
    })
    toast.success('已添加博主')
    addOpen.value = false
    Object.assign(addForm, { uperName: '', uperId: '', secUid: '', douyinNo: '', savePath: '', openSync: true, fullSync: false, downloadOriginalQuality: true })
    await loadList()
  }
  catch (err) {
    toast.error(errorMessage(err, '添加博主失败'))
  }
  finally {
    addSaving.value = false
  }
}

function liveBadge(f: any) {
  if (!f.liveMonitorEnabled)
    return { text: '未监测', tone: 'outline' as const, dot: false }
  if (Number(f.liveStatus) === 2)
    return { text: '直播中', tone: 'red' as const, dot: true }
  if (Number(f.liveStatus) === 1)
    return { text: '未开播', tone: 'neutral' as const, dot: false }
  return { text: '未知', tone: 'neutral' as const, dot: false }
}
function resetFilters() {
  keyword.value = ''
  stateFilter.value = 'all'
}
function switchAccount(key: string) {
  if (activeKey.value === key)
    return
  activeKey.value = key
  pageIndex.value = 1
}

let timer: ReturnType<typeof setTimeout> | null = null
function submitSearch() {
  if (timer)
    clearTimeout(timer)
  if (pageIndex.value !== 1)
    pageIndex.value = 1
  else
    loadList()
}
watch(keyword, () => {
  if (timer)
    clearTimeout(timer)
  timer = setTimeout(submitSearch, 350)
})
watch(stateFilter, () => {
  pageIndex.value = 1
})
watch(pageIndex, loadList)
watch(pageSize, () => {
  if (pageIndex.value !== 1)
    pageIndex.value = 1
  else
    loadList()
})
watch(activeKey, () => {
  pageIndex.value = 1
  loadList()
})

onMounted(async () => {
  await loadGroups()
  await loadList()
})
</script>

<template>
  <BasicPage title="关注列表">
    <template #actions>
      <Button variant="outline" size="sm" :disabled="syncing" @click="syncFollows">
        <Loader2Icon v-if="syncing" class="animate-spin" />
        <RefreshCwIcon v-else />同步关注
      </Button>
      <Button size="sm" @click="addOpen = true">
        <UserPlusIcon />新增博主
      </Button>
    </template>

    <div class="space-y-3">
      <PageErrorAlert :message="loadError" @retry="loadList" />

      <div v-if="groups.length" class="relative">
        <div class="no-scrollbar flex gap-2 overflow-x-auto pb-1 pr-6">
          <button
            v-for="g in groups"
            :key="String(g.key)"
            type="button"
            class="flex shrink-0 items-center gap-2 rounded-full border px-3 py-1.5 text-xs font-medium transition-colors"
            :class="String(g.key) === activeKey ? 'border-primary bg-primary text-primary-foreground' : 'bg-card hover:bg-accent'"
            @click="switchAccount(String(g.key))"
          >
            {{ g.name || '未命名账号' }}
            <span class="tabular-nums opacity-70">{{ formatNumber(g.total ?? 0) }}</span>
          </button>
        </div>
        <div class="pointer-events-none absolute inset-y-0 right-0 w-8 bg-gradient-to-l from-background to-transparent" />
      </div>

      <Card class="gap-0 overflow-hidden py-0">
        <div class="space-y-2 border-b p-3">
          <div class="flex flex-wrap items-center gap-2">
            <SearchInput
              v-model="keyword"
              placeholder="搜索博主名称或抖音号"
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
              <Badge v-if="stateFilter !== 'all'" variant="secondary" class="ml-0.5 h-4 px-1 text-[10px]">
                1
              </Badge>
              <ChevronDownIcon class="size-3.5 transition-transform" :class="mobileFilterOpen ? 'rotate-180' : ''" />
            </Button>
            <div class="hidden items-center gap-2 md:flex">
              <SimpleSelect v-model="stateFilter" :options="stateOptions" class="w-32" placeholder="状态" />
              <SimpleSelect v-model="pageSize" :options="pageSizeOptions" class="w-32" placeholder="每页条数" />
              <Button v-if="hasFilter" variant="ghost" size="sm" @click="resetFilters">
                重置
              </Button>
            </div>
            <div class="ml-auto hidden text-xs text-muted-foreground md:block">
              共 {{ formatNumber(total) }} 位博主
            </div>
          </div>

          <div v-if="mobileFilterOpen" class="flex items-center gap-2 pt-1 md:hidden">
            <SimpleSelect v-model="stateFilter" :options="stateOptions" class="flex-1" placeholder="状态" />
            <Button v-if="hasFilter" variant="ghost" size="sm" @click="resetFilters">
              重置
            </Button>
          </div>
        </div>

        <div v-if="!groups.length" class="flex h-48 flex-col items-center justify-center gap-3 text-sm text-muted-foreground">
          <HeartIcon class="size-7 opacity-50" />
          暂无抖音授权账号，请先在「抖音授权」中添加账号
          <Button size="sm" variant="outline" as-child>
            <RouterLink to="/cookies">
              前往抖音授权
            </RouterLink>
          </Button>
        </div>

        <template v-else>
          <!-- 桌面端表格 -->
          <div class="hidden md:block">
            <Table>
              <TableHeader>
                <TableRow>
                  <TableHead>博主</TableHead>
                  <TableHead class="hidden xl:table-cell">
                    保存文件夹
                  </TableHead>
                  <TableHead class="w-16">
                    原画
                  </TableHead>
                  <TableHead class="w-16">
                    全量
                  </TableHead>
                  <TableHead class="w-20">
                    同步
                  </TableHead>
                  <TableHead class="w-44">
                    直播监测
                  </TableHead>
                  <TableHead class="w-14 text-right">
                    操作
                  </TableHead>
                </TableRow>
              </TableHeader>
              <TableBody>
                <template v-if="loading">
                  <TableRow v-for="i in 5" :key="i">
                    <TableCell>
                      <div class="flex items-center gap-3">
                        <Skeleton class="size-10 rounded-full" /><div class="space-y-1.5">
                          <Skeleton class="h-4 w-32" /><Skeleton class="h-3 w-44" />
                        </div>
                      </div>
                    </TableCell>
                    <TableCell colspan="6">
                      <Skeleton class="h-4 w-full" />
                    </TableCell>
                  </TableRow>
                </template>
                <TableRow v-else-if="!displayRows.length">
                  <TableCell colspan="7" class="h-36 text-center text-sm text-muted-foreground">
                    {{ hasFilter ? '没有符合条件的博主' : '该账号暂无关注博主' }}
                  </TableCell>
                </TableRow>
                <TableRow v-for="f in displayRows" v-else :key="f.id">
                  <TableCell class="min-w-0">
                    <div class="flex min-w-0 items-center gap-3">
                      <span class="flex size-10 shrink-0 items-center justify-center overflow-hidden rounded-full bg-primary/10 text-sm font-semibold text-primary">
                        <img v-if="f.uperAvatar" :src="f.uperAvatar" alt="" class="size-full object-cover" loading="lazy" @error="($event.target as HTMLImageElement).style.display = 'none'">
                        <span v-if="!f.uperAvatar">{{ (f.uperName || '博').slice(0, 1) }}</span>
                      </span>
                      <div class="min-w-0">
                        <div class="flex flex-wrap items-center gap-1.5 text-[13px] font-semibold">
                          {{ f.uperName || '未知博主' }}
                          <span class="text-xs font-normal text-muted-foreground">@{{ f.douyinNo || f.secUid?.slice(0, 10) || '--' }}</span>
                        </div>
                        <div class="mt-0.5 line-clamp-1 text-xs break-words text-muted-foreground">
                          {{ f.signature || '暂无签名' }}
                        </div>
                      </div>
                    </div>
                  </TableCell>
                  <TableCell class="hidden xl:table-cell">
                    <button type="button" class="flex max-w-36 items-center gap-1.5 truncate rounded-md px-2 py-1 text-xs hover:bg-accent" @click="openRename(f)">
                      <FolderIcon class="size-3.5 shrink-0 text-muted-foreground" />
                      <span class="truncate">{{ f.savePath || f.uperName || '默认文件夹' }}</span>
                    </button>
                  </TableCell>
                  <TableCell>
                    <Switch :model-value="!!f.downloadOriginalQuality" :disabled="savingId === f.id" :aria-label="`${f.uperName} 原画下载`" @update:model-value="saveFollow(f, { downloadOriginalQuality: $event === true })" />
                  </TableCell>
                  <TableCell>
                    <Switch :model-value="!!f.fullSync" :disabled="savingId === f.id" :aria-label="`${f.uperName} 全量同步`" @update:model-value="saveFollow(f, { fullSync: $event === true })" />
                  </TableCell>
                  <TableCell>
                    <Switch :model-value="!!f.openSync" :disabled="savingId === f.id" :aria-label="`${f.uperName} 同步开关`" @update:model-value="saveFollow(f, { openSync: $event === true })" />
                  </TableCell>
                  <TableCell>
                    <div class="flex items-center gap-1">
                      <StatusBadge :tone="liveBadge(f).tone" :dot="liveBadge(f).dot">
                        {{ liveBadge(f).text }}
                      </StatusBadge>
                      <Button variant="ghost" size="icon-xs" :aria-label="f.liveEmailNotificationEnabled ? '关闭开播邮件提醒' : '开启开播邮件提醒'" @click="toggleLiveEmail(f)">
                        <BellIcon v-if="f.liveEmailNotificationEnabled" />
                        <BellOffIcon v-else class="opacity-50" />
                      </Button>
                      <Button variant="ghost" size="icon-xs" aria-label="刷新直播状态" :disabled="refreshingLiveId === f.id" @click="refreshLive(f)">
                        <Loader2Icon v-if="refreshingLiveId === f.id" class="animate-spin" />
                        <RefreshCwIcon v-else />
                      </Button>
                    </div>
                  </TableCell>
                  <TableCell class="w-14 text-right">
                    <DropdownMenu>
                      <DropdownMenuTrigger as-child>
                        <Button variant="ghost" size="icon-sm" :aria-label="`更多操作：${f.uperName || ''}`">
                          <MoreHorizontalIcon />
                        </Button>
                      </DropdownMenuTrigger>
                      <DropdownMenuContent align="end" class="w-44">
                        <DropdownMenuItem @click="openRename(f)">
                          <PencilIcon />重命名保存文件夹
                        </DropdownMenuItem>
                        <DropdownMenuItem @click="toggleLiveMonitor(f)">
                          <BellIcon />{{ f.liveMonitorEnabled ? '关闭直播监测' : '开启直播监测' }}
                        </DropdownMenuItem>
                        <DropdownMenuItem @click="refreshLive(f)">
                          <RefreshCwIcon />刷新直播状态
                        </DropdownMenuItem>
                        <DropdownMenuSeparator />
                        <DropdownMenuItem variant="destructive" @click="deleteFollow(f)">
                          <Trash2Icon />删除博主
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
              <Skeleton v-for="i in 3" :key="i" class="h-24 w-full" />
            </div>
            <div v-else-if="!displayRows.length" class="flex h-32 items-center justify-center text-sm text-muted-foreground">
              {{ hasFilter ? '没有符合条件的博主' : '该账号暂无关注博主' }}
            </div>
            <div v-for="f in displayRows" v-else :key="f.id" class="flex min-w-0 flex-col gap-2.5 overflow-hidden p-3.5">
              <div class="flex min-w-0 items-start gap-2.5">
                <span class="flex size-10 shrink-0 items-center justify-center overflow-hidden rounded-full bg-primary/10 text-sm font-semibold text-primary">
                  <img v-if="f.uperAvatar" :src="f.uperAvatar" alt="" class="size-full object-cover" loading="lazy" @error="($event.target as HTMLImageElement).style.display = 'none'">
                  <span v-if="!f.uperAvatar">{{ (f.uperName || '博').slice(0, 1) }}</span>
                </span>
                <div class="min-w-0 flex-1">
                  <div class="flex flex-wrap items-center gap-1.5 text-[13px] font-semibold">
                    {{ f.uperName || '未知博主' }}
                    <span class="text-xs font-normal text-muted-foreground">@{{ f.douyinNo || '--' }}</span>
                  </div>
                  <div class="mt-0.5 line-clamp-2 text-xs break-words text-muted-foreground">
                    {{ f.signature || '暂无签名' }}
                  </div>
                </div>
                <Switch :model-value="!!f.openSync" :disabled="savingId === f.id" :aria-label="`${f.uperName} 同步开关`" @update:model-value="saveFollow(f, { openSync: $event === true })" />
                <DropdownMenu>
                  <DropdownMenuTrigger as-child>
                    <Button variant="ghost" size="icon-sm" aria-label="更多操作">
                      <MoreHorizontalIcon />
                    </Button>
                  </DropdownMenuTrigger>
                  <DropdownMenuContent align="end" class="w-44">
                    <DropdownMenuItem @click="openRename(f)">
                      <PencilIcon />重命名保存文件夹
                    </DropdownMenuItem>
                    <DropdownMenuItem @click="toggleLiveMonitor(f)">
                      <BellIcon />{{ f.liveMonitorEnabled ? '关闭直播监测' : '开启直播监测' }}
                    </DropdownMenuItem>
                    <DropdownMenuItem @click="refreshLive(f)">
                      <RefreshCwIcon />刷新直播状态
                    </DropdownMenuItem>
                    <DropdownMenuSeparator />
                    <DropdownMenuItem variant="destructive" @click="deleteFollow(f)">
                      <Trash2Icon />删除博主
                    </DropdownMenuItem>
                  </DropdownMenuContent>
                </DropdownMenu>
              </div>
              <div class="flex flex-wrap items-center gap-x-3 gap-y-2 text-xs text-muted-foreground">
                <button type="button" class="flex max-w-full items-center gap-1 truncate" @click="openRename(f)">
                  <FolderIcon class="size-3.5 shrink-0" />{{ f.savePath || f.uperName || '默认文件夹' }}
                </button>
                <StatusBadge :tone="liveBadge(f).tone" :dot="liveBadge(f).dot">
                  {{ liveBadge(f).text }}
                </StatusBadge>
                <button type="button" class="flex items-center gap-1" @click="toggleLiveEmail(f)">
                  <BellIcon v-if="f.liveEmailNotificationEnabled" class="size-3.5" />
                  <BellOffIcon v-else class="size-3.5 opacity-50" />
                  {{ f.liveEmailNotificationEnabled ? '开播提醒已开' : '开播提醒已关' }}
                </button>
                <span class="flex items-center gap-1.5">原画 <Switch :model-value="!!f.downloadOriginalQuality" :disabled="savingId === f.id" :aria-label="`${f.uperName} 原画下载`" @update:model-value="saveFollow(f, { downloadOriginalQuality: $event === true })" /></span>
                <span class="flex items-center gap-1.5">全量 <Switch :model-value="!!f.fullSync" :disabled="savingId === f.id" :aria-label="`${f.uperName} 全量同步`" @update:model-value="saveFollow(f, { fullSync: $event === true })" /></span>
              </div>
            </div>
          </div>

          <PaginationBar
            v-if="!loading"
            :page="pageIndex"
            :total-pages="totalPages"
            :total="total"
            unit="位博主"
            @update:page="pageIndex = $event"
          />
        </template>
      </Card>
    </div>

    <!-- 重命名保存文件夹 -->
    <Dialog v-model:open="renameOpen">
      <DialogContent class="sm:max-w-sm">
        <DialogHeader>
          <DialogTitle>重命名保存文件夹</DialogTitle>
          <DialogDescription>设置「{{ renameItem?.uperName }}」作品的保存文件夹名称，留空则使用博主姓名。</DialogDescription>
        </DialogHeader>
        <div class="grid gap-2">
          <Label for="rename-folder">文件夹名称</Label>
          <Input id="rename-folder" v-model="renameValue" maxlength="20" placeholder="例如：影视飓风" />
        </div>
        <DialogFooter>
          <Button variant="outline" :disabled="renameSaving" @click="renameOpen = false">
            取消
          </Button>
          <Button :disabled="renameSaving" @click="submitRename">
            <Loader2Icon v-if="renameSaving" class="animate-spin" />保存
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>

    <!-- 新增博主 -->
    <Dialog v-model:open="addOpen">
      <DialogContent class="flex max-h-[88vh] flex-col sm:max-w-lg">
        <DialogHeader class="shrink-0">
          <DialogTitle>新增非关注博主</DialogTitle>
          <DialogDescription>添加后按设定的保存目录同步该博主的作品，UID 与 SecUid 可在抖音主页链接或抓包中获取。</DialogDescription>
        </DialogHeader>
        <div class="min-h-0 flex-1 space-y-3 overflow-y-auto pr-1">
          <div class="grid gap-2 sm:grid-cols-2">
            <div class="grid gap-1.5">
              <Label for="add-name">博主姓名 <span class="text-destructive">*</span></Label>
              <Input id="add-name" v-model="addForm.uperName" maxlength="20" placeholder="请输入博主姓名" />
            </div>
            <div class="grid gap-1.5">
              <Label for="add-uid">博主 UID <span class="text-destructive">*</span></Label>
              <Input id="add-uid" v-model="addForm.uperId" maxlength="100" placeholder="请输入博主 UID" />
            </div>
          </div>
          <div class="grid gap-1.5">
            <Label for="add-sec">SecUid <span class="text-destructive">*</span></Label>
            <Input id="add-sec" v-model="addForm.secUid" maxlength="500" placeholder="请输入博主 SecUid" />
          </div>
          <div class="grid gap-2 sm:grid-cols-2">
            <div class="grid gap-1.5">
              <Label for="add-no">抖音号</Label>
              <Input id="add-no" v-model="addForm.douyinNo" maxlength="100" placeholder="选填，资料页显示的抖音号" />
            </div>
            <div class="grid gap-1.5">
              <Label for="add-path">保存文件夹</Label>
              <Input id="add-path" v-model="addForm.savePath" maxlength="20" placeholder="不填默认使用博主姓名" />
            </div>
          </div>
          <div class="grid gap-2.5 rounded-lg border p-3">
            <div class="flex items-center justify-between gap-3">
              <div>
                <div class="text-[13px] font-medium">
                  是否同步
                </div><div class="text-xs text-muted-foreground">
                  关闭后仅保留记录，不自动下载新作品
                </div>
              </div>
              <Switch v-model="addForm.openSync" aria-label="是否同步" />
            </div>
            <div class="flex items-center justify-between gap-3">
              <div>
                <div class="text-[13px] font-medium">
                  全量同步
                </div><div class="text-xs text-muted-foreground">
                  首次同步时抓取全部历史作品
                </div>
              </div>
              <Switch v-model="addForm.fullSync" aria-label="全量同步" />
            </div>
            <div class="flex items-center justify-between gap-3">
              <div>
                <div class="text-[13px] font-medium">
                  原画下载
                </div><div class="text-xs text-muted-foreground">
                  下载更高清晰度的原始视频
                </div>
              </div>
              <Switch v-model="addForm.downloadOriginalQuality" aria-label="原画下载" />
            </div>
          </div>
        </div>
        <DialogFooter class="shrink-0">
          <Button variant="outline" :disabled="addSaving" @click="addOpen = false">
            取消
          </Button>
          <Button :disabled="addSaving" @click="submitAdd">
            <Loader2Icon v-if="addSaving" class="animate-spin" /><PlusIcon v-else />添加博主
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
