<script setup lang="ts">
import { CheckCircle2Icon, CircleAlertIcon, Loader2Icon, QrCodeIcon, RefreshCwIcon } from '@lucide/vue'
import { computed, onBeforeUnmount, ref, watch } from 'vue'

import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import { Input } from '@/components/ui/input'
import { errorMessage } from '@/lib/api-client'
import { cookieApi } from '@/services/api/dysync'

import type { QrLoginResult } from './qr-login.types'

// 与后端 DouyinQrLoginStates 保持一致
type QrState = 'starting' | 'waiting' | 'scanned' | 'confirming' | 'success' | 'expired' | 'failed' | 'canceled'

// 与后端 DouyinQrLoginActionDto 保持一致
interface BrowserAction {
  type: 'down' | 'move' | 'up' | 'scroll' | 'text' | 'key'
  x?: number
  y?: number
  deltaY?: number
  text?: string
  key?: 'Enter' | 'Backspace' | 'Tab' | 'Escape'
}

const props = defineProps<{ open: boolean }>()
const emit = defineEmits<{
  (e: 'update:open', value: boolean): void
  (e: 'success', result: QrLoginResult): void
}>()

const POLL_INTERVAL = 1500
// 浏览器画面的刷新间隔：刚操作过时刷得快一些，方便看到点击、拖动的反馈
const SCREEN_INTERVAL_IDLE = 1200
const SCREEN_INTERVAL_ACTIVE = 150
const ACTIVE_WINDOW = 4000
const MOVE_THROTTLE = 40
const WHEEL_THROTTLE = 80

const FALLBACK_STATUS: Record<QrState, string> = {
  starting: '正在启动浏览器…',
  waiting: '请使用抖音 App 扫码登录',
  scanned: '已扫码，请在手机上确认',
  confirming: '已确认，正在获取登录凭证…',
  success: '登录成功',
  expired: '二维码已失效，请刷新后重试',
  failed: '扫码登录失败',
  canceled: '扫码已取消',
}

const sessionId = ref('')
const state = ref<QrState>('starting')
const statusMessage = ref('')
const qrImage = ref('')
const qrVersion = ref(0)
const screenImage = ref('')
const showScreen = ref(false)
const inputText = ref('')
const screenLoading = ref(false)
const screenImg = ref<HTMLImageElement | null>(null)

let pollTimer: ReturnType<typeof setTimeout> | undefined
let screenTimer: ReturnType<typeof setTimeout> | undefined
let screenFetching = false
let lastInteractAt = 0
let lastMoveAt = 0
let lastWheelAt = 0
let pressing = false
// 后端提示需要在页面上操作时自动切到浏览器画面，只切一次，之后尊重用户自己的选择
let autoSwitched = false
// 操作必须按顺序送达（按下、移动、松开），用一条 Promise 链串起来
let actionChain: Promise<unknown> = Promise.resolve()
// 每次重新获取二维码都换一个序号，旧会话还没返回的请求回来后直接丢弃
let runSeq = 0

const isFinal = computed(() => ['success', 'expired', 'failed', 'canceled'].includes(state.value))
const isScanning = computed(() => state.value === 'waiting' || state.value === 'scanned')
// 二维码图片没取到时，直接展示浏览器画面让用户扫
const screenVisible = computed(() => isScanning.value && (showScreen.value || !qrImage.value))
const displayStatus = computed(() => statusMessage.value || FALLBACK_STATUS[state.value])
const statusClass = computed(() => {
  if (state.value === 'scanned' || state.value === 'confirming' || state.value === 'success')
    return 'text-emerald-600 dark:text-emerald-400'
  if (state.value === 'expired')
    return 'text-amber-600 dark:text-amber-400'
  if (state.value === 'failed' || state.value === 'canceled')
    return 'text-destructive'
  return 'text-foreground'
})

function clearTimers() {
  if (pollTimer) {
    clearTimeout(pollTimer)
    pollTimer = undefined
  }
  if (screenTimer) {
    clearTimeout(screenTimer)
    screenTimer = undefined
  }
}

function cancelSession() {
  const id = sessionId.value
  sessionId.value = ''
  if (id)
    cookieApi.qrCancel(id).catch(() => {})
}

function stop() {
  runSeq++
  clearTimers()
  cancelSession()
  screenLoading.value = false
}

function start() {
  stop()
  const seq = runSeq
  state.value = 'starting'
  statusMessage.value = FALLBACK_STATUS.starting
  qrImage.value = ''
  qrVersion.value = 0
  screenImage.value = ''
  showScreen.value = false
  inputText.value = ''
  screenLoading.value = false
  screenFetching = false
  autoSwitched = false
  pressing = false
  lastInteractAt = 0
  actionChain = Promise.resolve()

  cookieApi.qrStart()
    .then((res) => {
      if (seq !== runSeq) {
        // 等待期间弹窗已关闭或已重新获取，这个会话不要了
        if (res?.id)
          cookieApi.qrCancel(res.id).catch(() => {})
        return
      }
      sessionId.value = res?.id || ''
      if (!sessionId.value) {
        state.value = 'failed'
        statusMessage.value = '启动扫码会话失败，请稍后重试'
        return
      }
      applyStatus(res)
      schedulePoll(seq)
    })
    .catch((err) => {
      if (seq !== runSeq)
        return
      state.value = 'failed'
      statusMessage.value = errorMessage(err, '无法开始扫码，请稍后重试')
    })
}

function schedulePoll(seq: number) {
  if (pollTimer)
    clearTimeout(pollTimer)
  pollTimer = setTimeout(poll, POLL_INTERVAL, seq)
}

function applyStatus(data: any) {
  state.value = data?.state || state.value
  statusMessage.value = data?.message || ''
  if (data?.qrImage)
    qrImage.value = data.qrImage
  qrVersion.value = data?.qrVersion || 0
  if (data?.showBrowser && !autoSwitched) {
    autoSwitched = true
    showScreen.value = true
  }
}

function poll(seq: number) {
  if (seq !== runSeq || !sessionId.value)
    return

  cookieApi.qrStatus(sessionId.value, qrVersion.value)
    .then((data) => {
      if (seq !== runSeq)
        return
      applyStatus(data)

      if (data?.state === 'success') {
        const result: QrLoginResult = {
          cookie: data.cookie,
          secUserId: data.secUserId || undefined,
          nickname: data.nickname || undefined,
        }
        // 结果已拿到，通知后端丢弃会话里的 Cookie
        stop()
        emit('success', result)
        emit('update:open', false)
        return
      }

      if (isFinal.value)
        return
      schedulePoll(seq)
    })
    .catch((err) => {
      if (seq !== runSeq)
        return
      state.value = 'failed'
      statusMessage.value = errorMessage(err, '扫码状态查询失败，请重试')
    })
}

// 浏览器画面：显示期间循环刷新，上一张回来后再请求下一张
function loadScreen(seq: number) {
  if (seq !== runSeq || !sessionId.value || !screenVisible.value || screenFetching)
    return

  screenFetching = true
  screenLoading.value = true
  cookieApi.qrScreenshot(sessionId.value)
    .then((res) => {
      if (seq === runSeq && res?.image)
        screenImage.value = res.image
    })
    .catch(() => {})
    .then(() => {
      screenFetching = false
      screenLoading.value = false
      if (seq !== runSeq || !screenVisible.value)
        return
      const delay = Date.now() - lastInteractAt < ACTIVE_WINDOW ? SCREEN_INTERVAL_ACTIVE : SCREEN_INTERVAL_IDLE
      if (screenTimer)
        clearTimeout(screenTimer)
      screenTimer = setTimeout(loadScreen, delay, seq)
    })
}

function sendAction(action: BrowserAction) {
  const id = sessionId.value
  if (!id)
    return
  lastInteractAt = Date.now()
  actionChain = actionChain.then(() =>
    cookieApi.qrAction(id, action as Record<string, any>).catch(() => {}),
  )
}

// 把鼠标在图片上的位置换算成页面坐标（截图像素与页面坐标一致）
function toPagePoint(e: MouseEvent) {
  const img = screenImg.value
  if (!img || !img.naturalWidth)
    return null
  const rect = img.getBoundingClientRect()
  if (!rect.width || !rect.height)
    return null
  return {
    x: Math.round(((e.clientX - rect.left) / rect.width) * img.naturalWidth),
    y: Math.round(((e.clientY - rect.top) / rect.height) * img.naturalHeight),
  }
}

function onPointerDown(e: PointerEvent) {
  if (e.button !== 0)
    return
  const point = toPagePoint(e)
  if (!point)
    return
  pressing = true
  ;(e.currentTarget as HTMLElement).setPointerCapture(e.pointerId)
  sendAction({ type: 'down', ...point })
}

function onPointerMove(e: PointerEvent) {
  if (!pressing || Date.now() - lastMoveAt < MOVE_THROTTLE)
    return
  const point = toPagePoint(e)
  if (!point)
    return
  lastMoveAt = Date.now()
  sendAction({ type: 'move', ...point })
}

function onPointerUp(e: PointerEvent) {
  if (!pressing)
    return
  pressing = false
  const point = toPagePoint(e)
  if (point)
    sendAction({ type: 'up', ...point })
}

function onWheel(e: WheelEvent) {
  if (Date.now() - lastWheelAt < WHEEL_THROTTLE)
    return
  const point = toPagePoint(e)
  if (!point)
    return
  lastWheelAt = Date.now()
  sendAction({ type: 'scroll', ...point, deltaY: e.deltaY })
}

function sendText() {
  if (!inputText.value)
    return
  sendAction({ type: 'text', text: inputText.value })
  inputText.value = ''
}

function sendKey(key: 'Enter' | 'Backspace') {
  sendAction({ type: 'key', key })
}

function toggleScreen() {
  showScreen.value = !showScreen.value
}

function close() {
  emit('update:open', false)
}

watch(screenVisible, (visible) => {
  if (visible) {
    loadScreen(runSeq)
  }
  else if (screenTimer) {
    clearTimeout(screenTimer)
    screenTimer = undefined
  }
})

watch(
  () => props.open,
  (open) => {
    if (open)
      start()
    else
      stop()
  },
  { immediate: true },
)

onBeforeUnmount(stop)
</script>

<template>
  <Dialog :open="props.open" @update:open="(value) => { if (!value) close() }">
    <DialogContent
      :class="screenVisible ? 'flex max-h-[92vh] flex-col gap-0 overflow-hidden p-0 sm:max-w-[960px]' : 'flex max-h-[92vh] flex-col gap-0 overflow-hidden p-0 sm:max-w-md'"
      @interact-outside.prevent
    >
      <DialogHeader class="shrink-0 border-b px-5 py-4">
        <DialogTitle class="flex items-center gap-2 pr-8 text-base">
          <QrCodeIcon class="size-4 shrink-0" />
          抖音扫码登录
        </DialogTitle>
        <DialogDescription>
          打开抖音 App 扫一扫，确认后自动获取 Cookie
        </DialogDescription>
      </DialogHeader>

      <div class="min-h-0 flex-1 overflow-y-auto px-5 py-5">
        <!-- 失败状态 -->
        <div v-if="state === 'failed' || state === 'canceled'" class="flex flex-col items-center gap-3 py-2 text-center">
          <div class="flex w-full items-start gap-2 rounded-md border border-destructive/30 border-l-[3px] bg-card px-3 py-2.5 text-left text-xs break-words text-destructive">
            <CircleAlertIcon class="mt-0.5 size-4 shrink-0" />
            <span class="min-w-0 flex-1">{{ displayStatus }}</span>
          </div>
          <p class="text-xs leading-relaxed text-muted-foreground">
            也可以关闭此窗口，在新增授权里手动粘贴 Cookie。
          </p>
          <Button size="sm" @click="start">
            <RefreshCwIcon />重新获取二维码
          </Button>
        </div>

        <template v-else>
          <!-- 浏览器画面 -->
          <div v-if="screenVisible" class="flex min-w-0 flex-col gap-3">
            <div class="flex min-h-56 w-full items-center justify-center overflow-hidden rounded-xl border bg-white p-1.5">
              <img
                v-if="screenImage"
                ref="screenImg"
                :src="screenImage"
                alt="扫码浏览器画面"
                class="block max-h-[56vh] w-auto max-w-full cursor-pointer touch-none select-none"
                draggable="false"
                @pointerdown.prevent="onPointerDown"
                @pointermove="onPointerMove"
                @pointerup="onPointerUp"
                @pointercancel="onPointerUp"
                @wheel.prevent="onWheel"
                @contextmenu.prevent
              >
              <div v-else class="flex flex-col items-center gap-2 py-10 text-xs text-muted-foreground">
                <Loader2Icon class="size-5 animate-spin" />
                正在获取浏览器画面…
              </div>
            </div>

            <div class="flex min-w-0 flex-wrap items-center gap-1.5">
              <Input
                v-model="inputText"
                class="h-9 w-full sm:w-auto sm:min-w-40 sm:flex-1"
                placeholder="先点画面里的输入框，再在这里输入（如短信验证码）"
                :disabled="!screenImage"
                aria-label="输入要发送到浏览器画面的文字"
                @keydown.enter.prevent="sendText"
              />
              <Button size="sm" class="h-9" :disabled="!inputText || !screenImage" @click="sendText">
                发送
              </Button>
              <Button variant="outline" size="sm" class="h-9" :disabled="!screenImage" @click="sendKey('Backspace')">
                退格
              </Button>
              <Button variant="outline" size="sm" class="h-9" :disabled="!screenImage" @click="sendKey('Enter')">
                回车
              </Button>
            </div>

            <p class="text-xs leading-relaxed text-muted-foreground">
              这是服务器上浏览器的实时画面，可以直接点击、拖动、滚动完成抖音的身份验证。画面有延迟，操作后请稍等片刻。
            </p>
            <div class="flex justify-center">
              <Button variant="ghost" size="sm" class="text-muted-foreground" @click="toggleScreen">
                返回二维码
              </Button>
            </div>
          </div>

          <!-- 二维码 -->
          <div v-else class="flex flex-col items-center gap-3">
            <div class="relative flex size-60 items-center justify-center overflow-hidden rounded-xl border bg-white p-2.5">
              <img
                v-if="qrImage"
                :src="qrImage"
                alt="抖音登录二维码"
                class="size-full [image-rendering:pixelated] transition-opacity"
                :class="state !== 'waiting' ? 'opacity-15' : ''"
                draggable="false"
              >
              <Loader2Icon v-else class="size-7 animate-spin text-zinc-400" />

              <div
                v-if="state === 'scanned' || state === 'confirming'"
                class="absolute inset-0 flex flex-col items-center justify-center gap-1.5 bg-white/60 text-emerald-600"
              >
                <CheckCircle2Icon class="size-12" />
                <span class="text-xs font-medium text-emerald-700">已扫码</span>
              </div>
              <div v-else-if="state === 'expired'" class="absolute inset-0 flex flex-col items-center justify-center gap-2 bg-white/70">
                <Button size="sm" @click="start">
                  <RefreshCwIcon />刷新二维码
                </Button>
              </div>
            </div>

            <p class="text-sm font-semibold" :class="statusClass">
              {{ displayStatus }}
            </p>

            <template v-if="isScanning">
              <p class="text-xs leading-relaxed text-muted-foreground">
                打开抖音 App，点击左上角「扫一扫」。手机和本服务不在同一网络时，抖音可能要求额外的身份验证。
              </p>
              <Button v-if="qrImage" variant="ghost" size="sm" class="h-auto py-1 text-xs text-muted-foreground" @click="toggleScreen">
                需要验证或没反应？打开浏览器画面操作
              </Button>
            </template>
          </div>
        </template>
      </div>

      <DialogFooter class="shrink-0 border-t px-5 py-3">
        <Button variant="outline" size="sm" @click="close">
          关闭
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
