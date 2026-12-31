<script setup lang="ts">
import { ActivityIcon, AlertTriangleIcon, FilmIcon, HardDriveIcon, Loader2Icon, RefreshCwIcon, UsersIcon } from '@lucide/vue'
import { computed, onMounted, ref } from 'vue'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import SimpleSelect from '@/components/dysync/simple-select.vue'
import { BasicPage } from '@/components/global-layout'
import { Badge } from '@/components/ui/badge'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Popover, PopoverContent, PopoverTrigger } from '@/components/ui/popover'
import { Skeleton } from '@/components/ui/skeleton'
import { errorMessage } from '@/lib/api-client'
import { formatDateTime, formatFileSizeGiBText, formatNumber, videoTypeLabel } from '@/lib/format'
import { taskApi, videoApi } from '@/services/api/dysync'

defineOptions({ name: 'DashboardPage' })

const loading = ref(true)
const loadError = ref('')
const statsReady = ref(true)
const rebuilding = ref(false)
const stats = ref<any>({})
const authors = ref<any[]>([])
const authorTotal = ref(0)
const authorMax = ref(1)
const trend = ref<any[]>([])
const recent = ref<any[]>([])
const taskSummary = ref<any>({})
const range = ref('30')

const rangeOptions = [
  { label: '近 7 天', value: '7' },
  { label: '近 30 天', value: '30' },
]

const kpis = computed(() => [
  {
    label: '视频总数',
    value: formatNumber(stats.value.videoCount ?? 0),
    foot: `${formatNumber(stats.value.categoryCount ?? 0)} 个分类`,
    icon: FilmIcon,
    tone: 'bg-blue-500/12 text-blue-600 dark:text-blue-300',
  },
  {
    label: '作品文件大小',
    value: formatFileSizeGiBText(stats.value.videoSizeTotal) === '--' ? '--' : String(stats.value.videoSizeTotal || '--'),
    unit: 'GiB',
    foot: `磁盘占用 ${formatFileSizeGiBText(stats.value.totalDiskSize)}`,
    icon: HardDriveIcon,
    tone: 'bg-emerald-500/12 text-emerald-600 dark:text-emerald-300',
  },
  {
    label: '视频作者',
    value: formatNumber(stats.value.authorCount ?? 0),
    foot: `${authors.value.length ? '按已同步作品数量排序' : '暂无作者数据'}`,
    icon: UsersIcon,
    tone: 'bg-violet-500/12 text-violet-600 dark:text-violet-300',
  },
  {
    label: '图片与图文',
    value: formatNumber(stats.value.graphicVideoCount ?? 0),
    foot: `占用 ${formatFileSizeGiBText(stats.value.graphicVideoSize)}`,
    icon: ActivityIcon,
    tone: 'bg-amber-500/15 text-amber-600 dark:text-amber-300',
  },
])

const categories = computed(() => [
  { name: '我收藏的', count: stats.value.collectCount ?? 0, size: stats.value.videoCollectSize, color: '#3b82f6' },
  { name: '我喜欢的', count: stats.value.favoriteCount ?? 0, size: stats.value.videoFavoriteSize, color: '#f43f5e' },
  { name: '我关注的', count: stats.value.followCount ?? 0, size: stats.value.videoFollowSize, color: '#10b981' },
  { name: '图文视频', count: stats.value.graphicVideoCount ?? 0, size: stats.value.graphicVideoSize, color: '#f59e0b' },
  { name: '合集', count: stats.value.mixCount ?? 0, size: stats.value.videoMixSize, color: '#8b5cf6' },
  { name: '短剧', count: stats.value.seriesCount ?? 0, size: stats.value.videoSeriesSize, color: '#06b6d4' },
])
const categoryTotal = computed(() => categories.value.reduce((sum, c) => sum + Number(c.count || 0), 0))

const chart = computed(() => {
  const W = 640
  const H = 230
  const L = 34
  const R = 10
  const T = 12
  const B = 26
  const rows = trend.value
  const values = rows.map(r => Number(r.collect || 0) + Number(r.favorite || 0) + Number(r.follow || 0) + Number(r.graphic || 0) + Number(r.mix || 0) + Number(r.series || 0))
  const max = Math.max(10, ...values)
  const niceMax = Math.ceil(max / 5) * 5
  const n = rows.length
  const x = (i: number) => n <= 1 ? L + (W - L - R) / 2 : L + (i / (n - 1)) * (W - L - R)
  const y = (v: number) => T + (1 - v / niceMax) * (H - T - B)
  const points = values.map((v, i) => [x(i), y(v)] as const)
  let line = ''
  points.forEach((p, i) => {
    line += `${i === 0 ? 'M' : 'L'}${p[0].toFixed(1)},${p[1].toFixed(1)} `
  })
  const area = points.length ? `${line}L${points[points.length - 1][0].toFixed(1)},${y(0)} L${points[0][0].toFixed(1)},${y(0)} Z` : ''
  const grid = [0, 0.25, 0.5, 0.75, 1].map(ratio => ({ y: T + (1 - ratio) * (H - T - B), label: Math.round(niceMax * ratio) }))
  const labels = rows.map((r, i) => ({ i, text: String(r.date || '').slice(4).replace(/^(\d{2})(\d{2})$/, '$1-$2') })).filter((_, i) => i % Math.max(1, Math.ceil(n / 7)) === 0 || i === n - 1)
  return { W, H, L, R, T, B, line: line.trim(), area, grid, points, labels, x, hasData: n > 0, total: values.reduce((a, b) => a + b, 0), last: values[values.length - 1] || 0 }
})

async function rebuildStatistics() {
  if (rebuilding.value)
    return
  rebuilding.value = true
  try {
    await videoApi.rebuildStatistics()
    toast.success('已提交重建统计任务，稍后自动刷新')
    setTimeout(load, 1500)
  }
  catch (err) {
    toast.error(errorMessage(err, '重建统计失败'))
  }
  finally {
    rebuilding.value = false
  }
}

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    const [statRes, authorRes, chartRes, recentRes, sumRes, statusRes] = await Promise.allSettled([
      videoApi.statics(),
      videoApi.staticsAuthors(1, 10, true),
      videoApi.chart(Number(range.value)),
      videoApi.paged({ pageIndex: 1, pageSize: 5 }),
      taskApi.summary(),
      videoApi.statisticsStatus(),
    ])
    if (statRes.status === 'fulfilled')
      stats.value = statRes.value || {}
    else
      throw statRes.reason
    if (authorRes.status === 'fulfilled') {
      authors.value = Array.isArray(authorRes.value?.data) ? authorRes.value.data.slice(0, 8) : []
      authorTotal.value = Number(authorRes.value?.total || 0)
      authorMax.value = Math.max(1, Number(authorRes.value?.maxCount || 1))
    }
    trend.value = chartRes.status === 'fulfilled' && Array.isArray(chartRes.value) ? chartRes.value : []
    recent.value = recentRes.status === 'fulfilled' && Array.isArray(recentRes.value?.data) ? recentRes.value.data.slice(0, 5) : []
    taskSummary.value = sumRes.status === 'fulfilled' ? (sumRes.value || {}) : {}
    statsReady.value = statusRes.status === 'fulfilled' ? Boolean(statusRes.value?.ready) : true
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载看板数据失败')
  }
  finally {
    loading.value = false
  }
}

function changeRange() {
  toNumberRefresh()
}
function toNumberRefresh() {
  videoApi.chart(Number(range.value)).then((res) => {
    trend.value = Array.isArray(res) ? res : []
  }).catch(() => {})
}

onMounted(load)
</script>

<template>
  <BasicPage title="数据看板">
    <template #status>
      <Popover v-if="!statsReady">
        <PopoverTrigger as-child>
          <button
            type="button"
            class="inline-flex h-6 items-center gap-1.5 rounded-full border border-amber-500/40 bg-amber-500/10 px-2.5 text-xs font-medium text-amber-700 transition-colors hover:bg-amber-500/20 dark:text-amber-300"
          >
            <AlertTriangleIcon class="size-3.5 shrink-0" />
            统计未就绪
          </button>
        </PopoverTrigger>
        <PopoverContent align="start" class="w-72 space-y-2 p-3 text-xs">
          <div class="font-medium text-foreground">
            视频统计尚未初始化
          </div>
          <p class="leading-relaxed text-muted-foreground">
            当前看板数据可能不准确，点击页头「重建统计」可重新扫描全部作品并刷新统计结果。
          </p>
        </PopoverContent>
      </Popover>
    </template>
    <template #actions>
      <Button v-if="!statsReady" size="sm" variant="outline" :disabled="rebuilding" @click="rebuildStatistics">
        <Loader2Icon v-if="rebuilding" class="animate-spin" />
        重建统计
      </Button>
      <SimpleSelect v-model="range" :options="rangeOptions" class="w-28" @change="changeRange" />
      <Button variant="outline" size="sm" :disabled="loading" @click="load">
        <RefreshCwIcon :class="loading ? 'animate-spin' : ''" />
        刷新
      </Button>
    </template>

    <div class="space-y-4">
      <PageErrorAlert :message="loadError" @retry="load" />

      <div class="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Card v-for="kpi in kpis" :key="kpi.label">
          <CardHeader class="flex flex-row items-center justify-between space-y-0 pb-2">
            <CardTitle class="text-sm font-medium text-muted-foreground">
              {{ kpi.label }}
            </CardTitle>
            <span class="flex size-8 items-center justify-center rounded-lg" :class="kpi.tone">
              <component :is="kpi.icon" class="size-4" />
            </span>
          </CardHeader>
          <CardContent>
            <Skeleton v-if="loading" class="h-8 w-28" />
            <template v-else>
              <div class="text-2xl font-bold tabular-nums tracking-tight">
                {{ kpi.value }}<span v-if="kpi.unit" class="ml-1 text-sm font-medium text-muted-foreground">{{ kpi.unit }}</span>
              </div>
              <p class="mt-1 text-xs text-muted-foreground">
                {{ kpi.foot }}
              </p>
            </template>
          </CardContent>
        </Card>
      </div>

      <div class="grid grid-cols-1 gap-4 xl:grid-cols-12">
        <Card class="min-w-0 xl:col-span-7">
          <CardHeader class="flex flex-row flex-wrap items-start justify-between gap-2">
            <div>
              <CardTitle>同步趋势</CardTitle>
              <CardDescription>近 {{ range }} 天每日新增收录的作品数量</CardDescription>
            </div>
            <Badge variant="secondary">
              期间新增 {{ formatNumber(chart.total) }}
            </Badge>
          </CardHeader>
          <CardContent>
            <Skeleton v-if="loading" class="h-56 w-full" />
            <div v-else-if="!chart.hasData" class="flex h-56 items-center justify-center text-sm text-muted-foreground">
              所选时间范围内暂无同步记录
            </div>
            <svg v-else :viewBox="`0 0 ${chart.W} ${chart.H}`" class="h-auto w-full overflow-visible" role="img" aria-label="同步趋势图">
              <defs>
                <linearGradient id="trendArea" x1="0" y1="0" x2="0" y2="1">
                  <stop offset="0" stop-color="var(--primary)" stop-opacity="0.22" />
                  <stop offset="1" stop-color="var(--primary)" stop-opacity="0" />
                </linearGradient>
              </defs>
              <g v-for="g in chart.grid" :key="g.y">
                <line :x1="chart.L" :x2="chart.W - chart.R" :y1="g.y" :y2="g.y" stroke="var(--border)" :stroke-dasharray="g.label === 0 ? '0' : '3 4'" />
                <text :x="chart.L - 8" :y="g.y + 3.5" text-anchor="end" class="fill-muted-foreground text-[10px]">{{ g.label }}</text>
              </g>
              <text v-for="l in chart.labels" :key="l.i" :x="chart.x(l.i)" :y="chart.H - 8" text-anchor="middle" class="fill-muted-foreground text-[10px]">{{ l.text }}</text>
              <path :d="chart.area" fill="url(#trendArea)" />
              <path :d="chart.line" fill="none" stroke="var(--primary)" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round" />
              <circle v-for="p in chart.points" :key="p[0]" :cx="p[0]" :cy="p[1]" r="2.6" fill="var(--background)" stroke="var(--primary)" stroke-width="1.6" />
            </svg>
            <div v-if="!loading && chart.hasData" class="mt-2 flex items-center justify-between text-xs text-muted-foreground">
              <span>数据来自近 {{ range }} 天的同步记录</span>
              <span>最近一天新增 <strong class="font-semibold text-foreground">{{ chart.last }}</strong> 个作品</span>
            </div>
          </CardContent>
        </Card>

        <Card class="min-w-0 xl:col-span-5">
          <CardHeader class="flex flex-row flex-wrap items-start justify-between gap-2">
            <div class="min-w-0">
              <CardTitle>存储分布</CardTitle>
              <CardDescription>按来源分类的数量与占用空间</CardDescription>
            </div>
            <Badge variant="secondary">
              共 {{ categories.length }} 类
            </Badge>
          </CardHeader>
          <CardContent>
            <template v-if="loading">
              <Skeleton class="mb-4 h-2.5 w-full" />
              <Skeleton v-for="i in 6" :key="i" class="mb-3 h-5 w-full" />
            </template>
            <template v-else>
              <div class="mb-4 flex h-2.5 gap-0.5 overflow-hidden rounded-full bg-muted">
                <template v-for="c in categories" :key="c.name">
                  <div v-if="c.count > 0" :style="{ width: `${Math.max(2, (Number(c.count) / Math.max(1, categoryTotal)) * 100)}%`, backgroundColor: c.color }" />
                </template>
              </div>
              <div class="divide-y">
                <div v-for="c in categories" :key="c.name" class="flex items-center gap-2.5 py-2 text-sm">
                  <span class="size-2 shrink-0 rounded-sm" :style="{ backgroundColor: c.color }" />
                  <span class="min-w-0 flex-1 truncate">{{ c.name }}</span>
                  <span class="font-semibold tabular-nums">{{ formatNumber(c.count) }}</span>
                  <span class="w-20 text-right text-xs tabular-nums text-muted-foreground">{{ formatFileSizeGiBText(c.size) }}</span>
                </div>
              </div>
            </template>
          </CardContent>
        </Card>
      </div>

      <div class="grid grid-cols-1 gap-4 xl:grid-cols-12">
        <Card class="min-w-0 xl:col-span-7">
          <CardHeader class="flex flex-row flex-wrap items-start justify-between gap-2">
            <div class="min-w-0">
              <CardTitle>热门作者</CardTitle>
              <CardDescription>按已同步作品数量排序，共 {{ formatNumber(authorTotal) }} 位作者</CardDescription>
            </div>
            <Button variant="ghost" size="sm" as-child>
              <RouterLink to="/follows">
                查看全部
              </RouterLink>
            </Button>
          </CardHeader>
          <CardContent>
            <Skeleton v-if="loading" class="h-40 w-full" />
            <div v-else-if="!authors.length" class="flex h-32 items-center justify-center text-sm text-muted-foreground">
              暂无作者统计
            </div>
            <div v-else class="grid gap-x-7 gap-y-1 sm:grid-cols-2">
              <div v-for="(a, i) in authors" :key="a.name || i" class="flex min-w-0 items-center gap-2.5 py-1.5">
                <span class="w-4 text-right text-[11px] font-medium tabular-nums text-muted-foreground">{{ i + 1 }}</span>
                <span class="w-20 shrink-0 truncate text-xs font-medium">{{ a.name || '未知作者' }}</span>
                <div class="h-1.5 min-w-4 flex-1 overflow-hidden rounded-full bg-muted">
                  <div class="h-full rounded-full bg-primary" :style="{ width: `${Math.max(6, Math.round((Number(a.count || 0) / authorMax) * 100))}%` }" />
                </div>
                <span class="w-9 text-right text-xs font-semibold tabular-nums">{{ formatNumber(a.count) }}</span>
              </div>
            </div>
          </CardContent>
        </Card>

        <Card class="min-w-0 xl:col-span-5">
          <CardHeader class="flex flex-row flex-wrap items-start justify-between gap-2">
            <div class="min-w-0">
              <CardTitle>最近同步</CardTitle>
              <CardDescription>任务队列 {{ formatNumber(taskSummary.running ?? 0) }} 个运行中，{{ formatNumber(taskSummary.failed ?? 0) }} 个失败</CardDescription>
            </div>
            <Button variant="ghost" size="sm" as-child>
              <RouterLink to="/records">
                全部记录
              </RouterLink>
            </Button>
          </CardHeader>
          <CardContent>
            <Skeleton v-if="loading" class="h-40 w-full" />
            <div v-else-if="!recent.length" class="flex h-32 items-center justify-center text-sm text-muted-foreground">
              暂无同步记录
            </div>
            <div v-else class="divide-y">
              <RouterLink v-for="v in recent" :key="v.id" to="/records" class="flex min-w-0 items-center gap-3 py-2.5 transition-colors hover:text-primary">
                <div class="flex size-9 shrink-0 items-center justify-center rounded-lg bg-secondary text-secondary-foreground">
                  <FilmIcon class="size-4" />
                </div>
                <div class="min-w-0 flex-1">
                  <div class="truncate text-[13px] font-medium">
                    {{ v.videoTitle || '未命名作品' }}
                  </div>
                  <div class="truncate text-xs text-muted-foreground">
                    {{ v.author || '未知作者' }} · {{ formatDateTime(v.syncTime) }}
                  </div>
                </div>
                <Badge variant="secondary">
                  {{ videoTypeLabel(v.viedoType, v.viedoTypeStr) }}
                </Badge>
              </RouterLink>
            </div>
          </CardContent>
        </Card>
      </div>
    </div>
  </BasicPage>
</template>
