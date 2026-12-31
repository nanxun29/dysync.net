<script setup lang="ts">
import { BellRingIcon, CheckIcon, ChevronDownIcon, ClockIcon, CloudIcon, DatabaseIcon, DownloadIcon, Loader2Icon, PencilIcon, SaveIcon } from '@lucide/vue'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'

import PageErrorAlert from '@/components/dysync/page-error-alert.vue'
import PasswordInput from '@/components/dysync/password-input.vue'
import SimpleSelect from '@/components/dysync/simple-select.vue'
import { BasicPage, TwoColLayout } from '@/components/global-layout'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Collapsible, CollapsibleContent, CollapsibleTrigger } from '@/components/ui/collapsible'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import { Textarea } from '@/components/ui/textarea'
import { errorMessage } from '@/lib/api-client'
import { configApi } from '@/services/api/dysync'

import DatabaseMigrationPanel from './components/database-migration-panel.vue'
import SettingRow from './components/setting-row.vue'

defineOptions({ name: 'SettingsPage' })

const route = useRoute()
const router = useRouter()

const TABS = [
  { key: 'schedule', label: '任务调度', icon: ClockIcon },
  { key: 'download', label: '下载策略', icon: DownloadIcon },
  { key: 'naming', label: '文件命名', icon: PencilIcon },
  { key: 'storage', label: '存储与通知', icon: CloudIcon },
  { key: 'database', label: '数据迁移', icon: DatabaseIcon },
] as const

const SECTION_APP_KEYS: Record<string, Array<keyof typeof app>> = {
  schedule: ['cron', 'batchCount', 'onlySyncNew', 'debugLogEnabled', 'logKeepDay'],
  download: [
    'downDynamicVideo',
    'keepDynamicVideo',
    'downImageVideo',
    'downMp3',
    'downImage',
    'videoQuality',
    'videoEncoder',
    'autoDistinct',
    'priorityLevel',
    'closeNfo',
    'skipFileExistenceCheck',
  ],
  naming: ['followedTitleTemplate', 'followedTitleSeparator', 'fullFollowedTitleTemplate', 'uperUseViedoTitle', 'uperSaveTogether'],
  storage: ['storageMinFreeSpaceGb', 'audioExportPath'],
  database: [],
}

const TEMPLATE_VARIABLE_GROUPS = [
  {
    group: '作品信息',
    items: [
      { token: '{标题}', label: '作品标题' },
      { token: '{作者}', label: '博主昵称' },
      { token: '{分辨率}', label: '分辨率' },
    ],
  },
  {
    group: '时间标识',
    items: [
      { token: '{发布日期}', label: '发布日期' },
      { token: '{发布时间}', label: '发布时间' },
      { token: '{作品ID}', label: '作品编号' },
    ],
  },
] as const

const activeTab = ref<string>('schedule')
const loading = ref(true)
const loadError = ref('')
const saving = ref(false)
const testingStorage = ref(false)
const testingEmail = ref(false)
const advancedNamingOpen = ref(false)
const copiedToken = ref('')

const isMac = computed(() => typeof navigator !== 'undefined' && /Mac|iPhone|iPad|iPod/i.test(navigator.userAgent))
const saveShortcut = computed(() => isMac.value ? '⌘S' : 'Ctrl S')

const app = reactive({
  cron: '30',
  batchCount: '18',
  onlySyncNew: true,
  debugLogEnabled: false,
  downDynamicVideo: true,
  keepDynamicVideo: true,
  downImageVideo: true,
  downMp3: false,
  downImage: false,
  videoQuality: '0',
  videoEncoder: '265',
  autoDistinct: true,
  skipFileExistenceCheck: false,
  closeNfo: false,
  priorityLevel: '',
  followedTitleTemplate: '',
  followedTitleSeparator: '_',
  fullFollowedTitleTemplate: '',
  uperUseViedoTitle: false,
  uperSaveTogether: false,
  logKeepDay: '10',
  storageMinFreeSpaceGb: '10',
  audioExportPath: '',
})
const storage = reactive({
  storageType: '0',
  endpoint: '',
  basePath: '',
  userName: '',
  password: '',
  hasPassword: false,
  allowInvalidCertificate: false,
})
const email = reactive({
  enabled: false,
  host: '',
  port: '465',
  securityMode: '2',
  userName: '',
  password: '',
  hasPassword: false,
  fromAddress: '',
  fromName: '',
  recipients: '',
})

let rawConfig: Record<string, any> = {}
let savedSnapshot = ''

const qualityOptions = [
  { label: '原画（1080P 及以上）', value: '0' },
  { label: '高清 1080P', value: '1' },
  { label: '标清 720P', value: '2' },
]
const encoderOptions = [
  { label: '优先 H.265（HEVC）', value: '265' },
  { label: '优先 H.264（AVC）', value: '264' },
]
const storageOptions = [
  { label: '本地目录', value: '0' },
  { label: 'WebDAV', value: '1' },
  { label: 'OpenList', value: '2' },
]
const securityOptions = [
  { label: 'SSL 加密连接', value: '2' },
  { label: 'STARTTLS', value: '1' },
  { label: '不加密', value: '0' },
]

function snapshot() {
  return JSON.stringify({ app, storage, email })
}
const dirty = computed(() => !loading.value && snapshot() !== savedSnapshot)
const storageDirty = computed(() => {
  if (loading.value || !savedSnapshot)
    return false
  try {
    const saved = JSON.parse(savedSnapshot)
    return JSON.stringify({ storage, email }) !== JSON.stringify({ storage: saved.storage, email: saved.email })
  }
  catch {
    return false
  }
})

function sectionDirty(key: string) {
  if (loading.value || !savedSnapshot)
    return false
  try {
    const saved = JSON.parse(savedSnapshot)
    const keys = SECTION_APP_KEYS[key] || []
    const appChanged = keys.some(k => app[k] !== saved.app?.[k])
    if (key === 'storage')
      return appChanged || storageDirty.value
    return appChanged
  }
  catch {
    return false
  }
}

function copyTemplateToken(token: string) {
  navigator.clipboard?.writeText(token)
  copiedToken.value = token
  toast.success(`已复制占位符 ${token}`)
  setTimeout(() => {
    if (copiedToken.value === token)
      copiedToken.value = ''
  }, 1500)
}

function priorityTokens() {
  try {
    const arr = JSON.parse(app.priorityLevel || '[]')
    return Array.isArray(arr) ? arr.map((x: any) => typeof x === 'string' ? x : x?.name).filter(Boolean) : []
  }
  catch {
    return []
  }
}
const priorityPreview = computed(() => {
  const tokens = priorityTokens()
  return tokens.length ? tokens.join(' → ') : '收藏 → 喜欢 → 关注 → 合集'
})

async function load() {
  loading.value = true
  loadError.value = ''
  try {
    const [cfgRes, storageRes, emailRes] = await Promise.allSettled([
      configApi.get(),
      configApi.storageConfig(),
      configApi.emailConfig(),
    ])
    if (cfgRes.status !== 'fulfilled')
      throw cfgRes.reason
    rawConfig = cfgRes.value && typeof cfgRes.value === 'object' ? cfgRes.value : {}
    Object.assign(app, {
      cron: String(rawConfig.cron ?? 30),
      batchCount: String(rawConfig.batchCount ?? 18),
      onlySyncNew: rawConfig.onlySyncNew ?? true,
      debugLogEnabled: rawConfig.debugLogEnabled ?? false,
      downDynamicVideo: rawConfig.downDynamicVideo ?? false,
      keepDynamicVideo: rawConfig.keepDynamicVideo ?? false,
      downImageVideo: rawConfig.downImageVideo ?? false,
      downMp3: rawConfig.downMp3 ?? false,
      downImage: rawConfig.downImage ?? false,
      videoQuality: String(rawConfig.videoQuality ?? 0),
      videoEncoder: String(rawConfig.videoEncoder ?? 265),
      autoDistinct: rawConfig.autoDistinct ?? false,
      skipFileExistenceCheck: rawConfig.skipFileExistenceCheck ?? false,
      closeNfo: rawConfig.closeNfo ?? false,
      priorityLevel: rawConfig.priorityLevel || '',
      followedTitleTemplate: rawConfig.followedTitleTemplate || '',
      followedTitleSeparator: rawConfig.followedTitleSeparator || '_',
      fullFollowedTitleTemplate: rawConfig.fullFollowedTitleTemplate || '',
      uperUseViedoTitle: rawConfig.uperUseViedoTitle ?? false,
      uperSaveTogether: rawConfig.uperSaveTogether ?? false,
      logKeepDay: String(rawConfig.logKeepDay ?? 10),
      storageMinFreeSpaceGb: String(rawConfig.storageMinFreeSpaceGb ?? 10),
      audioExportPath: rawConfig.audioExportPath || '',
    })
    if (storageRes.status === 'fulfilled' && storageRes.value) {
      const s = storageRes.value
      Object.assign(storage, {
        storageType: String(s.storageType ?? 0),
        endpoint: s.endpoint || '',
        basePath: s.basePath || '',
        userName: s.userName || '',
        password: '',
        hasPassword: !!s.hasPassword || !!s.password,
        allowInvalidCertificate: !!s.allowInvalidCertificate,
      })
    }
    if (emailRes.status === 'fulfilled' && emailRes.value) {
      const e = emailRes.value
      Object.assign(email, {
        enabled: !!e.enabled,
        host: e.host || '',
        port: String(e.port ?? 465),
        securityMode: String(e.securityMode ?? 2),
        userName: e.userName || '',
        password: '',
        hasPassword: !!e.hasPassword,
        fromAddress: e.fromAddress || '',
        fromName: e.fromName || '',
        recipients: e.recipients || '',
      })
    }
    savedSnapshot = snapshot()
  }
  catch (err) {
    loadError.value = errorMessage(err, '加载系统配置失败')
  }
  finally {
    loading.value = false
  }
}

function buildAppPayload() {
  return {
    ...rawConfig,
    cron: Math.max(1, Number(app.cron) || 0),
    batchCount: Math.min(40, Math.max(1, Number(app.batchCount) || 0)),
    onlySyncNew: app.onlySyncNew,
    debugLogEnabled: app.debugLogEnabled,
    downDynamicVideo: app.downDynamicVideo,
    keepDynamicVideo: app.keepDynamicVideo,
    downImageVideo: app.downImageVideo,
    downMp3: app.downMp3,
    downImage: app.downImage,
    videoQuality: Number(app.videoQuality),
    videoEncoder: Number(app.videoEncoder),
    autoDistinct: app.autoDistinct,
    skipFileExistenceCheck: app.skipFileExistenceCheck,
    closeNfo: app.closeNfo,
    priorityLevel: app.priorityLevel,
    followedTitleTemplate: app.followedTitleTemplate,
    followedTitleSeparator: app.followedTitleSeparator,
    fullFollowedTitleTemplate: app.fullFollowedTitleTemplate || app.followedTitleTemplate,
    uperUseViedoTitle: app.uperUseViedoTitle,
    uperSaveTogether: app.uperSaveTogether,
    logKeepDay: Math.max(1, Number(app.logKeepDay) || 10),
    storageMinFreeSpaceGb: Math.max(0, Number(app.storageMinFreeSpaceGb) || 0),
    audioExportPath: app.audioExportPath,
  }
}

async function save() {
  if (!dirty.value || saving.value)
    return
  if (!/^\d{1,7}$/.test(app.cron.trim()) || Number(app.cron) < 1) {
    toast.error('同步周期需为大于 0 的整数分钟')
    return
  }
  if (!/^\d{1,3}$/.test(app.batchCount.trim()) || Number(app.batchCount) < 1 || Number(app.batchCount) > 40) {
    toast.error('单次最多下载数量需在 1 至 40 之间')
    return
  }
  if (!/^\d{1,5}$/.test(app.logKeepDay.trim()) || Number(app.logKeepDay) < 1) {
    toast.error('日志保留天数需为大于 0 的整数')
    return
  }
  if (!/^\d+(?:\.\d{1,2})?$/.test(app.storageMinFreeSpaceGb.trim()) || Number(app.storageMinFreeSpaceGb) < 0) {
    toast.error('最小剩余空间需为不小于 0 的数字')
    return
  }
  saving.value = true
  try {
    await configApi.update(buildAppPayload())
    if (storageDirty.value) {
      await configApi.updateStorageConfig({
        storageType: Number(storage.storageType),
        endpoint: storage.endpoint,
        basePath: storage.basePath,
        localStagingPath: '',
        sourcePath: '',
        userName: storage.userName,
        password: storage.password || '',
        allowInvalidCertificate: storage.allowInvalidCertificate,
      })
      await configApi.updateEmailConfig({
        enabled: email.enabled,
        host: email.host,
        port: Number(email.port) || 465,
        securityMode: Number(email.securityMode),
        userName: email.userName,
        password: email.password || '',
        fromAddress: email.fromAddress,
        fromName: email.fromName,
        recipients: email.recipients,
      })
      email.password = ''
      storage.password = ''
    }
    toast.success('配置已保存并生效')
    await load()
  }
  catch (err) {
    toast.error(errorMessage(err, '保存配置失败'))
  }
  finally {
    saving.value = false
  }
}
function discard() {
  if (!dirty.value || saving.value)
    return
  Object.assign(app, JSON.parse(savedSnapshot).app)
  Object.assign(storage, JSON.parse(savedSnapshot).storage)
  Object.assign(email, JSON.parse(savedSnapshot).email)
  toast.info('已放弃未保存的修改')
}

async function testStorage() {
  if (testingStorage.value)
    return
  testingStorage.value = true
  try {
    await configApi.testStorage({
      storageType: Number(storage.storageType),
      endpoint: storage.endpoint,
      basePath: storage.basePath,
      localStagingPath: '',
      sourcePath: '',
      userName: storage.userName,
      password: storage.password || '',
      allowInvalidCertificate: storage.allowInvalidCertificate,
    })
    toast.success('存储连接测试通过')
  }
  catch (err) {
    toast.error(errorMessage(err, '存储连接测试失败'))
  }
  finally {
    testingStorage.value = false
  }
}
async function testEmail() {
  if (testingEmail.value)
    return
  testingEmail.value = true
  try {
    const res = await configApi.testEmailConfig({
      enabled: email.enabled,
      host: email.host,
      port: Number(email.port) || 465,
      securityMode: Number(email.securityMode),
      userName: email.userName,
      password: email.password || '',
      fromAddress: email.fromAddress,
      fromName: email.fromName,
      recipients: email.recipients,
    })
    toast.success(res?.message || '测试邮件已发送')
  }
  catch (err) {
    toast.error(errorMessage(err, '测试邮件发送失败'))
  }
  finally {
    testingEmail.value = false
  }
}

function syncTabFromRoute() {
  const raw = String(route.query.tab || 'schedule')
  const mapped = raw === 'prefs' ? 'download' : raw
  activeTab.value = TABS.some(t => t.key === mapped) ? mapped : 'schedule'
}
function switchTab(key: string) {
  activeTab.value = key
  router.replace({ query: { ...route.query, tab: key } })
}
function onKeydown(e: KeyboardEvent) {
  if ((e.metaKey || e.ctrlKey) && e.key.toLowerCase() === 's') {
    e.preventDefault()
    if (dirty.value)
      void save()
  }
}
watch(() => route.query.tab, syncTabFromRoute)
onMounted(() => {
  syncTabFromRoute()
  load()
  window.addEventListener('keydown', onKeydown)
})
onBeforeUnmount(() => window.removeEventListener('keydown', onKeydown))
</script>

<template>
  <BasicPage title="系统配置">
    <TwoColLayout>
      <template #aside>
        <!-- 移动端单行横向滚动胶囊条 -->
        <div class="relative lg:hidden">
          <div class="no-scrollbar flex items-center gap-1.5 overflow-x-auto pb-1 pr-6">
            <button
              v-for="tab in TABS"
              :key="tab.key"
              type="button"
              class="flex h-8 shrink-0 items-center gap-1.5 rounded-full border px-3 text-xs font-medium whitespace-nowrap transition-colors"
              :class="activeTab === tab.key ? 'border-primary bg-primary text-primary-foreground' : 'bg-card text-muted-foreground hover:bg-accent hover:text-foreground'"
              @click="switchTab(tab.key)"
            >
              <component :is="tab.icon" class="size-3.5 shrink-0" />
              <span>{{ tab.label }}</span>
              <span v-if="sectionDirty(tab.key)" class="size-1.5 shrink-0 rounded-full bg-amber-500" aria-label="有未保存的修改" />
            </button>
          </div>
          <div class="pointer-events-none absolute inset-y-0 right-0 w-8 bg-gradient-to-l from-background to-transparent" />
        </div>

        <!-- 桌面端左侧竖排导航 -->
        <div class="hidden space-y-1 lg:block">
          <button
            v-for="tab in TABS"
            :key="tab.key"
            type="button"
            class="flex h-9 w-full items-center gap-2.5 rounded-lg px-2.5 text-left text-[13px] font-medium transition-colors"
            :class="activeTab === tab.key ? 'bg-accent font-semibold text-foreground' : 'text-muted-foreground hover:bg-accent hover:text-foreground'"
            @click="switchTab(tab.key)"
          >
            <component :is="tab.icon" class="size-4 shrink-0" />
            <span class="truncate">{{ tab.label }}</span>
            <span v-if="sectionDirty(tab.key)" class="ml-auto size-1.5 shrink-0 rounded-full bg-amber-500" aria-label="有未保存的修改" />
          </button>
        </div>
      </template>

      <div class="min-w-0 space-y-4" :class="dirty ? 'pb-20' : ''">
        <DatabaseMigrationPanel v-if="activeTab === 'database'" />

        <template v-else>
          <PageErrorAlert :message="loadError" @retry="load" />

          <template v-if="loading">
            <Card v-for="i in 2" :key="i">
              <CardHeader><Skeleton class="h-5 w-32" /></CardHeader>
              <CardContent class="space-y-4">
                <Skeleton v-for="j in 3" :key="j" class="h-10 w-full" />
              </CardContent>
            </Card>
          </template>

          <template v-else>
            <!-- 任务调度 -->
            <template v-if="activeTab === 'schedule'">
              <Card class="gap-0 overflow-hidden py-0">
                <CardHeader class="border-b py-4">
                  <CardTitle class="text-[15px]">
                    同步调度
                  </CardTitle>
                  <CardDescription>控制定时同步的周期、单轮上限与日志保留策略</CardDescription>
                </CardHeader>
                <CardContent class="py-2">
                  <SettingRow title="同步周期" description="每隔多少分钟自动执行一次同步任务">
                    <Input v-model="app.cron" inputmode="numeric" class="text-right tabular-nums md:text-left" aria-label="同步周期" />
                    <span class="shrink-0 text-xs text-muted-foreground">分钟</span>
                  </SettingRow>
                  <SettingRow title="单次最多下载" description="每轮同步最多下载的作品数量，范围 1 至 40">
                    <Input v-model="app.batchCount" inputmode="numeric" class="text-right tabular-nums md:text-left" aria-label="单次最多下载" />
                    <span class="shrink-0 text-xs text-muted-foreground">个</span>
                  </SettingRow>
                  <SettingRow title="仅同步新作品" description="开启后跳过已存在的作品，不再检查远端更新与替换">
                    <Switch v-model="app.onlySyncNew" aria-label="仅同步新作品" />
                  </SettingRow>
                  <SettingRow title="调试日志" description="记录更详细的调度与下载日志，便于排查问题">
                    <Switch v-model="app.debugLogEnabled" aria-label="调试日志" />
                  </SettingRow>
                  <SettingRow title="日志保留天数" description="超过天数的历史日志文件会被自动清理">
                    <Input v-model="app.logKeepDay" inputmode="numeric" class="text-right tabular-nums md:text-left" aria-label="日志保留天数" />
                    <span class="shrink-0 text-xs text-muted-foreground">天</span>
                  </SettingRow>
                </CardContent>
              </Card>
            </template>

            <!-- 下载策略（内容类型 + 画质编码 + 去重刮削） -->
            <template v-else-if="activeTab === 'download'">
              <Card class="gap-0 overflow-hidden py-0">
                <CardHeader class="border-b py-4">
                  <CardTitle class="text-[15px]">
                    内容类型
                  </CardTitle>
                  <CardDescription>选择需要下载和保留的作品内容</CardDescription>
                </CardHeader>
                <CardContent class="py-2">
                  <SettingRow title="动态视频" description="下载图文中包含的动态视频片段">
                    <Switch v-model="app.downDynamicVideo" aria-label="动态视频" />
                  </SettingRow>
                  <SettingRow title="保留原视频" description="同时保留动态视频的原始文件，便于二次处理" :class="!app.downDynamicVideo ? 'opacity-50' : ''">
                    <Switch v-model="app.keepDynamicVideo" :disabled="!app.downDynamicVideo" aria-label="保留原视频" />
                  </SettingRow>
                  <SettingRow title="图文视频" description="下载图文作品中的图片与配乐，生成可播放的图文视频">
                    <Switch v-model="app.downImageVideo" aria-label="图文视频" />
                  </SettingRow>
                  <SettingRow title="保留音频" description="保存图文作品的原始音频文件" :class="!app.downImageVideo ? 'opacity-50' : ''">
                    <Switch v-model="app.downMp3" :disabled="!app.downImageVideo" aria-label="保留音频" />
                  </SettingRow>
                  <SettingRow title="保留图片" description="单独保存图文作品的原始图片" :class="!app.downImageVideo ? 'opacity-50' : ''">
                    <Switch v-model="app.downImage" :disabled="!app.downImageVideo" aria-label="保留图片" />
                  </SettingRow>
                </CardContent>
              </Card>
              <Card class="gap-0 overflow-hidden py-0">
                <CardHeader class="border-b py-4">
                  <CardTitle class="text-[15px]">
                    画质与编码
                  </CardTitle>
                  <CardDescription>影响下载速度与 Emby、Jellyfin 的兼容性</CardDescription>
                </CardHeader>
                <CardContent class="py-2">
                  <SettingRow title="视频画质" description="原画需要账号具备对应清晰度权限">
                    <SimpleSelect v-model="app.videoQuality" :options="qualityOptions" aria-label="视频画质" />
                  </SettingRow>
                  <SettingRow title="视频编码" description="优先下载所选编码，没有可用码流时会自动回退到另一种编码">
                    <SimpleSelect v-model="app.videoEncoder" :options="encoderOptions" aria-label="视频编码" />
                  </SettingRow>
                </CardContent>
              </Card>
              <Card class="gap-0 overflow-hidden py-0">
                <CardHeader class="border-b py-4">
                  <CardTitle class="text-[15px]">
                    去重与刮削
                  </CardTitle>
                  <CardDescription>同一作品来自多个来源时的处理策略</CardDescription>
                </CardHeader>
                <CardContent class="py-2">
                  <SettingRow title="去除重复作品" description="同一作品出现在多个来源时只保留一份文件">
                    <Switch v-model="app.autoDistinct" aria-label="去除重复作品" />
                  </SettingRow>
                  <SettingRow title="去重优先级" :description="`多个来源冲突时按顺序保留，当前顺序：${priorityPreview}`">
                    <Input v-model="app.priorityLevel" placeholder="留空使用默认优先级" aria-label="去重优先级" />
                  </SettingRow>
                  <SettingRow title="关闭刮削" description="不生成媒体库所需的刮削信息与海报">
                    <Switch v-model="app.closeNfo" aria-label="关闭刮削" />
                  </SettingRow>
                  <SettingRow title="检查文件存在" description="下载前检查目标路径是否已有同名文件，可减少重复下载">
                    <Switch v-model="app.skipFileExistenceCheck" aria-label="检查文件存在" />
                  </SettingRow>
                </CardContent>
              </Card>
            </template>

            <!-- 文件命名 -->
            <template v-else-if="activeTab === 'naming'">
              <Card class="gap-0 overflow-hidden py-0">
                <CardHeader class="border-b py-4">
                  <CardTitle class="text-[15px]">
                    文件命名规则
                  </CardTitle>
                  <CardDescription>调整后仅对之后同步的作品生效，点击下方占位符即可复制使用</CardDescription>
                </CardHeader>
                <CardContent class="py-2">
                  <SettingRow title="标题模板" description="由占位符拼接而成的命名模板，例如 {作者}_{标题}">
                    <Input v-model="app.followedTitleTemplate" placeholder="{作者}_{标题}" aria-label="标题模板" />
                  </SettingRow>
                  <div class="space-y-2 border-b py-3">
                    <div class="text-xs font-medium text-muted-foreground">
                      可用占位符（点击复制）
                    </div>
                    <div class="space-y-2">
                      <div v-for="grp in TEMPLATE_VARIABLE_GROUPS" :key="grp.group" class="flex flex-wrap items-center gap-1.5">
                        <span class="mr-1 text-[11px] text-muted-foreground">{{ grp.group }}</span>
                        <button
                          v-for="item in grp.items"
                          :key="item.token"
                          type="button"
                          class="inline-flex h-6 items-center gap-1 rounded-md border bg-muted/50 px-2 font-mono text-[11px] text-foreground transition-colors hover:border-primary/40 hover:bg-accent"
                          :title="item.label"
                          @click="copyTemplateToken(item.token)"
                        >
                          <CheckIcon v-if="copiedToken === item.token" class="size-3 text-emerald-600 dark:text-emerald-400" />
                          <span>{{ item.token }}</span>
                        </button>
                      </div>
                    </div>
                  </div>
                  <SettingRow title="占位符分隔符" description="不同占位符之间的连接字符">
                    <Input v-model="app.followedTitleSeparator" maxlength="10" placeholder="_" aria-label="占位符分隔符" />
                  </SettingRow>
                  <SettingRow title="博主作品使用作品标题" description="开启后关注博主作品直接使用作品标题命名，不再套用标题模板">
                    <Switch v-model="app.uperUseViedoTitle" aria-label="博主作品使用作品标题" />
                  </SettingRow>
                  <SettingRow title="博主作品统一存储" description="开启后同一博主的所有作品保存到同一个目录中">
                    <Switch v-model="app.uperSaveTogether" aria-label="博主作品统一存储" />
                  </SettingRow>

                  <Collapsible v-model:open="advancedNamingOpen" class="border-t pt-2">
                    <CollapsibleTrigger as-child>
                      <button type="button" class="flex w-full items-center justify-between py-2 text-xs font-medium text-muted-foreground transition-colors hover:text-foreground">
                        <span>高级：完整模板自定义</span>
                        <ChevronDownIcon class="size-4 transition-transform" :class="advancedNamingOpen ? 'rotate-180' : ''" />
                      </button>
                    </CollapsibleTrigger>
                    <CollapsibleContent class="pb-2">
                      <SettingRow title="完整模板预览" description="展示作品最终使用的基础命名模板，留空则与标题模板一致">
                        <Input v-model="app.fullFollowedTitleTemplate" placeholder="默认与标题模板一致" aria-label="完整模板预览" />
                      </SettingRow>
                    </CollapsibleContent>
                  </Collapsible>
                </CardContent>
              </Card>
            </template>

            <!-- 存储与通知 -->
            <template v-else>
              <Card class="gap-0 overflow-hidden py-0">
                <CardHeader class="border-b py-4">
                  <CardTitle class="text-[15px]">
                    存储方式
                  </CardTitle>
                  <CardDescription>作品文件最终保存的位置</CardDescription>
                </CardHeader>
                <CardContent class="space-y-3 py-4">
                  <div class="grid gap-1.5">
                    <Label>存储类型</Label>
                    <SimpleSelect v-model="storage.storageType" :options="storageOptions" aria-label="存储类型" />
                  </div>
                  <template v-if="storage.storageType !== '0'">
                    <div class="grid gap-3 sm:grid-cols-2">
                      <div class="grid gap-1.5">
                        <Label for="st-endpoint">服务地址</Label>
                        <Input id="st-endpoint" v-model="storage.endpoint" placeholder="http://openlist:5244/dav" />
                      </div>
                      <div class="grid gap-1.5">
                        <Label for="st-base">目标基础目录</Label>
                        <Input id="st-base" v-model="storage.basePath" placeholder="/yidongpan/collect" />
                      </div>
                      <div class="grid gap-1.5">
                        <Label for="st-user">用户名</Label>
                        <Input id="st-user" v-model="storage.userName" autocomplete="off" placeholder="服务访问账号" />
                      </div>
                      <div class="grid gap-1.5">
                        <Label for="st-pass">密码</Label>
                        <PasswordInput id="st-pass" v-model="storage.password" autocomplete="new-password" :placeholder="storage.hasPassword ? '已设置，留空表示不修改' : '服务访问密码'" />
                      </div>
                    </div>
                    <label class="flex items-center justify-between gap-3 rounded-lg border px-3 py-2.5 text-[13px]">
                      <span>允许不安全的 HTTPS 证书</span>
                      <Switch v-model="storage.allowInvalidCertificate" aria-label="允许不安全的 HTTPS 证书" />
                    </label>
                  </template>
                  <div class="grid gap-3 sm:grid-cols-2">
                    <div class="grid gap-1.5">
                      <Label for="st-minfree">最小剩余空间（GB）</Label>
                      <Input id="st-minfree" v-model="app.storageMinFreeSpaceGb" inputmode="numeric" />
                    </div>
                    <div class="grid gap-1.5">
                      <Label for="st-audio">音频导出目录</Label>
                      <Input id="st-audio" v-model="app.audioExportPath" placeholder="留空使用默认目录" />
                    </div>
                  </div>
                  <div>
                    <Button variant="outline" size="sm" :disabled="testingStorage" @click="testStorage">
                      <Loader2Icon v-if="testingStorage" class="animate-spin" />测试存储连接
                    </Button>
                  </div>
                </CardContent>
              </Card>

              <Card class="gap-0 overflow-hidden py-0">
                <CardHeader class="border-b py-4">
                  <div class="flex items-center justify-between gap-3">
                    <div>
                      <CardTitle class="flex items-center gap-2 text-[15px]">
                        <BellRingIcon class="size-4" />邮件通知
                      </CardTitle>
                      <CardDescription>同步失败、授权过期、开播提醒等通过邮件通知</CardDescription>
                    </div>
                    <Switch v-model="email.enabled" aria-label="邮件通知" />
                  </div>
                </CardHeader>
                <CardContent class="space-y-3 py-4" :class="!email.enabled ? 'opacity-60' : ''">
                  <div class="grid gap-3 sm:grid-cols-3">
                    <div class="grid gap-1.5 sm:col-span-2">
                      <Label for="em-host">邮件服务器</Label>
                      <Input id="em-host" v-model="email.host" :disabled="!email.enabled" placeholder="smtp.qq.com" />
                    </div>
                    <div class="grid gap-1.5">
                      <Label for="em-port">端口</Label>
                      <Input id="em-port" v-model="email.port" :disabled="!email.enabled" inputmode="numeric" />
                    </div>
                    <div class="grid gap-1.5 sm:col-span-1">
                      <Label>加密方式</Label>
                      <SimpleSelect v-model="email.securityMode" :disabled="!email.enabled" :options="securityOptions" aria-label="加密方式" />
                    </div>
                    <div class="grid gap-1.5">
                      <Label for="em-user">账号</Label>
                      <Input id="em-user" v-model="email.userName" :disabled="!email.enabled" autocomplete="off" placeholder="发件邮箱账号" />
                    </div>
                    <div class="grid gap-1.5">
                      <Label for="em-pass">密码或授权码</Label>
                      <PasswordInput id="em-pass" v-model="email.password" :disabled="!email.enabled" autocomplete="new-password" :placeholder="email.hasPassword ? '已设置，留空表示不修改' : '邮箱授权码'" />
                    </div>
                    <div class="grid gap-1.5">
                      <Label for="em-from">发件人地址</Label>
                      <Input id="em-from" v-model="email.fromAddress" :disabled="!email.enabled" placeholder="name@example.com" />
                    </div>
                    <div class="grid gap-1.5">
                      <Label for="em-name">发件人名称</Label>
                      <Input id="em-name" v-model="email.fromName" :disabled="!email.enabled" placeholder="抖小云" />
                    </div>
                  </div>
                  <div class="grid gap-1.5">
                    <Label for="em-to">收件人</Label>
                    <Textarea id="em-to" v-model="email.recipients" :disabled="!email.enabled" rows="2" placeholder="多个收件人用英文逗号分隔" />
                  </div>
                  <div>
                    <Button variant="outline" size="sm" :disabled="!email.enabled || testingEmail" @click="testEmail">
                      <Loader2Icon v-if="testingEmail" class="animate-spin" />发送测试邮件
                    </Button>
                  </div>
                </CardContent>
              </Card>
            </template>
          </template>
        </template>
      </div>
    </TwoColLayout>

    <!-- 底部悬浮保存栏 -->
    <div v-if="dirty" class="fixed bottom-4 left-1/2 z-50 flex w-[min(620px,calc(100vw-24px))] -translate-x-1/2 items-center gap-3 rounded-xl border bg-popover px-3.5 py-2.5 text-xs shadow-lg">
      <span class="size-1.5 shrink-0 rounded-full bg-amber-500" />
      <span class="min-w-0 flex-1 truncate">有未保存的修改</span>
      <div class="flex shrink-0 items-center gap-1.5">
        <Button variant="ghost" size="sm" :disabled="saving" @click="discard">
          放弃修改
        </Button>
        <Button size="sm" :disabled="saving" @click="save">
          <Loader2Icon v-if="saving" class="animate-spin" /><SaveIcon v-else />保存修改<span class="ml-1 hidden text-[10px] opacity-70 lg:inline">{{ saveShortcut }}</span>
        </Button>
      </div>
    </div>
  </BasicPage>
</template>
