import type { App } from 'vue'

import { MutationCache, QueryCache, QueryClient, VueQueryPlugin } from '@tanstack/vue-query'
import { FetchError } from 'ofetch'
import { toast } from 'vue-sonner'

function handleError(error: Error) {
  if (error instanceof FetchError && error.status === 401)
    return

  const message = error instanceof FetchError ? error.data?.message || error.statusText : error.message
  const text = typeof message === 'string' && message ? message.replace(/[。.]$/, '') : '请求失败'
  toast.error(text)
}

const queryClient = new QueryClient({
  queryCache: new QueryCache({ onError: handleError }),
  mutationCache: new MutationCache({ onError: handleError }),
  defaultOptions: {
    queries: {
      staleTime: 1000 * 60 * 5,
    },
  },
})

export function setupTanstackVueQuery(app: App) {
  app.use(VueQueryPlugin, {
    queryClient,
  })
}
