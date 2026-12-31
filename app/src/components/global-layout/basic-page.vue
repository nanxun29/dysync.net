<script setup lang="ts">
import type { LayoutHeaderProps } from './types'

import BasicHeader from './basic-header.vue'

defineProps<LayoutHeaderProps>()
</script>

<template>
  <div>
    <BasicHeader
      :title="title"
      :description="description"
      :sticky="sticky"
    >
      <template #status>
        <slot name="status" />
      </template>
      <template #actions>
        <slot name="actions" />
      </template>
    </BasicHeader>

    <div class="pt-3 pb-2">
      <slot />
    </div>
  </div>
</template>
