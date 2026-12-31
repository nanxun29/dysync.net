<script setup lang="ts">
defineProps<{
  title: string
  description?: string
}>()
</script>

<template>
  <div class="flex flex-col gap-2.5 border-b py-3 last:border-b-0 md:flex-row md:items-start md:justify-between md:gap-6">
    <div class="min-w-0 flex-1">
      <div class="text-[13px] font-medium">
        {{ title }}
      </div>
      <div v-if="description" class="mt-0.5 text-xs leading-relaxed text-muted-foreground">
        {{ description }}
      </div>
    </div>
    <div class="flex w-full shrink-0 items-center gap-2 md:w-72 md:justify-end">
      <slot />
    </div>
  </div>
</template>
