import { createApp } from 'vue'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import '@shared/styles/ink-paper.css'
import '@shared/styles/console.css'
import '../styles/global.css'
import ConsoleApp from './ConsoleApp.vue'

import '@fontsource/inter/400.css'
import '@fontsource/inter/600.css'
import '@fontsource/noto-serif-sc/400.css'
import '@fontsource/noto-serif-sc/600.css'

// Apply the stored skin choice and follow it when another tab changes it.
usePortalSkin()

createApp(ConsoleApp).mount('#app')
