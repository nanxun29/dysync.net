<script setup lang="ts">
import { EyeIcon, EyeOffIcon, Loader2Icon, LockKeyholeIcon, PlayIcon, UserIcon } from '@lucide/vue'
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { toast } from 'vue-sonner'

import { Button } from '@/components/ui/button'
import { Card, CardContent, CardDescription, CardHeader, CardTitle } from '@/components/ui/card'
import { Input } from '@/components/ui/input'
import { Label } from '@/components/ui/label'
import { useAuth } from '@/composables/use-auth'

const { t } = useI18n()
const { login, loading } = useAuth()

const username = ref('')
const password = ref('')
const showPassword = ref(false)
const errorText = ref('')

async function onSubmit() {
  if (loading.value)
    return
  errorText.value = ''
  if (!username.value.trim() || !password.value) {
    errorText.value = '请输入用户名和密码'
    return
  }
  try {
    await login(username.value, password.value)
    toast.success('登录成功')
  }
  catch (err) {
    errorText.value = err instanceof Error ? err.message : '登录失败，请检查用户名或密码'
  }
}
</script>

<template>
  <div class="grid min-h-screen w-full lg:grid-cols-2">
    <section class="relative hidden flex-col justify-between overflow-hidden bg-zinc-950 p-10 text-zinc-50 lg:flex">
      <div class="pointer-events-none absolute inset-0 bg-[linear-gradient(to_right,rgba(255,255,255,0.06)_1px,transparent_1px),linear-gradient(to_bottom,rgba(255,255,255,0.06)_1px,transparent_1px)] bg-[size:44px_44px] [mask-image:radial-gradient(70%_60%_at_40%_35%,#000_20%,transparent_100%)]" />
      <div class="relative flex items-center gap-2.5 text-[15px] font-semibold">
        <span class="flex size-9 items-center justify-center rounded-[9px] bg-zinc-50 text-zinc-900">
          <PlayIcon class="size-4 fill-current" />
        </span>
        抖小云 · dysync.net
      </div>
      <div class="relative max-w-lg space-y-4">
        <h1 class="text-3xl font-bold leading-snug tracking-tight">
          把喜欢的抖音内容，<span class="text-blue-300">安静地</span>收进你的媒体库。
        </h1>
        <p class="text-sm leading-relaxed text-zinc-400">
          自动同步收藏、喜欢与关注博主的作品，原画下载并生成 Emby 与 Jellyfin 可识别的刮削信息。
        </p>
        <ul class="space-y-3 pt-2 text-sm text-zinc-200">
          <li class="flex items-start gap-2.5">
            <span class="mt-0.5 size-1.5 shrink-0 rounded-full bg-blue-300" />定时同步收藏夹、我喜欢与关注博主，多账号隔离
          </li>
          <li class="flex items-start gap-2.5">
            <span class="mt-0.5 size-1.5 shrink-0 rounded-full bg-blue-300" />下载画质、编码与命名规则均可配置，支持去重与替换
          </li>
          <li class="flex items-start gap-2.5">
            <span class="mt-0.5 size-1.5 shrink-0 rounded-full bg-blue-300" />通过 OpenList 直传 NAS 与网盘，也可保存到本地目录
          </li>
          <li class="flex items-start gap-2.5">
            <span class="mt-0.5 size-1.5 shrink-0 rounded-full bg-blue-300" />关注博主开播邮件提醒，任务异常与授权过期及时通知
          </li>
        </ul>
      </div>
      <div class="relative flex items-center justify-between text-xs text-zinc-500">
        <span>© 2026 dysync.net</span>
        <span>抖小云 · 抖音同步工具</span>
      </div>
    </section>

    <section class="flex items-center justify-center bg-background p-6 sm:p-10">
      <main class="w-full max-w-sm space-y-6">
        <div class="flex items-center gap-2 text-sm font-semibold lg:hidden">
          <span class="flex size-8 items-center justify-center rounded-lg bg-primary text-primary-foreground">
            <PlayIcon class="size-3.5 fill-current" />
          </span>
          抖小云 · dysync.net
        </div>

        <Card class="border-0 shadow-none sm:border sm:shadow-xs">
          <CardHeader class="space-y-1.5">
            <CardTitle class="text-2xl font-bold tracking-tight">
              欢迎回来
            </CardTitle>
            <CardDescription>使用管理员账号登录抖小云管理后台</CardDescription>
          </CardHeader>
          <CardContent>
            <form class="grid gap-4" @submit.prevent="onSubmit">
              <div class="grid gap-2">
                <Label for="username">用户名</Label>
                <div class="relative">
                  <UserIcon class="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
                  <Input id="username" v-model="username" autocomplete="username" placeholder="请输入用户名" class="pl-9" />
                </div>
              </div>
              <div class="grid gap-2">
                <Label for="password">密码</Label>
                <div class="relative">
                  <LockKeyholeIcon class="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
                  <Input
                    id="password"
                    v-model="password"
                    :type="showPassword ? 'text' : 'password'"
                    autocomplete="current-password"
                    placeholder="请输入密码"
                    class="px-9"
                  />
                  <button
                    type="button"
                    class="absolute right-3 top-1/2 -translate-y-1/2 text-muted-foreground transition-colors hover:text-foreground"
                    :aria-label="showPassword ? '隐藏密码' : '显示密码'"
                    @click="showPassword = !showPassword"
                  >
                    <EyeOffIcon v-if="showPassword" class="size-4" />
                    <EyeIcon v-else class="size-4" />
                  </button>
                </div>
              </div>

              <p v-if="errorText" class="text-sm text-destructive" role="alert">
                {{ errorText }}
              </p>

              <Button type="submit" class="mt-1 h-9 w-full" :disabled="loading">
                <Loader2Icon v-if="loading" class="size-4 animate-spin" />
                {{ loading ? '登录中…' : t('login') }}
              </Button>
            </form>
          </CardContent>
        </Card>

        <div class="rounded-lg border bg-muted/50 px-3.5 py-2.5 text-xs leading-relaxed text-muted-foreground">
          首次部署？默认账号 <code class="rounded border bg-background px-1 py-0.5 text-foreground">douyin</code>，
          密码 <code class="rounded border bg-background px-1 py-0.5 text-foreground">douyin2026</code>，登录后请尽快修改。
        </div>
      </main>
    </section>
  </div>
</template>
