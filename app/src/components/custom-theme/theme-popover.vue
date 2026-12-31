<script setup lang="ts">
import { SlidersHorizontalIcon } from '@lucide/vue'

import { Button } from '@/components/ui/button'
import {
  Popover,
  PopoverContent,
  PopoverTrigger,
} from '@/components/ui/popover'
import { Tooltip, TooltipContent, TooltipProvider, TooltipTrigger } from '@/components/ui/tooltip'

import AsideVariant from './aside-variant.vue'
import ContentLayout from './content-layout.vue'
import CustomColor from './custom-color.vue'
import CustomRadius from './custom-radius.vue'
import CustomThemeTitle from './custom-theme-title.vue'
import MenuStyle from './menu-style.vue'
import ToggleColorMode from './toggle-color-mode.vue'
</script>

<template>
  <Popover>
    <TooltipProvider>
      <Tooltip>
        <TooltipTrigger as-child>
          <PopoverTrigger as-child>
            <Button
              variant="outline"
              size="icon-sm"
              :aria-label="$t('theme.customize')"
            >
              <SlidersHorizontalIcon />
              <span class="sr-only">{{ $t('theme.customize') }}</span>
            </Button>
          </PopoverTrigger>
        </TooltipTrigger>
        <TooltipContent>
          {{ $t('theme.customize') }}
        </TooltipContent>
      </Tooltip>
    </TooltipProvider>
    <PopoverContent align="end" class="w-96 max-w-[calc(100vw-2rem)] max-h-(--reka-popover-content-available-height) overflow-y-auto">
      <CustomThemeTitle />
      <ToggleColorMode />
      <CustomColor />
      <CustomRadius />
      <div class="hidden md:block">
        <ContentLayout />
        <AsideVariant />
        <MenuStyle />
      </div>
    </PopoverContent>
  </Popover>
</template>
