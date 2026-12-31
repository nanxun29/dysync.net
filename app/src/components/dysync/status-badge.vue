<script setup lang="ts">
import { computed } from 'vue'

const props = defineProps<{
  tone?: 'blue' | 'green' | 'amber' | 'red' | 'neutral' | 'outline'
  dot?: boolean
}>()

const TONE_MAP: Record<string, string> = {
  blue: 'bg-blue-500/12 text-blue-700 dark:bg-blue-400/15 dark:text-blue-300',
  green: 'bg-emerald-500/12 text-emerald-700 dark:bg-emerald-400/15 dark:text-emerald-300',
  amber: 'bg-amber-500/15 text-amber-700 dark:bg-amber-400/15 dark:text-amber-300',
  red: 'bg-red-500/12 text-red-700 dark:bg-red-400/15 dark:text-red-300',
  neutral: 'bg-secondary text-secondary-foreground',
  outline: 'border border-border text-muted-foreground',
}

const cls = computed(() => TONE_MAP[props.tone || 'neutral'] || TONE_MAP.neutral)
</script>

<template>
  <span
    class="inline-flex h-[22px] w-fit shrink-0 items-center gap-1 rounded-full px-2 text-[11.5px] font-medium leading-none whitespace-nowrap"
    :class="cls"
  >
    <span v-if="dot" class="size-1.5 rounded-full bg-current" />
    <slot />
  </span>
</template>
