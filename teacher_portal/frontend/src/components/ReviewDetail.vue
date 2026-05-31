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
            <span class="item-meta-tag">{{ item.subjectName }}</span>
            <span class="item-meta-tag">{{ item.gradeName }}</span>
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
            <div class="grade-selector">
              <select :value="selectedGrades[item.id] ?? item.grade" @change="selectedGrades[item.id] = Number(($event.target as HTMLSelectElement).value)" class="grade-select">
                <option :value="item.grade">{{ item.gradeName }}（当前）</option>
                <option v-for="g in otherGrades(item.grade)" :key="g.value" :value="g.value">{{ g.displayName }}</option>
              </select>
            </div>
            <button class="btn btn-reject" @click="reviewItem(item.id, 3)">驳回</button>
            <button class="btn btn-confirm" @click="reviewItem(item, 2)">确认</button>
          </div>
        </div>
      </div>

      <div v-if="sourceUploadId" class="review-footer">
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
import { useEnumOptions } from '@/composables/useEnumOptions'
import ImageViewer from './ImageViewer.vue'
import type { MistakeItemReview } from '@/types'

const props = withDefaults(defineProps<{ sourceUploadId?: string | null; mistakeId?: string | null }>(), {
  sourceUploadId: null,
  mistakeId: null,
})
const emit = defineEmits<{ back: []; completed: [] }>()

const { apiFetch, resolveImageUrl } = useAuth()
const { showToast } = useToast()
const { enumOptions } = useEnumOptions()

const items = ref<MistakeItemReview[]>([])
const selectedGrades = ref<Record<string, number>>({})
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
  isLoading.value = true
  try {
    let result: any
    if (props.mistakeId) {
      const response = await apiFetch(`/api/mistake/${props.mistakeId}`)
      result = await response.json()
    } else if (props.sourceUploadId) {
      const response = await apiFetch(`/api/mistake/review-detail/${props.sourceUploadId}`)
      result = await response.json()
    } else {
      isLoading.value = false
      return
    }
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

const reviewItem = async (itemOrId: MistakeItemReview | string, status: number) => {
  const id = typeof itemOrId === 'string' ? itemOrId : itemOrId.id
  const item = typeof itemOrId === 'string' ? null : itemOrId
  const selectedGrade = item ? (selectedGrades.value[item.id] ?? item.grade) : undefined
  const grade = item && selectedGrade && selectedGrade !== item.grade ? selectedGrade : undefined
  try {
    const body: Record<string, unknown> = { id, reviewStatus: status }
    if (grade) body.grade = grade
    const response = await apiFetch('/api/mistake/review-item', {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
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

const otherGrades = (currentGrade: number) => {
  if (enumOptions.value.grades.length === 0) {
    const defaultGrades = [
      { value: 1, name: 'GRADE_PRIMARY_1', displayName: '一年级' },
      { value: 2, name: 'GRADE_PRIMARY_2', displayName: '二年级' },
      { value: 3, name: 'GRADE_PRIMARY_3', displayName: '三年级' },
      { value: 4, name: 'GRADE_PRIMARY_4', displayName: '四年级' },
      { value: 5, name: 'GRADE_PRIMARY_5', displayName: '五年级' },
      { value: 6, name: 'GRADE_PRIMARY_6', displayName: '六年级' },
      { value: 7, name: 'GRADE_MIDDLE_1', displayName: '初一' },
      { value: 8, name: 'GRADE_MIDDLE_2', displayName: '初二' },
      { value: 9, name: 'GRADE_MIDDLE_3', displayName: '初三' },
      { value: 10, name: 'GRADE_HIGH_1', displayName: '高一' },
      { value: 11, name: 'GRADE_HIGH_2', displayName: '高二' },
      { value: 12, name: 'GRADE_HIGH_3', displayName: '高三' },
    ]
    return defaultGrades.filter(g => g.value !== currentGrade)
  }
  return enumOptions.value.grades.filter(g => g.value !== currentGrade)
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

watch([() => props.sourceUploadId, () => props.mistakeId], () => {
  if (props.sourceUploadId || props.mistakeId) loadDetail()
})

onMounted(() => { if (props.sourceUploadId || props.mistakeId) loadDetail() })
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
  align-items: center;
}

.grade-selector {
  flex: 1;
}

.grade-select {
  width: 100%;
  height: 40px;
  padding: 0 12px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-subtle);
  font-size: 14px;
  color: var(--color-text-primary);
  appearance: none;
  -webkit-appearance: none;
  background-image: url("data:image/svg+xml,%3Csvg width='12' height='8' viewBox='0 0 12 8' fill='none' xmlns='http://www.w3.org/2000/svg'%3E%3Cpath d='M1 1.5L6 6.5L11 1.5' stroke='%23788394' stroke-width='1.5' stroke-linecap='round' stroke-linejoin='round'/%3E%3C/svg%3E");
  background-repeat: no-repeat;
  background-position: right 12px center;
  padding-right: 32px;
}

.item-meta-tag {
  display: inline-flex;
  align-items: center;
  padding: 2px 8px;
  border-radius: var(--radius-full);
  font-size: 11px;
  font-weight: 500;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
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
