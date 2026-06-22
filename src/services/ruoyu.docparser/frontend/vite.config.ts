import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

export default defineConfig({
  plugins: [vue()],
  server: {
    host: '0.0.0.0',
    port: 5176,
    proxy: {
      '/parse': {
        target: 'http://localhost:5013',
        changeOrigin: true
      },
      '/health': {
        target: 'http://localhost:5013',
        changeOrigin: true
      }
    }
  },
  build: {
    outDir: '../wwwroot'
  }
})
