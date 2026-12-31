<script setup lang='ts'>
import { cn } from '@/lib/utils'
</script>

<template>
  <div
    :class="cn(
      `grid grid-cols-1 lg:grid-cols-[200px_1fr] gap-4 w-full`,
    )"
  >
    <aside class="min-w-0">
      <slot name="aside" />
    </aside>

    <section class="min-w-0">
      <slot name="default" />
    </section>
  </div>
</template>
