<template>
  <div class="picker" :class="{ 'is-inline': inline }" @focusout="onBlur">
    <div v-if="modelValue" class="picked">
      <span class="cx-avatar" :class="avatarTone(modelValue.id)" aria-hidden="true">{{ modelValue.name.slice(0, 1) }}</span>
      <span class="picked-copy"><strong>{{ modelValue.name }}</strong><small v-if="modelValue.grade">{{ gradeLabel(modelValue.grade) }}</small></span>
      <button type="button" class="round-btn" :disabled="disabled" :aria-label="`取消选择${modelValue.name}`" title="取消选择" @click="clear">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
      </button>
    </div>
    <template v-else>
      <svg class="search-icon" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 4 4"/></svg>
      <input
        ref="input"
        v-model="query"
        class="cx-input"
        type="search"
        role="combobox"
        autocomplete="off"
        aria-autocomplete="list"
        :placeholder="placeholder"
        :aria-label="label"
        :aria-expanded="open"
        :aria-controls="listId"
        :aria-activedescendant="open && options[active] ? `${listId}-${active}` : undefined"
        :aria-keyshortcuts="hotkey"
        :disabled="disabled"
        @keydown="onKeydown"
        @focus="open = query.trim() !== ''"
      >
      <button v-if="query" type="button" class="round-btn" aria-label="清除" @click="clear">
        <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
      </button>
      <kbd v-else-if="hotkey" class="hotkey" aria-hidden="true">{{ hotkey }}</kbd>
    </template>

    <div v-show="open && !modelValue" :id="listId" class="options" role="listbox" :aria-label="label">
      <p v-if="failure" class="note is-bad" role="alert">{{ failure }}</p>
      <p v-else-if="searching && !options.length" class="note">正在查找…</p>
      <p v-else-if="!options.length" class="note">没有找到“{{ query.trim() }}”，换个名字试试</p>
      <button
        v-for="(s, i) in options"
        :id="`${listId}-${i}`"
        :key="s.id"
        type="button"
        role="option"
        class="option"
        :class="{ 'is-active': i === active }"
        :aria-selected="i === active"
        :disabled="s.id === excludeId"
        tabindex="-1"
        @mousedown.prevent
        @mouseenter="active = i"
        @click="pick(s)"
      >
        <span class="cx-avatar" :class="avatarTone(s.id)" aria-hidden="true">{{ s.name.slice(0, 1) }}</span>
        <span class="option-copy"><strong>{{ s.name }}</strong><small>{{ gradeLabel(s.grade) }} · <span class="cx-mono">{{ s.id.slice(0, 8) }}</span></small></span>
        <small v-if="s.id === excludeId" class="option-tag">当前学生</small>
      </button>
    </div>
  </div>
</template>

<script setup lang="ts">
import { nextTick, onBeforeUnmount, ref, useId, watch } from 'vue'
import { avatarTone } from '@shared/composables/useConsoleCopy'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { gradeLabel, type StudentOption } from './mistakes'

/** Finds one student by name as the administrator types, and shows the choice as a removable token. */
const props = defineProps<{
  api: ConsoleApi
  modelValue: StudentOption | null
  label: string
  placeholder: string
  /** The key shown in the empty box; the page that owns the picker listens for it. */
  hotkey?: string
  /** A student who is listed but cannot be picked. */
  excludeId?: string
  /** Lays the matches out below the box instead of floating them over the page. */
  inline?: boolean
  disabled?: boolean
}>()
const emit = defineEmits<{ 'update:modelValue': [value: StudentOption | null] }>()

const SEARCH_DELAY = 250
const listId = useId()
const input = ref<HTMLInputElement | null>(null)
const query = ref('')
const options = ref<StudentOption[]>([])
const active = ref(-1)
const open = ref(false)
const searching = ref(false)
const failure = ref('')
let sequence = 0
let timer: ReturnType<typeof setTimeout> | undefined

const canPick = (i: number) => Boolean(options.value[i]) && options.value[i].id !== props.excludeId

watch(query, (value) => {
  clearTimeout(timer)
  sequence++
  failure.value = ''
  const name = value.trim()
  open.value = name !== ''
  searching.value = name !== ''
  if (!name) {
    options.value = []
    active.value = -1
    return
  }
  timer = setTimeout(() => { void find(name) }, SEARCH_DELAY)
})

async function find(name: string) {
  const current = ++sequence
  try {
    const result = await props.api.get<{ items: StudentOption[] }>(`/api/console/students?name=${encodeURIComponent(name)}`)
    if (current !== sequence) return
    options.value = result.items
    active.value = result.items.findIndex(s => s.id !== props.excludeId)
  } catch (e) {
    if (current !== sequence) return
    options.value = []
    active.value = -1
    failure.value = consoleErrorMessage(e)
  } finally {
    if (current === sequence) searching.value = false
  }
}

function pick(student: StudentOption) {
  query.value = ''
  open.value = false
  emit('update:modelValue', student)
}

async function clear() {
  query.value = ''
  if (props.modelValue) emit('update:modelValue', null)
  await nextTick()
  input.value?.focus()
}

function onKeydown(event: KeyboardEvent) {
  // Keys that confirm an input method's candidate are not for the list.
  if (event.isComposing) return
  if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
    if (!options.value.some((_, i) => canPick(i))) return
    event.preventDefault()
    open.value = true
    const step = event.key === 'ArrowDown' ? 1 : -1
    do active.value = (active.value + step + options.value.length) % options.value.length
    while (!canPick(active.value))
  } else if (event.key === 'Enter') {
    event.preventDefault()
    // While a newer name is still being looked up, the listed matches belong to the old one.
    if (open.value && !searching.value && canPick(active.value)) pick(options.value[active.value])
  } else if (event.key === 'Escape' && query.value) {
    // The first Esc empties the box; only the next one reaches a dialog around it.
    event.preventDefault()
    event.stopPropagation()
    query.value = ''
  }
}

function onBlur(event: FocusEvent) {
  const next = event.relatedTarget as Node | null
  if (!next || !(event.currentTarget as HTMLElement).contains(next)) open.value = false
}

onBeforeUnmount(() => {
  sequence++
  clearTimeout(timer)
})

defineExpose({ focus: () => { input.value?.focus(); input.value?.select() } })
</script>

<style scoped>
.picker {
  position: relative;
  min-width: 0;
}

.search-icon {
  position: absolute;
  top: 18px;
  left: 11px;
  color: var(--color-text-muted);
  transform: translateY(-50%);
  pointer-events: none;
}

.cx-input {
  width: 100%;
  padding-left: 33px;
  padding-right: 36px;
}

.cx-input::-webkit-search-cancel-button {
  display: none;
}

.round-btn {
  width: 22px;
  height: 22px;
  flex: none;
  display: grid;
  place-items: center;
  padding: 0;
  border: 0;
  border-radius: 50%;
  background: color-mix(in srgb, var(--ink) 8%, transparent);
  color: var(--color-text-secondary);
  cursor: pointer;
}

.round-btn:hover:not(:disabled) {
  background: color-mix(in srgb, var(--ink) 15%, transparent);
  color: var(--color-text-primary);
}

.round-btn:focus-visible {
  outline: 2px solid var(--color-brand);
  outline-offset: 1px;
}

.cx-input ~ .round-btn,
.hotkey {
  position: absolute;
  top: 18px;
  right: 8px;
  transform: translateY(-50%);
}

.hotkey {
  min-width: 20px;
  height: 20px;
  display: grid;
  place-items: center;
  border: 1px solid var(--color-border);
  border-bottom-width: 2px;
  border-radius: 5px;
  background: var(--paper);
  color: var(--color-text-muted);
  font-family: var(--font-mono);
  font-size: 11px;
  line-height: 1;
  pointer-events: none;
}

.cx-input:focus ~ .hotkey {
  opacity: 0;
}

/* ---------- The chosen student ---------- */

.picked {
  display: flex;
  align-items: center;
  gap: 8px;
  height: 36px;
  padding: 0 7px 0 5px;
  border: 1px solid color-mix(in srgb, var(--color-brand) 45%, transparent);
  border-radius: var(--radius-sm);
  background: color-mix(in srgb, var(--color-brand) 7%, var(--paper-high));
}

.picked .cx-avatar {
  width: 24px;
  height: 24px;
  font-size: 11.5px;
}

.picked-copy {
  flex: 1;
  display: flex;
  align-items: baseline;
  gap: 7px;
  min-width: 0;
  white-space: nowrap;
}

.picked-copy strong {
  overflow: hidden;
  font-size: 13.5px;
  font-weight: 600;
  text-overflow: ellipsis;
}

.picked-copy small {
  color: var(--color-text-tertiary);
  font-size: 12px;
}

/* ---------- Matches ---------- */

.options {
  position: absolute;
  top: calc(100% + 6px);
  right: 0;
  left: 0;
  z-index: 5;
  min-width: 240px;
  max-height: 300px;
  padding: 5px;
  overflow-y: auto;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-elevated);
}

.is-inline .options {
  position: static;
  max-height: 200px;
  margin-top: 6px;
  background: var(--paper-high);
  box-shadow: none;
}

.note {
  margin: 0;
  padding: 10px;
  color: var(--color-text-tertiary);
  font-size: 12.5px;
  line-height: 1.5;
}

.note.is-bad {
  color: var(--color-accent-red);
}

.option {
  display: flex;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 7px 8px;
  border: 0;
  border-radius: var(--radius-sm);
  background: transparent;
  color: inherit;
  font: inherit;
  text-align: left;
  cursor: pointer;
}

.option.is-active:not(:disabled) {
  background: color-mix(in srgb, var(--color-brand) 9%, transparent);
}

.option:disabled {
  cursor: not-allowed;
  opacity: 0.55;
}

.option .cx-avatar {
  width: 30px;
  height: 30px;
}

.option-copy {
  flex: 1;
  min-width: 0;
  line-height: 1.35;
}

.option-copy strong {
  display: block;
  font-size: 13.5px;
  font-weight: 600;
}

.option-copy small,
.option-tag {
  color: var(--color-text-tertiary);
  font-size: 12px;
}

@media (max-width: 640px) {
  /* 16px keeps iOS from zooming into the field. */
  .cx-input {
    height: 40px;
    font-size: 16px;
  }

  .search-icon,
  .cx-input ~ .round-btn {
    top: 20px;
  }

  .picked {
    height: 40px;
  }

  .hotkey {
    display: none;
  }
}
</style>
