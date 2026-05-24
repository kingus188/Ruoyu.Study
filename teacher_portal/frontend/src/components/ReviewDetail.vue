<template>
  <div class="review-detail-wrapper">
    <div v-if="isLoading" class="loading-state">
      <div class="global-spinner"></div>
      <span>加载中...</span>
    </div>

    <template v-else>
      <div class="review-header">
        <button class="back-btn" @click="$emit('back')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><polyline points="15 18 9 12 15 6"/></svg>
          返回列表
        </button>
        <div class="review-summary">
          <span class="summary-total">共 {{ items.length }} 道题</span>
          <span class="summary-pending" v-if="pendingCount > 0">{{ pendingCount }} 道待审核</span>
          <span class="summary-confirmed">{{ confirmedCount }} 道已确认</span>
          <span class="summary-rejected" v-if="rejectedCount > 0">{{ rejectedCount }} 道已驳回</span>
        </div>
      </div>

      <div class="original-images" v-if="originalImageUrls.length > 0">
        <div class="section-label">原始图片</div>
        <div class="image-grid">
          <div v-for="(url, idx) in originalImageUrls" :key="idx" class="image-thumb" @click="previewImage(idx)">
            <img :src="url" alt="原始图片" loading="lazy" />
          </div>
        </div>
      </div>

      <div class="items-list">
        <div v-for="item in items" :key="item.id" class="item-card" :class="'status-' + item.reviewStatus">
          <div class="item-header">
            <span class="item-status-tag" :class="'tag-' + item.reviewStatus">{{ item.reviewStatusName }}</span>
          </div>

          <div class="item-regions" v-if="item.sourceRegions.length > 0">
            <div v-for="(region, rIdx) in item.sourceRegions" :key="rIdx" class="region-thumb" @click="previewRegionImage(region.sourceImagePath)">
              <img :src="getImageUrl(region.sourceImagePath, 'small')" alt="题目图片" loading="lazy" />
            </div>
          </div>

          <div v-if="item.reviewComment" class="item-review-comment">
            审核备注：{{ item.reviewComment }}
          </div>

          <div v-if="item.reviewStatus === 1" class="item-actions">
            <button class="btn btn-reject" @click="reviewItem(item.id, 3)">驳回</button>
            <button class="btn btn-confirm" @click="reviewItem(item.id, 2)">确认</button>
          </div>
        </div>
      </div>

      <div class="review-footer">
        <button class="btn btn-complete" :disabled="pendingCount > 0 || isCompleting" @click="completeReview">
          <span v-if="isCompleting">处理中...</span>
          <span v-else>完成审核</span>
        </button>
      </div>
    </template>

    <ImageViewer
      v-model:visible="viewerVisible"
      :images="viewerImages"
      :initial-index="viewerInitialIndex"
      @close="viewerVisible = false"
    />
  </div>
</template>

<script setup lang="ts">
import { ref, computed, onMounted, watch } from 'vue'
import { useAuth } from '@/composables/useAuth'
import { useToast } from '@/composables/useToast'
import ImageViewer from './ImageViewer.vue'
import type { MistakeItemReview } from '@/types'

const props = defineProps<{ sourceUploadId: string | null }>()
const emit = defineEmits<{ back: []; completed: [] }>()

const { apiFetch, resolveImageUrl } = useAuth()
const { showToast } = useToast()

const items = ref<MistakeItemReview[]>([])
const isLoading = ref(false)
const isCompleting = ref(false)
const viewerVisible = ref(false)
const viewerImages = ref<string[]>([])
const viewerInitialIndex = ref(0)

const pendingCount = computed(() => items.value.filter(i => i.reviewStatus === 1).length)
const confirmedCount = computed(() => items.value.filter(i => i.reviewStatus === 2).length)
const rejectedCount = computed(() => items.value.filter(i => i.reviewStatus === 3).length)

const originalImageUrls = computed(() => {
  const paths = new Set<string>()
  items.value.forEach(item => {
    item.sourceRegions.forEach(r => paths.add(r.sourceImagePath))
  })
  return Array.from(paths).map(p => getImageUrl(p, 'medium'))
})

const getImageUrl = (path: string, size: string) => {
  return resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) || ''
}

const loadDetail = async () => {
  if (!props.sourceUploadId) return
  isLoading.value = true
  try {
    const response = await apiFetch(`/api/mistake/review-detail/${props.sourceUploadId}`)
    const result = await response.json()
    if (result.success) {
      items.value = result.items || []
    }
  } catch {
    showToast('加载失败', 'warning')
  } finally {
    isLoading.value = false
  }
}

const previewImage = (idx: number) => {
  const paths = Array.from(new Set(items.value.flatMap(i => i.sourceRegions.map(r => r.sourceImagePath))))
  viewerImages.value = paths.map(p => getImageUrl(p, 'large'))
  viewerInitialIndex.value = idx
  viewerVisible.value = true
}

const previewRegionImage = (path: string) => {
  const paths = Array.from(new Set(items.value.flatMap(i => i.sourceRegions.map(r => r.sourceImagePath))))
  const idx = paths.indexOf(path)
  viewerImages.value = paths.map(p => getImageUrl(p, 'large'))
  viewerInitialIndex.value = idx >= 0 ? idx : 0
  viewerVisible.value = true
}

const reviewItem = async (id: string, status: number) => {
  try {
    const response = await apiFetch('/api/mistake/review-item', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ id, reviewStatus: status }),
    })
    const result = await response.json()
    if (result.success) {
      showToast(status === 2 ? '已确认' : '已驳回', 'success')
      loadDetail()
    } else {
      showToast(result.message || '操作失败', 'warning')
    }
  } catch {
    showToast('操作失败', 'warning')
  }
}

const completeReview = async () => {
  if (!props.sourceUploadId) return
  isCompleting.value = true
  try {
    const response = await apiFetch('/api/mistake/complete-review', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ sourceUploadId: props.sourceUploadId }),
    })
    const result = await response.json()
    if (result.success) {
      showToast('审核完成', 'success')
      emit('completed')
    } else {
      showToast(result.message || '操作失败', 'warning')
    }
  } catch {
    showToast('操作失败', 'warning')
  } finally {
    isCompleting.value = false
  }
}

watch(() => props.sourceUploadId, (newVal) => {
  if (newVal) loadDetail()
})

onMounted(() => { if (props.sourceUploadId) loadDetail() })
</script>

<style scoped>
.review-detail-wrapper {
  width: min(720px, 92vw);
  display: flex;
  flex-direction: column;
  gap: 16px;
}

.loading-state {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  padding: 48px 20px;
  gap: 12px;
  color: var(--color-text-muted);
  font-size: 13px;
}

.review-header {
  display: flex;
  align-items: center;
  justify-content: space-between;
  flex-wrap: wrap;
  gap: 8px;
}

.back-btn {
  display: flex;
  align-items: center;
  gap: 6px;
  padding: 8px 14px;
  background: var(--color-surface-subtle);
  border: none;
  border-radius: var(--radius-md);
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
}

.back-btn:active { transform: scale(0.96); }

.review-summary {
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
  color: var(--color-text-muted);
}

.summary-total strong { color: var(--color-text-primary); }
.summary-pending { color: var(--color-accent-orange); font-weight: 600; }
.summary-confirmed { color: var(--color-accent-green); }
.summary-rejected { color: var(--color-text-muted); }

.section-label {
  font-size: 13px;
  font-weight: 600;
  color: var(--color-text-secondary);
  margin-bottom: 8px;
}

.image-grid {
  display: flex;
  gap: 8px;
  overflow-x: auto;
  padding-bottom: 4px;
}

.image-thumb {
  width: 80px;
  height: 80px;
  flex-shrink: 0;
  border-radius: var(--radius-md);
  overflow: hidden;
  cursor: pointer;
  border: 1px solid var(--color-border-subtle);
}

.image-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.items-list {
  display: flex;
  flex-direction: column;
  gap: 12px;
}

.item-card {
  padding: 16px;
  background: var(--color-surface-elevated);
  border: 1px solid var(--color-border-subtle);
  border-radius: var(--radius-lg);
  transition: all 0.25s var(--ease-out-expo);
}

.item-card.status-2 { border-left: 3px solid var(--color-accent-green); }
.item-card.status-3 { border-left: 3px solid var(--color-text-muted); opacity: 0.7; }

.item-header {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 10px;
  flex-wrap: wrap;
}

.item-number {
  font-size: 14px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.item-status-tag {
  display: inline-flex;
  align-items: center;
  padding: 2px 8px;
  border-radius: var(--radius-full);
  font-size: 11px;
  font-weight: 600;
}

.tag-1 { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }
.tag-2 { background: var(--color-accent-green-bg); color: var(--color-accent-green); }
.tag-3 { background: var(--color-surface-subtle); color: var(--color-text-muted); }

.item-regions {
  display: flex;
  gap: 8px;
  margin-bottom: 10px;
  overflow-x: auto;
}

.region-thumb {
  width: 120px;
  height: 80px;
  flex-shrink: 0;
  border-radius: var(--radius-md);
  overflow: hidden;
  border: 1px solid var(--color-border-subtle);
  cursor: pointer;
}

.region-thumb img {
  width: 100%;
  height: 100%;
  object-fit: cover;
}

.item-review-comment {
  font-size: 12px;
  color: var(--color-text-muted);
  padding: 8px 10px;
  background: var(--color-surface-subtle);
  border-radius: var(--radius-sm);
  margin-bottom: 8px;
}

.item-actions {
  display: flex;
  gap: 10px;
  justify-content: flex-end;
}

.btn {
  height: 40px;
  padding: 0 20px;
  border: none;
  border-radius: var(--radius-md);
  font-size: 14px;
  font-weight: 500;
  cursor: pointer;
  transition: all 0.25s var(--ease-out-expo);
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  -webkit-tap-highlight-color: transparent;
}

.btn-reject {
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  border: 1px solid var(--color-border);
}

.btn-reject:active { transform: scale(0.96); }

.btn-confirm {
  background: var(--color-brand);
  color: #ffffff;
}

.btn-confirm:active { transform: scale(0.97); }

.btn-complete {
  width: 100%;
  height: 52px;
  background: var(--color-brand);
  color: #ffffff;
  font-size: 15px;
  box-shadow: 0 1px 2px rgba(41, 37, 36, 0.08);
}

.btn-complete:active:not(:disabled) { transform: scale(0.97); }
.btn-complete:disabled { opacity: 0.5; cursor: not-allowed; }

.review-footer {
  padding-top: 8px;
}
</style>
