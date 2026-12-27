<template>
  <section class="rp-layout" aria-label="调整排版">
    <div class="rp-row rp-layout-head">
      <h3 ref="heading" tabindex="-1">调整排版</h3>
      <slot />
      <button v-if="adjusted" class="rp-flat rp-end" @click="emit('reset')">全部恢复</button>
    </div>
    <ol ref="list" class="rp-layout-list" role="list">
      <li v-for="(item, i) in items" :key="item.id" :class="{ 'is-open': open.includes(item.id) }">
        <button
          class="rp-plain rp-layout-row"
          :aria-expanded="open.includes(item.id)"
          :aria-label="'第 ' + (i + 1) + ' 题排版，' + layoutSummary(item, questions[item.id])"
          @click="toggle(item.id)"
        >
          <i aria-hidden="true">{{ i + 1 }}</i>
          <span class="rp-grow">
            <strong>{{ questions[item.id]?.content || '图片题目' }}</strong>
            <span class="rp-muted ip-facts"
              ><span v-for="fact in layoutFacts(item, questions[item.id])" :key="fact.text" :class="{ 'is-adjusted': fact.adjusted }">{{ fact.text }}</span></span
            >
          </span>
          <span class="ip-chevron" aria-hidden="true"></span>
        </button>
        <div v-if="open.includes(item.id)" class="rp-layout-fields" role="group" :aria-label="'第 ' + (i + 1) + ' 题'">
          <div v-for="field in fieldsOf(item)" :key="field.key" class="rp-layout-field">
            <div class="rp-grow">
              <span>{{ field.name }}</span>
              <!-- One line in every state, so neither a change nor a mistake shifts the controls below it. -->
              <span v-if="invalid?.key === field.key" class="rp-field-error" role="alert"
                >{{ field.picture ? '请填 1–182，已还原' : '请填非负数，已还原' }}</span>
              <small v-else-if="typing?.held && typing.key === field.key" class="rp-muted">松开后更新</small>
              <button v-else-if="field.value !== field.standard" class="rp-flat rp-reset"
                :aria-label="field.name + '恢复默认 ' + field.standard + ' 毫米'" @click="restore(item, field, $event)">
                恢复默认 {{ field.standard }}
              </button>
              <small v-else class="rp-muted">默认值</small>
            </div>
            <div class="rp-stepper">
              <button class="rp-flat" title="减 5 mm，按住连续减" :aria-label="field.name + '减少 5 毫米'" :aria-disabled="field.value <= field.min"
                @pointerdown="hold(item, field, -5, $event)" @click="tap(item, field, -5)"><PracticeIcon name="minus" /></button>
              <label><input
                :aria-label="field.name + '（毫米）'"
                type="text" inputmode="decimal" autocomplete="off"
                :title="String(field.value).length > 6 ? field.value + ' mm' : undefined"
                :aria-invalid="invalid?.key === field.key"
                :value="typing?.key === field.key ? typing.text : field.value"
                @input="typing = { key: field.key, text: ($event.target as HTMLInputElement).value }"
                @blur="typing = undefined"
                @change="type(item, field, $event)"
                @keydown="onKey(item, field, $event)"
              /><span aria-hidden="true">mm</span></label>
              <button class="rp-flat" title="加 5 mm，按住连续加" :aria-label="field.name + '增加 5 毫米'" :aria-disabled="field.value >= field.max"
                @pointerdown="hold(item, field, 5, $event)" @click="tap(item, field, 5)"><PracticeIcon name="plus" /></button>
            </div>
          </div>
          <label class="rp-layout-field">
            <span class="rp-grow">另起一页<small v-if="!i" class="rp-muted">第 1 题总在页首</small></span>
            <input type="checkbox" :disabled="!i && !item.breakBefore" :checked="item.breakBefore" @change="emit('edit', item, { breakBefore: !item.breakBefore })" />
          </label>
        </div>
      </li>
    </ol>
  </section>
</template>
<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue'
import PracticeIcon from './PracticeIcon.vue'
import { answerSpace, isAdjusted, layoutFacts, layoutSummary, pictureWidth, type Choice, type Question } from './practice'
/** The checked questions in print order; the one opened last is kept in view. */
const props = defineProps<{ items: Choice[]; questions: Record<string, Question>; open: string[] }>()
const emit = defineEmits<{ edit: [Choice, Partial<Choice>]; reset: []; 'update:open': [string[]] }>()
interface Field {
  key: string
  name: string
  value: number
  standard: number
  min: number
  max: number
  picture?: string
}
const adjusted = computed(() => props.items.some((item) => isAdjusted(item, props.questions[item.id])))
function fieldsOf(item: Choice): Field[] {
  const question = props.questions[item.id]
  const pictures = question?.pictures || []
  return [
    { key: item.id + ':space', name: '作答留白', value: answerSpace(item, question), standard: question?.answerSpaceMm ?? 0, min: 0, max: Infinity },
    ...pictures.map((picture, n) => ({
      key: item.id + ':' + picture.key,
      name: pictures.length > 1 ? '图 ' + (n + 1) + ' 宽度' : '图片宽度',
      value: pictureWidth(item, picture),
      standard: picture.printWidthMm,
      min: 1,
      max: 182,
      picture: picture.key,
    })),
  ]
}
/** An invalid width or answer space is reported beside its own field, where the user is looking. */
const invalid = ref<{ key: string }>()
/** What is being typed. The panel also redraws when an earlier edit finishes, which must not put the old value back. */
const typing = ref<{ key: string; text: string; held?: boolean }>()
watch(typing, (now) => now && (invalid.value = undefined))
let invalidTimer: number | undefined
function reject(field: Field) {
  invalid.value = { key: field.key }
  // The value is already back to a valid one, so the notice only has to be read, not resolved.
  clearTimeout(invalidTimer)
  invalidTimer = window.setTimeout(() => (invalid.value = undefined), 6000)
}
onBeforeUnmount(() => clearTimeout(invalidTimer))
/** null, or the catalog value itself, goes back to the default. */
function set(item: Choice, field: Field, value: number | null) {
  invalid.value = undefined
  const own = value === field.standard ? null : value
  if (!field.picture) return emit('edit', item, { spaceMm: own })
  const widths = { ...item.pictureWidthsMm }
  if (own === null) delete widths[field.picture]
  else widths[field.picture] = own
  emit('edit', item, { pictureWidthsMm: Object.keys(widths).length ? widths : null })
}
const tenth = (value: number) => Math.round(value * 10) / 10
const limited = (field: Field, value: number) => tenth(Math.min(field.max, Math.max(field.min, value)))
/** Where a stepper starts from: what stands in the field, also when it was typed and not taken over yet. */
function standing(field: Field) {
  const typed = typing.value?.key === field.key ? read(typing.value.text) : NaN
  return Number.isNaN(typed) ? field.value : limited(field, typed)
}
function step(item: Choice, field: Field, by: number, from = field.value) {
  const value = limited(field, from + by)
  if (value !== field.value) set(item, field, value)
  return value
}
/** Held down, a button keeps counting in the field and saves the result once, on release. */
let held = false
function hold(item: Choice, field: Field, by: number, event: PointerEvent) {
  held = false
  if (event.button) return
  let value = standing(field),
    timer = window.setTimeout(function count() {
      held = true
      value = limited(field, value + by)
      typing.value = { key: field.key, text: String(value), held: true }
      timer = window.setTimeout(count, 120)
    }, 450)
  const ends = ['pointerup', 'pointercancel', 'blur']
  const release = () => {
    clearTimeout(timer)
    ends.forEach((name) => window.removeEventListener(name, release))
    if (!held) return
    typing.value = undefined
    // Leaving the field may have saved what was typed since the press began, so compare with what holds now.
    const now = props.items.find((x) => x.id === item.id),
      own = now && fieldsOf(now).find((x) => x.key === field.key)
    if (now && own && value !== own.value) set(now, own, value)
    window.setTimeout(() => (held = false)) // After the click that ends the same press.
  }
  ends.forEach((name) => window.addEventListener(name, release))
}
function tap(item: Choice, field: Field, by: number) {
  if (held) return
  // A touch screen leaves the keyboard in the field, so the typed value may not have been taken over yet.
  const from = standing(field)
  typing.value = undefined
  step(item, field, by, from)
}
/** The button goes with the override it removes; the keyboard stays on the same field. */
function restore(item: Choice, field: Field, event: MouseEvent) {
  const row = (event.currentTarget as HTMLElement | null)?.closest?.('.rp-layout-field')
  set(item, field, null)
  row?.querySelector<HTMLElement>('.rp-stepper button')?.focus()
}
/** Up and down step by 1 mm, with Shift by 5. Escape first takes back what is being typed. */
function onKey(item: Choice, field: Field, event: KeyboardEvent) {
  const input = event.target as HTMLInputElement
  if (event.key === 'Escape' && input.value !== String(field.value)) {
    event.preventDefault()
    typing.value = undefined
    input.value = String(field.value)
    return
  }
  const way = { ArrowUp: 1, ArrowDown: -1 }[event.key]
  if (!way) return
  event.preventDefault()
  const typed = read(input.value)
  typing.value = undefined
  input.value = String(step(item, field, way * (event.shiftKey ? 5 : 1), Number.isNaN(typed) ? field.value : typed))
}
const read = (text: string) => {
  const raw = text.trim().replace(/[０-９．]/g, (c) => String.fromCharCode(c.charCodeAt(0) - 0xfee0))
  return /^\d+(\.\d+)?$|^\.\d+$/.test(raw) ? Number(raw) : NaN
}
/**
 * Reads a typed millimetre value. The fields are text inputs (numeric keypad via inputmode) so a mouse
 * wheel or trackpad over a focused field cannot change the value behind the user's back and trigger a
 * save and a new layout. An empty or invalid entry is rejected rather than read as 0.
 */
function type(item: Choice, field: Field, event: Event) {
  const input = event.target as HTMLInputElement
  const value = tenth(read(input.value))
  typing.value = undefined
  if (!(value >= field.min && value <= field.max)) {
    // Set by hand as well: the bound value has not changed, so nothing else would replace the entry.
    input.value = String(field.value)
    reject(field)
    return
  }
  input.value = String(value)
  invalid.value = undefined
  // The same value written another way (80.0, ０８０) changes nothing, so nothing is saved or regenerated.
  if (value !== field.value) set(item, field, value)
}
const list = ref<HTMLElement>(),
  heading = ref<HTMLElement>()
// 全部恢复 leaves with the last override; without this the keyboard would start over at the top of the dialog.
watch(adjusted, (now) => {
  if (!now && typeof document !== 'undefined' && document.activeElement === document.body) heading.value?.focus()
}, { flush: 'post' })
/** Brings the controls of the question opened last into view, moving no further than they need. */
function reveal(smooth = false) {
  const view = list.value,
    last = props.open[props.open.length - 1],
    row = view?.children?.[props.items.findIndex((item) => item.id === last)]
  if (!view?.getBoundingClientRect || !row) return
  const area = view.getBoundingClientRect(),
    own = row.getBoundingClientRect()
  let by = own.top < area.top ? own.top - area.top : Math.max(0, Math.min(own.bottom + 8 - area.bottom, own.top - area.top))
  // Half a line at the top edge would look like a drawing error: start on a whole one where there is room.
  if (by)
    for (const each of view.querySelectorAll('.rp-layout-row, .rp-layout-field')) {
      const line = each.getBoundingClientRect(),
        rest = line.bottom - by - area.top
      if (line.top - by < area.top - 0.5 && rest > 0.5 && by + rest <= own.top - area.top + 0.5) by += rest
    }
  const calm = !smooth || window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  if (by) view.scrollBy?.({ top: by, behavior: calm ? 'auto' : 'smooth' })
}
/** Questions open and close on their own: closing the last one would pull the rows from under the pointer. */
function toggle(id: string) {
  emit('update:open', props.open.includes(id) ? props.open.filter((x) => x !== id) : [...props.open, id])
}
watch(() => props.open, (now, was) => {
  invalid.value = undefined
  if (now.length > was.length) reveal(true) // Closing one leaves everything else where it is.
}, { flush: 'post' })
// The dialog around this panel only opens once its content is mounted.
onMounted(() => nextTick(() => reveal()))
defineExpose({ focus: () => list.value?.querySelector<HTMLElement>('.is-open .rp-layout-row')?.focus({ preventScroll: true }) })
</script>
