<template>
  <div class="tutor-answer" :class="{ 'is-streaming': streaming }" @click="openSource">
    <div v-for="block in blocks" :key="block.id" class="tutor-answer-block" v-html="block.html"></div>
  </div>
</template>

<script setup lang="ts">
import { onUnmounted, shallowRef, watch } from 'vue'
import 'katex/dist/katex.min.css'
import { createTutorAnswerRenderer, type TutorAnswerBlock } from '../utils/tutorMarkdown'

const props = defineProps<{ content: string; streaming?: boolean }>()
const emit = defineEmits<{ source: [id: string] }>()
function openSource(event: MouseEvent) {
  const target = event.target instanceof Element ? event.target.closest<HTMLButtonElement>('button[data-tutor-mistake]') : null
  const id = target?.dataset.tutorMistake
  if (id && /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/.test(id)) emit('source', id)
}
const render = createTutorAnswerRenderer()
const blocks = shallowRef<TutorAnswerBlock[]>([])
let frame = 0
const draw = () => { frame = 0; blocks.value = render(props.content, { streaming: props.streaming }) }
// Fragments can arrive many times per frame; parse at most once per frame while streaming.
watch(() => [props.content, props.streaming], () => {
  if (!props.streaming) { cancelAnimationFrame(frame); draw() }
  else if (!frame) frame = requestAnimationFrame(draw)
}, { immediate: true })
onUnmounted(() => cancelAnimationFrame(frame))
</script>

<style scoped>
.tutor-answer { min-width: 0; max-width: 100%; overflow-wrap: anywhere; }
.tutor-answer-block { display: contents; }
.tutor-answer :deep(.tutor-mistake-source) { display: inline; color: var(--color-brand); font: inherit; text-decoration: underline; text-underline-offset: .2em; background: transparent; border: 0; padding: 0; cursor: pointer; }
.tutor-answer :deep(.tutor-mistake-source:focus-visible) { outline: 2px solid var(--color-brand); outline-offset: 3px; }
.tutor-answer :deep(p), .tutor-answer :deep(ul), .tutor-answer :deep(ol), .tutor-answer :deep(blockquote), .tutor-answer :deep(pre), .tutor-answer :deep(table) { margin: .75em 0; }
.tutor-answer :deep(h1), .tutor-answer :deep(h2), .tutor-answer :deep(h3), .tutor-answer :deep(h4), .tutor-answer :deep(h5), .tutor-answer :deep(h6) { font-family: var(--font-sans); font-size: 1.08em; font-weight: 650; line-height: 1.6; letter-spacing: .01em; margin: 1.35em 0 .45em; color: var(--color-text-primary); }
/* Steps are the landmarks of a solution: a short brand bar makes them easy to find while scrolling back. */
.tutor-answer :deep(:is(h1, h2, h3)) { position: relative; padding-inline-start: 14px; font-size: 1.12em; }
.tutor-answer :deep(:is(h1, h2, h3)::before) { content: ''; position: absolute; inset-inline-start: 0; top: .34em; width: 4px; height: .95em; border-radius: 2px; background: var(--color-brand); }
.tutor-answer :deep(strong) { font-weight: 650; color: var(--color-text-primary); }
.tutor-answer :deep(li::marker) { color: var(--color-brand-lighter); font-weight: 600; }
.tutor-answer :deep(.tutor-answer-block:first-child > :first-child) { margin-top: 0; }
.tutor-answer :deep(.tutor-answer-block:last-child > :last-child) { margin-bottom: 0; }
.tutor-answer :deep(ul), .tutor-answer :deep(ol) { padding-inline-start: 1.6em; }
.tutor-answer :deep(li + li) { margin-top: .3em; }
.tutor-answer :deep(blockquote) { padding: .55em 1em; border-inline-start: 3px solid var(--color-brand-lighter); border-radius: 0 12px 12px 0; background: var(--tint-brand); color: var(--color-text-secondary); }
.tutor-answer :deep(blockquote > :first-child) { margin-top: 0; }
.tutor-answer :deep(blockquote > :last-child) { margin-bottom: 0; }
.tutor-answer :deep(code) { font-size: .9em; padding: .1em .3em; border-radius: 4px; background: var(--color-surface-subtle); }
.tutor-answer :deep(pre) { max-width: 100%; overflow-x: auto; padding: .75em 1em; border: 1px solid var(--color-border-subtle); border-radius: 12px; background: var(--color-surface-subtle); white-space: pre; }
.tutor-answer :deep(pre code) { padding: 0; background: transparent; }
.tutor-answer :deep(table) { display: block; max-width: 100%; overflow-x: auto; border-collapse: collapse; }
.tutor-answer :deep(th), .tutor-answer :deep(td) { padding: .35em .7em; border: 1px solid var(--color-border); text-align: start; }
.tutor-answer :deep(th) { background: var(--color-surface-subtle); font-weight: 600; }
.tutor-answer :deep(hr) { border: 0; border-top: 1px solid var(--color-border); margin: 1em 0; }
.tutor-answer :deep(.katex) { display: inline-block; max-width: 100%; padding: .15em 0; overflow-x: auto; overflow-y: hidden; vertical-align: middle; font-size: 1.1em; }
.tutor-answer :deep(.katex-display) { max-width: 100%; margin: .9em 0; padding: .7em 1em; overflow-x: auto; overflow-y: hidden; border: 1px solid var(--color-border-subtle); border-radius: 12px; background: var(--color-surface-elevated); }
.tutor-answer :deep(.katex-display > .katex) { max-width: none; overflow: visible; }
.tutor-answer :deep(.katex-error) { white-space: pre-wrap; overflow-wrap: anywhere; }
/* A soft caret marks where the streamed reply is still being written. */
.tutor-answer.is-streaming :deep(.tutor-answer-block:last-child > :last-child:not(ul, ol, table, pre)::after),
.tutor-answer.is-streaming :deep(.tutor-answer-block:last-child > :is(ul, ol):last-child > li:last-child::after),
.tutor-answer.is-streaming:not(:has(.tutor-answer-block))::after { content: ''; display: inline-block; width: .5em; height: 1.05em; margin-inline-start: .15em; border-radius: 2px; background: var(--color-brand); vertical-align: -.15em; animation: tutor-caret 1s steps(2, start) infinite; }
@keyframes tutor-caret { to { visibility: hidden; } }
@media (prefers-reduced-motion: reduce) { .tutor-answer.is-streaming :deep(*::after) { animation: none !important; opacity: .55; } }
</style>
