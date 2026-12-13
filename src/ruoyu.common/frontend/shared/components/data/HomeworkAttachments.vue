<template>
  <div v-if="images.length || links.length || worksheet || exercises.length" class="assignment-attachments">
    <section v-for="exercise in exercises" :key="exercise.path" class="worksheet-download analysis-exercise">
      <div><h3>学情练习</h3><span>{{ exercise.name }}</span></div>
      <button type="button" :disabled="!!activeExercise" @click="downloadExercise(exercise)">
        {{ activeExercise === exercise.path ? '下载中…' : '下载练习 PDF' }}
      </button>
      <p v-if="failedExercise === exercise.path" role="alert">练习下载失败，请重试。</p>
    </section>
    <section v-if="worksheet" class="worksheet-download">
      <div><h3>作业题单</h3><span>{{ worksheet.displayName }}</span></div>
      <button type="button" :disabled="downloading" @click="download">{{downloading?'下载中…':'下载题单 PDF'}}</button>
      <p v-if="downloadError" role="alert">{{downloadError}}</p>
    </section>
    <section v-if="images.length" class="attachment-section" aria-label="附件">
      <h3>附件<span class="attachment-count">{{ images.length }} 张</span></h3>
      <div class="attachment-images">
        <button v-for="(item, index) in images" :key="item.imagePath!" type="button" :aria-label="`查看附件图片 ${index + 1}${item.displayName ? `：${item.displayName}` : ''}`" @click="previewIndex = index; preview = true">
          <img v-image-state :src="imageUrl(item.imagePath!, 'medium')" :alt="item.displayName || `附件图片 ${index + 1}`" loading="lazy" />
          <span class="image-number" aria-hidden="true">{{ index + 1 }}</span>
          <svg class="image-expand" aria-hidden="true" width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8"><path d="M8 3H3v5M16 3h5v5M21 16v5h-5M8 21H3v-5" /></svg>
        </button>
      </div>
    </section>
    <section v-if="links.length" class="attachment-section" aria-label="相关链接">
      <h3>相关链接<span class="attachment-count">{{ links.length }}</span></h3>
      <ul class="attachment-links">
        <li v-for="(item, index) in links" :key="index">
          <a :href="safeUrl(item.url)" :title="item.url || undefined" target="_blank" rel="noopener noreferrer">
            <span class="link-icon" aria-hidden="true"><svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round"><path d="m10 13 4-4m-6 6-1 1a4 4 0 0 1-6-6l4-4a4 4 0 0 1 6 0m2 2 1-1a4 4 0 0 1 6 6l-4 4a4 4 0 0 1-6 0" /></svg></span>
            <span class="link-content"><span class="link-title">{{ item.displayName || item.url }}</span><span v-if="item.displayName" class="link-host">{{ linkHost(item.url) }}</span></span>
            <svg class="link-external" aria-hidden="true" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round"><path d="M14 3h7v7m0-7L10 14M10 3H5a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-5" /></svg>
          </a>
        </li>
      </ul>
    </section>
    <ImagePreview v-model:visible="preview" :image-urls="images.map(item => imageUrl(item.imagePath!, 'full'))" :initial-index="previewIndex" />
  </div>
</template>
<script setup lang="ts">
import { vImageState } from '@shared/utils/imageState'
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import ImagePreview from './ImagePreview.vue'
import { resolveImageUrl } from '../../utils/url'
export interface HomeworkAttachment { id?: string; kind: string; imagePath?: string | null; url?: string | null; displayName?: string | null; sortOrder?: number }
const props = defineProps<{ attachments?: HomeworkAttachment[] | null; fetcher?: (url:string)=>Promise<Response>; studentId?:string }>()
const worksheet = computed(()=>props.attachments?.find(a=>a.kind==='worksheet' && a.id))
const downloading=ref(false),downloadError=ref('')
async function download(){
  const file=worksheet.value
  if(!props.fetcher || !file?.id || downloading.value)return
  downloading.value=true;downloadError.value=''
  try{
    const res=await props.fetcher('/api/homework/'+encodeURIComponent(file.id)+'/worksheet'+(props.studentId?'?studentId='+encodeURIComponent(props.studentId):''))
    if(!res.ok || res.headers.get('content-type')?.split(';')[0]!=='application/pdf') throw Error()
    const url=URL.createObjectURL(await res.blob()),link=document.createElement('a')
    link.href=url;link.download=file.displayName||'作业题单.pdf';document.body.appendChild(link);link.click();link.remove()
    window.setTimeout(()=>URL.revokeObjectURL(url),30000)
  }catch{downloadError.value='题单下载失败，请重试。'}finally{downloading.value=false}
}
const preview = ref(false)
const previewIndex = ref(0)
const safeUrl = (value?: string | null) => {
  try { const url = new URL(value || ''); return ['http:', 'https:'].includes(url.protocol) && !url.username && !url.password ? url.href : undefined }
  catch { return undefined }
}
const images = computed(() => (props.attachments ?? []).filter(a => a.kind === 'image' && a.imagePath))
// Only use the exact portal route. Never send a session token to a stored link's host.
const assignmentLinks = computed(() => (props.attachments ?? []).filter(a => a.kind === 'link' && safeUrl(a.url)))
const isExercise = (item: HomeworkAttachment) => {
  const url = new URL(item.url!)
  return url.pathname.startsWith('/api/students/') && url.pathname.includes('/analysis-reports/') &&
    url.searchParams.get('exercise') === '1'
}
const links = computed(() => assignmentLinks.value.filter(a => !isExercise(a)))
const exercises = computed(() => assignmentLinks.value.filter(isExercise).flatMap(item => {
  const url = new URL(item.url!)
  const match = /^\/api\/students\/([\da-f-]{36})\/analysis-reports\/[\da-f-]{36}\/revisions\/[1-9]\d*\/files\/[\da-f-]{36}$/i.exec(url.pathname)
  if (!match || match[1]?.toLowerCase() !== props.studentId?.toLowerCase() ||
      !/^\?subject=[1-9]&exercise=1$/.test(url.search)) return []
  return [{ path: url.pathname + url.search, name: item.displayName || '学情练习.pdf' }]
}))
const activeExercise = ref(''), failedExercise = ref('')
let generation = 0
function resetDownload() {
  generation++
  activeExercise.value = failedExercise.value = ''
}
onBeforeUnmount(resetDownload)
watch(() => [props.studentId, props.attachments], resetDownload)
async function downloadExercise(exercise: { path: string; name: string }) {
  if (!props.fetcher || activeExercise.value) return
  const request = generation
  activeExercise.value = exercise.path
  failedExercise.value = ''
  try {
    const response = await props.fetcher(exercise.path)
    if (!response.ok || response.headers.get('content-type')?.split(';')[0] !== 'application/octet-stream')
      throw new Error('Exercise unavailable')
    const bytes = await response.blob()
    if (request !== generation) return
    const link = document.createElement('a')
    link.href = URL.createObjectURL(bytes)
    link.download = exercise.name
    document.body.appendChild(link)
    link.click()
    link.remove()
    window.setTimeout(() => URL.revokeObjectURL(link.href), 30000)
  } catch {
    if (request === generation) failedExercise.value = exercise.path
  } finally {
    if (request === generation) activeExercise.value = ''
  }
}
const linkHost = (value?: string | null) => {
  const url = safeUrl(value)
  return url ? new URL(url).host : ''
}
const imageUrl = (path: string, size: string) => resolveImageUrl(`/api/image?path=${encodeURIComponent(path)}&size=${size}`) || ''
watch(() => props.attachments, () => { preview.value = false; previewIndex.value = 0 })
</script>
<style scoped>
.worksheet-download{display:flex;align-items:center;justify-content:space-between;gap:8px;flex-wrap:wrap;background:#f3f5f2;border:1px solid #d6dfd7;border-radius:10px;padding:14px}
.worksheet-download h3{margin:0 0 4px}.worksheet-download span{font-size:13px;color:#58655c;overflow-wrap:anywhere}.worksheet-download button{cursor:pointer;border:1px solid #b6c9bc;border-radius:7px;background:white;color:#2f513d;padding:8px 12px}.worksheet-download p{width:100%}
.analysis-exercise > div { min-width: 0; }
.assignment-attachments { display: flex; flex-direction: column; gap: 24px; min-width: 0; margin: 20px 0; }
h3 { display: flex; align-items: center; gap: 8px; font-size: 14px; font-weight: 600; color: var(--color-text-primary); margin: 0 0 12px; }
.attachment-count { font-size: 12px; font-weight: 400; color: var(--color-text-muted); }
.attachment-images { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 10px; }
.attachment-images button { position: relative; aspect-ratio: 4 / 3; min-width: 0; padding: 8px; overflow: hidden; border: 1px solid var(--color-border); border-radius: 10px; background: var(--color-surface-subtle); cursor: pointer; }
.attachment-images img { width: 100%; height: 100%; object-fit: contain; display: block; }
.image-number, .image-expand { position: absolute; bottom: 6px; padding: 3px 5px; border-radius: 4px; background: var(--color-surface-elevated); color: var(--color-text-secondary); }
.image-number { left: 6px; font-size: 10px; line-height: 14px; }
.image-expand { right: 6px; }
.attachment-links { list-style: none; padding: 0; margin: 0; display: flex; flex-direction: column; gap: 8px; }
.attachment-links a { display: flex; align-items: center; gap: 12px; min-height: 48px; box-sizing: border-box; padding: 10px 12px; border: 1px solid var(--color-border); border-radius: 10px; color: var(--color-brand); background: var(--color-surface); text-decoration: none; }
.link-icon { display: flex; align-items: center; justify-content: center; flex: 0 0 30px; height: 30px; border-radius: 8px; background: var(--color-surface-elevated); }
.link-content { min-width: 0; flex: 1; display: flex; flex-direction: column; gap: 3px; }
.link-title { font-size: 13px; line-height: 1.6; overflow-wrap: anywhere; display: -webkit-box; -webkit-box-orient: vertical; -webkit-line-clamp: 2; overflow: hidden; }
.link-host { font-size: 11px; color: var(--color-text-muted); overflow-wrap: anywhere; }
.link-external { flex-shrink: 0; color: var(--color-text-muted); }
button:focus-visible, a:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 3px; }
@media (hover: hover) {
  .attachment-images button:hover, .attachment-links a:hover { border-color: var(--color-border-hover); background: var(--color-surface-elevated); }
}
@media (max-width: 399px) {
  .attachment-images { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
</style>
