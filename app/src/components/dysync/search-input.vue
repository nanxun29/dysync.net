<script setup lang="ts">
import { SearchIcon, XIcon } from '@lucide/vue'

import { Input } from '@/components/ui/input'
import { Tooltip, TooltipContent, TooltipTrigger } from '@/components/ui/tooltip'
import { cn } from '@/lib/utils'

const props = defineProps<{
  modelValue: string
  placeholder?: string
  ariaLabel?: string
  class?: string
  inputClass?: string
}>()

const emit = defineEmits<{
  'update:modelValue': [value: string]
  'submit': [value: string]
  'clear': []
}>()

function onInput(value: string | number) {
  emit('update:modelValue', String(value ?? ''))
}

function handleClear() {
  emit('update:modelValue', '')
  emit('clear')
  emit('submit', '')
}

function handleKeydown(e: KeyboardEvent) {
  if (e.key === 'Enter') {
    e.preventDefault()
    emit('submit', props.modelValue)
  }
}
</script>

<template>
  <div :class="cn('relative w-full', props.class)">
    <SearchIcon class="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
    <Input
      :model-value="modelValue"
      :placeholder="placeholder"
      :aria-label="ariaLabel ?? placeholder ?? '搜索'"
      :class="cn('h-9 ps-8', modelValue ? 'pe-8' : '', inputClass)"
      @update:model-value="onInput"
      @keydown="handleKeydown"
    />
    <Tooltip v-if="modelValue">
      <TooltipTrigger as-child>
        <button
          type="button"
          aria-label="清除搜索"
          class="absolute top-1/2 right-1.5 inline-flex size-6 -translate-y-1/2 items-center justify-center rounded-sm text-muted-foreground transition-colors hover:bg-accent hover:text-foreground"
          @click="handleClear"
        >
          <XIcon class="size-3.5" />
        </button>
      </TooltipTrigger>
      <TooltipContent>清除搜索</TooltipContent>
    </Tooltip>
  </div>
</template>
