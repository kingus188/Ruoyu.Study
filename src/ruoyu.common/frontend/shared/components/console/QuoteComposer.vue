<template>
  <div class="composer">
    <div class="modes" role="tablist" aria-label="添加激励语">
      <button
        v-for="m in MODES"
        :id="`quote-tab-${m.id}`"
        :key="m.id"
        type="button"
        role="tab"
        :aria-selected="mode === m.id"
        :aria-controls="`quote-panel-${m.id}`"
        :tabindex="mode === m.id ? 0 : -1"
        @click="mode = m.id"
        @keydown.left.prevent="switchMode"
        @keydown.right.prevent="switchMode"
      >{{ m.label }}</button>
    </div>

    <form v-if="mode === 'write'" id="quote-panel-write" class="pane" role="tabpanel" aria-labelledby="quote-tab-write" @submit.prevent="submit">
      <textarea
        ref="field"
        v-model="draft"
        class="cx-input lines-field"
        rows="3"
        :placeholder="`写一句，2–${maxLength} 个字。\n也可以粘贴多行，每行一句。`"
        aria-label="激励语"
        aria-describedby="quote-draft-status"
        @input="follow"
        @click="draft && follow()"
        @keyup="draft && follow()"
        @keydown.enter="onEnter"
      ></textarea>
      <p v-if="error" class="pane-error" role="alert">{{ error }}</p>
      <ul v-if="issues.length" class="issues">
        <li v-for="line in issues.slice(0, 3)" :key="line.row">{{ issueText(line) }}</li>
        <li v-if="issues.length > 3">还有 {{ issues.length - 3 }} 行也需要修改</li>
      </ul>
      <div class="pane-foot">
        <span id="quote-draft-status" class="status" :class="{ over: tooMany }">{{ status }}</span>
        <button type="submit" class="cx-btn cx-btn-primary" :disabled="busy || !ready.length || tooMany">
          {{ ready.length > 1 ? `加入 ${ready.length} 句` : '加入轮换' }}
        </button>
      </div>
    </form>

    <form v-else id="quote-panel-ai" class="pane" role="tabpanel" aria-labelledby="quote-tab-ai" @submit.prevent="emit('generate')">
      <p v-if="aiConfigured === false" class="unconfigured">
        <strong>还没有配置 AI 服务</strong>
        <span>配置好之后，可以在这里按主题生成候选。现在请用“自己写”添加。</span>
      </p>
      <template v-else>
        <input v-model="theme" class="cx-input theme" maxlength="60" placeholder="主题（可选），如：背单词、期末复习" aria-label="主题">
        <p v-if="error" class="pane-error" role="alert">{{ error }}</p>
        <div class="pane-foot">
          <div class="counts" role="group" aria-label="生成数量">
            <button v-for="n in [5, 10, 15, 20]" :key="n" type="button" class="cx-chip" :aria-pressed="count === n" @click="count = n">{{ n }} 句</button>
          </div>
          <button type="submit" class="cx-btn cx-btn-primary" :disabled="busy || generating || !aiConfigured">
            <span v-if="generating" class="spin" aria-hidden="true"></span>{{ generating ? '正在生成…' : '生成' }}
          </button>
        </div>
      </template>
    </form>
  </div>
</template>

<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { MAX_BATCH, lineAtCaret, parseDraft, type DraftLine } from '@shared/utils/loginQuotePool'

const props = defineProps<{
  /** Lines already in the pool, so repeats show before sending. */
  pooled: ReadonlySet<string>
  maxLength: number
  /** Unknown until the pool has loaded. */
  aiConfigured?: boolean
  busy: boolean
  generating: boolean
  error: string
}>()

const emit = defineEmits<{ add: [lines: DraftLine[]], generate: [], preview: [text: string] }>()
const mode = defineModel<'write' | 'ai'>('mode', { required: true })
const draft = defineModel<string>('draft', { required: true })
const theme = defineModel<string>('theme', { required: true })
const count = defineModel<number>('count', { required: true })

const MODES = [{ id: 'write', label: '自己写' }, { id: 'ai', label: 'AI 生成' }] as const
const field = ref<HTMLTextAreaElement | null>(null)

const lines = computed(() => parseDraft(draft.value, props.pooled, props.maxLength))
const ready = computed(() => lines.value.filter(line => !line.issue))
const tooMany = computed(() => ready.value.length > MAX_BATCH)
// A single short line is just being typed, so only the count shows.
const issues = computed(() => lines.value.filter(line => line.issue && !(line.issue === 'short' && lines.value.length === 1)))
const status = computed(() => {
  if (tooMany.value) return `一次最多加入 ${MAX_BATCH} 句`
  if (lines.value.length > 1) return `${lines.value.length} 行，${ready.value.length} 句可以加入`
  return `${lines.value[0]?.text.length ?? 0}/${props.maxLength}`
})

function issueText(line: DraftLine): string {
  const where = lines.value.length > 1 ? `第 ${line.row} 行` : '这句'
  if (line.issue === 'long') return `${where}有 ${line.text.length} 个字，最多 ${props.maxLength} 个`
  if (line.issue === 'short') return `${where}太短，至少 2 个字`
  return line.issue === 'pooled' ? `${where}已经在列表里` : `${where}和前面重复`
}

function follow() {
  emit('preview', lineAtCaret(draft.value, field.value?.selectionStart ?? draft.value.length))
}

/** Enter adds, Shift+Enter starts a new row; Enter that confirms an input method's candidate does neither. */
function onEnter(event: KeyboardEvent) {
  if (event.shiftKey || event.isComposing) return
  event.preventDefault()
  submit()
}

function submit() {
  if (props.busy || !ready.value.length || tooMany.value) return
  emit('add', lines.value)
}

function switchMode() {
  mode.value = mode.value === 'write' ? 'ai' : 'write'
  void nextTick(() => document.getElementById(`quote-tab-${mode.value}`)?.focus())
}
</script>

<style scoped>
.composer {
  padding: 0 16px 16px;
}

.modes {
  display: flex;
  gap: 20px;
  margin-bottom: 14px;
  border-bottom: 1px solid var(--color-border-subtle);
}

.modes button {
  height: 44px;
  margin-bottom: -1px;
  padding: 0;
  border: 0;
  border-bottom: 2px solid transparent;
  background: transparent;
  color: var(--color-text-tertiary);
  font: inherit;
  font-size: 13.5px;
  cursor: pointer;
  transition: color 0.15s ease, border-color 0.15s ease;
}

.modes button:hover { color: var(--color-text-primary); }

.modes button[aria-selected='true'] {
  border-bottom-color: var(--color-brand);
  color: var(--color-text-primary);
  font-weight: 600;
}

.modes button:focus-visible {
  border-radius: 4px;
  outline: 2px solid var(--color-brand);
  outline-offset: -4px;
}

.pane {
  display: grid;
  gap: 12px;
}

.lines-field {
  width: 100%;
  height: auto;
  min-height: 84px;
  max-height: 220px;
  padding: 10px 12px;
  field-sizing: content;
  font-size: 14px;
  line-height: 1.65;
  resize: vertical;
}

.theme {
  width: 100%;
  height: 40px;
}

.pane-foot {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
}

.status {
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  font-variant-numeric: tabular-nums;
}

.status.over,
.pane-error {
  color: var(--color-accent-red);
}

.pane-error {
  font-size: 13px;
  line-height: 1.6;
}

.issues {
  display: grid;
  gap: 2px;
  margin: 0;
  padding: 0;
  color: var(--color-accent-orange);
  font-size: 12.5px;
  line-height: 1.6;
  list-style: none;
}

.counts {
  display: flex;
  gap: 6px;
}

.counts .cx-chip {
  padding: 0 10px;
}

.unconfigured {
  display: grid;
  gap: 4px;
  padding: 6px 0 4px;
  color: var(--color-text-tertiary);
  font-size: 13px;
  line-height: 1.7;
}

.unconfigured strong {
  color: var(--color-text-primary);
  font-size: 13.5px;
  font-weight: 600;
}

.spin {
  width: 13px;
  height: 13px;
  border: 2px solid color-mix(in srgb, currentColor 35%, transparent);
  border-top-color: currentColor;
  border-radius: 50%;
  animation: quote-spin 0.8s linear infinite;
}

@keyframes quote-spin { to { transform: rotate(360deg); } }

@media (max-width: 640px) {
  .pane-foot .cx-btn { height: 42px; padding: 0 18px; }
  .counts .cx-chip { height: 36px; }
  /* 16px keeps iOS from zooming into the field. */
  .lines-field, .theme { font-size: 16px; }
}

@media (prefers-reduced-motion: reduce) {
  .spin { animation-duration: 2s; }
}
</style>
