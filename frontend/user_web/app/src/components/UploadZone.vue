<template>
  <div class="upload-zone-wrapper">
    <div
      class="upload-zone"
      :class="{ dragging: isDragging }"
      @click="handleZoneClick"
      @dragover.prevent="handleDragOver"
      @dragleave="handleDragLeave"
      @drop.prevent="handleDrop"
    >
      <input
        ref="fileInputRef"
        type="file"
        accept="image/*"
        capture="environment"
        class="file-input"
        @change="handleFileChange"
      />

      <Transition name="fade-slide">
        <div v-if="!previewUrl" class="upload-content">
          <svg class="upload-icon" viewBox="0 0 24 24" fill="none" stroke-width="1.5">
            <path d="M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4"/>
            <polyline points="17 8 12 3 7 8"/>
            <line x1="12" y1="3" x2="12" y2="15"/>
          </svg>
          <div class="upload-text">
            点击上传或拍照
            <span class="upload-hint">支持 JPG、PNG 格式</span>
          </div>
        </div>
      </Transition>

      <Transition name="fade">
        <div v-if="previewUrl" class="preview-container">
          <img :src="previewUrl" alt="预览" class="preview-image" />
          <button class="remove-btn" @click.stop="removeImage" title="移除图片">
            <svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="#78716c" stroke-width="2">
              <line x1="18" y1="6" x2="6" y2="18"/>
              <line x1="6" y1="6" x2="18" y2="18"/>
            </svg>
          </button>
        </div>
      </Transition>
    </div>

    <Transition name="fade">
      <div v-if="showStudentHint" class="student-hint" @click="handleSwitchStudent">
        <span>为 <strong>{{ selectedStudent.name }}</strong> 上传错题</span>
        <svg class="switch-icon" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
          <polyline points="6 9 12 15 18 9"/>
        </svg>
      </div>
    </Transition>
  </div>
</template>

<script setup>
import { ref, watch, computed } from 'vue'
import { useAuth } from '@/composables/useAuth'

const emit = defineEmits(['upload-success', 'need-select-student'])

const { isLoggedIn, showLoginDialog, showLogin, students, selectedStudent, openStudentSelector } = useAuth()
const fileInputRef = ref(null)
const previewUrl = ref(null)
const isDragging = ref(false)

const pendingFileAction = ref(null)
const pendingFile = ref(null)

const showStudentHint = computed(() => {
  return isLoggedIn.value && students.value.length > 1 && selectedStudent.value && !previewUrl.value
})

watch(showLoginDialog, (newVal) => {
  if (!newVal && isLoggedIn.value && pendingFileAction.value) {
    pendingFileAction.value()
    pendingFileAction.value = null
  }
})

const handleZoneClick = (e) => {
  if (!previewUrl.value) {
    if (!isLoggedIn.value) {
      showLogin()
      pendingFileAction.value = () => {
        fileInputRef.value?.click()
      }
    } else {
      fileInputRef.value?.click()
    }
  }
}

const handleDragOver = () => {
  isDragging.value = true
}

const handleDragLeave = () => {
  isDragging.value = false
}

const handleDrop = (e) => {
  isDragging.value = false
  const files = e.dataTransfer.files
  if (files.length > 0 && files[0].type.startsWith('image/')) {
    if (!isLoggedIn.value) {
      showLogin()
      pendingFileAction.value = () => {
        processFile(files[0])
      }
    } else {
      processFile(files[0])
    }
  }
}

const handleFileChange = (e) => {
  const file = e.target.files[0]
  if (file && file.type.startsWith('image/')) {
    processFile(file)
  }
}

const processFile = (file) => {
  if (students.value.length > 1 && !selectedStudent.value) {
    pendingFile.value = file
    emit('need-select-student')
    return
  }
  displayPreview(file)
}

const displayPreview = (file) => {
  const reader = new FileReader()
  reader.onload = (e) => {
    previewUrl.value = e.target.result
    emit('upload-success', file)
  }
  reader.readAsDataURL(file)
}

const removeImage = () => {
  previewUrl.value = null
  if (fileInputRef.value) {
    fileInputRef.value.value = ''
  }
}

const handleSwitchStudent = () => {
  openStudentSelector()
}

watch(selectedStudent, (newVal) => {
  if (newVal && pendingFile.value) {
    displayPreview(pendingFile.value)
    pendingFile.value = null
  }
})
</script>

<style scoped>
.upload-zone {
  position: relative;
  width: min(320px, 85vw);
  height: min(420px, 65vh);
  border: 1px dashed #dddad6;
  border-radius: 20px;
  background: linear-gradient(145deg, #ffffff 0%, #fafaf9 60%, #f5f5f4 100%);
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
  cursor: pointer;
  overflow: hidden;
  -webkit-touch-callout: none;
  user-select: none;
}

.upload-zone.dragging {
  border-color: #a8a29e;
  background: #f5f5f4;
  transform: scale(1.03);
}

@media (hover: none) {
  .upload-zone:active {
    transform: scale(0.98);
    background: #f5f5f4;
  }
}

@media (hover: hover) {
  .upload-zone:hover {
    border-color: #c4bfb9;
    transform: translateY(-4px);
    box-shadow: 0 16px 40px -12px rgba(68, 64, 60, 0.06);
  }
}

.file-input {
  display: none;
}

.upload-content {
  position: absolute;
  inset: 0;
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: 24px;
  padding: 32px;
}

.upload-icon {
  width: 56px;
  height: 56px;
  stroke: #a8a29e;
  stroke-linecap: round;
  stroke-linejoin: round;
  transition: all 0.4s cubic-bezier(0.4, 0, 0.2, 1);
}

@media (min-width: 768px) {
  .upload-icon {
    width: 64px;
    height: 64px;
  }
}

.upload-zone:hover .upload-icon {
  stroke: #8c857e;
  transform: translateY(-3px);
}

.upload-text {
  text-align: center;
  color: #78716c;
  font-size: 14px;
  line-height: 1.8;
  font-weight: 400;
  transition: color 0.3s ease;
}

.upload-zone:hover .upload-text {
  color: #57534e;
}

.upload-hint {
  display: block;
  font-size: 12px;
  color: #a8a29e;
  margin-top: 6px;
}

.preview-container {
  position: absolute;
  inset: 0;
  padding: 12px;
}

.preview-image {
  width: 100%;
  height: 100%;
  object-fit: cover;
  border-radius: 16px;
}

.remove-btn {
  position: absolute;
  top: 20px;
  right: 20px;
  width: 36px;
  height: 36px;
  background: rgba(255, 255, 255, 0.95);
  border: none;
  border-radius: 50%;
  cursor: pointer;
  display: flex;
  align-items: center;
  justify-content: center;
  opacity: 1;
  transform: scale(1);
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  backdrop-filter: blur(8px);
  -webkit-backdrop-filter: blur(8px);
  box-shadow: 0 2px 8px rgba(68, 64, 60, 0.1);
}

@media (min-width: 768px) {
  .remove-btn {
    opacity: 0;
    transform: scale(0.8);
  }
  .preview-container:hover .remove-btn {
    opacity: 1;
    transform: scale(1);
  }
}

.remove-btn:hover {
  transform: scale(1.1);
  box-shadow: 0 4px 12px rgba(68, 64, 60, 0.1);
}

.remove-btn:active {
  transform: scale(0.9);
  background: #fff;
}

.fade-slide-enter-active,
.fade-slide-leave-active {
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.fade-slide-enter-from {
  opacity: 0;
  transform: scale(0.9);
}

.fade-slide-leave-to {
  opacity: 0;
  transform: scale(0.9);
}

.fade-enter-active,
.fade-leave-active {
  transition: opacity 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.fade-enter-from,
.fade-leave-to {
  opacity: 0;
}

.upload-zone-wrapper {
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
}

.student-hint {
  display: flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  color: #78716c;
  cursor: pointer;
  padding: 6px 14px;
  background: #f5f5f4;
  border-radius: 20px;
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
  user-select: none;
}

.student-hint:hover {
  background: #e7e5e4;
  color: #57534e;
}

.student-hint strong {
  color: #44403c;
  font-weight: 600;
}

.switch-icon {
  transition: transform 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.student-hint:hover .switch-icon {
  transform: translateY(2px);
}
</style>
