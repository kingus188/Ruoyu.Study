<template>
  <div ref="reader" class="report-reader" :class="{ outlined: headings.length }">
    <aside v-if="headings.length" aria-label="分析目录">
      <details ref="outline" :open="wide">
        <summary>目录 <span>{{ headings.length }}</span></summary>
        <button v-for="title in headings" :key="title.target" type="button"
          :style="{ paddingInlineStart: Math.min(3, (title.level || 1) - 1) * 12 + 6 + 'px' }"
          @click="jump(title.target)">{{ plain(title) }}</button>
      </details>
    </aside>
    <article class="reading" aria-label="试卷分析正文"><Body /></article>
  </div>
</template>

<script setup lang="ts">
import { computed, h, nextTick, onBeforeUnmount, ref, type VNodeChild } from 'vue'
import { render } from '@/utils/reportMath'
import type { ReportNode, ReportView } from '../../types/examReport'
import { subjectName } from '../../utils/examArchive'

const props = defineProps<{ report: ReportView }>()
const emit = defineEmits<{ page: [position: number] }>()
const reader = ref<HTMLElement>()
const outline = ref<HTMLDetailsElement>()
const media = window.matchMedia('(min-width: 900px)')
const wide = ref(media.matches)
function resize() { wide.value = media.matches }
media.addEventListener('change', resize)
onBeforeUnmount(() => media.removeEventListener('change', resize))
function flatten(nodes: ReportNode[]): ReportNode[] {
  return nodes.flatMap(n => [n, ...flatten(n.children ?? [])])
}
const headings = computed(() => flatten(props.report.document.blocks).filter(n => n.kind === 'heading'))
function plain(n: ReportNode): string {
  return n.text ?? (n.children ?? []).map(plain).join('')
}
function jump(id?: string) {
  if (!id) return
  if (!wide.value && outline.value) outline.value.open = false
  void nextTick(() => {
    const target = reader.value?.querySelector<HTMLElement>('#' + CSS.escape(id))
    target?.focus({ preventScroll: true })
    target?.scrollIntoView({ block: 'start' })
  })
}

type Correction = { question: string; answer?: string; explanation?: string }
type Score = { earned?: number; maximum?: number; label?: string; a?: number; maxA?: number; b?: number; maxB?: number }
function score(s: Score) { return (s.earned ?? '待核实') + ' / ' + (s.maximum ?? '待核实') }
function correction(item: Correction) {
  return h('section', { class: 'correction' }, [
    h('strong', item.question || '请对照原卷'), h('p', '参考答案　' + (item.answer || '待核实')),
    item.explanation ? h('p', item.explanation) : null,
  ])
}
const tags: Record<string, string> = {
  paragraph: 'p', 'ordered-list': 'ol', list: 'ul', item: 'li', quote: 'blockquote', 'table-header': 'tr',
  'table-row': 'tr', cell: 'td', strong: 'strong', emphasis: 'em', rule: 'hr', break: 'br',
}
const labels: Record<string, string> = { important: '重点', 'mistake-reason': '错因分析', answer: '参考答案', suggestion: '提分建议' }
function node(n: ReportNode): VNodeChild {
  const children = n.kind === 'table' ? [] : (n.children ?? []).map(node)
  const text = n.text ?? ''
  switch (n.kind) {
    case 'text': return text
    case 'space': return ' '
    case 'heading': return h('h' + Math.max(2, Math.min(6, (n.level ?? 1) + 1)), { id: n.target, tabindex: -1 }, children)
    case 'link': return h('button', { type: 'button', onClick: () => jump(n.target?.slice(1)) }, children)
    case 'image':
    case 'exam-page':
    case 'annotated-page': {
      const page = props.report.sources.originals.find(p => p.id === n.target)
      if (!page) return '原卷页不可用'
      const label = n.kind === 'image' ? plain(n) : n.kind === 'annotated-page' ? '查看批注' : '查看原卷'
      return h('button', { class: 'page-link', type: 'button', onClick: () => emit('page', page.position) },
        (label || '查看原图') + ' · 第 ' + page.position + ' 页 ↗')
    }
    case 'checkbox': return h('input', { disabled: true, type: 'checkbox', checked: n.value === true })
    case 'code': return h('code', text)
    case 'code-block': return h('pre', text)
    case 'table': return h('div', { class: 'table-wrap', tabindex: 0 }, [h('table', n.children?.map(row =>
      h('tr', row.children?.map(cell => h(row.kind === 'table-header' ? 'th' : 'td', cell.children?.map(node))))))])
    case 'callout': return h('section', { class: ['callout', n.target] }, [h('strong', labels[n.target ?? ''] ?? '提示'), ...children])
    case 'page-break': return h('hr', { class: 'page-break' })
    case 'exam-info': {
      const info = n.value as { title?: string; date?: string; subject: number }
      return h('p', [info.title, subjectName(info.subject), info.date].filter(Boolean).join(' · '))
    }
    case 'exam-score': return h('p', { class: 'report-score' }, '卷面成绩　' + score(n.value as Score))
    case 'score-breakdown': return h('p', (n.value as Score[] | undefined)?.map(s => s.label + ' 卷 ' + score(s)).join('　') || '未记录分卷成绩')
    case 'mistake': return correction(n.value as Correction)
    case 'mistake-list': {
      const items = n.value as Correction[]
      return items.length ? h('div', items.map(correction)) : h('p', '本卷没有已确认的错题。')
    }
    case 'math':
    case 'display-math':
      return h('span', { class: 'formula', key: text + n.line, onVnodeMounted(v) {
        render(text, v.el as HTMLElement, { displayMode: n.kind === 'display-math', trust: false,
          throwOnError: false, maxSize: 20, maxExpand: 500, strict: 'error' })
      } })
    default: return Object.prototype.hasOwnProperty.call(tags, n.kind) ? h(tags[n.kind], children) : '暂不支持此内容'
  }
}
const Body = () => props.report.document.blocks.map(node)
</script>

<style scoped>
.report-reader { display: grid; align-items: start; min-width: 0; gap: 14px; }
aside { min-width: 0; color: var(--ink-soft); }
summary { cursor: pointer; font-weight: 600; padding: 12px 6px; }
summary span { color: var(--ink-muted); font-variant-numeric: tabular-nums; margin-left: 5px; }
aside button, .reading :deep(button) { font: inherit; color: var(--color-brand); cursor: pointer; background: transparent; border: 0; text-align: left; overflow-wrap: anywhere; }
aside button { width: 100%; font-size: 14px; min-height: 42px; line-height: 1.5; }
aside button:hover, .reading :deep(button:hover) { text-decoration: underline; }
.reading { min-width: 0; color: var(--ink); font-size: 16px; line-height: 1.85; overflow-wrap: anywhere; }
.reading :deep(:is(h2,h3,h4,h5,h6)) { scroll-margin-top: 84px; font-family: var(--font-display); line-height: 1.45; margin: 1.3em 0 .5em; }
.reading :deep(> :first-child) { margin-top: 0; }
.reading :deep(p) { margin: .6em 0; }
.reading :deep(.report-score) { font-size: 18px; color: var(--color-brand); font-weight: 650; }
.reading :deep(.callout), .reading :deep(blockquote) { border-left: 3px solid var(--color-brand); padding: 12px 16px; background: var(--paper); margin: 16px 0; }
.reading :deep(.mistake-reason) { border-color: var(--color-accent-red); }
.reading :deep(.callout > strong:first-child) { display: block; margin-bottom: 4px; }
.reading :deep(.correction) { white-space: pre-wrap; border-top: 1px solid var(--line); padding: 12px 0; }
.reading :deep(.page-link) { min-height: 40px; padding: 4px 12px; background: var(--paper); border-radius: var(--radius-md); }
.reading :deep(.formula), .reading :deep(.table-wrap), .reading :deep(pre) { display: block; max-width: 100%; overflow: auto; }
.reading :deep(.formula) { display: inline-block; vertical-align: middle; }
.reading :deep(table) { border-collapse: collapse; min-width: 100%; }
.reading :deep(:is(td,th)) { padding: 6px 12px; text-align: left; border: 1px solid var(--line); }
.reading :deep(th) { background: var(--paper); }
.reading :deep(hr) { border: 0; border-top: 1px solid var(--line); margin-block: 24px; }
.reading :deep(.page-break) { border-top-style: dashed; }
@media (min-width: 900px) {
  .outlined { grid-template-columns: minmax(140px, 22%) minmax(0, 1fr); gap: 28px; }
  aside { position: sticky; top: 72px; max-height: 70svh; overflow: auto; }
}
</style>
