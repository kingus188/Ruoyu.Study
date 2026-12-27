<template>
  <section class="composer" aria-labelledby="homework-composer-title">
    <header class="composer-head">
      <div class="composer-heading">
        <h3 id="homework-composer-title" class="composer-title">{{ draft.isAppending ? '继续上传' : '提交作业' }}</h3>
        <p v-if="draft.appendNote" class="composer-note">{{ draft.appendNote }}</p>
      </div>
      <PhotoCount :count="draft.images.length" :limit="draft.maxBatchCount" />
    </header>

    <div class="composer-field">
      <PhotoPicker :draft="draft" :limit="draft.maxBatchCount" :start-number="draft.existingImageCount + 1" />
      <p v-if="draft.isAppending" class="quota-note">提交后本作业共 {{ draft.existingImageCount + draft.images.length }} / {{ MAX_TOTAL_COUNT }} 张</p>
    </div>

    <div class="composer-field">
      <div class="field-label">
        <label for="homework-composer-comments">给老师留言<span class="label-optional">（可选）</span></label>
        <span class="field-hint" :class="{ 'is-near-limit': draft.comments.length >= COMMENT_WARN_LENGTH }">
          {{ draft.comments.length }} / {{ MAX_COMMENT_LENGTH }}
        </span>
      </div>
      <textarea
        id="homework-composer-comments"
        v-model="draft.comments"
        class="comments-input"
        :placeholder="draft.isAppending ? '留空则保留原来的留言' : '比如哪道题不确定，想请老师重点看看'"
        rows="2"
        :maxlength="MAX_COMMENT_LENGTH"
        :disabled="draft.isSubmitting"
      ></textarea>
    </div>
  </section>
</template>

<script setup lang="ts">
import PhotoCount from './PhotoCount.vue'
import PhotoPicker from './PhotoPicker.vue'
import { MAX_TOTAL_COUNT, MAX_COMMENT_LENGTH, COMMENT_WARN_LENGTH, type NormalDraft } from '@/composables/useHomeworkSubmission'

defineProps<{ draft: NormalDraft }>()
</script>

<style scoped src="../styles/submit-composer.css"></style>
<style scoped>
.quota-note {
  margin: 10px 0 0;
  font-size: 12.5px;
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
  min-height: 66px;
  max-height: 220px;
  /* Grows with a longer message where the browser supports it. */
  field-sizing: content;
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
