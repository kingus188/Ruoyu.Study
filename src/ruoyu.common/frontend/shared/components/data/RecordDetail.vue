<template>
  <BaseDrawer :visible="visible" max-width="520px" drawer-class="detail-drawer" @close="handleClose">
    <template #header>
      <CloseButton variant="floating" @click="handleClose" />
    </template>

    <SkeletonCard v-if="loading" variant="detail" media :count="2" />

    <p v-else-if="error" class="ip-alert detail-error" role="alert">{{ error }} <button type="button" @click="$emit('retry')">重试</button></p>
    <div v-else-if="record" class="detail-content">
      <div class="detail-main">
        <RecordPhotoGallery
          ref="gallery"
          v-if="imageUrls.length"
          :key="displayRecord.id"
          v-model:index="photo"
          :images="imageUrls"
          :thumbnails="thumbnailUrls"
          @preview="$emit('open-preview', imageUrls, $event)"
        />

        <div class="detail-info">
          <div class="detail-meta-list">
            <MistakeRecap :record="displayRecord" reviewer>
              <template #metadata>
                <span>{{ [displayRecord.subjectName || displayRecord.subject, displayRecord.gradeName || displayRecord.grade].filter(Boolean).join(' · ') }}</span>
                <time :datetime="displayRecord.createdAt" :title="exactLabel(displayRecord.createdAt)">{{ momentLabel(displayRecord.createdAt) }}</time>
              </template>
            </MistakeRecap>
            <slot name="practice" />
          </div>
        </div>
      </div>
    </div>
  </BaseDrawer>
</template>

<script setup lang="ts">
import MistakeRecap from '@shared/components/data/MistakeRecap.vue'
import RecordPhotoGallery from '@shared/components/data/RecordPhotoGallery.vue'
import { computed, ref, toRef, watch } from 'vue'
import type { RecordItem } from '@/types'
import { exactLabel, momentLabel } from '@shared/utils/dateTime'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import { useBackClose } from '@shared/composables/useBackClose'
import SkeletonCard from '@shared/components/common/SkeletonCard.vue'

const props = defineProps<{
  visible: boolean
  record: RecordItem | null
  detailData: RecordItem | null
  error?: string
  loading: boolean
  /** Picture shown in the viewer over this record; the photo here follows it. */
  previewIndex?: number
}>()

const emit = defineEmits<{
  retry: []
  close: []
  'open-preview': [urls: string[], index: number]
}>()

const displayRecord = computed<RecordItem>(() => {
  return props.detailData || props.record || {} as RecordItem
})

const photo = ref(0)
const gallery = ref<InstanceType<typeof RecordPhotoGallery> | null>(null)
defineExpose({ resume: () => gallery.value?.resume() })
watch(() => displayRecord.value.id, () => { photo.value = 0 })
watch(() => props.previewIndex, index => { if (index !== undefined && index < imageUrls.value.length) photo.value = index })

const imageUrls = computed(() => {
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

const thumbnailUrls = computed(() => {
  if (props.detailData?.thumbnailUrls) return props.detailData.thumbnailUrls
  if (props.detailData?.imageUrls) return props.detailData.imageUrls
  if (props.record?.thumbnailUrl) return [props.record.thumbnailUrl]
  if (props.record?.imageUrl) return [props.record.imageUrl]
  return []
})

const handleClose = () => {
  emit('close')
}
useBackClose(toRef(props, 'visible'), handleClose)
</script>

<style>
/* BaseDrawer teleports to <body>, so scoped :deep() rules never reach its container;
   these rules are global and keyed by this drawer's class instead. */
.drawer-overlay > .drawer-container.detail-drawer {
  max-height: 85vh;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-header {
  padding: 12px 12px 0;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-handle {
  margin-bottom: 0;
  border-radius: 100px;
}

.drawer-overlay > .drawer-container.detail-drawer .drawer-body {
  padding: 12px 20px max(20px, env(safe-area-inset-bottom));
}

@media (min-width: 768px) {
  .drawer-overlay > .drawer-container.detail-drawer {
    border-radius: var(--radius-xl);
    max-height: 90vh;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-handle {
    display: none;
  }
}

@media (min-width: 1024px) {
  .drawer-overlay > .drawer-container.detail-drawer {
    width: min(1100px, calc(100vw - 48px));
    max-width: none;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-header {
    padding: 12px 12px 0;
  }
  .drawer-overlay > .drawer-container.detail-drawer .drawer-body {
    padding: 0 20px 20px;
  }
}
</style>

<style scoped>
/* The close button floats over the drawer's top corner; the alert starts below it. */
.detail-error { margin: 40px 0 8px; }
.detail-main {
  display: flex;
  flex-direction: column;
}


.detail-info {
  padding: 0 4px;
}

@media (min-width: 768px) {
  .detail-info {
    min-width: 0;
    padding: 0;
    overflow-wrap: anywhere;
  }
}

.detail-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 12px;
  flex-wrap: wrap;
  gap: 8px;
}

@media (min-width: 1024px) {
  .detail-header {
    margin-bottom: 20px;
  }
}


.detail-tags {
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  margin-top: 16px;
}

.detail-tags .tag {
  padding: 4px 12px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-sm);
  font-size: 12px;
  color: var(--color-text-tertiary);
}

@media (min-width: 1024px) {
  .detail-tags {
    gap: 10px;
  }
  .detail-tags .tag {
    padding: 5px 14px;
    font-size: 13px;
    border-radius: 10px;
  }
}
.detail-tags-row {
  display: flex;
  gap: 8px;
  align-items: center;
}

.detail-time {
  font-size: 13px;
  color: var(--color-text-muted);
}

@media (min-width: 1024px) {
  .detail-time {
    font-size: 14px;
  }
}

.detail-meta-list {
  display: grid;
  grid-template-columns: minmax(0, 1fr);
  gap: 10px;
  margin-bottom: 16px;
}

@media (min-width: 1024px) {
  .detail-meta-list {
    gap: 12px;
    margin-bottom: 24px;
  }
}

.detail-meta-item {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 10px 12px;
  background: var(--color-surface);
  border-radius: 10px;
}

@media (min-width: 1024px) {
  .detail-meta-item {
    padding: 12px 14px;
    border-radius: var(--radius-md);
  }
}

.detail-meta-label {
  font-size: 11px;
  color: var(--color-text-muted);
  font-weight: 500;
}

.detail-meta-value {
  font-size: 13px;
  color: var(--color-brand);
  font-weight: 600;
}

@media (min-width: 1024px) {
  .detail-meta-value {
    font-size: 14px;
  }
}
</style>
