<template>
  <div class="guide-surface">
    <main>
      <nav class="guide-nav" aria-label="页面导航">
        <a href="index.html">← 使用指南</a>
        <button type="button" class="share-button" @click="share">复制分享链接</button>
      </nav>
      <div v-if="copyState" class="share-feedback" role="status">
        <span v-if="copyState === 'copied'">分享链接已复制</span>
        <label v-else>请长按或选中下方链接复制
          <input ref="urlField" :value="shareUrl" readonly @focus="urlField?.select()" />
        </label>
      </div>
      <header>
        <h1>{{ title }}</h1>
        <p class="intro">{{ intro }}</p>
        <div class="guide-actions">
          <a class="screening-link" :href="actionUrl">{{ actionLabel }}</a>
          <a class="demo-jump" href="#walkthrough">看操作动图 ↓</a>
        </div>
      </header>
      <div class="guide-layout">
        <slot />
        <figure id="walkthrough">
          <div class="demo-head">
            <h2>操作演示</h2>
            <button type="button" aria-controls="demo" @click="playing = !playing">{{ playing ? '停止动图' : '播放动图' }}</button>
          </div>
          <img id="demo" :src="playing ? demo + '-demo.gif' : demo + '-preview.png'" width="420" :height="demoHeight" :alt="demoAlt">
          <figcaption>橙色框标出这一步要点击的按钮。<a :href="demo + '-demo.gif'" download>保存 GIF</a></figcaption>
        </figure>
      </div>
      <footer><a class="screening-link" :href="actionUrl">{{ actionLabel }}</a></footer>
    </main>
  </div>
</template>

<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { copyText } from '@shared/utils/shareActions'

defineProps<{ title: string; intro: string; actionLabel: string; actionUrl: string; demo: string; demoAlt: string; demoHeight: number }>()

const playing = ref(false)
const copyState = ref<'' | 'copied' | 'manual'>('')
const urlField = ref<HTMLInputElement>()
const shareUrl = new URL(window.location.pathname, window.location.origin).href

async function share() {
  copyState.value = await copyText(shareUrl) ? 'copied' : 'manual'
  if (copyState.value === 'manual') {
    await nextTick()
    urlField.value?.focus()
    urlField.value?.select()
  }
}
</script>
