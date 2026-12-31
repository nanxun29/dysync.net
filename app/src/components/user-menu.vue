<script setup lang="ts">
import { Loader2Icon, LogOutIcon, SettingsIcon, ShieldCheckIcon } from '@lucide/vue'
import { computed, ref } from 'vue'
import { useRouter } from 'vue-router'

import type { User } from '@/components/app-sidebar/types'

import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { Button } from '@/components/ui/button'
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog'
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuGroup,
  DropdownMenuItem,
  DropdownMenuLabel,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu'
import { useAuth } from '@/composables/use-auth'
import { cn } from '@/lib/utils'
import { useAuthStore } from '@/stores/auth'

const {
  user,
  side = 'bottom',
  align = 'end',
  contentClass,
} = defineProps<{
  user: User
  side?: 'top' | 'right' | 'bottom' | 'left'
  align?: 'start' | 'center' | 'end'
  contentClass?: string
}>()

const { logout } = useAuth()
const authStore = useAuthStore()
const router = useRouter()

const logoutDialogOpen = ref(false)
const loggingOut = ref(false)

const displayName = computed(() => authStore.userName || user.name)
const userInitials = computed(() => {
  const name = displayName.value.trim()
  return name ? name.slice(0, 1).toUpperCase() : '云'
})

async function confirmLogout() {
  if (loggingOut.value)
    return
  loggingOut.value = true
  try {
    await logout()
    logoutDialogOpen.value = false
  }
  finally {
    loggingOut.value = false
  }
}
</script>

<template>
  <DropdownMenu>
    <DropdownMenuTrigger as-child>
      <slot name="trigger">
        <Button
          variant="outline"
          size="icon-sm"
          class="p-0.5"
          :aria-label="displayName"
        >
          <Avatar class="size-full rounded-[4px]">
            <AvatarImage :src="user.avatar" :alt="displayName" />
            <AvatarFallback class="rounded-[4px] text-xs">
              {{ userInitials }}
            </AvatarFallback>
          </Avatar>
        </Button>
      </slot>
    </DropdownMenuTrigger>
    <DropdownMenuContent
      :class="cn('min-w-52 rounded-lg', contentClass)"
      :side="side"
      :align="align"
      :side-offset="4"
    >
      <DropdownMenuLabel class="p-0 font-normal">
        <div class="flex items-center gap-2 px-1 py-1.5 text-left text-sm">
          <Avatar class="size-8 rounded-lg">
            <AvatarImage :src="user.avatar" :alt="displayName" />
            <AvatarFallback class="rounded-lg">
              {{ userInitials }}
            </AvatarFallback>
          </Avatar>
          <div class="grid flex-1 text-left text-sm leading-tight">
            <span class="truncate font-semibold">{{ displayName }}</span>
            <span class="truncate text-xs text-muted-foreground">{{ user.email }}</span>
          </div>
        </div>
      </DropdownMenuLabel>

      <DropdownMenuSeparator />
      <DropdownMenuGroup>
        <DropdownMenuItem @click="router.push('/settings')">
          <SettingsIcon />
          系统配置
        </DropdownMenuItem>
        <DropdownMenuItem @click="router.push('/cookies')">
          <ShieldCheckIcon />
          抖音授权
        </DropdownMenuItem>
      </DropdownMenuGroup>

      <DropdownMenuSeparator />
      <DropdownMenuItem variant="destructive" @click="logoutDialogOpen = true">
        <LogOutIcon />
        退出登录
      </DropdownMenuItem>
    </DropdownMenuContent>
  </DropdownMenu>

  <Dialog v-model:open="logoutDialogOpen">
    <DialogContent class="sm:max-w-md">
      <DialogHeader>
        <DialogTitle>确认退出登录？</DialogTitle>
        <DialogDescription>
          退出后需要重新输入管理员账号密码才能继续访问后台
        </DialogDescription>
      </DialogHeader>
      <DialogFooter>
        <Button variant="outline" :disabled="loggingOut" @click="logoutDialogOpen = false">
          取消
        </Button>
        <Button variant="destructive" :disabled="loggingOut" @click="confirmLogout">
          <Loader2Icon v-if="loggingOut" class="animate-spin" />
          退出登录
        </Button>
      </DialogFooter>
    </DialogContent>
  </Dialog>
</template>
