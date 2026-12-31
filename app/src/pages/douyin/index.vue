<script setup lang="ts">
import { Loader2Icon, PlayIcon, RefreshCwIcon } from '@lucide/vue'
import { computed, onMounted, ref, watch } from 'vue'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import SearchInput from '@/components/dysync/search-input.vue'
import SimpleSelect from '@/components/dysync/simple-select.vue'
import StatusBadge from '@/components/dysync/status-badge.vue'
import { BasicPage } from '@/components/global-layout'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { errorMessage } from '@/lib/api-client'
import { formatBytes, formatDateTime } from '@/lib/format'
import { videoApi } from '@/services/api/dysync'

defineOptions({ name: 'DouyinPage' })

const loading = ref(false)
const loadingMore = ref(false)
const loadError = ref('')
const summary = ref<any>({ accounts: [] })
const authors = ref<any[]>([])
const videos = ref<any[]>([])
const total = ref(0)
const cookieId = ref('')
const authorId = ref('')
const type = ref('all')
const order = ref('latest')
const keyword = ref('')
const pageIndex = ref(1)
const playing = ref<any>(null)

const orderOptions = [
  { label: '最近同步', value: 'latest' },
  { label: '最新发布', value: 'publish' },
]
const typeTabs = computed(() => [
  { key: 'all', label: '全部', count: Number(summary.value.total || 0) },
  { key: 'collect', label: '我收藏的', count: Number(summary.value.collect || 0) },
  { key: 'favorite', label: '我喜欢的', count: Number(summary.value.favorite || 0) },
  { key: 'follow', label: '我关注的', count: Number(summary.value.follow || 0) },
  { key: 'mix', label: '合集', count: Number(summary.value.mix || 0) },
  { key: 'series', label: '短剧', count: Number(summary.value.series || 0) },
])
const hasMore = computed(() => videos.value.length < total.value)
const hasFilter = computed(() => !!keyword.value.trim() || !!authorId.value || type.value !== 'all' || order.value !== 'latest')

async function loadSummary() {
  try {
    const res = await videoApi.feedSummary(cookieId.value || undefined)
    summary.value = res || { accounts: [] }
    const accounts = summary.value.accounts || []
    if (accounts.length && !accounts.some((a: any) => a.id === cookieId.value))
      cookieId.value = accounts[0].id
  }
  catch (err) {
    toast.error(errorMessage(err, '加载账号信息失败'))
  }
}
async function loadAuthors() {
  try {
    const res = await videoApi.feedAuthors({ cookieId: cookieId.value || undefined, pageIndex: 1, pageSize: 36, order: 'count' })
    authors.value = Array.isArray(res?.data) ? res.data : []
  }
  catch {
    authors.value = []
  }
}
async function loadVideos(reset = true) {
  if (reset) {
    pageIndex.value = 1
    loading.value = true
    loadError.value = ''
  }
  else {
    loadingMore.value = true
  }
  try {
    const res = await videoApi.feed({
      cookieId: cookieId.value || undefined,
      authorId: authorId.value || undefined,
      type: type.value === 'all' ? undefined : type.value,
      order: order.value,
      keyword: keyword.value.trim() || undefined,
      pageIndex: pageIndex.value,
      pageSize: 24,
    })
    const list = Array.isArray(res?.data) ? res.data : []
    videos.value = reset ? list : [...videos.value, ...list]
    total.value = Number(res?.total || list.length)
  }
  catch (err) {
    const msg = errorMessage(err, '加载视频列表失败')
    if (reset) {
      loadError.value = msg
      videos.value = []
      total.value = 0
    }
    else {
      toast.error(msg)
    }
  }
  finally {
    loading.value = false
    loadingMore.value = false
  }
}
function loadMore() {
  if (!hasMore.value || loadingMore.value)
    return
  pageIndex.value++
  void loadVideos(false)
}
async function refreshAll() {
  await loadSummary()
  await Promise.all([loadAuthors(), loadVideos()])
}
function selectAuthor(id: string) {
  authorId.value = authorId.value === id ? '' : id
}
function selectCookie(id: string) {
  if (cookieId.value === id)
    return
  cookieId.value = id
  authorId.value = ''
  refreshAll()
}
function selectType(key: string) {
  type.value = key
  void loadVideos()
}
function resetFilters() {
  keyword.value = ''
  authorId.value = ''
  type.value = 'all'
  order.value = 'latest'
  void loadVideos()
}

let timer: ReturnType<typeof setTimeout> | null = null
function submitSearch() {
  if (timer)
    clearTimeout(timer)
  void loadVideos()
}
watch(keyword, () => {
  if (timer)
    clearTimeout(timer)
  timer = setTimeout(() => {
    void loadVideos()
  }, 350)
})
watch(order, () => loadVideos())
watch(authorId, () => loadVideos())

onMounted(async () => {
  await loadSummary()
  await Promise.all([loadAuthors(), loadVideos()])
})
</script>

<template>
  <BasicPage title="我的抖音">
    <template #actions>
      <SimpleSelect
        v-if="(summary.accounts || []).length > 1"
        :model-value="cookieId"
        :options="(summary.accounts || []).map((a: any) => ({ label: a.name || a.id, value: a.id }))"
        class="w-36"
        placeholder="切换账号"
        @update:model-value="selectCookie"
      />
      <Button variant="outline" size="sm" :disabled="loading" @click="refreshAll">
        <RefreshCwIcon :class="loading ? 'animate-spin' : ''" />刷新
      </Button>
    </template>

    <div class="space-y-3">
      <PageErrorAlert :message="loadError" @retry="loadVideos(true)" />

      <div v-if="authors.length" class="relative">
        <div class="no-scrollbar flex gap-2 overflow-x-auto pb-1 pr-6">
          <button
            type="button"
            class="flex shrink-0 items-center gap-1.5 rounded-full border bg-card px-3 py-1.5 text-xs font-medium shadow-xs transition-colors hover:border-ring"
            :class="!authorId ? 'border-primary bg-primary text-primary-foreground' : ''"
            @click="authorId = ''"
          >
            全部博主
          </button>
          <button
            v-for="a in authors"
            :key="a.authorId || a.name"
            type="button"
            class="flex shrink-0 items-center gap-2 rounded-full border bg-card py-1 pr-3 pl-1 text-xs font-medium shadow-xs transition-colors hover:border-ring"
            :class="authorId === a.authorId ? 'border-primary bg-primary text-primary-foreground' : ''"
            @click="selectAuthor(a.authorId)"
          >
            <img v-if="a.sampleVideoId" :src="videoApi.avatar(a.sampleVideoId)" alt="" class="size-6 rounded-full bg-muted object-cover" loading="lazy">
            <span class="max-w-28 truncate">{{ a.name || '未知博主' }}</span>
            <span class="opacity-60 tabular-nums">{{ a.count ?? 0 }}</span>
          </button>
        </div>
        <div class="pointer-events-none absolute inset-y-0 right-0 w-8 bg-gradient-to-l from-background to-transparent" />
      </div>

      <Card class="gap-0 overflow-hidden py-0">
        <div class="flex flex-wrap items-center gap-2 p-3">
          <div class="no-scrollbar flex max-w-full gap-1 overflow-x-auto rounded-lg bg-muted p-0.5">
            <button
              v-for="t in typeTabs"
              :key="t.key"
              type="button"
              class="flex h-8 shrink-0 items-center gap-1.5 rounded-md px-2.5 text-xs font-medium whitespace-nowrap transition-colors"
              :class="type === t.key ? 'bg-background font-semibold text-foreground shadow-xs' : 'text-muted-foreground hover:text-foreground'"
              @click="selectType(t.key)"
            >
              {{ t.label }}
              <span class="text-[11px] opacity-60 tabular-nums">{{ t.count }}</span>
            </button>
          </div>
          <div class="flex w-full min-w-0 items-center gap-2 sm:ml-auto sm:w-auto">
            <SearchInput v-model="keyword" placeholder="搜索标题或博主" class="min-w-0 flex-1 sm:w-56" @submit="submitSearch" />
            <SimpleSelect v-model="order" :options="orderOptions" class="w-28 shrink-0" placeholder="排序方式" />
            <Button v-if="hasFilter" variant="ghost" size="sm" class="shrink-0" @click="resetFilters">
              重置
            </Button>
          </div>
        </div>
      </Card>

      <div v-if="loading" class="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5 xl:grid-cols-6">
        <div v-for="i in 12" :key="i" class="space-y-2">
          <Skeleton class="aspect-[3/4] w-full rounded-xl" />
          <Skeleton class="h-4 w-4/5" />
        </div>
      </div>
      <Card v-else-if="!videos.length" class="flex flex-col items-center justify-center gap-2 py-16 text-sm text-muted-foreground">
        <PlayIcon class="size-8 opacity-40" />
        {{ authorId || keyword || type !== 'all' ? '没有符合条件的视频' : '还没有已同步的可播放视频' }}
      </Card>
      <template v-else>
        <div class="grid grid-cols-2 gap-3 sm:grid-cols-3 lg:grid-cols-5 xl:grid-cols-6">
          <article
            v-for="v in videos"
            :key="v.id"
            class="group flex min-w-0 cursor-pointer flex-col overflow-hidden rounded-xl border bg-card shadow-xs transition-all hover:-translate-y-0.5 hover:shadow-md"
            @click="playing = v"
          >
            <div class="relative flex aspect-[3/4] items-center justify-center overflow-hidden bg-zinc-900 text-white/90">
              <img :src="videoApi.cover(v.id)" alt="" class="absolute inset-0 size-full object-cover transition-transform duration-300 group-hover:scale-105" loading="lazy" @error="($event.target as HTMLImageElement).style.display = 'none'">
              <span class="relative z-10 flex size-10 items-center justify-center rounded-full border border-white/30 bg-white/20 backdrop-blur-sm transition-transform group-hover:scale-110">
                <PlayIcon class="size-4 fill-current" />
              </span>
              <span v-if="v.typeName || v.isImagePost" class="absolute top-2 left-2 z-10 rounded-full bg-black/55 px-2 py-0.5 text-[10.5px] text-white backdrop-blur-sm">
                {{ v.typeName || '图文' }}
              </span>
              <span v-if="v.resolution" class="absolute top-2 right-2 z-10 rounded bg-black/55 px-1.5 py-0.5 text-[10.5px] text-white">{{ v.resolution }}</span>
              <span class="absolute bottom-2 left-2 z-10 max-w-[70%] truncate text-[11px] text-white drop-shadow">{{ formatBytes(v.fileSize) }}</span>
            </div>
            <div class="flex flex-1 flex-col gap-1.5 p-2.5">
              <div class="line-clamp-2 min-h-9 text-[12.5px] leading-snug font-medium break-words">
                {{ v.title || '未命名作品' }}
              </div>
              <div class="flex items-center justify-between gap-2 text-[11px] text-muted-foreground">
                <span class="flex min-w-0 items-center gap-1.5">
                  <img :src="videoApi.avatar(v.id)" alt="" class="size-4 shrink-0 rounded-full bg-muted object-cover" loading="lazy" @error="($event.target as HTMLImageElement).style.display = 'none'">
                  <span class="truncate">{{ v.author || '未知作者' }}</span>
                </span>
                <span class="shrink-0">{{ formatDateTime(v.syncTime, 'MM-DD HH:mm') }}</span>
              </div>
            </div>
          </article>
        </div>
        <div class="flex justify-center pt-1">
          <Button v-if="hasMore" variant="outline" size="sm" :disabled="loadingMore" @click="loadMore">
            <Loader2Icon v-if="loadingMore" class="animate-spin" />
            加载更多（已显示 {{ videos.length }} / {{ total }}）
          </Button>
          <span v-else class="text-xs text-muted-foreground">已显示全部 {{ total }} 个作品</span>
        </div>
      </template>
    </div>

    <Dialog :open="!!playing" @update:open="(v) => { if (!v) playing = null }">
      <DialogContent class="flex max-h-[92vh] flex-col overflow-hidden p-0 sm:max-w-md">
        <DialogHeader class="shrink-0 border-b p-4 pb-3">
          <DialogTitle class="line-clamp-2 pr-6 text-sm leading-snug">
            {{ playing?.title || '作品播放' }}
          </DialogTitle>
          <DialogDescription>{{ playing?.author || '未知作者' }} · {{ formatDateTime(playing?.createTime) }} 发布</DialogDescription>
        </DialogHeader>
        <div v-if="playing" class="min-h-0 flex-1 bg-black">
          <video :key="playing.id" :src="videoApi.play(playing.id)" class="max-h-[62vh] w-full" controls autoplay playsinline />
        </div>
        <div v-if="playing" class="flex shrink-0 flex-wrap items-center gap-2 border-t p-3 text-xs text-muted-foreground">
          <StatusBadge tone="neutral">
            {{ playing.typeName || '视频' }}
          </StatusBadge>
          <span v-if="playing.resolution">{{ playing.resolution }}</span>
          <span>{{ formatBytes(playing.fileSize) }}</span>
          <span class="ml-auto">{{ formatDateTime(playing.syncTime) }} 同步</span>
        </div>
      </DialogContent>
    </Dialog>
  </BasicPage>
</template>
