import type { PluginOption } from 'vite'

import tailwindcss from '@tailwindcss/vite'
import vue from '@vitejs/plugin-vue'
import process from 'node:process'
import { fileURLToPath, URL } from 'node:url'
import { visualizer } from 'rollup-plugin-visualizer'
import { loadEnv } from 'vite'
import Layouts from 'vite-plugin-vue-layouts'
import { defineConfig } from 'vitest/config'
import VueRouter from 'vue-router/vite'

const RouteGenerateExclude = ['**/components/**', '**/layouts/**', '**/data/**', '**/types/**']

export default defineConfig(({ mode }) => {
  const env = loadEnv(mode, process.cwd())
  const proxyTarget = env.VITE_PROXY_TARGET || 'http://localhost:10101'

  return {
    plugins: [
      VueRouter({
        exclude: RouteGenerateExclude,
        dts: 'src/types/route-map.d.ts',
      }),
      vue(),
      tailwindcss(),
      ...(process.env.ANALYZE
        ? [visualizer({ gzipSize: true, brotliSize: true }) as PluginOption]
        : []),
      Layouts({
        defaultLayout: 'default',
      }),
    ],
    resolve: {
      alias: {
        '@': fileURLToPath(new URL('./src', import.meta.url)),
      },
      dedupe: ['vue'],
    },
    server: {
      host: '0.0.0.0',
      port: 8001,
      proxy: {
        '/api': {
          target: proxyTarget,
          changeOrigin: true,
        },
        '/douyin-cookie.zip': {
          target: proxyTarget,
          changeOrigin: true,
        },
      },
    },
    build: {
      chunkSizeWarningLimit: 2048,
    },
    test: {
      coverage: {
        provider: 'v8',
        reporter: ['text', 'html'],
        include: [
          'src/lib/**/*.ts',
          'src/services/**/*.ts',
          'src/stores/**/*.ts',
          'src/composables/**/*.ts',
          'src/utils/**/*.ts',
          'src/validators/**/*.ts',
          'src/router/guard/**/*.ts',
        ],
        exclude: ['src/**/*.d.ts'],
      },
    },
  }
})
