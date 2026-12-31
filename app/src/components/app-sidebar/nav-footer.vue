<script setup lang="ts">
import { ChevronsUpDownIcon } from '@lucide/vue'
import { computed } from 'vue'

import { Avatar, AvatarFallback, AvatarImage } from '@/components/ui/avatar'
import { SidebarMenu, SidebarMenuButton, SidebarMenuItem, useSidebar } from '@/components/ui/sidebar'
import UserMenu from '@/components/user-menu.vue'
import { useAuthStore } from '@/stores/auth'

import type { User } from './types'

const { user } = defineProps<
  { user: User }
>()

const { isMobile } = useSidebar()
const authStore = useAuthStore()
const displayName = computed(() => authStore.userName || user.name)
const userInitial = computed(() => displayName.value.trim().slice(0, 1).toUpperCase() || '云')
</script>

<template>
  <SidebarMenu class="group-data-[collapsible=icon]:items-center">
    <SidebarMenuItem>
      <UserMenu
        :user="user"
        :side="isMobile ? 'bottom' : 'right'"
        align="end"
        content-class="w-(--reka-dropdown-menu-trigger-width)"
      >
        <template #trigger>
          <SidebarMenuButton
            size="lg"
            class="data-[state=open]:bg-sidebar-accent data-[state=open]:text-sidebar-accent-foreground group-data-[collapsible=icon]:justify-center"
          >
            <Avatar class="size-8 shrink-0 rounded-lg">
              <AvatarImage :src="user.avatar" :alt="displayName" />
              <AvatarFallback class="rounded-lg text-xs">
                {{ userInitial }}
              </AvatarFallback>
            </Avatar>
            <div class="grid flex-1 text-left text-sm leading-tight group-data-[collapsible=icon]:hidden">
              <span class="truncate font-semibold">{{ displayName }}</span>
              <span class="truncate text-xs text-muted-foreground">{{ user.email }}</span>
            </div>
            <ChevronsUpDownIcon class="ml-auto size-4 group-data-[collapsible=icon]:hidden" />
          </SidebarMenuButton>
        </template>
      </UserMenu>
    </SidebarMenuItem>
  </SidebarMenu>
</template>
