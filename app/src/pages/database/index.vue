<script setup lang="ts">
import { onMounted } from 'vue'
import { useRouter } from 'vue-router'

defineOptions({ name: 'DatabaseRedirectPage' })

const router = useRouter()

onMounted(() => {
  void router.replace('/settings?tab=database')
})
</script>

<template>
  <div />
</template>
