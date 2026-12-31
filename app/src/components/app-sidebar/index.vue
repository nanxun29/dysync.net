<script setup lang="ts">
import { PlayIcon } from '@lucide/vue'
import { storeToRefs } from 'pinia'
import { RouterLink } from 'vue-router'

import { Sidebar, SidebarContent, SidebarFooter, SidebarHeader, SidebarMenu, SidebarMenuButton, SidebarMenuItem, SidebarRail } from '@/components/ui/sidebar'
import { useSidebarConfigStore } from '@/stores/sidebar-config'

import { sidebarData } from './data/sidebar-data'
import NavFooter from './nav-footer.vue'
import NavTeam from './nav-team.vue'

const { asideVariant } = storeToRefs(useSidebarConfigStore())
</script>

<template>
  <Sidebar :variant="asideVariant" collapsible="icon" class="z-50">
    <SidebarHeader class="h-14 justify-center border-b py-1 group-data-[collapsible=icon]:items-center group-data-[collapsible=icon]:px-0">
      <SidebarMenu class="group-data-[collapsible=icon]:items-center">
        <SidebarMenuItem>
          <SidebarMenuButton size="lg" as-child class="data-[slot=sidebar-menu-button]:p-1.5 group-data-[collapsible=icon]:justify-center">
            <RouterLink to="/dashboard" aria-label="抖小云">
              <div class="flex aspect-square size-8 shrink-0 items-center justify-center rounded-lg bg-sidebar-primary text-sidebar-primary-foreground">
                <PlayIcon class="size-4 fill-current" />
              </div>
              <div class="grid flex-1 text-left text-sm leading-tight group-data-[collapsible=icon]:hidden">
                <span class="truncate font-semibold">抖小云</span>
                <span class="truncate text-xs text-muted-foreground">dysync.net</span>
              </div>
            </RouterLink>
          </SidebarMenuButton>
        </SidebarMenuItem>
      </SidebarMenu>
    </SidebarHeader>

    <SidebarContent>
      <NavTeam :nav-main="sidebarData.navMain" />
    </SidebarContent>

    <SidebarFooter
      class="h-14 justify-center border-t py-1 group-data-[collapsible=icon]:items-center group-data-[collapsible=icon]:px-0"
    >
      <NavFooter :user="sidebarData.user" />
    </SidebarFooter>

    <SidebarRail />
  </Sidebar>
</template>
