<script setup lang="ts">
import { AlertTriangleIcon, ChevronDownIcon, DatabaseIcon, Loader2Icon, RefreshCwIcon, ServerIcon, ShieldCheckIcon } from '@lucide/vue'
import { useMediaQuery } from '@vueuse/core'
import { computed, onBeforeUnmount, onMounted, reactive, ref } from 'vue'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import PasswordInput from '@/components/dysync/password-input.vue'
import SimpleSelect from '@/components/dysync/simple-select.vue'
import StatusBadge from '@/components/dysync/status-badge.vue'
import { Alert, AlertDescription } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from '@/components/ui/collapsible'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Progress } from '@/components/ui/progress'
import { Skeleton } from '@/components/ui/skeleton'
import { errorMessage } from '@/lib/api-client'
import { formatDateTime, formatNumber } from '@/lib/format'
import { configApi } from '@/services/api/dysync'

defineOptions({ name: 'DatabaseMigrationPanel' })

const DB_LABELS: Record<string, string> = { Sqlite: 'SQLite', MySql: 'MySQL', PostgreSql: 'PostgreSQL' }
const STATE_LABELS: Record<string, string> = {
  Idle: '空闲',
  Queued: '排队中',
  Running: '迁移中',
  Succeeded: '已完成',
  Failed: '失败',
}

const isDesktop = useMediaQuery('(min-width: 768px)')
const guideOpen = ref(isDesktop.value)
const confirmOpen = ref(false)
const loading = ref(true)
const loadError = ref('')
const status = ref<any>({})
const job = ref<any>(null)
const preparing = ref(false)
const selecting = ref(false)
const migrating = ref(false)
let pollTimer: ReturnType<typeof setInterval> | null = null
let pollCount = 0

const dbType = ref('Sqlite')
const form = reactive({ host: '', port: '', userName: '', password: '', databaseName: '', connectionString: '' })

const dbOptions = [
  { label: 'SQLite', value: 'Sqlite' },
  { label: 'MySQL', value: 'MySql' },
  { label: 'PostgreSQL', value: 'PostgreSql' },
]
const currentLabel = computed(() => DB_LABELS[status.value.dbType] || status.value.dbType || '--')
const targetLabel = computed(() => DB_LABELS[dbType.value] || dbType.value)
const isMigrating = computed(() => job.value && ['Queued', 'Running'].includes(job.value.state))
const jobTone = computed(() => job.value?.state === 'Succeeded' ? 'green' : job.value?.state === 'Failed' ? 'red' : job.value?.state === 'Running' || job.value?.state === 'Queued' ? 'blue' : 'neutral')

async function loadStatus() {
  loading.value = true
  loadError.value = ''
  try {
    status.value = (await configApi.databaseStatus()) || {}
    if (status.value.dbType)
      dbType.value = status.value.dbType === 'Sqlite' ? 'PostgreSql' : status.value.dbType
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载数据库状态失败')
  }
  finally {
    loading.value = false
  }
}

function stopPoll() {
  if (pollTimer) {
    clearInterval(pollTimer)
    pollTimer = null
  }
}
async function pollStatus() {
  pollCount++
  if (pollCount > 120) {
    stopPoll()
    return
  }
  try {
    const res = await configApi.migrationStatus()
    job.value = res
    if (res && (res.state === 'Succeeded' || res.state === 'Failed')) {
      stopPoll()
      if (res.state === 'Succeeded') {
        toast.success('数据库迁移完成，服务即将重启并切换连接')
        await loadStatus()
      }
      else {
        toast.error(res.message || '数据库迁移失败')
      }
    }
  }
  catch {
    // 5 秒限频，下一次轮询再取
  }
}

async function prepare() {
  if (preparing.value)
    return
  preparing.value = true
  try {
    const res = await configApi.prepareMigration()
    toast.success(res?.message || '当前数据库连接已保存')
    await loadStatus()
  }
  catch (err) {
    toast.error(errorMessage(err, '准备迁移失败'))
  }
  finally {
    preparing.value = false
  }
}
async function selectSqlite() {
  if (selecting.value)
    return
  selecting.value = true
  try {
    await configApi.selectSqlite()
    toast.success('已确认继续使用 SQLite')
    await loadStatus()
  }
  catch (err) {
    toast.error(errorMessage(err, '操作失败'))
  }
  finally {
    selecting.value = false
  }
}
function requestMigrate() {
  if (migrating.value || isMigrating.value)
    return
  if (dbType.value === 'Sqlite') {
    toast.info('目标数据库为当前 SQLite，无需迁移')
    return
  }
  if (!form.host.trim() || !form.databaseName.trim() || !form.userName.trim()) {
    toast.error('请填写目标数据库的主机地址、数据库名与用户名')
    return
  }
  confirmOpen.value = true
}
async function confirmMigrate() {
  if (migrating.value)
    return
  migrating.value = true
  try {
    const payload: Record<string, any> = {
      dbType: dbType.value,
      host: form.host.trim(),
      port: form.port ? Number(form.port) : (dbType.value === 'MySql' ? 3306 : 5432),
      userName: form.userName.trim(),
      password: form.password,
      databaseName: form.databaseName.trim(),
      connectionString: form.connectionString.trim() || undefined,
    }
    const res = await configApi.migrateDatabase(payload)
    job.value = res || { state: 'Queued' }
    confirmOpen.value = false
    toast.success('迁移任务已提交，正在后台迁移业务数据')
    stopPoll()
    pollCount = 0
    pollTimer = setInterval(pollStatus, 5200)
  }
  catch (err) {
    toast.error(errorMessage(err, '提交迁移任务失败'))
  }
  finally {
    migrating.value = false
  }
}

onMounted(loadStatus)
onBeforeUnmount(stopPoll)
</script>

<template>
  <div class="min-w-0 space-y-4">
    <PageErrorAlert :message="loadError" @retry="loadStatus" />

    <Card class="min-w-0 gap-0 overflow-hidden py-0">
      <CardHeader class="flex flex-row items-start justify-between gap-3 border-b py-4">
        <div class="min-w-0">
          <CardTitle class="text-[15px]">
            当前数据库
          </CardTitle>
          <CardDescription>正在提供服务的持久化存储</CardDescription>
        </div>
        <div class="flex shrink-0 items-center gap-2">
          <StatusBadge tone="green" dot>
            运行中
          </StatusBadge>
          <Button variant="outline" size="sm" :disabled="loading" @click="loadStatus">
            <RefreshCwIcon :class="loading ? 'animate-spin' : ''" />刷新
          </Button>
        </div>
      </CardHeader>
      <CardContent class="py-4">
        <Skeleton v-if="loading" class="h-24 w-full" />
        <template v-else>
          <div class="mb-4 flex items-center gap-3">
            <span class="flex size-11 shrink-0 items-center justify-center rounded-xl bg-muted"><DatabaseIcon class="size-5" /></span>
            <div class="min-w-0">
              <div class="text-base font-semibold">
                {{ currentLabel }}
              </div>
              <div class="text-xs text-muted-foreground">
                {{ status.isExternal ? '外部数据库（通过环境变量配置）' : '本地持久化数据库' }}
              </div>
            </div>
          </div>
          <dl class="text-xs">
            <div class="flex items-center justify-between gap-3 border-t py-2.5">
              <dt class="shrink-0 text-muted-foreground">
                可迁移
              </dt>
              <dd class="text-right">
                {{ status.canMigrate ? '支持迁移到其他数据库' : '当前环境暂不支持迁移' }}
              </dd>
            </div>
            <div class="flex items-center justify-between gap-3 border-t py-2.5">
              <dt class="shrink-0 text-muted-foreground">
                需要确认
              </dt>
              <dd class="text-right">
                {{ status.requiresSelection ? '首次使用需要确认数据库类型' : '已完成确认' }}
              </dd>
            </div>
          </dl>

          <Alert v-if="status.requiresSelection" variant="warning" class="mt-3">
            <AlertTriangleIcon />
            <div class="col-start-2 flex flex-wrap items-center justify-between gap-2">
              <AlertDescription class="text-xs text-foreground/90">
                首次登录需要确认继续使用 SQLite 数据库
              </AlertDescription>
              <Button size="xs" variant="outline" :disabled="selecting" @click="selectSqlite">
                <Loader2Icon v-if="selecting" class="animate-spin" />继续使用 SQLite
              </Button>
            </div>
          </Alert>

          <div class="mt-3 flex flex-wrap gap-2">
            <Button variant="outline" size="sm" :disabled="preparing" @click="prepare">
              <Loader2Icon v-if="preparing" class="animate-spin" /><ShieldCheckIcon v-else />保存当前连接
            </Button>
          </div>
          <p class="mt-2 text-xs leading-relaxed text-muted-foreground">
            「保存当前连接」会记录当前数据库配置，移除 Docker Compose 中的数据库环境变量并重建容器后，仍会连接当前数据库
          </p>
        </template>
      </CardContent>
    </Card>

    <Card class="min-w-0 gap-0 overflow-hidden py-0">
      <CardHeader class="border-b py-4">
        <CardTitle class="text-[15px]">
          迁移目标
        </CardTitle>
        <CardDescription>填写目标数据库连接信息，迁移期间服务保持只读，完成后自动切换连接并重启</CardDescription>
      </CardHeader>
      <CardContent class="space-y-3.5 py-4">
        <div class="grid gap-1.5">
          <Label>目标数据库类型</Label>
          <SimpleSelect v-model="dbType" :options="dbOptions" placeholder="选择数据库类型" />
        </div>
        <template v-if="dbType !== 'Sqlite'">
          <div class="grid gap-3 sm:grid-cols-2">
            <div class="grid gap-1.5">
              <Label for="db-host">主机地址</Label>
              <Input id="db-host" v-model="form.host" placeholder="192.168.1.10" />
            </div>
            <div class="grid gap-1.5">
              <Label for="db-port">端口</Label>
              <Input id="db-port" v-model="form.port" inputmode="numeric" :placeholder="dbType === 'MySql' ? '3306' : '5432'" />
            </div>
            <div class="grid gap-1.5">
              <Label for="db-name">数据库名</Label>
              <Input id="db-name" v-model="form.databaseName" placeholder="dysync" />
            </div>
            <div class="grid gap-1.5">
              <Label for="db-user">用户名</Label>
              <Input id="db-user" v-model="form.userName" autocomplete="off" placeholder="dysync" />
            </div>
            <div class="grid gap-1.5 sm:col-span-2">
              <Label for="db-pass">密码</Label>
              <PasswordInput id="db-pass" v-model="form.password" autocomplete="new-password" placeholder="数据库密码" />
            </div>
          </div>
          <div class="grid gap-1.5">
            <Label for="db-conn">连接字符串（可选）</Label>
            <Input id="db-conn" v-model="form.connectionString" placeholder="留空则根据上方主机、端口、账号自动拼接" />
          </div>
        </template>
        <div class="flex flex-wrap items-center gap-2">
          <Button size="sm" :disabled="migrating || isMigrating || dbType === 'Sqlite'" @click="requestMigrate">
            <Loader2Icon v-if="migrating || isMigrating" class="animate-spin" /><ServerIcon v-else />开始迁移
          </Button>
          <span class="text-xs text-muted-foreground">请先在目标数据库服务器中创建空数据库，并确保业务表为空</span>
        </div>

        <div v-if="job" class="space-y-2 rounded-lg border p-3">
          <div class="flex flex-wrap items-center justify-between gap-2 text-xs">
            <span class="font-medium">迁移任务 {{ STATE_LABELS[job.state] || job.state }}</span>
            <StatusBadge :tone="jobTone" :dot="isMigrating">
              {{ STATE_LABELS[job.state] || job.state }}
            </StatusBadge>
          </div>
          <Progress :model-value="Number(job.progressPercent || 0)" class="h-1.5" />
          <div class="flex flex-wrap justify-between gap-2 text-xs text-muted-foreground">
            <span class="break-words">{{ job.message || '正在迁移业务数据' }}</span>
            <span class="tabular-nums">
              {{ job.targetDbType ? `${DB_LABELS[job.sourceDbType] || job.sourceDbType} → ${DB_LABELS[job.targetDbType] || job.targetDbType} · ` : '' }}{{ formatNumber(job.completedTables || 0) }} / {{ formatNumber(job.tableCount || 0) }} 张表 · {{ formatNumber(job.migratedRows || 0) }} 行
            </span>
          </div>
          <div v-if="job.currentTable" class="text-xs text-muted-foreground">
            当前表：<span class="font-mono break-all">{{ job.currentTable }}</span>
          </div>
          <div v-if="job.completedAt" class="text-xs text-muted-foreground">
            完成时间：{{ formatDateTime(job.completedAt) }}
          </div>
        </div>
      </CardContent>
    </Card>

    <Card class="min-w-0 gap-0 overflow-hidden py-0">
      <Collapsible v-model:open="guideOpen">
        <CollapsibleTrigger as-child>
          <button type="button" class="flex w-full items-center justify-between px-6 py-4 text-left text-[15px] font-semibold transition-colors hover:bg-muted/40">
            <span>迁移说明</span>
            <ChevronDownIcon class="size-4 text-muted-foreground transition-transform" :class="guideOpen ? 'rotate-180' : ''" />
          </button>
        </CollapsibleTrigger>
        <CollapsibleContent>
          <CardContent class="space-y-2 border-t py-4 text-xs leading-relaxed text-muted-foreground">
            <p>1. 迁移会复制全部业务表数据，目标数据库必须为空库，避免出现同名表导致失败。</p>
            <p>2. 迁移期间同步任务会暂停写入，看板与列表保持只读；迁移完成后服务自动重启并切换到目标数据库。</p>
            <p>3. 如迁移失败，原数据库不受影响，可修正连接信息后重新提交迁移任务。</p>
          </CardContent>
        </CollapsibleContent>
      </Collapsible>
    </Card>

    <Dialog v-model:open="confirmOpen">
      <DialogContent class="sm:max-w-md">
        <DialogHeader>
          <DialogTitle>确认开始数据库迁移</DialogTitle>
          <DialogDescription>
            将从 {{ currentLabel }} 迁移全部业务表到 {{ targetLabel }}（{{ form.host }} / {{ form.databaseName }}）。迁移期间服务将短暂只读，完成后自动切换并重启。
          </DialogDescription>
        </DialogHeader>
        <DialogFooter>
          <Button variant="outline" :disabled="migrating" @click="confirmOpen = false">
            取消
          </Button>
          <Button variant="destructive" :disabled="migrating" @click="confirmMigrate">
            <Loader2Icon v-if="migrating" class="animate-spin" />确认迁移
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  </div>
</template>
