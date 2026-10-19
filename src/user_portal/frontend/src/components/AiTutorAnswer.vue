<template>
  <div class="tutor-answer" v-html="html"></div>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import 'katex/dist/katex.min.css'
import { renderTutorAnswer } from '../utils/tutorMarkdown'

const props = defineProps<{ content: string }>()
const html = computed(() => renderTutorAnswer(props.content))
</script>

<style scoped>
.tutor-answer { min-width: 0; max-width: 100%; overflow-wrap: anywhere; }
.tutor-answer :deep(p), .tutor-answer :deep(ul), .tutor-answer :deep(ol), .tutor-answer :deep(blockquote), .tutor-answer :deep(pre), .tutor-answer :deep(table) { margin: .75em 0; }
.tutor-answer :deep(> :first-child) { margin-top: 0; }
.tutor-answer :deep(> :last-child) { margin-bottom: 0; }
.tutor-answer :deep(h1), .tutor-answer :deep(h2), .tutor-answer :deep(h3), .tutor-answer :deep(h4), .tutor-answer :deep(h5), .tutor-answer :deep(h6) { font-family: var(--font-sans); font-size: 1.1em; font-weight: 600; line-height: 1.6; margin: 1em 0 .4em; }
.tutor-answer :deep(ul), .tutor-answer :deep(ol) { padding-inline-start: 1.6em; }
.tutor-answer :deep(li + li) { margin-top: .3em; }
.tutor-answer :deep(blockquote) { padding-inline-start: 1em; border-inline-start: 2px solid var(--color-border); color: var(--color-text-secondary); }
.tutor-answer :deep(code) { font-size: .9em; padding: .1em .3em; border-radius: 4px; background: var(--color-surface-subtle); }
.tutor-answer :deep(pre) { max-width: 100%; overflow-x: auto; padding: .75em 1em; border-radius: 8px; background: var(--color-surface-subtle); white-space: pre; }
.tutor-answer :deep(pre code) { padding: 0; background: transparent; }
.tutor-answer :deep(table) { display: block; max-width: 100%; overflow-x: auto; border-collapse: collapse; }
.tutor-answer :deep(th), .tutor-answer :deep(td) { padding: .35em .7em; border: 1px solid var(--color-border); text-align: start; }
.tutor-answer :deep(hr) { border: 0; border-top: 1px solid var(--color-border); margin: 1em 0; }
.tutor-answer :deep(.katex) { display: inline-block; max-width: 100%; padding: .15em 0; overflow-x: auto; overflow-y: hidden; vertical-align: middle; font-size: 1.1em; }
.tutor-answer :deep(.katex-display) { max-width: 100%; padding: .25em 0; overflow-x: auto; overflow-y: hidden; }
.tutor-answer :deep(.katex-display > .katex) { max-width: none; overflow: visible; }
.tutor-answer :deep(.katex-error) { white-space: pre-wrap; overflow-wrap: anywhere; }
</style>
