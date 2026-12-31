const TOKEN_KEY = 'dysync_token'
const USER_KEY = 'dysync_user'

export function getToken(): string {
  if (typeof localStorage === 'undefined')
    return ''
  return localStorage.getItem(TOKEN_KEY) || ''
}

export function setToken(token: string, expiresMs?: number): void {
  localStorage.setItem(TOKEN_KEY, token)
  if (expiresMs && expiresMs > 0)
    localStorage.setItem(`${TOKEN_KEY}_exp`, String(Date.now() + expiresMs))
}

export function clearToken(): void {
  localStorage.removeItem(TOKEN_KEY)
  localStorage.removeItem(`${TOKEN_KEY}_exp`)
}

export function getUserName(): string {
  return localStorage.getItem(USER_KEY) || ''
}

export function setUserName(name: string): void {
  localStorage.setItem(USER_KEY, name)
}
