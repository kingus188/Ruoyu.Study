<template>
  <section class="composer" aria-labelledby="checkin-composer-title">
    <header class="composer-head">
      <div class="composer-heading">
        <h3 id="checkin-composer-title" class="composer-title">今日签到</h3>
        <p class="composer-note">{{ dateLabel }} · 照片选好后会自动上传</p>
      </div>
      <PhotoCount :count="draft.images.length" :limit="MAX_BATCH_COUNT" />
    </header>

    <div class="composer-field">
      <PhotoPicker :draft="draft" :limit="MAX_BATCH_COUNT" noun="照片" />
    </div>
  </section>
</template>

<script setup lang="ts">
import { computed } from 'vue'
import PhotoCount from './PhotoCount.vue'
import PhotoPicker from './PhotoPicker.vue'
import { MAX_BATCH_COUNT, type CheckInDraft } from '@/composables/useHomeworkSubmission'

const props = defineProps<{ draft: CheckInDraft, date: string }>()

const dateLabel = computed(() => {
  const parts = props.date.split('-')
  return parts.length === 3 ? `${Number(parts[1])}月${Number(parts[2])}日` : props.date
})
</script>

<style scoped src="../styles/submit-composer.css"></style>
