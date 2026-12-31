<script setup lang="ts">
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '@/components/ui/select'
import { cn } from '@/lib/utils'

const props = defineProps<{
  modelValue?: string
  options: Array<{ label: string, value: string }>
  placeholder?: string
  class?: string
  disabled?: boolean
}>()

const emit = defineEmits<{
  (e: 'update:modelValue', value: string): void
  (e: 'change', value: string): void
}>()

function onChange(value: unknown) {
  const next = String(value ?? '')
  emit('update:modelValue', next)
  emit('change', next)
}
</script>

<template>
  <Select :model-value="props.modelValue ?? ''" :disabled="disabled" @update:model-value="onChange">
    <SelectTrigger :class="cn('w-full', props.class)" :aria-label="placeholder">
      <SelectValue :placeholder="placeholder || '请选择'" />
    </SelectTrigger>
    <SelectContent>
      <SelectItem v-for="option in options" :key="option.value" :value="option.value">
        {{ option.label }}
      </SelectItem>
    </SelectContent>
  </Select>
</template>
