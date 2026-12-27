import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'
import { resolve } from 'path'
import { createHash, randomUUID } from 'node:crypto'
import { readFileSync, writeFileSync } from 'node:fs'

const buildId = randomUUID()

export default defineConfig({
  define: { 'import.meta.env.VITE_PORTAL_BUILD_ID': JSON.stringify(buildId) },
  plugins: [vue(), {
    name: 'portal-mcp-installer',
    apply: 'build',
    writeBundle({ dir }) {
      if (!dir) throw new Error('Missing portal build output directory')
      // Vite copies public/ verbatim, including CRLF from Windows source archives.
      const installer = resolve(dir, 'mcp/install.py')
      const source = readFileSync(installer, 'utf8')
      const canonical = source.replace(/\r\n/g, '\n')
      if (source !== canonical) writeFileSync(installer, canonical)

      const setup = readFileSync(resolve(dir, 'mcp/setup.html'), 'utf8')
      const published = setup.match(/SHA-256[^<]*<code>([a-f0-9]{64})<\/code>/)?.[1]
      const actual = createHash('sha256').update(readFileSync(installer)).digest('hex')
      if (published !== actual) {
        throw new Error('MCP installer SHA-256 mismatch. Review install.py and update public/mcp/setup.html.')
      }
    },
  }, {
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
