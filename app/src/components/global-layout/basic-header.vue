<script setup lang="ts">
import type { LayoutHeaderProps } from './types'

defineProps<LayoutHeaderProps>()
</script>

<template>
  <header class="flex flex-col justify-between gap-2.5 py-1.5 sm:flex-row sm:items-center">
    <div class="flex min-w-0 flex-wrap items-center gap-2">
      <h1 class="text-xl font-bold tracking-tight sm:text-2xl">
        {{ title }}
      </h1>
      <slot name="status" />
    </div>

    <aside class="flex flex-wrap items-center gap-2">
      <slot name="actions" />
    </aside>
  </header>
</template>
