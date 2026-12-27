<template>
  <main class="guide">
    <GuideBar>
      <button type="button" class="guide-bar-action" @click="share">
        <svg viewBox="0 0 24 24" width="15" height="15" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M10 13.5a4 4 0 0 0 5.7.3l3-3a4 4 0 0 0-5.7-5.7l-1.2 1.2M14 10.5a4 4 0 0 0-5.7-.3l-3 3a4 4 0 0 0 5.7 5.7l1.2-1.2"/></svg>
        复制分享链接
      </button>
    </GuideBar>
    <div class="share-state" role="status">
      <p v-if="copyState === 'copied'">分享链接已复制</p>
      <label v-else-if="copyState === 'manual'">请长按或选中下方链接复制
        <input ref="urlField" :value="shareUrl" readonly @focus="urlField?.select()">
      </label>
    </div>

    <div class="layout">
      <header>
        <a class="ip-back" href="/guides/index.html">使用指南</a>
        <h1>{{ guide.title }}</h1>
        <p class="intro">{{ guide.intro }}</p>
        <div class="start">
          <a class="start-link" :href="actionUrl">{{ guide.action }}</a>
          <p class="place"><span>位置</span><template v-for="(part, index) in guide.place" :key="part"><i v-if="index" aria-hidden="true">›</i>{{ part }}</template></p>
        </div>
      </header>
      <GuideWalkthrough ref="demo" v-model="current" class="demo" :frames="guide.frames" :gif="guide.gif" />
      <article :aria-label="`${guide.title}的步骤`"><slot /></article>
    </div>

    <footer>
      <div class="done">
        <p><strong>看完了？</strong>现在就去试一次。</p>
        <a class="start-link" :href="actionUrl">{{ guide.action }}</a>
      </div>
      <GuideCard v-for="other in others" :key="other.href" compact :guide="other" />
    </footer>
  </main>
</template>

<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, provide, ref } from 'vue'
import { copyText } from '@shared/utils/shareActions'
import { buildStudentLink } from '@shared/utils/studentLink'
import { GUIDES, type Guide } from '../../utils/guides'
import GuideBar from './GuideBar.vue'
import GuideCard from './GuideCard.vue'
import GuideWalkthrough from './GuideWalkthrough.vue'
import { WALKTHROUGH } from './walkthrough'

const props = defineProps<{ guide: Guide }>()

const current = ref(0)
const demo = ref<InstanceType<typeof GuideWalkthrough>>()
provide(WALKTHROUGH, { frames: props.guide.frames, current, open: index => demo.value?.open(index) })

const actionUrl = buildStudentLink(window.location.origin, { go: props.guide.go })
const others = computed(() => GUIDES.filter(item => item !== props.guide))

const copyState = ref<'' | 'copied' | 'manual'>('')
const urlField = ref<HTMLInputElement>()
const shareUrl = new URL(window.location.pathname, window.location.origin).href

let fade: ReturnType<typeof setTimeout> | undefined
onBeforeUnmount(() => clearTimeout(fade))

async function share() {
  clearTimeout(fade)
  copyState.value = await copyText(shareUrl) ? 'copied' : 'manual'
  if (copyState.value === 'copied') fade = setTimeout(() => { copyState.value = '' }, 4000)
  if (copyState.value === 'manual') {
    await nextTick()
    urlField.value?.focus()
    urlField.value?.select()
  }
}
</script>

<style scoped>
.guide { position: relative; width: 100%; max-width: 1080px; margin: 0 auto; padding: 0 clamp(16px, 4vw, 40px) max(56px, env(safe-area-inset-bottom)); }

.share-state { color: var(--color-brand); font-size: 13px; }
/* The confirmation sits under its button without moving the article. */
.share-state p { position: absolute; top: 66px; right: clamp(16px, 4vw, 40px); z-index: 1; padding: 6px 14px; border-radius: var(--radius-full); background: var(--tint-brand-strong); box-shadow: var(--shadow-hover); font-weight: 600; }
.share-state label { display: grid; gap: 6px; }
.share-state input { width: 100%; padding: 10px 12px; border: 1px solid var(--field-line); border-radius: var(--radius-md); background: var(--field-bg); color: var(--color-text-primary); font: 14px/1.5 var(--font-sans); }

header { grid-area: head; min-width: 0; }
h1 { margin-top: 4px; font-family: var(--font-display); font-size: clamp(27px, 4vw, 40px); font-weight: 600; letter-spacing: 0.03em; line-height: 1.35; text-wrap: balance; }
.intro { max-width: 38em; margin-top: 8px; color: var(--color-text-secondary); font-size: 15px; line-height: 1.75; }
.start { display: flex; flex-wrap: wrap; align-items: center; gap: 14px 20px; margin-top: 20px; }
.start-link {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-height: 46px;
  padding: 0 26px;
  border-radius: var(--radius-full);
  background: var(--color-brand);
  color: var(--color-on-brand);
  font-size: 15px;
  font-weight: 600;
  text-decoration: none;
  white-space: nowrap;
  box-shadow: 0 10px 22px -14px color-mix(in srgb, var(--color-brand) 80%, transparent);
  transition: background-color 0.2s var(--ease-out-quart);
}
.start-link:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.place { display: flex; flex-wrap: wrap; align-items: baseline; gap: 2px 7px; color: var(--color-text-secondary); font-size: 13.5px; line-height: 1.6; }
.place span { margin-right: 3px; color: var(--color-text-tertiary); }
.place i { color: var(--color-text-muted); font-style: normal; }

.layout { display: grid; grid-template-columns: minmax(0, 1fr) clamp(320px, 34vw, 372px); grid-template-rows: auto 1fr; grid-template-areas: "head demo" "steps demo"; gap: 40px clamp(32px, 5vw, 72px); align-items: start; padding-top: 6px; }
article { grid-area: steps; min-width: 0; }
.demo { grid-area: demo; }
/* The demo stays beside the text while the steps scroll, where all of it fits on screen. */
@media (min-width: 741px) and (min-height: 660px) { .demo { position: sticky; top: 20px; } }

footer { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 16px; margin-top: clamp(32px, 5vw, 56px); padding-top: 28px; border-top: 1px solid var(--color-border); }
.done { display: flex; flex-direction: column; align-items: flex-start; justify-content: center; gap: 16px; padding: 22px 26px; border-radius: var(--radius-xl); background: var(--tint-brand); color: var(--color-text-secondary); font-size: 15px; line-height: 1.6; }
.done strong { display: block; color: var(--color-text-primary); font-family: var(--font-display); font-size: 20px; font-weight: 600; letter-spacing: 0.02em; }

@media (hover: hover) { .start-link:hover { background: var(--color-brand-light); } }
@media (max-width: 740px) {
  .layout { grid-template-columns: minmax(0, 1fr); grid-template-rows: none; grid-template-areas: "head" "demo" "steps"; gap: 28px; }
  .demo { justify-self: center; width: 100%; max-width: 420px; }
  footer { grid-template-columns: minmax(0, 1fr); }
}
@media (max-width: 600px) {
  .start .start-link { width: 100%; }
  .done .start-link { width: 100%; }
}
</style>
