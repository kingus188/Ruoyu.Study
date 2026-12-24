import { createApp } from 'vue'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import '@shared/styles/ink-paper.css'
import './styles/global.css'
import './styles/task-dialog.css'
import App from './App.vue'

// Apply the stored skin choice and follow it when another tab changes it.
usePortalSkin()

createApp(App).mount('#app')

// The web fonts' stylesheet lists over 200 files. Load it after the first paint; system fonts stand in until then.
requestAnimationFrame(() => setTimeout(() => { import('./fonts').catch(() => {}) }))
