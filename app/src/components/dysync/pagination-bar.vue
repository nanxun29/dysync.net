<script setup lang="ts">
import { ChevronLeftIcon, ChevronRightIcon } from '@lucide/vue'
import { computed } from 'vue'

import { Button } from '@/components/ui/button'
import { formatNumber } from '@/lib/format'
import { cn } from '@/lib/utils'

const props = defineProps<{
  page: number
  totalPages: number
  total?: number
  unit?: string
  class?: string
}>()

const emit = defineEmits<{
  'update:page': [page: number]
}>()

const visiblePages = computed<Array<number | 'ellipsis'>>(() => {
  const pages: Array<number | 'ellipsis'> = []
  for (let i = 1; i <= props.totalPages; i++) {
    if (i === 1 || i === props.totalPages || Math.abs(i - props.page) <= 1) {
      pages.push(i)
    }
    else if (pages.at(-1) !== 'ellipsis') {
      pages.push('ellipsis')
    }
  }
  return pages
})

function go(next: number) {
  if (next < 1 || next > props.totalPages || next === props.page)
    return
  emit('update:page', next)
}
</script>

<template>
  <nav
    v-if="totalPages > 1"
    aria-label="分页"
    :class="cn('flex flex-wrap items-center justify-between gap-2 border-t px-3 py-2.5 text-xs text-muted-foreground', props.class)"
  >
    <span>
      第 {{ page }} / {{ totalPages }} 页<template v-if="total !== undefined">，共 {{ formatNumber(total) }} {{ unit || '条' }}</template>
    </span>
    <div class="flex items-center gap-1">
      <Button
        variant="outline"
        size="sm"
        aria-label="上一页"
        :disabled="page <= 1"
        @click="go(page - 1)"
      >
        <ChevronLeftIcon class="size-4" />
        <span class="hidden sm:inline">上一页</span>
      </Button>
      <div class="hidden items-center gap-1 sm:flex">
        <template v-for="(item, idx) in visiblePages" :key="item === 'ellipsis' ? `e-${idx}` : item">
          <span v-if="item === 'ellipsis'" class="px-1 text-muted-foreground">…</span>
          <Button
            v-else
            size="sm"
            :variant="item === page ? 'default' : 'outline'"
            class="min-w-8 px-2 tabular-nums"
            @click="go(item)"
          >
            {{ item }}
          </Button>
        </template>
      </div>
      <span class="px-2 tabular-nums sm:hidden">{{ page }} / {{ totalPages }}</span>
      <Button
        variant="outline"
        size="sm"
        aria-label="下一页"
        :disabled="page >= totalPages"
        @click="go(page + 1)"
      >
        <span class="hidden sm:inline">下一页</span>
        <ChevronRightIcon class="size-4" />
      </Button>
    </div>
  </nav>
</template>
