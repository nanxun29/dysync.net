<script setup lang="ts">
import { useCookies } from '@vueuse/integrations/useCookies'
import { storeToRefs } from 'pinia'
import { RouterView } from 'vue-router'

import { sidebarData } from '@/components/app-sidebar/data/sidebar-data'
import AppSidebar from '@/components/app-sidebar/index.vue'
import CommandMenuPanel from '@/components/command-menu-panel/index.vue'
import ThemePopover from '@/components/custom-theme/theme-popover.vue'
import ToggleTheme from '@/components/toggle-theme.vue'
import { Separator } from '@/components/ui/separator'
import { SidebarInset, SidebarProvider, SidebarTrigger } from '@/components/ui/sidebar'
import { SIDEBAR_COOKIE_NAME } from '@/components/ui/sidebar/utils'
import UserMenu from '@/components/user-menu.vue'
import { cn } from '@/lib/utils'
import { useSidebarConfigStore } from '@/stores/sidebar-config'
import { useThemeStore } from '@/stores/theme'

const defaultOpen = useCookies([SIDEBAR_COOKIE_NAME])
const themeStore = useThemeStore()
const { contentLayout } = storeToRefs(themeStore)
const { asideVariant, userMenuPosition } = storeToRefs(useSidebarConfigStore())
</script>

<template>
  <SidebarProvider :default-open="defaultOpen.get(SIDEBAR_COOKIE_NAME)">
    <AppSidebar />
    <SidebarInset class="min-w-0 max-w-full">
      <header
        class="sticky top-0 z-40 flex h-14 shrink-0 items-center gap-3 border-b bg-background/85 p-4 backdrop-blur-md transition-[width,height] ease-linear supports-backdrop-filter:bg-background/75 sm:gap-4"
        :class="asideVariant === 'inset' ? 'md:top-2 md:rounded-t-xl' : ''"
      >
        <SidebarTrigger class="-ml-1" />
        <Separator orientation="vertical" />
        <CommandMenuPanel />
        <div class="flex-1" />
        <div class="ml-auto flex items-center space-x-2">
          <ToggleTheme />
          <ThemePopover />
          <UserMenu
            v-if="userMenuPosition === 'header'"
            :user="sidebarData.user"
          />
          <div v-else class="md:hidden">
            <UserMenu :user="sidebarData.user" />
          </div>
        </div>
      </header>

      <main
        :class="cn(
          'relative grow p-4',
          contentLayout === 'centered' ? 'container mx-auto ' : '',
        )"
      >
        <RouterView />
      </main>
    </SidebarInset>
  </SidebarProvider>
</template>
