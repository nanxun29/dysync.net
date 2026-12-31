<script setup lang="ts">
import { EyeIcon, EyeOffIcon } from '@lucide/vue'
import { shallowRef } from 'vue'

import { Input } from '@/components/ui/input'
import { cn } from '@/lib/utils'

defineOptions({ inheritAttrs: false })

const props = defineProps<{
  modelValue?: string
  placeholder?: string
  disabled?: boolean
  id?: string
  autocomplete?: string
  class?: string
}>()

const emit = defineEmits<{
  'update:modelValue': [value: string]
}>()

const visible = shallowRef(false)
</script>

<template>
  <div class="relative w-full">
    <Input
      :id="id"
      :model-value="modelValue ?? ''"
      :type="visible ? 'text' : 'password'"
      :placeholder="placeholder"
      :disabled="disabled"
      :autocomplete="autocomplete"
      :class="cn('pe-9', props.class)"
      v-bind="$attrs"
      @update:model-value="emit('update:modelValue', String($event ?? ''))"
    />
    <button
      type="button"
      :disabled="disabled"
      :aria-label="visible ? '隐藏密码' : '显示密码'"
      class="absolute top-1/2 right-2 inline-flex size-6 -translate-y-1/2 items-center justify-center rounded-sm text-muted-foreground transition-colors hover:text-foreground disabled:pointer-events-none disabled:opacity-50"
      @click="visible = !visible"
    >
      <EyeOffIcon v-if="visible" class="size-4" />
      <EyeIcon v-else class="size-4" />
    </button>
  </div>
</template>
