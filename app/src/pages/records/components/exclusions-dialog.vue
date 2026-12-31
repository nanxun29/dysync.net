<script setup lang="ts">
import { BanIcon, DownloadIcon, Loader2Icon, RefreshCwIcon, RotateCcwIcon } from '@lucide/vue'
import { computed, ref, watch } from 'vue'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import PaginationBar from '@/components/dysync/pagination-bar.vue'
import SearchInput from '@/components/dysync/search-input.vue'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Checkbox } from '@/components/ui/checkbox'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Skeleton } from '@/components/ui/skeleton'
import { errorMessage } from '@/lib/api-client'
import { formatDateTime, formatNumber, videoTypeLabel } from '@/lib/format'
import { videoApi } from '@/services/api/dysync'

defineOptions({ name: 'ExclusionsDialog' })

const props = defineProps<{
  open: boolean
}>()

const emit = defineEmits<{
  'update:open': [value: boolean]
  'restored': []
}>()

const loading = ref(false)
const loadError = ref('')
const items = ref<any[]>([])
const total = ref(0)
const pageIndex = ref(1)
const pageSize = 20
const keyword = ref('')
const selected = ref<Set<string>>(new Set())
const submittingMode = ref<'release' | 'redownload' | null>(null)

const totalPages = computed(() => Math.max(1, Math.ceil(total.value / pageSize)))
const selectedIds = computed(() => items.value.filter(i => selected.value.has(i.id)).map(i => i.id))
const allChecked = computed(() => items.value.length > 0 && items.value.every(i => selected.value.has(i.id)))
const someChecked = computed(() => items.value.some(i => selected.value.has(i.id)))

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    const res = await videoApi.exclusions({
      pageIndex: pageIndex.value,
      pageSize,
      keyword: keyword.value.trim() || undefined,
    })
    items.value = Array.isArray(res?.items) ? res.items : []
    total.value = Number(res?.totalCount || 0)
    const maxPage = Math.max(1, Math.ceil(total.value / pageSize))
    if (pageIndex.value > maxPage) {
      pageIndex.value = maxPage
      await load()
    }
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载永久排除列表失败')
    items.value = []
    total.value = 0
  }
  finally {
    loading.value = false
  }
}

function toggleAll(val: boolean | 'indeterminate') {
  const next = new Set(selected.value)
  if (val === true)
    items.value.forEach(i => next.add(i.id))
  else
    items.value.forEach(i => next.delete(i.id))
  selected.value = next
}

function toggleRow(id: string) {
  const next = new Set(selected.value)
  if (next.has(id))
    next.delete(id)
  else
    next.add(id)
  selected.value = next
}

async function handleUnexclude(createDownloadTask: boolean) {
  const ids = selectedIds.value
  if (!ids.length || submittingMode.value)
    return
  submittingMode.value = createDownloadTask ? 'redownload' : 'release'
  try {
    const res = await videoApi.unexclude(ids, createDownloadTask)
    const fallback = createDownloadTask
      ? `已解除 ${ids.length} 条排除并创建恢复下载任务`
      : `已解除 ${ids.length} 条永久排除`
    const msg = String(res?.message || fallback).replace(/。+$/, '')
    if (Array.isArray(res?.cannotQueueIds) && res.cannotQueueIds.length > 0)
      toast.warning(msg)
    else
      toast.success(msg)
    selected.value = new Set()
    await load()
    emit('restored')
  }
  catch (err) {
    toast.error(errorMessage(err, '解除排除失败'))
  }
  finally {
    submittingMode.value = null
  }
}

let searchTimer: ReturnType<typeof setTimeout> | null = null
function submitSearch() {
  if (searchTimer)
    clearTimeout(searchTimer)
  selected.value = new Set()
  if (pageIndex.value !== 1)
    pageIndex.value = 1
  else
    void load()
}

watch(keyword, () => {
  if (!props.open)
    return
  if (searchTimer)
    clearTimeout(searchTimer)
  searchTimer = setTimeout(submitSearch, 300)
})

watch(pageIndex, () => {
  if (!props.open)
    return
  selected.value = new Set()
  void load()
})

watch(() => props.open, (isOpen) => {
  if (isOpen) {
    selected.value = new Set()
    pageIndex.value = 1
    keyword.value = ''
    void load()
  }
})
</script>

<template>
  <Dialog :open="props.open" @update:open="emit('update:open', $event)">
    <DialogContent class="flex max-h-[85vh] flex-col gap-0 overflow-hidden p-0 sm:max-w-2xl">
      <DialogHeader class="shrink-0 border-b px-5 py-4">
        <DialogTitle class="flex items-center gap-2">
          <span>永久排除列表</span>
          <Badge v-if="!loading && total > 0" variant="secondary" class="font-normal tabular-nums">
            {{ formatNumber(total) }} 条
          </Badge>
        </DialogTitle>
        <DialogDescription>
          永久删除的作品会记录在此处以防重复下载，可解除排除或恢复下载
        </DialogDescription>
      </DialogHeader>

      <div class="shrink-0 border-b bg-muted/20 px-5 py-3">
        <div class="flex flex-wrap items-center gap-2">
          <SearchInput
            v-model="keyword"
            placeholder="搜索作品标题、作者或作品编号"
            class="min-w-0 flex-1"
            @submit="submitSearch"
          />
          <Button variant="outline" size="sm" :disabled="loading" @click="load">
            <RefreshCwIcon :class="loading ? 'animate-spin' : ''" />
            刷新
          </Button>
        </div>
        <div v-if="items.length" class="mt-2.5 flex items-center justify-between gap-2 text-xs text-muted-foreground">
          <label class="flex cursor-pointer items-center gap-2 select-none">
            <Checkbox
              :model-value="allChecked ? true : (someChecked ? 'indeterminate' : false)"
              aria-label="全选当前页排除记录"
              @update:model-value="toggleAll"
            />
            <span>全选当前页</span>
          </label>
          <span class="tabular-nums">
            已选 <strong class="text-foreground">{{ selectedIds.length }}</strong> / {{ items.length }} 条
          </span>
        </div>
      </div>

      <div class="min-h-0 flex-1 overflow-y-auto px-5 py-3">
        <PageErrorAlert :message="loadError" class="mb-3" @retry="load" />

        <div v-if="loading" class="space-y-2.5">
          <div v-for="i in 4" :key="i" class="flex items-start gap-3 rounded-lg border p-3">
            <Skeleton class="mt-0.5 size-4 shrink-0" />
            <div class="min-w-0 flex-1 space-y-2">
              <Skeleton class="h-4 w-3/4" />
              <Skeleton class="h-3.5 w-1/2" />
            </div>
          </div>
        </div>

        <div v-else-if="!items.length" class="flex flex-col items-center justify-center gap-2 py-12 text-center text-sm text-muted-foreground">
          <BanIcon class="size-7 opacity-40" />
          <span>{{ keyword.trim() ? '没有符合关键词的永久排除记录' : '暂无永久排除的作品' }}</span>
        </div>

        <div v-else class="space-y-2">
          <div
            v-for="item in items"
            :key="item.id"
            class="flex min-w-0 items-start gap-3 overflow-hidden rounded-lg border p-3 transition-colors"
            :class="selected.has(item.id) ? 'border-primary/40 bg-primary/5' : 'bg-card hover:bg-muted/30'"
          >
            <Checkbox
              :model-value="selected.has(item.id)"
              :aria-label="`选择 ${item.videoTitle || item.viedoId || '排除记录'}`"
              class="mt-0.5 shrink-0"
              @update:model-value="toggleRow(item.id)"
            />
            <div class="min-w-0 flex-1 space-y-1">
              <div class="line-clamp-2 text-sm font-medium leading-snug break-words">
                {{ item.videoTitle || '无标题作品' }}
              </div>
              <div class="flex flex-wrap items-center gap-x-2.5 gap-y-1 text-xs text-muted-foreground">
                <span class="truncate">{{ item.author || '--' }}</span>
                <Badge v-if="item.videoType != null" variant="secondary" class="h-5 px-1.5 text-[11px] font-normal">
                  {{ videoTypeLabel(item.videoType) }}
                </Badge>
                <span v-if="item.viedoId" class="font-mono text-[11px] break-all">
                  {{ item.viedoId }}
                </span>
                <span class="tabular-nums">
                  排除于 {{ formatDateTime(item.deleteTime) }}
                </span>
              </div>
            </div>
          </div>
        </div>

        <PaginationBar
          v-model:page="pageIndex"
          :total="total"
          :total-pages="totalPages"
          :loading="loading"
          class="mt-3 border-t-0 px-0 pb-0"
        />
      </div>

      <DialogFooter class="shrink-0 flex-col-reverse gap-2 border-t px-5 py-3 sm:flex-row sm:items-center sm:justify-between">
        <Button variant="outline" size="sm" :disabled="!!submittingMode" @click="emit('update:open', false)">
          关闭
        </Button>
        <div class="flex flex-wrap items-center justify-end gap-2">
          <Button
            variant="outline"
            size="sm"
            :disabled="!selectedIds.length || !!submittingMode"
            @click="handleUnexclude(false)"
          >
            <Loader2Icon v-if="submittingMode === 'release'" class="animate-spin" />
            <RotateCcwIcon v-else />
            仅解除排除
          </Button>
          <Button
            size="sm"
            :disabled="!selectedIds.length || !!submittingMode"
            @click="handleUnexclude(true)"
          >
            <Loader2Icon v-if="submittingMode === 'redownload'" class="animate-spin" />
            <DownloadIcon v-else />
            解除并重新下载
          </Button>
        </div>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
