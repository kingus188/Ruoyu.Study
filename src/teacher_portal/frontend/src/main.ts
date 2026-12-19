import { createApp } from 'vue'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import '@shared/styles/ink-paper.css'
import './styles/global.css'
import './styles/task-dialog.css'
import App from './App.vue'

import '@fontsource/inter/400.css'
import '@fontsource/inter/600.css'
import '@fontsource/noto-serif-sc/400.css'
import '@fontsource/noto-serif-sc/600.css'

// Follow the device's dark mode and other tabs for the stored skin choice.
usePortalSkin()

createApp(App).mount('#app')
