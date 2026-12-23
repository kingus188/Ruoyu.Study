<template>
  <!-- Docked beside the conversation on wide windows, a floating card on narrower desktops and a full page on phones. -->
  <section id="tutor-history-list" ref="panel" class="tutor-history" :class="{ 'is-docked': docked }" aria-label="该学生的对话历史" :aria-busy="!!historyAction">
    <header v-if="docked" class="tutor-history-head">
      <strong>对话历史</strong>
      <button type="button" class="tutor-history-toggle tutor-history-fold" aria-label="收起对话历史" title="收起对话历史" aria-expanded="true" aria-controls="tutor-history-list" @click="$emit('fold')">
        <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3.5" y="4.5" width="17" height="15" rx="3"/><path d="M9.5 4.5v15M16 9.5 13.5 12l2.5 2.5"/></svg>
      </button>
    </header>
    <button v-if="docked" type="button" class="tutor-history-new" data-tutor-new @click="$emit('fresh')">
      <svg width="17" height="17" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><path d="M12 5v14M5 12h14"/></svg>新对话
    </button>
    <div v-if="searchable" class="tutor-history-search">
      <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 4 4"/></svg>
      <input v-model="keyword" type="search" placeholder="搜索对话" aria-label="按标题搜索对话" autocomplete="off" @keydown.esc="clearKeyword">
    </div>
    <div class="tutor-history-list">
      <p v-if="historyError" class="ip-alert" role="alert">{{ historyError }} <button type="button" :disabled="!!historyAction" @click="refreshHistory">重新读取</button></p>
      <div v-if="historyAction === 'list' && !conversations.length" class="tutor-history-wait">
        <p class="tutor-sr" role="status">正在读取对话历史…</p>
        <i v-for="width in [78, 62, 84, 55]" :key="width" :style="{ width: `${width}%` }" aria-hidden="true"></i>
      </div>
      <p v-else-if="!conversations.length && !historyError" class="tutor-history-note">还没有保存的对话。</p>
      <p v-else-if="conversations.length && !historyGroups.length" class="tutor-history-note" role="status">没有标题包含“{{ keyword.trim() }}”的对话。</p>
      <template v-for="(group, index) in historyGroups" :key="`${index}:${group.label}`">
        <h3 class="tutor-history-group">{{ group.label }}</h3>
        <div v-for="item in group.items" :key="item.id" class="tutor-history-row" :class="{ 'is-current': item.id === conversationId, 'is-locked': busy && item.id !== conversationId }">
          <button type="button" class="tutor-history-item" :disabled="busy || historyAction === 'delete'" :aria-current="item.id === conversationId ? 'true' : undefined"
            :title="busy && item.id !== conversationId ? '回答结束或停止后，可以切换对话' : item.title" @click="$emit('open', item.id)">
            <span>{{ item.title }}</span><time :datetime="item.updatedAt" :title="exactLabel(item.updatedAt)">{{ historyTime(group.label, item.updatedAt) }}</time>
          </button>
          <button type="button" class="tutor-history-action" :aria-label="`删除对话：${item.title}`" title="删除" :disabled="!canDeleteConversation" @click="$emit('remove', item.id)">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M5 7h14M10 7V4.5h4V7M7 7l.8 12.5h8.4L17 7M10.5 11v5M13.5 11v5"/></svg>
          </button>
        </div>
      </template>
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed, ref } from 'vue'
import { clockLabel, exactLabel, momentLabel } from '@shared/utils/dateTime'
import type { useAiTutor } from '../composables/useAiTutor'

const props = defineProps<{ tutor: ReturnType<typeof useAiTutor>; docked: boolean }>()
defineEmits<{ fold: []; fresh: []; open: [id: string]; remove: [id: string] }>()
const { busy, conversations, conversationId, historyAction, historyError, refreshHistory, canDeleteConversation } = props.tutor

/** A handful of rows is quicker to scan than to search. */
const SEARCH_FROM = 7
const panel = ref<HTMLElement | null>(null), keyword = ref('')
defineExpose({ panel })
const searchable = computed(() => conversations.value.length >= SEARCH_FROM)
/** Escape empties the box first; only an empty box lets it fold the list. */
function clearKeyword(event: KeyboardEvent) {
  if (event.isComposing || !keyword.value) return
  event.preventDefault(); event.stopPropagation()
  keyword.value = ''
}
// Day buckets in the browser's local calendar; each row's tooltip keeps the exact moment.
/** Under 今天 and 昨天 the heading already names the day, so the row shows the time alone. */
const historyTime = (group: string, value: string) => group === '今天' || group === '昨天' ? clockLabel(value) : momentLabel(value)
const historyGroups = computed(() => {
  const now = new Date(), today = new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime(), day = 86_400_000
  const wanted = searchable.value ? keyword.value.trim().toLocaleLowerCase() : ''
  const groups: { label: string; items: typeof conversations.value }[] = []
  for (const item of conversations.value) {
    if (wanted && !item.title.toLocaleLowerCase().includes(wanted)) continue
    const time = new Date(item.updatedAt).getTime()
    const label = !Number.isFinite(time) ? '更早' : time >= today ? '今天' : time >= today - day ? '昨天' : time >= today - 6 * day ? '近 7 天' : '更早'
    const last = groups[groups.length - 1]
    if (last?.label === label) last.items.push(item)
    else groups.push({ label, items: [item] })
  }
  return groups
})
</script>

<style scoped>
.tutor-history { display: flex; flex-direction: column; min-height: 0; font-size: 13px; }
.tutor-history-list { flex: 1; min-height: 0; overflow-y: auto; overscroll-behavior-y: contain; scrollbar-width: thin; padding-bottom: 8px; }
.tutor-history-head { display: flex; align-items: center; justify-content: space-between; min-height: 40px; padding-left: 10px; }
.tutor-history-head strong { font-family: var(--font-display); font-size: 16px; font-weight: 600; letter-spacing: .04em; }
.tutor-history-fold { display: grid; place-items: center; width: 38px; height: 38px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-tertiary); cursor: pointer; transition: background-color .16s ease, color .16s ease; }
.tutor-history-fold:hover { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.tutor-history-new { display: flex; flex: none; align-items: center; justify-content: center; gap: 8px; min-height: 42px; margin: 8px 0 12px; border: 1px solid var(--tutor-tint-strong); border-radius: var(--radius-md); background: var(--tutor-tint); color: var(--color-brand); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; transition: background-color .16s ease, border-color .16s ease; }
.tutor-history-new:hover { border-color: var(--color-brand-lighter); background: var(--tutor-tint-strong); }
.tutor-history-search { position: relative; flex: none; margin-bottom: 6px; color: var(--color-text-tertiary); }
.tutor-history-search svg { position: absolute; left: 12px; top: 50%; transform: translateY(-50%); pointer-events: none; }
.tutor-history-search input { width: 100%; height: 38px; padding: 0 10px 0 35px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); font: inherit; font-size: 13px; transition: border-color .16s ease, box-shadow .16s ease; }
.tutor-history-search input::placeholder { color: var(--color-text-muted); }
.tutor-history-search input:focus { outline: none; border-color: var(--color-brand-lighter); box-shadow: 0 0 0 3px var(--tutor-ring); }
.tutor-history-group { margin: 16px 12px 4px; color: var(--color-text-tertiary); font-size: 11.5px; font-weight: 600; letter-spacing: .08em; }
.tutor-history-group:first-of-type { margin-top: 8px; }
.tutor-history-note { padding: 14px 10px; color: var(--color-text-tertiary); line-height: 1.7; overflow-wrap: anywhere; }
.tutor-history-wait { display: grid; gap: 22px; padding: 20px 10px; }
.tutor-history-wait i { height: 12px; border-radius: 6px; background: var(--color-surface-subtle); animation: tutor-wait 1.3s ease-in-out infinite alternate; }
.tutor-history-row { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; border-radius: var(--radius-md); transition: background-color .16s ease, opacity .16s ease; }
.tutor-history-row:hover, .tutor-history-row:focus-within { background: var(--color-surface-subtle); }
.tutor-history-row.is-current { background: var(--tutor-tint); }
.tutor-history-row.is-current::before { content: ''; position: absolute; left: 0; top: 11px; bottom: 11px; width: 3px; border-radius: 3px; background: var(--color-brand); }
.tutor-history-row.is-locked { opacity: .5; }
.tutor-history-item { display: flex; align-items: center; justify-content: space-between; gap: 12px; width: 100%; min-height: 44px; padding: 8px 4px 8px 12px; border: 0; border-radius: var(--radius-md); background: transparent; color: var(--color-text-primary); text-align: left; font: inherit; cursor: pointer; }
.tutor-history-item span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; font-size: 14px; }
.tutor-history-item time { flex: none; color: var(--color-text-tertiary); font-size: 12px; font-variant-numeric: tabular-nums; }
.tutor-history-item[aria-current="true"] span { font-weight: 600; color: var(--color-brand); }
.tutor-history-action { display: grid; place-items: center; width: 44px; height: 44px; border: 0; border-radius: var(--radius-sm); background: transparent; color: var(--color-text-tertiary); cursor: pointer; transition: opacity .16s ease, background-color .16s ease, color .16s ease; }
.tutor-history-action:hover:not(:disabled) { background: var(--color-accent-red-bg); color: var(--color-accent-red); }
.tutor-history-action:disabled { opacity: .45; }
button:disabled { cursor: default; }
/* The docked column is narrow: dates sit under the title instead of squeezing it. */
.is-docked .tutor-history-item { flex-direction: column; align-items: flex-start; justify-content: center; gap: 1px; min-height: 54px; }
.is-docked .tutor-history-item span { max-width: 100%; }
/* With a mouse, 删除 takes the timestamp's place on the hovered or focused row, so titles keep the full width. */
@media (hover: hover) and (pointer: fine) {
  .tutor-history-row { grid-template-columns: minmax(0, 1fr); }
  .tutor-history-item { padding-right: 12px; }
  .tutor-history-item time { transition: opacity .16s ease; }
  .tutor-history-action { position: absolute; top: 50%; right: 5px; width: 34px; height: 34px; transform: translateY(-50%); }
  .tutor-history-row:not(:hover, :focus-within) .tutor-history-action { opacity: 0; }
  .tutor-history:not(.is-docked) .tutor-history-row:is(:hover, :focus-within) time { opacity: 0; }
  .is-docked .tutor-history-row:is(:hover, :focus-within) .tutor-history-item { padding-right: 42px; }
}
@media (max-width: 1023px) {
  .tutor-history-search input { height: 44px; font-size: 16px; }
  .tutor-history-item { min-height: 56px; }
}
@media (max-width: 540px) {
  .tutor-history-item { flex-direction: column; align-items: flex-start; justify-content: center; gap: 2px; }
  .tutor-history-item span { max-width: 100%; font-size: 15px; }
}
.tutor-sr { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
@keyframes tutor-wait { from { opacity: .55; } to { opacity: 1; } }
@media (prefers-reduced-motion: reduce) { .tutor-history-wait i { animation: none; } }
</style>
