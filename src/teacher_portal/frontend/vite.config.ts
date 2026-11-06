import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import { resolve } from 'path'

export default defineConfig({
  plugins: [vue()],
  base: './',
  resolve: {
    alias: {
      '@': resolve(__dirname, 'src'),
      '@shared': resolve(__dirname, '../../ruoyu.common/frontend/shared'),
    },
  },
  server: {
    proxy: {
      // The administration console keeps its /teacher prefix on the API (ADR-0030).
      '/teacher/api/console': {
        target: 'http://localhost:5004',
        changeOrigin: true,
      },
      // homework 请求经 BFF（5004）同源透传到 homework:5009，不再直连 5009
      '/api': {
        target: 'http://localhost:5004',
        changeOrigin: true,
      },
    },
  },
  build: {
    outDir: 'dist',
    assetsDir: 'assets',
    sourcemap: false,
    rollupOptions: {
      // The administration console (ADR-0030) is its own page, so teacher bundles never load it.
      input: {
        index: resolve(__dirname, 'index.html'),
        console: resolve(__dirname, 'console/index.html'),
      },
      output: {
        manualChunks(id) {
          if (id.includes('node_modules/vue')) return 'vue'
        },
        chunkFileNames: 'assets/js/[name]-[hash].js',
        entryFileNames: 'assets/js/[name]-[hash].js',
        assetFileNames: 'assets/[ext]/[name]-[hash].[ext]',
      },
    },
  },
})
