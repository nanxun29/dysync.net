import { defineStore } from 'pinia'
import { shallowRef } from 'vue'

import { clearToken, getToken, getUserName, setToken, setUserName } from '@/lib/auth-token'
import { authApi } from '@/services/api/dysync'

export const useAuthStore = defineStore('user', () => {
  const isLogin = shallowRef(!!getToken())
  const userName = shallowRef(getUserName() || '管理员')
  const loading = shallowRef(false)

  async function login(username: string, password: string) {
    loading.value = true
    try {
      const data = await authApi.login({ userName: username.trim(), password })
      if (!data?.token)
        throw new Error('登录响应缺少凭证')
      setToken(data.token, data.expires)
      const name = data.userName || username.trim()
      userName.value = name
      setUserName(name)
      isLogin.value = true
      return data
    }
    finally {
      loading.value = false
    }
  }

  function markLoggedOut() {
    clearToken()
    isLogin.value = false
  }

  function logout() {
    markLoggedOut()
  }

  return { isLogin, userName, loading, login, logout, markLoggedOut }
})
