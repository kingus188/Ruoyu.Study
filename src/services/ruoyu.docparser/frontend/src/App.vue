<script setup lang="ts">
import { ref, computed } from 'vue'
import { ElMessage } from 'element-plus'
import { Upload, Document, Loading } from '@element-plus/icons-vue'
import axios from 'axios'
import { marked } from 'marked'
import katex from 'katex'
import 'katex/dist/katex.min.css'

interface ImageRef {
  image_id: string
  oss_path: string
  alt_text: string
  bbox: { x0: number; y0: number; x1: number; y1: number } | null
}

interface PageResult {
  page_number: number
  markdown: string
  images: ImageRef[]
}

interface ParseResponse {
  pages: PageResult[]
  llm_enhanced: boolean
}

const uploading = ref(false)
const enableOcr = ref(true)
const enableLlm = ref(false)
const result = ref<ParseResponse | null>(null)
const selectedPage = ref(0)
const rawView = ref(false)

// Custom marked renderer for KaTeX
const renderer = new marked.Renderer()
const originalText = renderer.text.bind(renderer)
renderer.text = function (token: any) {
  const text = token.text || token
  if (typeof text !== 'string') return originalText(token)
  // Inline math: $...$
  const inlineMath = text.replace(/\$([^$]+)\$/g, (_: string, formula: string) => {
    try {
      return katex.renderToString(formula, { throwOnError: false, displayMode: false })
    } catch {
      return `$${formula}$`
    }
  })
  if (inlineMath !== text) return inlineMath
  return originalText(token)
}

// Block math: $$...$$
const originalParagraph = renderer.paragraph.bind(renderer)
renderer.paragraph = function (token: any) {
  const text = token.text || ''
  if (typeof text === 'string' && text.startsWith('$$') && text.endsWith('$$')) {
    const formula = text.slice(2, -2)
    try {
      return katex.renderToString(formula, { throwOnError: false, displayMode: true })
    } catch {
      return `<p>${text}</p>`
    }
  }
  return originalParagraph(token)
}

marked.setOptions({ renderer })

const renderedMarkdown = computed(() => {
  if (!result.value || !result.value.pages[selectedPage.value]) return ''
  const md = result.value.pages[selectedPage.value].markdown
  return marked(md) as string
})

async function handleUpload(options: any) {
  const file = options.file as File
  if (!file) return

  uploading.value = true
  result.value = null
  selectedPage.value = 0

  const formData = new FormData()
  formData.append('file', file)
  formData.append('enable_ocr', String(enableOcr.value))
  formData.append('enable_llm', String(enableLlm.value))

  try {
    const response = await axios.post<ParseResponse>('/parse/upload', formData, {
      headers: { 'Content-Type': 'multipart/form-data' },
      timeout: 300000, // 5 minutes for large files
    })
    result.value = response.data
    ElMessage.success(`解析完成：${response.data.pages.length} 页`)
  } catch (err: any) {
    const msg = err.response?.data?.detail || err.message || '解析失败'
    ElMessage.error(msg)
  } finally {
    uploading.value = false
  }
}

function formatFileSize(bytes: number): string {
  if (bytes < 1024) return bytes + ' B'
  if (bytes < 1024 * 1024) return (bytes / 1024).toFixed(1) + ' KB'
  return (bytes / (1024 * 1024)).toFixed(1) + ' MB'
}
</script>

<template>
  <div class="app-container">
    <el-card class="header-card">
      <div class="header">
        <h1>DocParser 调试界面</h1>
        <span class="subtitle">上传 PDF / Word / PPT 文件，查看 Markdown 解析结果</span>
      </div>
    </el-card>

    <el-card class="upload-card">
      <div class="upload-section">
        <el-upload
          :auto-upload="false"
          :show-file-list="false"
          :on-change="() => {}"
          accept=".pdf,.docx,.pptx"
          :http-request="handleUpload"
        >
          <el-button type="primary" :icon="Upload" :loading="uploading" size="large">
            {{ uploading ? '解析中...' : '选择文件并解析' }}
          </el-button>
        </el-upload>

        <div class="options">
          <el-checkbox v-model="enableOcr" label="启用 OCR" />
          <el-checkbox v-model="enableLlm" label="启用 LLM 增强" />
        </div>
      </div>
    </el-card>

    <el-card v-if="result" class="result-card">
      <template #header>
        <div class="result-header">
          <span>解析结果（{{ result.pages.length }} 页{{ result.llm_enhanced ? '，LLM 增强' : '' }}）</span>
          <el-switch v-model="rawView" active-text="源码" inactive-text="渲染" />
        </div>
      </template>

      <div class="result-body">
        <div class="page-sidebar">
          <div
            v-for="(page, idx) in result.pages"
            :key="page.page_number"
            :class="['page-item', { active: selectedPage === idx }]"
            @click="selectedPage = idx"
          >
            第 {{ page.page_number }} 页
            <span v-if="page.images.length" class="img-badge">{{ page.images.length }} 图</span>
          </div>
        </div>

        <div class="page-content">
          <div v-if="rawView" class="raw-markdown">
            <pre>{{ result.pages[selectedPage]?.markdown }}</pre>
          </div>
          <div v-else class="rendered-markdown" v-html="renderedMarkdown" />
        </div>
      </div>
    </el-card>
  </div>
</template>

<style>
* {
  margin: 0;
  padding: 0;
  box-sizing: border-box;
}

body {
  font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, sans-serif;
  background: #f5f7fa;
  color: #303133;
}

.app-container {
  max-width: 1200px;
  margin: 0 auto;
  padding: 20px;
}

.header-card {
  margin-bottom: 16px;
}

.header h1 {
  font-size: 24px;
  font-weight: 600;
  color: #303133;
}

.header .subtitle {
  font-size: 14px;
  color: #909399;
}

.upload-card {
  margin-bottom: 16px;
}

.upload-section {
  display: flex;
  align-items: center;
  gap: 24px;
}

.options {
  display: flex;
  gap: 16px;
}

.result-card {
  min-height: 400px;
}

.result-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
}

.result-body {
  display: flex;
  gap: 16px;
  min-height: 500px;
}

.page-sidebar {
  width: 140px;
  flex-shrink: 0;
  border-right: 1px solid #ebeef5;
  padding-right: 12px;
}

.page-item {
  padding: 8px 12px;
  cursor: pointer;
  border-radius: 4px;
  font-size: 14px;
  display: flex;
  align-items: center;
  gap: 6px;
  margin-bottom: 4px;
}

.page-item:hover {
  background: #f5f7fa;
}

.page-item.active {
  background: #ecf5ff;
  color: #409eff;
  font-weight: 500;
}

.img-badge {
  font-size: 11px;
  background: #e6a23c;
  color: #fff;
  padding: 1px 6px;
  border-radius: 8px;
}

.page-content {
  flex: 1;
  overflow: auto;
}

.raw-markdown pre {
  white-space: pre-wrap;
  word-break: break-word;
  font-family: 'Consolas', 'Monaco', monospace;
  font-size: 13px;
  line-height: 1.6;
  background: #fafafa;
  padding: 16px;
  border-radius: 4px;
}

.rendered-markdown {
  line-height: 1.8;
  font-size: 15px;
}

.rendered-markdown h1,
.rendered-markdown h2,
.rendered-markdown h3 {
  margin: 16px 0 8px;
}

.rendered-markdown p {
  margin: 8px 0;
}

.rendered-markdown img {
  max-width: 100%;
  border: 1px solid #ebeef5;
  border-radius: 4px;
  margin: 8px 0;
}

.rendered-markdown table {
  border-collapse: collapse;
  width: 100%;
  margin: 8px 0;
}

.rendered-markdown th,
.rendered-markdown td {
  border: 1px solid #dcdfe6;
  padding: 8px 12px;
  text-align: left;
}

.rendered-markdown th {
  background: #f5f7fa;
}

.rendered-markdown code {
  background: #f5f7fa;
  padding: 2px 6px;
  border-radius: 3px;
  font-size: 13px;
}
</style>
