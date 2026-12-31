<script setup lang="ts">
import { BellRingIcon, ClockIcon, CloudIcon, DownloadIcon, Loader2Icon, PencilIcon, RotateCcwIcon, SaveIcon, SettingsIcon, SlidersHorizontalIcon } from '@lucide/vue'
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue'
import { useRoute, useRouter } from 'vue-router'
import { toast } from 'vue-sonner'

import SimpleSelect from '@/components/dysync/simple-select.vue'
import { BasicPage, TwoColLayout } from '@/components/global-layout'
import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { Skeleton } from '@/components/ui/skeleton'
import { Switch } from '@/components/ui/switch'
import { Textarea } from '@/components/ui/textarea'
import { errorMessage } from '@/lib/api-client'
import { configApi, videoApi } from '@/services/api/dysync'

import SettingRow from './components/setting-row.vue'

defineOptions({ name: 'SettingsPage' })

const route = useRoute()
const router = useRouter()

const TABS = [
  { key: 'schedule', label: '任务调度', icon: ClockIcon },
  { key: 'download', label: '视频下载', icon: DownloadIcon },
  { key: 'prefs', label: '下载偏好', icon: SlidersHorizontalIcon },
  { key: 'naming', label: '文件命名', icon: PencilIcon },
  { key: 'storage', label: '存储与通知', icon: CloudIcon },
] as const

const activeTab = ref<string>('schedule')
const loading = ref(true)
const loadError = ref('')
const saving = ref(false)
const runningJob = ref(false)
const rebuilding = ref(false)
const testingStorage = ref(false)
const testingEmail = ref(false)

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
  if (!dirty.value)
    return false
  return key === 'storage' ? storageDirty.value : true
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

async function runSyncNow() {
  if (runningJob.value)
    return
  runningJob.value = true
  try {
    await configApi.runJobNow()
    toast.success('已触发一次同步任务')
  }
  catch (err) {
    toast.error(errorMessage(err, '触发同步失败'))
  }
  finally {
    runningJob.value = false
  }
}
async function rebuildStats() {
  if (rebuilding.value)
    return
  rebuilding.value = true
  try {
    await videoApi.rebuildStatistics()
    toast.success('已提交重建统计任务')
  }
  catch (err) {
    toast.error(errorMessage(err, '重建统计失败'))
  }
  finally {
    rebuilding.value = false
  }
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
  const tab = String(route.query.tab || 'schedule')
  activeTab.value = TABS.some(t => t.key === tab) ? tab : 'schedule'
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
        <div class="space-y-1">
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

      <div class="min-w-0 space-y-4">
        <div v-if="loadError" class="flex flex-wrap items-center gap-3 rounded-lg border border-destructive/40 bg-destructive/5 px-4 py-3 text-sm text-destructive">
          <span class="flex-1">{{ loadError }}</span>
          <Button size="sm" variant="outline" @click="load">
            重试
          </Button>
        </div>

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
            <Card>
              <CardHeader class="border-b pb-4">
                <CardTitle class="text-[15px]">
                  同步调度
                </CardTitle>
                <CardDescription>控制定时同步的周期与每轮下载上限</CardDescription>
              </CardHeader>
              <CardContent class="pt-1">
                <SettingRow title="同步周期" description="每隔多少分钟自动执行一次同步任务。">
                  <Input v-model="app.cron" inputmode="numeric" class="text-right tabular-nums md:text-left" aria-label="同步周期" />
                  <span class="shrink-0 text-xs text-muted-foreground">分钟</span>
                </SettingRow>
                <SettingRow title="单次最多下载" description="每轮同步最多下载的作品数量，范围 1 至 40。">
                  <Input v-model="app.batchCount" inputmode="numeric" class="text-right tabular-nums md:text-left" aria-label="单次最多下载" />
                  <span class="shrink-0 text-xs text-muted-foreground">个</span>
                </SettingRow>
                <SettingRow title="仅同步新作品" description="开启后跳过已存在的作品，不再检查远端更新与替换。">
                  <Switch v-model="app.onlySyncNew" aria-label="仅同步新作品" />
                </SettingRow>
                <SettingRow title="调试日志" description="记录更详细的调度与下载日志，便于排查问题。">
                  <Switch v-model="app.debugLogEnabled" aria-label="调试日志" />
                </SettingRow>
                <SettingRow title="日志保留天数" description="超过天数的历史日志文件会被自动清理。">
                  <Input v-model="app.logKeepDay" inputmode="numeric" class="text-right tabular-nums md:text-left" aria-label="日志保留天数" />
                  <span class="shrink-0 text-xs text-muted-foreground">天</span>
                </SettingRow>
              </CardContent>
            </Card>
            <Card>
              <CardHeader class="border-b pb-4">
                <CardTitle class="text-[15px]">
                  手动维护
                </CardTitle>
                <CardDescription>立即触发任务或重建视频统计</CardDescription>
              </CardHeader>
              <CardContent class="pt-1">
                <SettingRow title="立即执行同步" description="不等下一个调度周期，马上触发一轮同步任务。">
                  <Button variant="outline" size="sm" :disabled="runningJob" @click="runSyncNow">
                    <Loader2Icon v-if="runningJob" class="animate-spin" /><RotateCcwIcon v-else />立即同步
                  </Button>
                </SettingRow>
                <SettingRow title="重建视频统计" description="当看板数据与实际记录不一致时，重新扫描全部作品并生成统计。">
                  <Button variant="outline" size="sm" :disabled="rebuilding" @click="rebuildStats">
                    <Loader2Icon v-if="rebuilding" class="animate-spin" /><SettingsIcon v-else />重建统计
                  </Button>
                </SettingRow>
              </CardContent>
            </Card>
          </template>

          <!-- 视频下载 -->
          <template v-else-if="activeTab === 'download'">
            <Card>
              <CardHeader class="border-b pb-4">
                <CardTitle class="text-[15px]">
                  内容类型
                </CardTitle>
                <CardDescription>选择需要下载和保留的作品内容</CardDescription>
              </CardHeader>
              <CardContent class="pt-1">
                <SettingRow title="动态视频" description="下载图文中包含的动态视频片段。">
                  <Switch v-model="app.downDynamicVideo" aria-label="动态视频" />
                </SettingRow>
                <SettingRow title="保留原视频" description="同时保留动态视频的原始文件，便于二次处理。" :class="!app.downDynamicVideo ? 'opacity-50' : ''">
                  <Switch v-model="app.keepDynamicVideo" :disabled="!app.downDynamicVideo" aria-label="保留原视频" />
                </SettingRow>
                <SettingRow title="图文视频" description="下载图文作品中的图片与配乐，生成可播放的图文视频。">
                  <Switch v-model="app.downImageVideo" aria-label="图文视频" />
                </SettingRow>
                <SettingRow title="保留音频" description="保存图文作品的原始音频文件。" :class="!app.downImageVideo ? 'opacity-50' : ''">
                  <Switch v-model="app.downMp3" :disabled="!app.downImageVideo" aria-label="保留音频" />
                </SettingRow>
                <SettingRow title="保留图片" description="单独保存图文作品的原始图片。" :class="!app.downImageVideo ? 'opacity-50' : ''">
                  <Switch v-model="app.downImage" :disabled="!app.downImageVideo" aria-label="保留图片" />
                </SettingRow>
              </CardContent>
            </Card>
            <Card>
              <CardHeader class="border-b pb-4">
                <CardTitle class="text-[15px]">
                  画质与编码
                </CardTitle>
                <CardDescription>影响下载速度与 Emby、Jellyfin 的兼容性</CardDescription>
              </CardHeader>
              <CardContent class="pt-1">
                <SettingRow title="视频画质" description="原画需要账号具备对应清晰度权限。">
                  <SimpleSelect v-model="app.videoQuality" :options="qualityOptions" aria-label="视频画质" />
                </SettingRow>
                <SettingRow title="视频编码" description="优先下载所选编码，没有可用码流时会自动回退到另一种编码。">
                  <SimpleSelect v-model="app.videoEncoder" :options="encoderOptions" aria-label="视频编码" />
                </SettingRow>
              </CardContent>
            </Card>
          </template>

          <!-- 下载偏好 -->
          <template v-else-if="activeTab === 'prefs'">
            <Card>
              <CardHeader class="border-b pb-4">
                <CardTitle class="text-[15px]">
                  去重与刮削
                </CardTitle>
                <CardDescription>同一作品来自多个来源时的处理策略</CardDescription>
              </CardHeader>
              <CardContent class="pt-1">
                <SettingRow title="去除重复作品" description="同一作品出现在多个来源时只保留一份文件。">
                  <Switch v-model="app.autoDistinct" aria-label="去除重复作品" />
                </SettingRow>
                <SettingRow title="去重优先级" :description="`多个来源冲突时按顺序保留，当前顺序：${priorityPreview}`">
                  <Input v-model="app.priorityLevel" placeholder="留空使用默认优先级" aria-label="去重优先级" />
                </SettingRow>
                <SettingRow title="关闭刮削" description="不生成媒体库所需的刮削信息与海报。">
                  <Switch v-model="app.closeNfo" aria-label="关闭刮削" />
                </SettingRow>
                <SettingRow title="检查文件存在" description="下载前检查目标路径是否已有同名文件，可减少重复下载。">
                  <Switch v-model="app.skipFileExistenceCheck" aria-label="检查文件存在" />
                </SettingRow>
              </CardContent>
            </Card>
          </template>

          <!-- 文件命名 -->
          <template v-else-if="activeTab === 'naming'">
            <Card>
              <CardHeader class="border-b pb-4">
                <CardTitle class="text-[15px]">
                  文件命名规则
                </CardTitle>
                <CardDescription>调整后仅对之后同步的作品生效，可用占位符：{作者}、{标题}、{发布日期} 等</CardDescription>
              </CardHeader>
              <CardContent class="pt-1">
                <SettingRow title="标题模板" description="由占位符拼接而成的命名模板，例如 {作者}_{标题}。">
                  <Input v-model="app.followedTitleTemplate" placeholder="{作者}_{标题}" aria-label="标题模板" />
                </SettingRow>
                <SettingRow title="占位符分隔符" description="不同占位符之间的连接字符。">
                  <Input v-model="app.followedTitleSeparator" maxlength="10" placeholder="_" aria-label="占位符分隔符" />
                </SettingRow>
                <SettingRow title="完整模板预览" description="展示作品最终使用的基础命名模板，留空则与标题模板一致。">
                  <Input v-model="app.fullFollowedTitleTemplate" placeholder="默认与标题模板一致" aria-label="完整模板预览" />
                </SettingRow>
                <SettingRow title="博主作品使用作品标题" description="开启后关注博主作品直接使用作品标题命名，不再套用标题模板。">
                  <Switch v-model="app.uperUseViedoTitle" aria-label="博主作品使用作品标题" />
                </SettingRow>
                <SettingRow title="博主作品统一存储" description="开启后同一博主的所有作品保存到同一个目录中。">
                  <Switch v-model="app.uperSaveTogether" aria-label="博主作品统一存储" />
                </SettingRow>
              </CardContent>
            </Card>
          </template>

          <!-- 存储与通知 -->
          <template v-else>
            <Card>
              <CardHeader class="border-b pb-4">
                <CardTitle class="text-[15px]">
                  存储方式
                </CardTitle>
                <CardDescription>作品文件最终保存的位置</CardDescription>
              </CardHeader>
              <CardContent class="space-y-3 pt-4">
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
                      <Input id="st-pass" v-model="storage.password" type="password" autocomplete="new-password" :placeholder="storage.hasPassword ? '已设置，留空表示不修改' : '服务访问密码'" />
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

            <Card>
              <CardHeader class="border-b pb-4">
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
              <CardContent class="space-y-3 pt-4" :class="!email.enabled ? 'pointer-events-none opacity-50' : ''">
                <div class="grid gap-3 sm:grid-cols-3">
                  <div class="grid gap-1.5 sm:col-span-2">
                    <Label for="em-host">邮件服务器</Label>
                    <Input id="em-host" v-model="email.host" placeholder="smtp.qq.com" />
                  </div>
                  <div class="grid gap-1.5">
                    <Label for="em-port">端口</Label>
                    <Input id="em-port" v-model="email.port" inputmode="numeric" />
                  </div>
                  <div class="grid gap-1.5 sm:col-span-1">
                    <Label>加密方式</Label>
                    <SimpleSelect v-model="email.securityMode" :options="securityOptions" aria-label="加密方式" />
                  </div>
                  <div class="grid gap-1.5">
                    <Label for="em-user">账号</Label>
                    <Input id="em-user" v-model="email.userName" autocomplete="off" placeholder="发件邮箱账号" />
                  </div>
                  <div class="grid gap-1.5">
                    <Label for="em-pass">密码或授权码</Label>
                    <Input id="em-pass" v-model="email.password" type="password" autocomplete="new-password" :placeholder="email.hasPassword ? '已设置，留空表示不修改' : '邮箱授权码'" />
                  </div>
                  <div class="grid gap-1.5">
                    <Label for="em-from">发件人地址</Label>
                    <Input id="em-from" v-model="email.fromAddress" placeholder="name@example.com" />
                  </div>
                  <div class="grid gap-1.5">
                    <Label for="em-name">发件人名称</Label>
                    <Input id="em-name" v-model="email.fromName" placeholder="抖小云" />
                  </div>
                </div>
                <div class="grid gap-1.5">
                  <Label for="em-to">收件人</Label>
                  <Textarea id="em-to" v-model="email.recipients" rows="2" placeholder="多个收件人用英文逗号分隔" />
                </div>
                <div>
                  <Button variant="outline" size="sm" :disabled="testingEmail" @click="testEmail">
                    <Loader2Icon v-if="testingEmail" class="animate-spin" />发送测试邮件
                  </Button>
                </div>
              </CardContent>
            </Card>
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
          <Loader2Icon v-if="saving" class="animate-spin" /><SaveIcon v-else />保存修改<span class="ml-1 hidden text-[10px] opacity-70 lg:inline">Ctrl S</span>
        </Button>
      </div>
    </div>
  </BasicPage>
</template>
