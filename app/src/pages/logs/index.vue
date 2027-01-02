<script setup lang="ts">
import { CheckIcon, ChevronLeftIcon, ChevronRightIcon, CopyIcon, RefreshCwIcon, ScrollTextIcon } from '@lucide/vue'
import dayjs from 'dayjs'
import { computed, onMounted, ref, watch } from 'vue'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import SearchInput from '@/components/dysync/search-input.vue'
import SimpleSelect from '@/components/dysync/simple-select.vue'
import { BasicPage } from '@/components/global-layout'
import { Button } from '@/components/ui/button'
import { Card } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Skeleton } from '@/components/ui/skeleton'
import { errorMessage } from '@/lib/api-client'
import { logsApi } from '@/services/api/dysync'

defineOptions({ name: 'LogsPage' })

const LOG_TYPE_OPTIONS = [
  { label: '运行日志', value: 'info' },
  { label: '警告与错误', value: 'error' },
  { label: '调试日志', value: 'debug' },
]

const loading = ref(false)
const loadError = ref('')
const logType = ref('info')
const logDate = ref(dayjs().format('YYYY-MM-DD'))
const keyword = ref('')
const rawContent = ref('')
const copied = ref(false)

const isToday = computed(() => logDate.value === dayjs().format('YYYY-MM-DD'))

const lines = computed(() => {
  if (!rawContent.value)
    return []
  const all = rawContent.value.replace(/\r\n/g, '\n').split('\n').filter(line => line.length > 0)
  const q = keyword.value.trim().toLowerCase()
  if (!q)
    return all
  return all.filter(line => line.toLowerCase().includes(q))
})

function stepDate(days: number) {
  const next = dayjs(logDate.value).add(days, 'day')
  if (next.isAfter(dayjs(), 'day'))
    return
  logDate.value = next.format('YYYY-MM-DD')
}

function goToday() {
  logDate.value = dayjs().format('YYYY-MM-DD')
}

function lineClass(line: string) {
  if (/\bERR\b|\bERROR\b|\bFTL\b|Exception/i.test(line))
    return 'text-destructive'
  if (/\bWRN\b|\bWARN\b/i.test(line))
    return 'text-amber-600 dark:text-amber-400'
  return 'text-foreground/90'
}

async function load() {
  if (!logDate.value)
    return

  loading.value = true
  loadError.value = ''
  try {
    const text = await logsApi.content(logType.value, logDate.value)
    rawContent.value = typeof text === 'string' ? text : ''
  }
  catch (err) {
    loadError.value = errorMessage(err, '读取日志失败')
    rawContent.value = ''
  }
  finally {
    loading.value = false
  }
}

async function copyLogs() {
  if (!lines.value.length)
    return
  try {
    await navigator.clipboard.writeText(lines.value.join('\n'))
    copied.value = true
    toast.success('日志内容已复制')
    setTimeout(() => {
      copied.value = false
    }, 1500)
  }
  catch {
    toast.error('复制失败，请检查浏览器剪贴板权限')
  }
}

watch([logType, logDate], () => {
  void load()
})

onMounted(load)
</script>

<template>
  <BasicPage title="系统日志">
    <template #actions>
      <Button variant="outline" size="sm" :disabled="!lines.length" @click="copyLogs">
        <CheckIcon v-if="copied" class="text-emerald-600 dark:text-emerald-400" />
        <CopyIcon v-else />
        <span class="hidden sm:inline">{{ copied ? '已复制' : '复制日志' }}</span>
      </Button>
      <Button variant="outline" size="sm" :disabled="loading" @click="load">
        <RefreshCwIcon :class="loading ? 'animate-spin' : ''" />
        刷新
      </Button>
    </template>

    <div class="space-y-3">
      <PageErrorAlert :message="loadError" @retry="load" />

      <Card class="gap-0 overflow-hidden py-0">
        <div class="flex flex-wrap items-center gap-2 border-b p-3">
          <SimpleSelect v-model="logType" :options="LOG_TYPE_OPTIONS" class="w-30" placeholder="日志级别" />

          <div class="flex w-full min-w-0 items-center gap-1 sm:w-auto">
            <Button variant="outline" size="icon-sm" class="shrink-0" aria-label="前一天" @click="stepDate(-1)">
              <ChevronLeftIcon />
            </Button>
            <Input
              v-model="logDate"
              type="date"
              :max="dayjs().format('YYYY-MM-DD')"
              aria-label="选择日期"
              class="h-9 min-w-0 flex-1 tabular-nums sm:w-38 sm:flex-none"
            />
            <Button variant="outline" size="icon-sm" class="shrink-0" aria-label="后一天" :disabled="isToday" @click="stepDate(1)">
              <ChevronRightIcon />
            </Button>
            <Button variant="ghost" size="sm" class="shrink-0" :disabled="isToday" @click="goToday">
              今天
            </Button>
          </div>

          <SearchInput
            v-model="keyword"
            placeholder="过滤日志关键词"
            class="w-full min-w-0 sm:ml-auto sm:max-w-64"
          />
        </div>

        <div v-if="loading" class="space-y-2 p-4">
          <Skeleton v-for="i in 8" :key="i" class="h-4 w-full" />
        </div>
        <div v-else-if="!lines.length" class="flex h-52 flex-col items-center justify-center gap-2 text-sm text-muted-foreground">
          <ScrollTextIcon class="size-7 opacity-45" />
          {{ keyword.trim() ? '当前日志中没有匹配关键词的记录' : '当天暂无日志记录' }}
        </div>
        <div v-else class="max-h-[65vh] overflow-y-auto bg-muted/25 p-3 font-mono text-xs leading-relaxed">
          <div
            v-for="(line, idx) in lines"
            :key="idx"
            class="flex min-w-0 gap-3 rounded px-1.5 py-0.5 hover:bg-muted/60"
          >
            <span class="w-8 shrink-0 select-none text-right text-muted-foreground/60 tabular-nums">{{ idx + 1 }}</span>
            <span class="min-w-0 flex-1 break-all whitespace-pre-wrap" :class="lineClass(line)">{{ line }}</span>
          </div>
        </div>
      </Card>
    </div>
  </BasicPage>
</template>
