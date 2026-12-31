<script setup lang="ts">
import { useEventListener } from '@vueuse/core'
import { useCookies } from '@vueuse/integrations/useCookies'
import { storeToRefs } from 'pinia'
import { shallowRef } from 'vue'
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
const { asideVariant } = storeToRefs(useSidebarConfigStore())

const scrolled = shallowRef(false)
useEventListener(window, 'scroll', () => {
  scrolled.value = (document.body.scrollTop || document.documentElement.scrollTop) > 10
}, { passive: true })
</script>

<template>
  <SidebarProvider :default-open="defaultOpen.get(SIDEBAR_COOKIE_NAME)">
    <AppSidebar />
    <SidebarInset class="min-w-0 max-w-full">
      <header
        :class="cn(
          'sticky top-0 z-40 flex h-14 shrink-0 items-center gap-2 border-b px-3 transition-[background-color,box-shadow,border-color] duration-200 sm:gap-3 sm:px-4',
          asideVariant === 'inset' ? 'md:rounded-t-xl' : '',
          scrolled
            ? 'border-border/80 bg-background/80 shadow-xs backdrop-blur-lg'
            : 'border-border/60 bg-background shadow-none',
        )"
      >
        <SidebarTrigger class="-ml-1" />
        <Separator orientation="vertical" class="!h-5" />
        <CommandMenuPanel />
        <div class="flex-1" />
        <div class="ml-auto flex items-center gap-2">
          <ToggleTheme />
          <ThemePopover />
          <div class="md:hidden">
            <UserMenu :user="sidebarData.user" />
          </div>
        </div>
      </header>

      <main
        :class="cn(
          'relative grow min-w-0 p-4',
          contentLayout === 'centered' ? 'container mx-auto' : '',
        )"
      >
        <RouterView />
      </main>
    </SidebarInset>
  </SidebarProvider>
</template>
