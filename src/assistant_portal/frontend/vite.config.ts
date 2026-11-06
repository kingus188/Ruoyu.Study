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
      // The administration console keeps its /assistant prefix on the API (ADR-0030).
      '/assistant/api/console': {
        target: 'http://localhost:5021',
        changeOrigin: true,
      },
      '/api': {
        target: 'http://localhost:5021',
        changeOrigin: true,
      },
    },
  },
  build: {
    outDir: 'dist',
    assetsDir: 'assets',
    sourcemap: false,
    rollupOptions: {
      // The administration console (ADR-0030) is its own page, so assistant bundles never load it.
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
