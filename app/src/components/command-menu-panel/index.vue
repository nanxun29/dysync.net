<script setup lang="ts">
import { MenuIcon, RefreshCwIcon, SearchIcon, ShieldCheckIcon, SlidersHorizontalIcon } from '@lucide/vue'
import { useEventListener } from '@vueuse/core'
import { computed, shallowRef } from 'vue'
import { useRouter } from 'vue-router'
import { toast } from 'vue-sonner'

import { Modal, ModalContent, ModalDescription, ModalHeader, ModalTitle } from '@/components/prop-ui/modal'
import { Button } from '@/components/ui/button'
import { Command, CommandEmpty, CommandGroup, CommandInput, CommandItem, CommandList, CommandSeparator } from '@/components/ui/command'
import { Empty, EmptyDescription, EmptyHeader, EmptyMedia, EmptyTitle } from '@/components/ui/empty'
import { Kbd, KbdGroup } from '@/components/ui/kbd'
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip'
import { settingsNavItems } from '@/constants/sidebar-data'
import { errorMessage } from '@/lib/api-client'
import { taskApi } from '@/services/api/dysync'

import CommandChangeTheme from './command-change-theme.vue'
import CommandItemHasIcon from './command-item-has-icon.vue'
import CommandToPage from './command-to-page.vue'

const open = shallowRef(false)
const router = useRouter()

useEventListener('keydown', (event: KeyboardEvent) => {
  if (event.key.toLowerCase() === 'k' && (event.metaKey || event.ctrlKey)) {
    event.preventDefault()
    handleOpenChange()
  }
})

function handleOpenChange() {
  open.value = !open.value
}

function goTo(url: string) {
  open.value = false
  router.push(url)
}

async function triggerSyncNow() {
  open.value = false
  try {
    const res = await taskApi.startSync()
    toast.success(`已创建 ${res?.count ?? 0} 个同步任务`)
  }
  catch (err) {
    toast.error(errorMessage(err, '创建同步任务失败'))
  }
}

const isMac = computed(() => typeof navigator !== 'undefined' && /Mac|iPhone|iPad|iPod/i.test(navigator.userAgent))
const firstKey = computed(() => isMac.value ? '⌘' : 'Ctrl')
</script>

<template>
  <div>
    <button
      type="button"
      class="hidden h-8 cursor-pointer items-center justify-between rounded-md border px-2 py-2 text-sm text-muted-foreground transition-colors hover:bg-accent hover:text-accent-foreground focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring md:flex md:min-w-48"
      :aria-label="$t('homePage.searchKeyWords')"
      @click="handleOpenChange"
    >
      <div class="flex items-center gap-1.5">
        <SearchIcon class="size-4" />
        <span class="text-xs">{{ $t('homePage.searchKeyWords') }}</span>
      </div>
      <KbdGroup>
        <Kbd>{{ firstKey }}</Kbd>
        <Kbd>K</Kbd>
      </KbdGroup>
    </button>

    <TooltipProvider>
      <Tooltip>
        <TooltipTrigger as-child>
          <Button
            variant="outline"
            size="icon-sm"
            class="md:hidden"
            :aria-label="$t('homePage.searchKeyWords')"
            @click="handleOpenChange"
          >
            <SearchIcon />
            <span class="sr-only">{{ $t('homePage.searchKeyWords') }}</span>
          </Button>
        </TooltipTrigger>
        <TooltipContent>
          {{ $t('homePage.searchKeyWords') }}
        </TooltipContent>
      </Tooltip>
    </TooltipProvider>

    <Modal v-model:open="open">
      <ModalContent class="overflow-hidden p-0 *:px-0">
        <ModalHeader class="sr-only">
          <ModalTitle>命令面板</ModalTitle>
          <ModalDescription>搜索页面、设置分区或快捷操作</ModalDescription>
        </ModalHeader>
        <Command>
          <CommandInput :placeholder="$t('commandMenu.placeholder')" />
          <CommandList>
            <CommandEmpty>
              <Empty>
                <EmptyHeader>
                  <EmptyMedia variant="icon">
                    <MenuIcon />
                  </EmptyMedia>
                  <EmptyTitle>{{ $t('commandMenu.noResults') }}</EmptyTitle>
                  <EmptyDescription>
                    {{ $t('commandMenu.noResultsDescription') }}
                  </EmptyDescription>
                </EmptyHeader>
              </Empty>
            </CommandEmpty>

            <CommandToPage @click="handleOpenChange" />
            <CommandSeparator />
            <CommandGroup heading="系统配置分区">
              <CommandItem
                v-for="item in settingsNavItems"
                :key="item.url"
                :value="`系统配置 ${item.title}`"
                @select="goTo(item.url!)"
              >
                <CommandItemHasIcon :name="item.title" :icon="SlidersHorizontalIcon" />
              </CommandItem>
            </CommandGroup>
            <CommandSeparator />
            <CommandGroup heading="高频操作">
              <CommandItem value="立即同步 开始同步任务" @select="triggerSyncNow">
                <CommandItemHasIcon name="立即同步" :icon="RefreshCwIcon" />
              </CommandItem>
              <CommandItem value="管理抖音授权 扫码登录 Cookie" @select="goTo('/cookies')">
                <CommandItemHasIcon name="管理抖音授权" :icon="ShieldCheckIcon" />
              </CommandItem>
            </CommandGroup>
            <CommandSeparator />
            <CommandChangeTheme @click="handleOpenChange" />
          </CommandList>
        </Command>
      </ModalContent>
    </Modal>
  </div>
</template>
