import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import { resolve } from 'path'
import { randomUUID } from 'node:crypto'

const buildId = randomUUID()

export default defineConfig({
  define: { 'import.meta.env.VITE_PORTAL_BUILD_ID': JSON.stringify(buildId) },
  plugins: [vue(), {
    name: 'portal-release-manifest',
    generateBundle() {
      this.emitFile({ type: 'asset', fileName: 'version.json', source: JSON.stringify({ buildId }) })
    },
  }],
  resolve: {
    alias: {
      '@': resolve(__dirname, 'src'),
      '@shared': resolve(__dirname, '../../ruoyu.common/frontend/shared'),
    },
  },
  server: {
    proxy: {
      // homework 请求经 BFF（5003）同源透传到 homework:5009，不再直连 5009
      '/api': {
        target: 'http://localhost:5003',
        changeOrigin: true,
      },
      '/teacher': {
        target: 'http://localhost:5004',
        changeOrigin: true,
        rewrite: (path) => path.replace(/^\/teacher/, ''),
      },
    },
  },
  build: {
    outDir: 'dist',
    assetsDir: 'assets',
    sourcemap: false,
    // Fonts are fetched only when a page uses them; inlined, they would travel with the stylesheet every time.
    assetsInlineLimit: file => /\.woff2?$/.test(file) ? false : undefined,
    rollupOptions: {
      // The administration console (ADR-0030) is its own page, so student bundles never load it.
      input: {
        index: resolve(__dirname, 'index.html'),
        // The public guide directory needs no sign-in; the two articles load the portal entry.
        guides: resolve(__dirname, 'guides/index.html'),
        worksheetGuide: resolve(__dirname, 'guides/worksheet-upload.html'),
        screeningGuide: resolve(__dirname, 'guides/book-screening.html'),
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
