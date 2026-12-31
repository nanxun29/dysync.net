import type { Router } from 'vue-router'

import { storeToRefs } from 'pinia'

import pinia from '@/plugins/pinia/setup'
import { useAuthStore } from '@/stores/auth'

const authPaths = ['/auth/sign-in']

export function setupAuthGuard(router: Router) {
  router.beforeEach((to, from) => {
    const authStore = useAuthStore(pinia)
    const { isLogin } = storeToRefs(authStore)

    const isAuthPage = authPaths.includes(to.path)
    const isFromAuthPage = authPaths.includes(from.path)

    if (isLogin.value && isAuthPage) {
      if (from.path && from.path !== to.path && !isFromAuthPage)
        return from
      return { path: '/dashboard' }
    }

    if (to.meta.auth && !isLogin.value && !isAuthPage) {
      return {
        name: '/auth/sign-in',
        query: { redirect: to.fullPath },
      }
    }
  })
}
