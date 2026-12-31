<script setup lang="ts">
import { AlertCircleIcon } from '@lucide/vue'

import { Alert, AlertDescription, AlertTitle } from '@/components/ui/alert'
import { Button } from '@/components/ui/button'

defineProps<{
  message: string
  title?: string
}>()

const emit = defineEmits<{
  retry: []
}>()
</script>

<template>
  <Alert v-if="message" variant="destructive">
    <AlertCircleIcon />
    <div class="col-start-2 flex flex-wrap items-center justify-between gap-2">
      <div class="min-w-0 flex-1">
        <AlertTitle v-if="title">
          {{ title }}
        </AlertTitle>
        <AlertDescription class="break-words text-foreground/90">
          {{ message }}
        </AlertDescription>
      </div>
      <Button size="sm" variant="outline" class="shrink-0" @click="emit('retry')">
        重试
      </Button>
    </div>
  </Alert>
</template>
