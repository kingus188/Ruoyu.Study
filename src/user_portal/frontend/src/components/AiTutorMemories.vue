<template>
  <section class="memories" aria-label="该学生的辅导记忆" :aria-busy="busy">
    <header><strong>辅导记忆</strong><div><button type="button" :disabled="busy" @click="refresh">刷新</button><button type="button" @click="$emit('close')">关闭</button></div></header>
    <p class="hint">事实来自学生自述；推断可能有误，可随时更正或删除。</p>
    <p v-if="busy" role="status">正在处理…</p><p v-if="error" role="alert">{{ error }}</p>
    <p v-if="loaded && !items.length">还没有辅导记忆。完整回答保存后，会按需要提炼。</p>
    <article v-for="item in items" :key="item.id">
      <template v-if="editing === item.id">
        <label>记忆内容<textarea v-model="content" :disabled="busy" rows="3" /></label>
        <label>性质<select v-model="kind" class="ip-select" :disabled="busy"><option value="fact">事实（学生自述）</option><option value="inference">推断（待验证）</option></select></label>
        <div><button type="button" :disabled="busy" @click="saveEdit(item)">保存更正</button><button type="button" :disabled="busy" @click="editing = null">取消</button></div>
      </template>
      <template v-else>
        <p>{{ item.content }}</p>
        <small>{{ item.kind === 'fact' ? '事实' : '推断' }} · {{ item.provenance === 'user-correction' ? '用户更正' : '对话提炼' }} · <time :datetime="item.updatedAt" :title="exactLabel(item.updatedAt)">{{ momentLabel(item.updatedAt) }}</time></small>
        <blockquote v-if="item.sourceQuote">来源原文：{{ item.sourceQuote }}</blockquote>
        <button v-if="item.sourceConversationId" type="button" @click="$emit('source', item.sourceConversationId)">查看来源对话</button>
        <div v-if="deleting === item.id" role="group" aria-label="确认删除记忆"><span>删除这条记忆？</span><button type="button" :disabled="busy" @click="deleteItem(item)">确认删除</button><button type="button" :disabled="busy" @click="deleting = null">取消</button></div>
        <div v-else><button type="button" :disabled="busy" @click="edit(item)">更正</button><button type="button" :disabled="busy" @click="deleting = item.id; editing = null">删除</button></div>
      </template>
    </article>
  </section>
</template>

<script setup lang="ts">
import { onMounted, ref, toRef, watch } from 'vue'
import { useTutorMemories, type TutorMemory } from '../composables/useTutorMemories'
import { useAuth } from '../composables/useAuth'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
const props = defineProps<{ sessionKey: string | null; studentId: string | null }>()
defineEmits<{ close: []; source: [id: string] }>()
const { apiFetch } = useAuth()
const { items, busy, error, loaded, refresh, save, remove } = useTutorMemories(toRef(props, 'sessionKey'), toRef(props, 'studentId'), apiFetch)
const editing = ref<string | null>(null), deleting = ref<string | null>(null), content = ref(''), kind = ref<TutorMemory['kind']>('fact')
function edit(item: TutorMemory) { editing.value = item.id; deleting.value = null; content.value = item.content; kind.value = item.kind }
async function saveEdit(item: TutorMemory) { if (await save(item, content.value, kind.value)) editing.value = null }
async function deleteItem(item: TutorMemory) { if (await remove(item)) deleting.value = null }
watch(() => [props.sessionKey, props.studentId], () => { editing.value = null; deleting.value = null; content.value = ''; void refresh() })
onMounted(refresh)
</script>

<style scoped>
.memories { flex: none; max-height: 50%; overflow: auto; width: 100%; max-width: 760px; margin-inline: auto; padding: 12px 16px; border-bottom: 1px solid var(--color-border); font-size: 13px; }
header, header div { display: flex; align-items: center; justify-content: space-between; gap: 8px; }
article { padding-block: 12px; border-top: 1px solid var(--color-border); }
p, blockquote { white-space: pre-wrap; overflow-wrap: anywhere; line-height: 1.7; }
.hint, small, blockquote { color: var(--color-text-secondary); }
blockquote { margin: 8px 0; padding-left: 10px; border-left: 2px solid var(--color-border); }
button { min-height: 40px; padding: 4px 10px; margin: 4px 4px 0 0; border: 1px solid var(--color-border-hover); border-radius: var(--radius-md); background: transparent; color: var(--color-text-primary); font: inherit; cursor: pointer; }
button:disabled { opacity: .5; cursor: default; }
label { display: grid; gap: 4px; margin-bottom: 8px; }
textarea, select { width: 100%; padding: 8px; border: 1px solid var(--color-border); border-radius: var(--radius-sm); background: var(--color-surface); color: var(--color-text-primary); font: inherit; }
textarea { resize: vertical; }
:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
</style>
