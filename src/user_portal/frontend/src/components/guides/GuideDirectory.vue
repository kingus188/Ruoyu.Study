<template>
  <main class="directory">
    <GuideBar><a class="guide-bar-action" href="/">返回学生端</a></GuideBar>
    <header>
      <h1>使用指南</h1>
      <p class="intro">跟着画面一步一步来。每篇都有可以点的演示，看完直接去做。</p>
    </header>
    <nav class="cards" aria-label="指南目录">
      <GuideCard v-for="(guide, index) in GUIDES" :key="guide.href" :guide="guide" :cover="index ? 2 : 3" />
    </nav>
    <p class="hint">
      <span class="hint-mark" aria-hidden="true">?</span>
      在学生端看到这个标记，点一下就能打开对应的指南。
    </p>
  </main>
</template>

<script setup lang="ts">
import { GUIDES } from '../../utils/guides'
import GuideBar from './GuideBar.vue'
import GuideCard from './GuideCard.vue'
</script>

<style scoped>
.directory { width: 100%; max-width: 980px; margin: 0 auto; padding: 0 clamp(16px, 4vw, 40px) max(56px, env(safe-area-inset-bottom)); }
header { padding: clamp(14px, 3vw, 34px) 0 clamp(20px, 3vw, 32px); }
h1 { font-family: var(--font-display); font-size: clamp(30px, 4.4vw, 42px); font-weight: 600; letter-spacing: 0.04em; line-height: 1.3; }
.intro { margin-top: 8px; color: var(--color-text-secondary); font-size: 15px; line-height: 1.7; text-wrap: pretty; }
.cards { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 20px; }
.hint { display: flex; align-items: center; justify-content: center; gap: 10px; margin-top: 28px; color: var(--color-text-tertiary); font-size: 13px; line-height: 1.6; }
.hint-mark { display: grid; flex: none; place-items: center; width: 22px; height: 22px; border: 1px solid color-mix(in srgb, var(--seal) 55%, transparent); border-radius: 50%; color: var(--seal); font-size: 12px; font-weight: 600; }
@media (max-width: 700px) { .cards { grid-template-columns: minmax(0, 1fr); gap: 14px; } }
</style>
