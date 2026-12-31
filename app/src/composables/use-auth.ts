import { storeToRefs } from 'pinia'
import { useRouter } from 'vue-router'

import { useAuthStore } from '@/stores/auth'

export function useAuth() {
  const router = useRouter()
  const authStore = useAuthStore()
  const { isLogin, loading, userName } = storeToRefs(authStore)

  function logout() {
    authStore.logout()
    router.push({ path: '/auth/sign-in' })
  }

  async function login(username: string, password: string) {
    await authStore.login(username, password)
    const redirect = router.currentRoute.value.query.redirect
    if (typeof redirect === 'string' && redirect.startsWith('/') && !redirect.startsWith('//'))
      await router.push(redirect)
    else
      await router.push('/dashboard')
  }

  return { isLogin, loading, userName, login, logout }
}
