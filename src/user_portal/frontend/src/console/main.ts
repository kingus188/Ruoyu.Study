import { createApp } from 'vue'
import '@shared/styles/ink-paper.css'
import '@shared/styles/console.css'
import '../styles/global.css'
import ConsoleApp from './ConsoleApp.vue'

import '@fontsource/inter/400.css'
import '@fontsource/inter/600.css'
import '@fontsource/noto-serif-sc/400.css'

createApp(ConsoleApp).mount('#app')
