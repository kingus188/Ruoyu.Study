<template>
  <section class="composer" aria-labelledby="checkin-composer-title">
    <header class="composer-head">
      <h3 id="checkin-composer-title" class="composer-title">今日签到</h3>
      <p class="composer-note">{{ dateLabel }} · 照片选好后会自动上传</p>
    </header>

    <div class="composer-field">
      <div class="field-label">
        <span>签到照片</span>
        <span class="field-hint"><b>{{ draft.images.length }}</b> / {{ MAX_BATCH_COUNT }} 张</span>
      </div>

      <div class="source-row">
        <button type="button" class="source-btn" :disabled="isFull || draft.isSubmitting" @click="cameraInputRef?.click()">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <path d="M23 19a2 2 0 0 1-2 2H3a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4l2-3h6l2 3h4a2 2 0 0 1 2 2z"/>
            <circle cx="12" cy="13" r="4"/>
          </svg>
          <span>拍照</span>
        </button>
        <button type="button" class="source-btn" :disabled="isFull || draft.isSubmitting" @click="albumInputRef?.click()">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.6" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
            <rect x="3" y="3" width="18" height="18" rx="2" ry="2"/>
            <circle cx="8.5" cy="8.5" r="1.5"/>
            <polyline points="21 15 16 10 5 21"/>
          </svg>
          <span>相册</span>
        </button>
      </div>

      <UploadThumbGrid
        v-if="draft.images.length"
        class="checkin-grid"
        :items="draft.images"
        :can-add="false"
        :disabled="draft.isSubmitting"
        @remove="draft.removeImage"
        @retry="draft.retryUpload"
      />

      <input ref="cameraInputRef" type="file" accept="image/*" capture="environment" class="file-input" @change="handleFileChange" />
      <input ref="albumInputRef" type="file" accept="image/*" multiple class="file-input" @change="handleFileChange" />
    </div>
  </section>
</template>

<script setup lang="ts">
import { ref, computed } from 'vue'
import UploadThumbGrid from './UploadThumbGrid.vue'
import { MAX_BATCH_COUNT, type CheckInDraft } from '@/composables/useHomeworkSubmission'

const props = defineProps<{ draft: CheckInDraft, date: string }>()

const cameraInputRef = ref<HTMLInputElement | null>(null)
const albumInputRef = ref<HTMLInputElement | null>(null)
const isFull = computed(() => props.draft.images.length >= MAX_BATCH_COUNT)

const dateLabel = computed(() => {
  const parts = props.date.split('-')
  return parts.length === 3 ? `${Number(parts[1])}月${Number(parts[2])}日` : props.date
})

const handleFileChange = (e: Event) => {
  const input = e.target as HTMLInputElement
  const files = Array.from(input.files || [])
  input.value = ''
  props.draft.addFiles(files)
}
</script>

<style scoped src="../styles/submit-composer.css"></style>
<style scoped>
.source-row {
  display: flex;
  gap: 10px;
}

.source-btn {
  flex: 1;
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 52px;
  padding: 12px;
  border: 1.5px dashed var(--color-border-hover);
  border-radius: 12px;
  background: var(--color-surface-subtle);
  color: var(--color-text-primary);
  font-family: inherit;
  font-size: 15px;
  font-weight: 600;
  cursor: pointer;
  transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart), color 0.2s var(--ease-out-quart);
}

.source-btn svg {
  color: var(--color-brand);
}

.source-btn:hover:not(:disabled) {
  border-color: var(--color-brand);
  background: color-mix(in srgb, var(--color-brand) 5%, var(--color-surface));
}

.source-btn:disabled {
  opacity: 0.5;
  cursor: not-allowed;
}

.checkin-grid {
  margin-top: 12px;
}
</style>
