<template>
  <section class="composer" aria-labelledby="homework-composer-title">
    <header class="composer-head">
      <h3 id="homework-composer-title" class="composer-title">{{ draft.isAppending ? '继续上传' : '提交作业' }}</h3>
      <p v-if="draft.appendNote" class="composer-note">{{ draft.appendNote }}</p>
    </header>

    <div class="composer-field">
      <div class="field-label">
        <span>作业图片</span>
        <span class="field-hint">本次 <b>{{ draft.images.length }}</b> / {{ draft.maxBatchCount }} 张</span>
      </div>

      <div
        class="upload-area"
        :class="{ 'is-dragover': isDragOver }"
        @dragenter.prevent="handleDragEnter"
        @dragover.prevent
        @dragleave="handleDragLeave"
        @drop.prevent="handleDrop"
      >
        <button
          v-if="draft.images.length === 0"
          type="button"
          class="dropzone"
          :disabled="draft.isSubmitting || draft.maxBatchCount === 0"
          @click="chooseFiles"
        >
          <span class="dropzone-icon" aria-hidden="true">
            <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round">
              <path d="M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2z"/>
              <circle cx="12" cy="13" r="4"/>
            </svg>
          </span>
          <span class="dropzone-title">拍照或选择图片</span>
          <span class="dropzone-hint">单次最多 {{ draft.maxBatchCount }} 张<span class="dropzone-drag">，也可以把图片拖到这里</span></span>
        </button>
        <UploadThumbGrid
          v-else
          :items="draft.images"
          :start-number="draft.existingImageCount + 1"
          :can-add="draft.images.length < draft.maxBatchCount"
          :disabled="draft.isSubmitting"
          @add="chooseFiles"
          @remove="draft.removeImage"
          @retry="draft.retryUpload"
        />
        <input ref="fileInputRef" type="file" accept="image/*" multiple class="file-input" @change="handleFileChange" />
      </div>
      <p v-if="draft.isAppending" class="quota-note">提交后本作业共 {{ draft.existingImageCount + draft.images.length }} / {{ MAX_TOTAL_COUNT }} 张</p>
    </div>

    <div class="composer-field">
      <div class="field-label">
        <label for="homework-composer-comments">备注<span class="label-optional">（可选）</span></label>
        <span class="field-hint" :class="{ 'is-near-limit': draft.comments.length >= COMMENT_WARN_LENGTH }">
          {{ draft.comments.length }} / {{ MAX_COMMENT_LENGTH }}
        </span>
      </div>
      <textarea
        id="homework-composer-comments"
        v-model="draft.comments"
        class="comments-input"
        :placeholder="draft.isAppending ? '留空则保留原来的备注' : '比如哪道题不确定，想请老师重点看看'"
        rows="3"
        :maxlength="MAX_COMMENT_LENGTH"
        :disabled="draft.isSubmitting"
      ></textarea>
    </div>
  </section>
</template>

<script setup lang="ts">
import { ref } from 'vue'
import UploadThumbGrid from './UploadThumbGrid.vue'
import { MAX_TOTAL_COUNT, MAX_COMMENT_LENGTH, COMMENT_WARN_LENGTH, type NormalDraft } from '@/composables/useHomeworkSubmission'

const props = defineProps<{ draft: NormalDraft }>()

const fileInputRef = ref<HTMLInputElement | null>(null)
const isDragOver = ref(false)
let dragDepth = 0

const chooseFiles = () => fileInputRef.value?.click()

const handleFileChange = (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || [])
  input.value = ''
  props.draft.addFiles(files)
}

// Desktop browsers can drop pictures onto the upload area; the same limits apply.
const handleDragEnter = () => {
  if (props.draft.isSubmitting) return
  dragDepth++
  isDragOver.value = true
}

const handleDragLeave = () => {
  dragDepth = Math.max(0, dragDepth - 1)
  if (dragDepth === 0) isDragOver.value = false
}

const handleDrop = (e: DragEvent) => {
  dragDepth = 0
  isDragOver.value = false
  if (props.draft.isSubmitting) return
  props.draft.addFiles(Array.from(e.dataTransfer?.files ?? []))
}
</script>

<style scoped src="../styles/submit-composer.css"></style>
<style scoped>
.upload-area {
  border-radius: 12px;
  transition: box-shadow 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart);
}

.upload-area.is-dragover {
  background: color-mix(in srgb, var(--color-brand) 6%, transparent);
  box-shadow: 0 0 0 2px var(--color-brand);
}

/* Empty state: one large target that reads as the first step. */
.dropzone {
  width: 100%;
  min-height: 152px;
  padding: 20px 16px;
  border: 1.5px dashed var(--color-border-hover);
  border-radius: 12px;
  background: var(--color-surface-subtle);
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 6px;
  cursor: pointer;
  color: var(--color-text-secondary);
  font-family: inherit;
  transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart);
}

.dropzone:hover:not(:disabled),
.dropzone:focus-visible {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 5%, var(--color-surface));
  outline: none;
}

.dropzone:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.dropzone-icon {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  width: 48px;
  height: 48px;
  margin-bottom: 4px;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-brand) 12%, var(--color-surface));
  color: var(--color-brand);
}

.dropzone-title {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.dropzone-hint {
  font-size: 12px;
  color: var(--color-text-muted);
}

/* Dragging only makes sense with a mouse. */
.dropzone-drag {
  display: none;
}

@media (hover: hover) and (pointer: fine) {
  .dropzone-drag {
    display: inline;
  }
}

.quota-note {
  margin: 8px 0 0;
  font-size: 12px;
  color: var(--color-text-muted);
  font-variant-numeric: tabular-nums;
}

.label-optional {
  font-weight: 400;
  color: var(--color-text-muted);
}

.comments-input {
  display: block;
  width: 100%;
  box-sizing: border-box;
  padding: 10px 12px;
  border: 1px solid var(--color-border);
  border-radius: 10px;
  background: var(--color-surface);
  color: var(--color-text-primary);
  font-size: 14px;
  line-height: 1.6;
  resize: vertical;
  font-family: inherit;
  min-height: 84px;
  transition: border-color 0.2s var(--ease-out-quart), box-shadow 0.2s var(--ease-out-quart);
}

.comments-input:focus {
  outline: none;
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent);
}

.comments-input:disabled {
  opacity: 0.7;
}
</style>
