<template>
  <div v-if="images.length || links.length || files.length" class="assignment-attachments">
    <section v-for="file in files" :key="file.path" class="worksheet-download">
      <div class="file-row">
        <span class="material-icon" aria-hidden="true">
          <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linejoin="round" stroke-linecap="round">
            <path d="M13 3H6a1 1 0 0 0-1 1v16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1V9zM13 3v6h6M9 13h6m-6 4h4"/>
          </svg>
        </span>
        <div class="material-copy">
          <h3>{{ file.title }}</h3>
          <span class="file-name">{{ file.name }}</span>
        </div>
        <button type="button" :disabled="!fetcher || downloads[file.path] === 'busy'" :aria-busy="downloads[file.path] === 'busy'"
          :aria-label="`下载${file.label} PDF`" :aria-description="file.name" @click="download(file)">
          <svg v-if="downloads[file.path] !== 'busy'" aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round">
            <path d="M12 3v12m-5-5 5 5 5-5M4 15v4a1 1 0 0 0 1 1h14a1 1 0 0 0 1-1v-4"/>
          </svg>
          {{ downloads[file.path] === 'busy' ? '下载中…' : '下载' }}
        </button>
      </div>
      <p v-if="downloads[file.path] === 'failed'" role="alert">{{ file.label }}下载失败，请重试。</p>
    </section>
    <section v-if="images.length" class="attachment-section" aria-label="附件">
      <h3 class="ip-group-title">附件<span class="ip-group-count">{{ images.length }} 张</span></h3>
      <div ref="grid" class="attachment-images" :class="{ pair: images.length <= 2, quartet: images.length === 4 }">
        <button v-for="(item, index) in images" :key="item.imagePath!" type="button"
          :aria-label="`查看附件图片 ${index + 1}${item.displayName ? `：${item.displayName}` : ''}`" @click="previewIndex = index; preview = true">
          <span class="image-frame">
            <img v-image-state :src="imageUrl(item.imagePath!, 'medium')" :alt="item.displayName || `附件图片 ${index + 1}`" loading="lazy" />
          </span>
          <span class="image-caption" aria-hidden="true">
            第 {{ index + 1 }} 张
            <svg width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
              <path d="M8 3H3v5M16 3h5v5M21 16v5h-5M8 21H3v-5" />
            </svg>
          </span>
        </button>
      </div>
    </section>
    <section v-if="links.length" class="attachment-section" aria-label="相关链接">
      <h3 class="ip-group-title">相关链接<span class="ip-group-count">{{ links.length }} 个</span></h3>
      <ul class="attachment-links">
        <li v-for="(item, index) in links" :key="index">
          <a :href="item.href" :title="item.href" target="_blank" rel="noopener noreferrer">
            <span class="material-icon" aria-hidden="true"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><path d="m10 13 4-4m-6 6-1 1a4 4 0 0 1-6-6l4-4a4 4 0 0 1 6 0m2 2 1-1a4 4 0 0 1 6 6l-4 4a4 4 0 0 1-6 0" /></svg></span>
            <span class="material-copy" :class="{ named: item.named }">
              <span class="link-title">{{ item.title }}</span>
              <span v-if="item.subtitle" class="link-subtitle">{{ item.subtitle }}</span>
            </span>
            <svg class="link-external" aria-hidden="true" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M14 3h7v7m0-7L10 14M10 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-5" /></svg>
          </a>
        </li>
      </ul>
    </section>
    <ImagePreview v-model:visible="preview" :image-urls="images.map(item => imageUrl(item.imagePath!, 'full'))"
      :thumbnail-urls="images.map(item => imageUrl(item.imagePath!, 'medium'))" :initial-index="previewIndex"
      :return-to="index => grid?.querySelectorAll('button')[index]" />
  </div>
</template>
<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import ImagePreview from './ImagePreview.vue'
import { resolveImageUrl } from '../../utils/url'
export interface HomeworkAttachment { id?: string; kind: string; imagePath?: string | null; url?: string | null; displayName?: string | null; sortOrder?: number }
const props = defineProps<{ attachments?: HomeworkAttachment[] | null; fetcher?: (url: string) => Promise<Response>; studentId?: string }>()
const grid = ref<HTMLElement | null>(null)
const preview = ref(false)
const previewIndex = ref(0)
const images = computed(() => (props.attachments ?? []).filter(a => a.kind === 'image' && a.imagePath))
const assignmentLinks = computed(() => (props.attachments ?? []).flatMap(item => {
  if (item.kind !== 'link' || !item.url) return []
  let url: URL
  try { url = new URL(item.url) } catch { return [] }
  if (!['http:', 'https:'].includes(url.protocol) || url.username || url.password) return []
  const exercise = url.pathname.startsWith('/api/students/') && url.pathname.includes('/analysis-reports/') &&
    url.searchParams.get('exercise') === '1'
  return [{ url, exercise, displayName: item.displayName?.trim() }]
}))
const links = computed(() => assignmentLinks.value.filter(item => !item.exercise).map(({ url, displayName }) => {
  const path = url.pathname + url.search + url.hash
  return {
    href: url.href,
    named: !!displayName,
    title: displayName || url.host,
    subtitle: displayName ? url.host : path === '/' ? '' : path,
  }
}))
interface PdfFile { path: string; name: string; title: string; label: string; contentType: string }
const files = computed(() => {
  const result: PdfFile[] = []
  // Only use the exact portal route. Never send a session token to a stored link's host.
  for (const { exercise, url, displayName } of assignmentLinks.value) {
    if (!exercise) continue
    const match = /^\/api\/students\/([\da-f-]{36})\/analysis-reports\/[\da-f-]{36}\/revisions\/[1-9]\d*\/files\/[\da-f-]{36}$/i.exec(url.pathname)
    if (!match || match[1]?.toLowerCase() !== props.studentId?.toLowerCase() ||
        !/^\?subject=[1-9]&exercise=1$/.test(url.search)) continue
    result.push({
      path: url.pathname + url.search, name: displayName || '学情练习.pdf',
      title: '学情练习', label: '练习', contentType: 'application/octet-stream',
    })
  }
  const sheet = props.attachments?.find(a => a.kind === 'worksheet' && a.id)
  if (sheet?.id) {
    const query = props.studentId ? '?studentId=' + encodeURIComponent(props.studentId) : ''
    result.push({
      path: '/api/homework/' + encodeURIComponent(sheet.id) + '/worksheet' + query,
      name: sheet.displayName || '作业题单.pdf', title: '作业题单', label: '题单', contentType: 'application/pdf',
    })
  }
  return result
})
const downloads = ref<Partial<Record<string, 'busy' | 'failed'>>>({})
function resetDownloads() {
  downloads.value = {}
}
onBeforeUnmount(resetDownloads)
watch([() => props.studentId, () => props.attachments], resetDownloads)

async function download(file: PdfFile) {
  const state = downloads.value
  if (!props.fetcher || state[file.path] === 'busy') return
  state[file.path] = 'busy'
  try {
    const response = await props.fetcher(file.path)
    if (!response.ok || response.headers.get('content-type')?.split(';')[0] !== file.contentType)
      throw new Error('PDF unavailable')
    const bytes = await response.blob()
    if (state !== downloads.value) return
    const link = document.createElement('a')
    link.href = URL.createObjectURL(bytes)
    link.download = file.name
    document.body.appendChild(link)
    link.click()
    link.remove()
    window.setTimeout(() => URL.revokeObjectURL(link.href), 30000)
    delete state[file.path]
  } catch {
    state[file.path] = 'failed'
  }
}
const imageUrl = (path: string, size: string) => resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) || ''
watch(() => props.attachments, () => { preview.value = false; previewIndex.value = 0 })
</script>
<style scoped>
.assignment-attachments { container-type: inline-size; display: grid; grid-template-columns: minmax(0, 1fr); gap: 20px; min-width: 0; margin: 20px 0; }
.material-copy h3 { margin: 0; font-size: 14px; font-weight: 600; color: var(--color-text-primary); }
.attachment-section h3 { margin-bottom: 10px; padding: 0; }
.file-row, .attachment-links {
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-elevated);
}
.file-row, .attachment-links a {
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 12px;
  color: var(--color-brand);
  text-decoration: none;
}
.material-icon { display: grid; place-items: center; flex: 0 0 34px; height: 34px; border-radius: var(--radius-sm); background: var(--role-accent-soft); }
.material-copy { flex: 1; min-width: 0; display: grid; gap: 2px; overflow-wrap: anywhere; line-height: 1.5; }
.file-name, .link-subtitle { font-size: 12px; color: var(--color-text-secondary); }
.file-name { text-wrap: balance; }
.file-row { position: relative; }
.file-row button {
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 5px;
  width: 5.5em;
  min-height: 34px;
  flex-shrink: 0;
  padding: 0;
  border: 0;
  border-radius: var(--radius-full);
  background: var(--role-accent-soft);
  color: inherit;
  font-size: 13px;
  font-weight: 600;
  white-space: nowrap;
  cursor: pointer;
}
.file-row button::after { content: ''; position: absolute; inset: 0; border-radius: var(--radius-md); }
.file-row button:disabled { opacity: .65; cursor: default; }
.worksheet-download p { margin: 6px 0 0; color: var(--color-accent-red); font-size: 13px; }

.attachment-images { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; }
.attachment-images.quartet { grid-template-columns: repeat(4, minmax(0, 1fr)); }
.attachment-images button {
  padding: 0;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  cursor: pointer;
}
.image-frame { display: block; height: clamp(92px, 29cqi, 144px); padding: 6px; background: var(--color-surface-subtle); }
.image-frame img { width: 100%; height: 100%; object-fit: contain; display: block; }
.image-caption { display: flex; align-items: center; justify-content: space-between; gap: 4px; padding: 6px 9px; font-size: 12px; line-height: 1.5; font-variant-numeric: tabular-nums; }
.image-caption svg { color: var(--color-brand); }

.attachment-links { list-style: none; padding: 0; margin: 0; }
.attachment-links a { padding-block: 10px; }
.attachment-links li:first-child a { border-start-start-radius: var(--radius-md); border-start-end-radius: var(--radius-md); }
.attachment-links li:last-child a { border-end-start-radius: var(--radius-md); border-end-end-radius: var(--radius-md); }
.attachment-links li + li::before { content: ''; display: block; height: 1px; background: var(--color-border-subtle); margin: 0 12px; }
/* Never truncate the host, whether it is the title or the second line. */
.named .link-title, .material-copy:not(.named) .link-subtitle { display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow: hidden; }
.link-title { font-size: 14px; font-weight: 500; }
.link-external { flex-shrink: 0; }
.file-row:has(button:focus-visible), .attachment-images button:focus-visible, a:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
@supports selector(:has(*)) { .file-row button:focus-visible { outline: none; } }
@media (hover: hover) {
  .attachment-links a:hover { background: var(--color-surface); }
  .attachment-images button:hover, .file-row:has(button:enabled:hover) {
    border-color: var(--color-brand-lighter);
    box-shadow: var(--shadow-active);
  }
}
@container (max-width: 460px) {
  .attachment-images.pair, .attachment-images.quartet { grid-template-columns: repeat(2, minmax(0, 1fr)); }
  .file-row, .attachment-links a { gap: 9px; padding: 10px; }
}
@container (max-width: 310px) {
  .attachment-images { gap: 6px; }
  .image-caption { padding-inline: 6px; }
  .file-row .material-icon { display: none; }
}
</style>
