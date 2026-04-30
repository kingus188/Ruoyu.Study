import { createApp } from 'vue'
import App from './App.vue'

// 自托管字体（Fontsource，仅导入实际使用的字重）
import '@fontsource/inter/400.css'
import '@fontsource/inter/600.css'
import '@fontsource/noto-serif-sc/400.css'
import '@fontsource/noto-serif-sc/600.css'

createApp(App).mount('#app')
