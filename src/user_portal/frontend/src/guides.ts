import { createApp } from 'vue'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import '@shared/styles/ink-paper.css'
import './styles/global.css'
import GuideDirectory from './components/guides/GuideDirectory.vue'

// The public guide directory: its own small page, so opening it never loads the portal or asks for a sign-in.
usePortalSkin()

createApp(GuideDirectory).mount('#app')

requestAnimationFrame(() => setTimeout(() => { import('./fonts').catch(() => {}) }))
