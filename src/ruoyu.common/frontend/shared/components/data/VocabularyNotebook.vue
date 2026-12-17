<template>
  <section class="vocabulary-notebook" :class="{ 'is-panel': !mode, 'query-results': mode === 'results', 'inline-catalog': mode === 'catalog' }" :aria-label="mode === 'results' ? '匹配的释义' : '补充生词'"
    :data-defer-update="editing || showSubmit || saving || uploading || writingPhoto ? '' : undefined">
    <!-- The teacher drawer's card header matches 每日学习量 and 教材 above it: icon tile, display title, one summary line. -->
    <header v-if="!mode" class="notebook-head">
      <span class="head-icon" aria-hidden="true">
        <svg viewBox="0 0 24 24"><path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H19v15H6.5A1.5 1.5 0 0 0 5 19.5z"/><path d="M5 19.5A1.5 1.5 0 0 0 6.5 21H19v-3"/><path d="M12 7.5v6M9 10.5h6"/></svg>
      </span>
      <div class="head-text">
        <h2>补充生词</h2>
        <p class="head-summary">{{ studentId && ready ? `生词本共 ${items.length} 条释义` : '从词库、照片或已学的词添加' }}</p>
      </div>
      <button type="button" class="refresh" :class="{ busy: loading }" :disabled="!studentId || loading" @click="load">
        <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M20 11a8 8 0 0 0-14.3-4.9L4 8"/><path d="M4 3.5V8h4.5"/><path d="M4 13a8 8 0 0 0 14.3 4.9L20 16"/><path d="M20 20.5V16h-4.5"/></svg>
        刷新
      </button>
    </header>
    <p v-if="!studentId" class="status">请先选择学生</p>
    <template v-if="studentId && mode !== 'results'">
      <form class="search" role="search" aria-label="搜索词库" @submit.prevent="search">
        <span class="search-field">
          <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="10.5" cy="10.5" r="6.5"/><path d="m15.5 15.5 4.5 4.5"/></svg>
          <input ref="catalogInput" v-model="keyword" type="search" maxlength="100" placeholder="输入英文单词或短语" aria-label="搜索单词" autocomplete="off" />
        </span>
        <button type="submit" class="primary" :disabled="searching || !keyword.trim()">{{ mode === 'catalog' ? '查词库' : '搜索' }}</button>
      </form>
      <!-- Each tile keeps its plain name (tests and screen readers find it by name); the caption only adds a hint. -->
      <div class="import-actions">
        <button type="button" aria-haspopup="dialog" aria-label="拍照加词" @click="openImportDialog('photo', $event)">
          <span class="tile-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="M3 8h4l2-3h6l2 3h4v12H3z"/><circle cx="12" cy="13" r="3.5"/></svg></span>
          <span class="tile-text"><b>拍照加词</b><small>识别单词表照片</small></span>
        </button>
        <button type="button" aria-haspopup="dialog" aria-label="词形与派生词" :aria-expanded="familyOpen" @click="openImportDialog('family', $event)">
          <span class="tile-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><circle cx="6" cy="5" r="2"/><circle cx="6" cy="19" r="2"/><circle cx="18" cy="6" r="2"/><path d="M6 7v10m0-3c8 0 12-1 12-6"/></svg></span>
          <span class="tile-text"><b>词形与派生词</b><small>从已学的词扩展</small></span>
        </button>
      </div>
      <VocabularyWordFamily v-if="familyOpen" :student-id="studentId" :fetcher="fetcher" :teacher="teacher" @close="familyOpen = false" @changed="load" />
      <dialog ref="photoDialog" class="photo-dialog" :class="{ 'show-preview': showCandidates && !listOpen }" aria-label="拍照加词" @close="listOpen = false">
        <header class="photo-dialog-head dialog-heading-row">
          <h2 class="dialog-title">拍照加词</h2>
          <CloseButton variant="quiet" aria-label="关闭拍照加词" autofocus @click="photoDialog?.close()" />
        </header>
        <div class="photo-dialog-body">
          <NotebookPhotoTasks v-if="listOpen" :key="studentId" :notice="taskNotice" :url="url('photo/tasks')" :fetcher="fetcher"
            @select="selectPhoto" @upload="newPhoto" />
          <template v-else>
          <div class="photo-nav">
            <button type="button" class="link" :disabled="writingPhoto" @click="showList">‹ 任务列表</button>
            <strong>{{ photo?.fileName || retryPhoto?.name }}</strong>
          </div>
          <p v-if="!photo && photoAction && !uploading" class="status" role="status">正在查询导入任务…</p>
          <div v-if="!selectedId && !photoBusy && !adding && !photoDone && !statusError && !photoAction" class="photo-pick">
            <p>选择一张单词表照片，识别后可逐词确认。</p>
            <label class="photo-button file-picker">
              选择照片<input type="file" accept="image/jpeg,image/png" aria-label="拍照导入单词表" @change="pickPhoto" />
            </label>
            <small>JPG 或 PNG，最大 20 MB</small>
          </div>
          <div v-if="photoBusy" class="photo-feedback">
            <span class="global-spinner" aria-hidden="true"></span>
            <div class="photo-feedback-text" role="status">
              <strong>{{ photo?.state === 'recognizing' ? '正在识别照片并核对词库' : '正在上传照片' }}</strong>
              <span v-if="elapsedSeconds !== null" class="elapsed">已等待 {{ elapsedSeconds }} 秒</span>
              <span class="hint">{{ photo?.state === 'recognizing' ? '可以离开此页，回来后查看识别结果。' : '上传完成后即可离开此页。' }}</span>
            </div>
            <button v-if="photo?.state === 'recognizing'" type="button" :disabled="photoAction" @click="closePhoto">取消识别</button>
          </div>
          <div v-if="adding && !showCandidates" class="photo-feedback" role="status">
            <span class="global-spinner" aria-hidden="true"></span>
            <div class="photo-feedback-text"><strong>正在加入生词本</strong><span v-if="photo?.total" class="elapsed">已处理 {{ photo.processed ?? 0 }}/{{ photo.total }} 个词条</span><span class="hint">可以离开此页，回来后查看加入结果。</span></div>
          </div>
          <div v-if="photoError" class="photo-feedback">
            <p class="photo-feedback-text status error" role="alert">{{ photoError }}</p>
            <button v-if="statusError" type="button" :disabled="photoAction" @click="refreshPhoto">重查进度</button>
            <button v-else-if="retryPhoto" type="button" :disabled="photoAction" @click="importPhoto(retryPhoto)">重试识别</button>
            <button v-if="!statusError && !photoBusy && !adding && !photoDone" type="button" :disabled="photoAction" @click="closePhoto">清除</button>
          </div>
          <section v-if="showCandidates" class="results photo" aria-label="照片里的单词">
            <h3>照片里的单词<small v-if="previewRows.length">待加入 {{ previewRows.length - savedCount }} · 已加入 {{ savedCount }}</small></h3>
            <p v-if="photoSummary" class="status" role="status">{{ photoSummary }}</p>
            <p v-if="photo?.message" class="status error" role="alert">{{ photo.message }}</p>
            <p v-if="!previewRows.length && !photoSummary && !photo?.message" class="status">没有从照片里识别出单词，换一张更清晰的照片再试。</p>
            <p v-if="previewRows.some(entry => !entry.saved && entry.row?.choice === SUBMIT)" class="hint">自己填写的新释义，审核通过后开始学。</p>
            <ul v-if="previewRows.length" class="candidates">
              <li v-for="{ key, word, row, saved, meaning } in previewRows" :key="key" :class="{ saved, failed: row?.error }">
                <component :is="saved ? 'details' : 'div'" class="candidate-frame">
                  <summary v-if="saved" class="saved-summary">
                    <span class="saved-check" aria-hidden="true">✓</span>
                    <b>{{ word }}</b><span class="saved-state">{{ row ? '已在生词本' : '已加入' }}</span>
                  </summary>
                  <div v-if="row" class="candidate">
                    <div v-if="!saved" class="candidate-bar">
                      <label class="candidate-head">
                        <input v-model="row.checked" type="checkbox" :disabled="candidateBusy" :aria-label="`选择 ${row.word}`" />
                        <span class="candidate-title">
                          <b>{{ row.word }}</b>
                          <span class="badge" :class="row.state">{{ chosenMeaning(row) ? '待加入' : !row.choice ? '请选择释义' : row.meaning.trim() ? '新词' : '待补释义' }}</span>
                        </span>
                      </label>
                      <button type="button" class="add-one" :aria-label="`加入 ${row.word}`"
                        :disabled="!canConfirmPhoto || !completeCandidate(row)" @click="addCandidates(row)">{{ singleAddKey === row.key && candidateBusy ? '加入中…' : '加入' }}</button>
                    </div>
                    <span v-if="row.choice !== SUBMIT && (chosenMeaning(row) || row.meaning)" class="candidate-definition">{{ [chosenMeaning(row)?.partOfSpeech ?? row.partOfSpeech, chosenMeaning(row)?.meaning ?? row.meaning].filter(Boolean).join(' ') }}</span>
                    <small v-if="row.recognized" class="revision">照片上是「{{ row.recognized }}」，已按拼写改正</small>
                    <select v-if="row.meanings.length" v-model="row.choice" :disabled="candidateBusy" @change="row.checked = !chosenInNotebook(row)" :aria-label="`${row.word} 的释义`">
                      <option v-if="row.state === 'choose'" value="" disabled>请选择一个释义</option>
                      <option v-for="meaning in row.meanings" :key="meaning.meaningId" :value="meaning.meaningId">{{ [meaning.partOfSpeech, meaning.meaning].filter(Boolean).join(' ') }}（{{ meaning.bookName }}{{ inNotebook(meaning.wordKey, meaning.meaningKey) ? ' · 已在生词本' : '' }}）</option>
                      <option :value="SUBMIT">{{ row.hasPrintedMeaning ? '都不对，用照片上的释义提交审核' : '没有合适的释义，自己填写' }}</option>
                    </select>
                    <div v-if="row.choice === SUBMIT" class="edit-row">
                      <label>拼写<input v-model="row.word" maxlength="100" placeholder="单词或短语" :disabled="candidateBusy" :aria-label="`${row.word} 的拼写`" /></label>
                      <label>词性<NotebookPartOfSpeech v-model="row.partOfSpeech" :original="row.printedPartOfSpeech" :catalog-labels="catalogLabels(row.word, row.meanings)"
                        :disabled="candidateBusy" :aria-label="`${row.word} 的词性`" /></label>
                      <label>中文释义<textarea v-model="row.meaning" rows="2" maxlength="500" placeholder="填写中文释义" :disabled="candidateBusy" :aria-label="`${row.word} 的中文释义`"></textarea></label>
                    </div>
                    <small v-if="row.error" class="review">{{ row.error }}</small>
                  </div>
                  <p v-else class="saved-definition">{{ meaning }}</p>
                </component>
              </li>
            </ul>
            <p v-if="incompleteCount" class="hint">{{ incompleteCount }} 个已选词还需选择释义或补全内容，可先加入其他已填好的词。</p>
          </section>
          <p v-if="photoDone && error" class="status error" role="alert">{{ error }} <button type="button" @click="load">重试</button></p>
          </template>
        </div>
        <footer v-if="showCandidates && !listOpen" class="photo-footer">
          <button type="button" :disabled="candidateBusy" @click="closePhoto">{{ candidates.length ? '清除预览' : '完成' }}</button>
          <button v-if="candidates.some(row => !chosenInNotebook(row))" type="button" class="primary" :disabled="!canConfirmPhoto || !readyRows.length" @click="addCandidates()">{{ readyRows.length ? `加入所选 ${readyRows.length} 个` : '加入所选' }}</button>
        </footer>
      </dialog>
      <p v-if="searchError" class="ip-alert" role="alert">{{ searchError }} <button type="button" :disabled="searching || !keyword.trim()" @click="search">重试</button></p>
      <p v-else-if="searching" class="status loading" role="status">正在搜索词库…</p>
      <div v-else-if="searched" class="results" aria-label="词库中的释义">
        <p v-if="!exactFound" class="status miss">词库里没有「{{ searchedKeyword }}」{{ groups.length ? '，下面是拼写相近的词' : '' }}。</p>
        <article v-for="group in groups" :key="group.wordId" class="result">
          <h3><span lang="en">{{ group.word }}</span><small v-if="group.phonetic"> {{ group.phonetic }}</small></h3>
          <ul>
            <li v-for="meaning in group.meanings" :key="meaning.meaningId">
              <span class="meaning"><b v-if="meaning.partOfSpeech">{{ meaning.partOfSpeech }}</b> {{ meaning.meaning }}<small>{{ meaning.bookName }}</small></span>
              <span v-if="inNotebook(meaning.wordKey, meaning.meaningKey)" class="badge learned">已在生词本</span>
              <button v-else type="button" class="add" :disabled="saving || !ready" @click="addExisting(meaning)">加入</button>
            </li>
          </ul>
        </article>
        <button v-if="!showSubmit" type="button" class="add-new" @click="openSubmit">{{ exactFound ? '没有我要的释义，自己填写' : `自己填写「${searchedKeyword}」的释义` }}</button>
      </div>
      <form v-if="showSubmit" class="submit" @submit.prevent="submit">
        <h3>填写新释义</h3>
        <div class="fields">
          <label>单词或短语<input v-model="draft.word" maxlength="100" required /></label>
          <label>词性<NotebookPartOfSpeech v-model="draft.partOfSpeech" :catalog-labels="catalogLabels(draft.word, matches)" /></label>
          <label class="wide">中文释义<input v-model="draft.meaning" maxlength="500" required /></label>
        </div>
        <p class="hint note">新释义要经管理员审核，审核通过后才开始学，也才对其他同学可见；没通过的词会留在生词本里并显示原因，不再安排学习，可以修改后重新提交。全新单词审核通过前没有音标和发音。</p>
        <div class="actions">
          <span v-if="sameSubmittedMeaning(draft.word, draft.meaning)" class="badge learned">已在生词本</span>
          <button v-else type="submit" class="primary" :disabled="saving || !ready || !draft.word.trim() || !draft.meaning.trim()">提交并加入</button>
          <button type="button" class="quiet" :disabled="saving" @click="showSubmit = false">取消</button>
        </div>
      </form>
    </template>
    <template v-if="studentId">
      <p v-if="notice" class="status notice" role="status">{{ notice }}</p>
      <p v-if="error" class="ip-alert" role="alert">{{ error }} <button type="button" :disabled="loading" @click="load">重试</button></p>
      <p v-else-if="loading && !ready" class="status loading" role="status">正在读取生词本…</p>
      <component :is="mode ? 'div' : 'details'" v-if="mode === 'results' || (!mode && ready)" :key="studentId" class="notebook-list">
        <summary v-if="!mode"><span class="summary-label">查看生词本</span><span class="summary-count">{{ items.length }}</span><span v-if="pendingCount" class="badge pending">待审核 <b>{{ pendingCount }}</b></span><span v-if="rejectedCount" class="badge rejected">未通过 <b>{{ rejectedCount }}</b></span></summary>
        <ul v-if="visibleItems.length" class="items" :class="{ paged: mode === 'results' }" aria-label="生词本里的词">
          <li v-for="item in visibleItems" :key="item.id" :class="[`is-${item.status}`, { editing: editing === item.id }]">
            <span class="item-text"><b>{{ item.word }}</b> <i v-if="item.partOfSpeech">{{ item.partOfSpeech }}</i> {{ item.meaning }}<small v-if="item.status === 'rejected'" class="review">{{ item.reviewComment ? `未通过原因：${item.reviewComment}` : '审核未通过，未说明原因' }}</small><small v-else-if="item.status === 'pending'" class="revision">审核通过后开始学</small><template v-else-if="item.original"><small class="revision">原来填写：{{ originalText(item.original) }}</small><small class="revision">{{ item.reviewComment || '审核时修正了内容' }}</small></template><small v-for="(source, index) in familySources(item)" :key="index" class="revision">来自 <span lang="en">{{ source.word }}</span> · {{ familyRelationLabel(source.relationType, source.direction) }}</small></span>
            <small v-if="mode && item.addedAt" class="added-date">{{ addedDate(item.addedAt) }} 加入</small>
            <div class="entry-actions">
              <span class="badges">
                <span v-if="item.status === 'pending'" class="badge pending">待审核</span>
                <span v-if="item.status === 'rejected'" class="badge rejected">未通过</span>
                <span v-if="item.status !== 'rejected' && item.original" class="badge revised">审核时已修改</span>
                <span v-if="item.learned" class="badge learned">已学</span>
                <span v-if="item.addedBy === 'teacher' && !teacherFiltered" class="badge teacher">老师加入</span>
              </span>
              <button v-if="item.status === 'rejected' && editing !== item.id" type="button" class="link" :disabled="saving" :aria-label="`修改并重新提交 ${item.word}`" @click="openResubmit(item)">修改并重新提交</button>
              <button v-if="teacher || item.addedBy === 'student'" type="button" class="link" :disabled="saving" :aria-label="`移除 ${item.word}`" @click="remove(item)">移除</button>
            </div>
            <form v-if="editing === item.id" class="submit resubmit" :aria-label="`修改 ${item.word}`" @submit.prevent="resubmit(item)">
              <div class="fields">
                <label>单词或短语<input v-model="edit.word" maxlength="100" required /></label>
                <label>词性<NotebookPartOfSpeech v-model="edit.partOfSpeech" :original="item.partOfSpeech" :catalog-labels="catalogLabels(edit.word, matches)" /></label>
                <label class="wide">中文释义<input v-model="edit.meaning" maxlength="500" required /></label>
              </div>
              <p class="hint">修改后重新提交给管理员审核，审核通过后开始学。</p>
              <p v-if="editError" class="status error" role="alert">{{ editError }}</p>
              <div class="actions">
                <button type="submit" class="primary" :disabled="saving || !edit.word.trim() || !edit.meaning.trim()">重新提交</button>
                <button type="button" :disabled="saving" @click="editing = ''">取消</button>
              </div>
            </form>
          </li>
        </ul>
        <p v-else class="status">生词本还是空的，搜索单词加入吧。</p>
      </component>
    </template>
  </section>
</template>

<script lang="ts">
// A rejected item stays listed with Lexarbor's reason (reviewComment, null when none was given) and is not learned.
// A revised item (review approved it with changed text) carries original, what was entered, and the note in reviewComment.
interface Original { word: string; partOfSpeech: string | null; meaning: string }
interface FamilySource { word: string; relationType: string; direction: string }
export interface NotebookItem { id: string; wordKey: string; meaningKey: string; word: string; partOfSpeech: string | null; meaning: string; status: 'ready' | 'pending' | 'rejected'; reviewComment?: string | null; original?: Original | null; familySources?: FamilySource[]; familySource?: FamilySource | null; addedBy: 'student' | 'teacher'; addedAt: string; learned: boolean }
</script>

<script setup lang="ts">
import { computed, onUnmounted, reactive, ref, watch } from 'vue'
import CloseButton from '../common/CloseButton.vue'
import VocabularyWordFamily from './VocabularyWordFamily.vue'
import NotebookPhotoTasks from './NotebookPhotoTasks.vue'
import NotebookPartOfSpeech from './NotebookPartOfSpeech.vue'
import { familyRelationLabel } from './vocabularyFamily'

type Item = NotebookItem
const familySources = (item: Item) => item.familySources ?? (item.familySource ? [item.familySource] : [])
interface Match { wordId: string; word: string; wordKey: string; phoneticUk: string | null; phoneticUs: string | null; bookId: string; bookName: string; meaningId: string; partOfSpeech: string | null; meaning: string; meaningKey: string }

// Photo import preview (ADR-0027): Lexarbor's existing meanings come first; a new word is submitted for review.
interface PhotoMeaning { meaningId: string; word: string; wordKey: string; partOfSpeech: string | null; meaning: string; meaningKey: string; bookName: string }
interface PhotoSelection { key: number; word: string; meaningId?: string; partOfSpeech?: string | null; meaning?: string }
interface PhotoCandidate { key: number; word: string; recognized: string | null; partOfSpeech: string | null; meaning: string | null; state: 'matched' | 'choose' | 'new'; meaningId: string | null; meanings: PhotoMeaning[]; selection?: PhotoSelection; error?: string }
interface AddedWord { key: number; word: string; meaning: string | null }
interface PhotoStatus { fileName?: string; addedTotal?: number; addedWords?: AddedWord[]; startedAt?: string; total?: number; processed?: number; id: string; version: number; state: 'recognizing' | 'ready' | 'failed' | 'adding'; candidates?: PhotoCandidate[]; message?: string; added: number; failed: number }
// choice: a meaning ID, SUBMIT to submit the (editable) printed text, or '' while a choice is still needed.
interface CandidateRow { key: number; checked: boolean; word: string; recognized: string | null; printedPartOfSpeech: string | null; partOfSpeech: string; meaning: string; hasPrintedMeaning: boolean; state: PhotoCandidate['state']; meanings: PhotoMeaning[]; choice: string; error: string }

// teacher: the Teacher Portal's routes for the selected student; otherwise the student's own User Portal routes.
const props = defineProps<{ studentId: string; fetcher: (url: string, options?: RequestInit) => Promise<Response>; teacher?: boolean
  mode?: 'catalog' | 'results'
  pageItems?: NotebookItem[]
  teacherFiltered?: boolean
  refreshPage?: (message?: string) => void
}>()

const items = ref<Item[]>([]), matches = ref<Match[]>([])
const visibleItems = computed(() => props.mode === 'results' ? props.pageItems ?? [] : items.value)
// The teacher card's summary line: words still waiting for review, and words review turned down.
const pendingCount = computed(() => items.value.filter(item => item.status === 'pending').length)
const rejectedCount = computed(() => items.value.filter(item => item.status === 'rejected').length)
const dateFormat = new Intl.DateTimeFormat('zh-CN', { month: 'numeric', day: 'numeric', timeZone: 'Asia/Shanghai' })
const addedDate = (value: string) => dateFormat.format(new Date(value))
const familyOpen = ref(false)
const ready = ref(false), loading = ref(false), saving = ref(false), searching = ref(false), searched = ref(false), showSubmit = ref(false)
const error = ref(''), searchError = ref(''), notice = ref(''), keyword = ref(''), searchedKeyword = ref('')
const draft = reactive({ word: '', partOfSpeech: '', meaning: '' })
// The rejected item being edited for resubmission (its id, or '' when no form is open).
const editing = ref(''), editError = ref('')
const edit = reactive({ word: '', partOfSpeech: '', meaning: '' })
const SUBMIT = '__submit__'
const candidates = ref<CandidateRow[]>([]), photo = ref<PhotoStatus | null>(null)
const singleAddKey = ref<number | null>(null)
const lastAddedWord = ref('')
const photoDialog = ref<HTMLDialogElement | null>(null)
const observedAt = ref(Date.now())
const elapsedSeconds = computed(() => {
  const start = Date.parse(photo.value?.startedAt ?? '')
  return photo.value?.state === 'recognizing' && Number.isFinite(start)
    ? Math.max(0, Math.floor((observedAt.value - start) / 1000)) : null
})
const taskNotice = ref('')
const listOpen = ref(false)
const writingPhoto = ref(false)
const selectedId = ref('')
function showList() {
  if (writingPhoto.value) return
  stopPhotoRequests()
  listOpen.value = true
}
function openImportDialog(kind: 'photo' | 'family', event: MouseEvent) {
  // Safari does not focus a tapped button before showModal records the return target.
  if (event.currentTarget instanceof HTMLButtonElement) event.currentTarget.focus({ preventScroll: true })
  if (kind === 'family') {
    familyOpen.value = true
    return
  }
  taskNotice.value = ''
  photoDialog.value?.showModal()
  showList()
}
function resetDetail() {
  singleAddKey.value = null
  taskNotice.value = ''
  stopPhotoRequests()
  photo.value = null
  candidates.value = []
  retryPhoto.value = null
  selectedId.value = ''
  statusError.value = false
  photoError.value = ''
  listOpen.value = false
}
function selectPhoto(id: string) {
  if (selectedId.value !== id) resetDetail()
  selectedId.value = id
  listOpen.value = false
  void refreshPhoto()
}
function newPhoto(file: File) {
  resetDetail()
  void importPhoto(file)
}
const photoAction = ref(false), uploading = ref(false), statusError = ref(false), photoError = ref('')
const retryPhoto = ref<File | null>(null)
let generation = 0, request: AbortController | null = null, searchRequest: AbortController | null = null, photoRequest: AbortController | null = null
let photoPoll: ReturnType<typeof setTimeout> | undefined

const photoBusy = computed(() => uploading.value || photo.value?.state === 'recognizing')
const adding = computed(() => photo.value?.state === 'adding')
const photoDone = computed(() => photo.value?.state === 'ready')
const candidateBusy = computed(() => photoAction.value || adding.value)
const showCandidates = computed(() => photoDone.value || (adding.value && singleAddKey.value !== null))
const canConfirmPhoto = computed(() => photoDone.value && ready.value && !photoAction.value && !statusError.value)
const photoLocked = computed(() => photoAction.value || photoBusy.value || adding.value || photoDone.value || statusError.value)
const photoSummary = computed(() => {
  const result = photo.value
  if (!result || result.state !== 'ready') return ''
  if (result.failed) return `已加入 ${result.added} 个，${result.failed} 个未确认加入，详见下方。`
  if (lastAddedWord.value) return `已将「${lastAddedWord.value}」加入生词本。`
  const added = result.addedTotal ?? result.added
  return added ? `已加入 ${added} 个；新词审核通过后开始学。` : ''
})

const student = () => encodeURIComponent(props.studentId)
const url = (path: '' | 'search' | 'items' | string) => props.teacher
  ? path === 'search' ? 'api/admin/vocabulary/notebook/search' : `api/admin/vocabulary/students/${student()}/notebook${path ? '/' + path : ''}`
  : `/api/vocabulary/notebook${path ? '/' + path : ''}?studentId=${student()}`
const append = (path: string, query: string) => path + (path.includes('?') ? '&' : '?') + query
const originalText = (original: Original) => [original.word, original.partOfSpeech, original.meaning].filter(Boolean).join(' ')

const groups = computed(() => {
  const byWord = new Map<string, { wordId: string; word: string; wordKey: string; phonetic: string; meanings: Match[] }>()
  for (const match of matches.value) {
    const group = byWord.get(match.wordId) ?? { wordId: match.wordId, word: match.word, wordKey: match.wordKey, phonetic: match.phoneticUs || match.phoneticUk ? `/${match.phoneticUs || match.phoneticUk}/` : '', meanings: [] }
    group.meanings.push(match)
    byWord.set(match.wordId, group)
  }
  return [...byWord.values()]
})
// Lexarbor's catalog key: trimmed, ASCII letters lowered. Its search also lists
// longer words with the same prefix, which do not mean the keyword itself is known.
const catalogKey = (text: string) => text.trim().replace(/[A-Z]/g, letter => letter.toLowerCase())
function catalogLabels(word: string, meanings: Pick<Match, 'wordKey' | 'partOfSpeech'>[]) {
  const key = catalogKey(word)
  // Catalog labels can be longer than the notebook submission's 32-character limit.
  return meanings.filter(meaning => meaning.wordKey === key && (meaning.partOfSpeech?.trim().length ?? 0) <= 32)
    .map(meaning => meaning.partOfSpeech)
}
const exactFound = computed(() => groups.value.some(group => group.wordKey === catalogKey(searchedKeyword.value)))
// Notebook items and catalog meanings share Lexarbor's comparison keys (the memory-card key).
// A rejected item does not count: adding the catalog meaning replaces it.
interface Key { wordKey: string; meaningKey: string }
const keyId = (wordKey: string, meaningKey: string) => JSON.stringify([wordKey, meaningKey])
const included = ref(new Set<string>())
const candidateKeys = computed(() => {
  const keys = new Map<string, Key>()
  function add(wordKey: string, meaningKey: string) {
    if (wordKey && meaningKey) keys.set(keyId(wordKey, meaningKey), { wordKey, meaningKey })
  }
  for (const match of matches.value) add(match.wordKey, match.meaningKey)
  for (const row of candidates.value) {
    for (const meaning of row.meanings) add(meaning.wordKey, meaning.meaningKey)
    if (row.choice === SUBMIT) add(catalogKey(row.word), catalogKey(row.meaning))
  }
  if (showSubmit.value) add(catalogKey(draft.word), catalogKey(draft.meaning))
  return [...keys.values()]
})
const inNotebook = (wordKey: string, meaningKey: string) => props.mode === 'catalog'
  ? included.value.has(keyId(wordKey, meaningKey)) : items.value.some(item =>
  item.status !== 'rejected' && item.wordKey === wordKey && item.meaningKey === meaningKey)

const chosenMeaning = (row: CandidateRow) => row.meanings.find(option => option.meaningId === row.choice)
function sameSubmittedMeaning(word: string, meaning: string) {
  if (props.mode === 'catalog') return inNotebook(catalogKey(word), catalogKey(meaning))
  return items.value.some(item => item.status !== 'rejected' && catalogKey(item.word) === catalogKey(word)
    && item.meaning.trim() === meaning.trim())
}
const chosenInNotebook = (row: CandidateRow) => {
  if (row.choice === SUBMIT) return sameSubmittedMeaning(row.word, row.meaning)
  if (!row.choice && row.meanings.length) return row.meanings.every(option => inNotebook(option.wordKey, option.meaningKey))
  const meaning = chosenMeaning(row)
  return !!meaning && inNotebook(meaning.wordKey, meaning.meaningKey)
}
const selectedRows = computed(() => candidates.value.filter(row => row.checked && !chosenInNotebook(row)))
const previewRows = computed(() => [
  ...candidates.value.map(row => ({ key: row.key, word: row.word, row, saved: chosenInNotebook(row), meaning: null })),
  ...(photo.value?.addedWords ?? []).map(entry => ({ ...entry, row: null, saved: true })),
].sort((a, b) => a.key - b.key))
const savedCount = computed(() => previewRows.value.filter(entry => entry.saved).length)
const checkedCount = computed(() => selectedRows.value.length)
const completeCandidate = (row: CandidateRow) => row.choice === SUBMIT
  ? !!row.word.trim() && !!row.meaning.trim() : !!chosenMeaning(row)
const readyRows = computed(() => selectedRows.value.filter(completeCandidate))
const incompleteCount = computed(() => checkedCount.value - readyRows.value.length)

class PhotoTaskRemoved extends Error {}

async function call<T>(path: string, options: RequestInit = {}): Promise<T> {
  const response = await props.fetcher(path, { cache: 'no-store', ...options })
  const body = await response.json().catch(() => null)
  if (response.status === 410 && body?.code === 'PHOTO_TASK_REMOVED') throw new PhotoTaskRemoved(body.message)
  if (!response.ok || body?.success !== true) throw new Error(typeof body?.message === 'string' ? body.message : '生词本暂时不可用，请重试')
  return body.data as T
}

let membershipTimer: ReturnType<typeof setTimeout> | undefined
async function readMembership() {
  clearTimeout(membershipTimer)
  request?.abort()
  const controller = request = new AbortController()
  ready.value = false
  error.value = ''
  try {
    const keys = candidateKeys.value
    const found = new Set<string>()
    for (let i = 0; i < keys.length; i += 100) {
      const data = await call<{ included: Key[] }>(url('membership'), {
        method: 'POST', signal: controller.signal, headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ keys: keys.slice(i, i + 100) }),
      })
      if (controller.signal.aborted) return
      for (const key of data.included) found.add(keyId(key.wordKey, key.meaningKey))
    }
    included.value = found
    ready.value = true
  } catch (failure) {
    if (!controller.signal.aborted) error.value = failure instanceof Error ? failure.message : '读取收录状态失败'
  }
}

if (props.mode === 'catalog') watch(() => JSON.stringify(candidateKeys.value), () => {
  clearTimeout(membershipTimer)
  request?.abort()
  ready.value = false
  membershipTimer = setTimeout(() => void readMembership(), 150)
}, { flush: 'sync' })

async function load() {
  if (props.mode) {
    props.refreshPage?.(notice.value)
    if (props.mode === 'catalog' && active) await readMembership()
    return
  }
  request?.abort()
  const epoch = ++generation, controller = request = new AbortController()
  if (!props.studentId) return
  loading.value = true; error.value = ''
  try {
    const data = await call<{ items: Item[] }>(url(''), { signal: controller.signal })
    if (epoch !== generation) return
    items.value = Array.isArray(data.items) ? data.items : []
    ready.value = true
  } catch (failure) {
    if (epoch === generation && !controller.signal.aborted) error.value = failure instanceof Error ? failure.message : '生词本暂时不可用，请重试'
  } finally {
    if (epoch === generation) loading.value = false
  }
}

async function search() {
  const text = keyword.value.trim()
  if (!text) return
  searchRequest?.abort()
  const controller = searchRequest = new AbortController()
  searching.value = true; searchError.value = ''; notice.value = ''; showSubmit.value = false
  try {
    const data = await call<{ items: Match[] }>(append(url('search'), 'keyword=' + encodeURIComponent(text)), { signal: controller.signal })
    if (controller !== searchRequest) return
    matches.value = Array.isArray(data.items) ? data.items : []
    searchedKeyword.value = text; searched.value = true
    if (!exactFound.value) openSubmit()
  } catch (failure) {
    if (controller === searchRequest && !controller.signal.aborted) searchError.value = failure instanceof Error ? failure.message : '词库暂时不可用，请重试'
  } finally {
    if (controller === searchRequest) searching.value = false
  }
}

const catalogInput = ref<HTMLInputElement | null>(null)
function searchFor(text: string) {
  keyword.value = text
  catalogInput.value?.focus()
  return search()
}
function refreshCatalog() {
  notice.value = ''
  return readMembership()
}
defineExpose({ searchFor, refreshCatalog })

function openSubmit() {
  draft.word = searchedKeyword.value || keyword.value.trim(); draft.partOfSpeech = ''; draft.meaning = ''
  showSubmit.value = true
}

async function save(body: object, success: string | ((entry: Item | null) => string)) {
  saving.value = true; notice.value = ''; error.value = ''
  try {
    const entry = await call<Item>(url('items'), { method: 'POST', body: JSON.stringify(body), headers: { 'Content-Type': 'application/json' } })
    notice.value = typeof success === 'string' ? success : success(entry ?? null)
    await load()
  } catch (failure) {
    error.value = failure instanceof Error ? failure.message : '加入失败，请重试'
  } finally {
    saving.value = false
  }
}

function addExisting(match: Match) {
  if (!ready.value || saving.value || inNotebook(match.wordKey, match.meaningKey)) return
  return save({ word: match.word, meaningId: match.meaningId }, `已加入「${match.word}」`)
}

async function submit() {
  const word = draft.word.trim(), meaning = draft.meaning.trim()
  if (saving.value || !ready.value || !word || !meaning || sameSubmittedMeaning(word, meaning)) return
  await save({ word, meaning, ...(draft.partOfSpeech.trim() ? { partOfSpeech: draft.partOfSpeech.trim() } : {}) }, entry => entry?.status === 'ready' ? `已提交「${word}」，已通过审核，可以开始学` : `已提交「${word}」，审核通过后开始学`)
  if (!error.value) showSubmit.value = false
}

function openResubmit(item: Item) {
  edit.word = item.word; edit.partOfSpeech = item.partOfSpeech ?? ''; edit.meaning = item.meaning
  editError.value = ''; notice.value = ''; editing.value = item.id
}

// Either the student or a teacher may resubmit any rejected word; on failure the form stays open with the message.
async function resubmit(item: Item) {
  const word = edit.word.trim(), meaning = edit.meaning.trim(), partOfSpeech = edit.partOfSpeech.trim()
  if (!word || !meaning) return
  saving.value = true; notice.value = ''; editError.value = ''
  try {
    const entry = await call<Item>(url(`items/${encodeURIComponent(item.id)}/resubmit`), { method: 'POST', body: JSON.stringify({ word, meaning, ...(partOfSpeech ? { partOfSpeech } : {}) }), headers: { 'Content-Type': 'application/json' } })
    editing.value = ''
    notice.value = entry?.status === 'ready' ? `已重新提交「${word}」，已通过审核` : `已重新提交「${word}」，审核通过后开始学`
    await load()
  } catch (failure) {
    editError.value = failure instanceof Error ? failure.message : '重新提交失败，请重试'
  } finally {
    saving.value = false
  }
}

function pickPhoto(event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  input.value = ''
  if (file) void importPhoto(file)
}

function stopPhotoRequests() {
  clearTimeout(photoPoll)
  photoRequest?.abort()
  photoRequest = null
  photoAction.value = false
  uploading.value = false
}

function applyPhoto(result: PhotoStatus | null, closed: boolean) {
  observedAt.value = Date.now()
  const previous = photo.value
  const key = singleAddKey.value
  if (result?.state !== 'adding') singleAddKey.value = null
  photo.value = result
  photoError.value = result?.state === 'failed' ? result.message || '照片识别失败，请重试' : ''
  statusError.value = false
  if (result?.state === 'ready') {
    retryPhoto.value = null
    if (previous?.id === result.id && previous.version === result.version && previous.state === 'ready') return
    const priorRows = previous?.id === result.id ? new Map(candidates.value.map(row => [row.key, row])) : new Map()
    lastAddedWord.value = result.addedWords?.find(entry => entry.key === key)?.word ?? ''
    candidates.value = (result.candidates ?? []).map(candidate => {
      const existing = priorRows.get(candidate.key)
      if (existing) {
        existing.error = candidate.error ?? ''
        return existing
      }
      const selection = candidate.selection
      const choice = selection ? (selection.meaningId || SUBMIT)
        : candidate.state === 'matched' && candidate.meaningId ? candidate.meaningId : candidate.state === 'new' ? SUBMIT : ''
      const meaning = selection?.meaning ?? candidate.meaning ?? ''
      const row: CandidateRow = {
        key: candidate.key, checked: true, word: selection?.word ?? candidate.word, recognized: candidate.recognized,
        printedPartOfSpeech: candidate.partOfSpeech, partOfSpeech: (selection ? selection.partOfSpeech : candidate.partOfSpeech) ?? '', meaning,
        hasPrintedMeaning: !!candidate.meaning?.trim(), state: candidate.state, meanings: candidate.meanings ?? [],
        choice, error: candidate.error ?? '',
      }
      if (chosenInNotebook(row)) row.checked = false
      return row
    })
    if (result.version) void load()
  } else if (!result) {
    candidates.value = []
    if (!closed && (previous?.state === 'adding' || previous?.state === 'recognizing')) {
      photoError.value = '这次导入已关闭或过期，请查看生词本后重试。'
      void load()
    }
  }
}

async function requestPhoto(path: string, options: RequestInit = {}) {
  stopPhotoRequests()
  const controller = photoRequest = new AbortController()
  photoAction.value = true
  writingPhoto.value = !!options.method
  uploading.value = options.method === 'PUT'
  photoError.value = ''
  try {
    const result = await call<PhotoStatus | null>(path, { ...options, signal: controller.signal })
    if (controller !== photoRequest) return
    if (result) selectedId.value = result.id
    applyPhoto(result, options.method === 'DELETE')
    if (options.method === 'DELETE' && !result) listOpen.value = photoDialog.value?.open ?? false
  } catch (failure) {
    if (controller !== photoRequest) return
    if (failure instanceof PhotoTaskRemoved) {
      applyPhoto(null, true)
      taskNotice.value = failure.message
      selectedId.value = ''
      retryPhoto.value = null
      listOpen.value = photoDialog.value?.open ?? false
      void load()
      return
    }
    statusError.value = options.method !== 'PUT' || photo.value !== null
    photoError.value = failure instanceof Error ? failure.message : '拍照导入暂时不可用，请重试'
  } finally {
    if (controller === photoRequest) {
      photoRequest = null
      writingPhoto.value = false
      photoAction.value = false
      uploading.value = false
      if (!statusError.value && (photo.value?.state === 'recognizing' || adding.value))
        photoPoll = setTimeout(() => void refreshPhoto(), 2500)
    }
  }
}

const photoPath = () => append(url('photo'), 'importId=' + encodeURIComponent(selectedId.value))
const refreshPhoto = () => requestPhoto(photoPath())

// The portal owns recognition once it accepts the upload.
async function importPhoto(file: File) {
  if (!props.studentId || photoLocked.value) return
  listOpen.value = false
  notice.value = ''
  if (!/^image\/(jpeg|png)$/.test(file.type) || !file.size || file.size > 20 * 1024 * 1024) {
    photoError.value = '请上传一张 20 MB 以内的 JPG 或 PNG 图片'
    retryPhoto.value = null
    return
  }
  if (file !== retryPhoto.value || !selectedId.value || photo.value?.state === 'failed') {
    selectedId.value = Array.from(crypto.getRandomValues(new Uint8Array(16)), byte => byte.toString(16).padStart(2, '0')).join('')
  }
  retryPhoto.value = file
  const form = new FormData()
  form.append('file', file)
  await requestPhoto(photoPath(), { method: 'PUT', body: form })
}

async function addCandidates(single?: CandidateRow) {
  const current = photo.value
  if (!current || !canConfirmPhoto.value) return
  if (single && (!candidates.value.includes(single) || chosenInNotebook(single) || !completeCandidate(single))) return
  const targets = single ? [single] : readyRows.value
  if (!targets.length) return
  singleAddKey.value = single?.key ?? null
  const rows: PhotoSelection[] = targets.map(row => {
    const meaning = chosenMeaning(row)
    return meaning ? { key: row.key, word: meaning.word, meaningId: meaning.meaningId }
      : { key: row.key, word: row.word.trim(), meaning: row.meaning.trim(), partOfSpeech: row.partOfSpeech.trim() || null }
  })
  await requestPhoto(url(`photo/${current.id}/confirm`), {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ version: current.version, rows }),
  })
}

async function closePhoto() {
  const current = photo.value
  if (adding.value || photoAction.value) return
  retryPhoto.value = null
  if (current) await requestPhoto(url(`photo/${current.id}`), { method: 'DELETE' })
  else photoError.value = ''
}

async function remove(item: Item) {
  saving.value = true; notice.value = ''; error.value = ''
  try {
    await call(url(`items/${encodeURIComponent(item.id)}/remove`), { method: 'POST', body: '{}', headers: { 'Content-Type': 'application/json' } })
    if (props.mode === 'results') props.refreshPage?.(`已移除「${item.word}」`)
    items.value = items.value.filter(entry => entry.id !== item.id)
  } catch (failure) {
    error.value = failure instanceof Error ? failure.message : '移除失败，请重试'
  } finally {
    saving.value = false
  }
}

let active = true
watch(() => props.studentId, () => {
  singleAddKey.value = null
  selectedId.value = ''
  writingPhoto.value = false
  listOpen.value = false
  familyOpen.value = false
  photoDialog.value?.close()
  items.value = []; matches.value = []; ready.value = false; searched.value = false; showSubmit.value = false; editing.value = ''; editError.value = ''
  keyword.value = ''; notice.value = ''; searchError.value = ''
  searchRequest?.abort()
  searchRequest = null
  searching.value = false
  stopPhotoRequests()
  photo.value = null; candidates.value = []; retryPhoto.value = null; photoError.value = ''; statusError.value = false
  photoAction.value = false
  if (props.mode === 'results') return
  if (props.mode === 'catalog') {
    included.value = new Set()
    void readMembership()
  } else void load()
}, { immediate: true, flush: 'sync' })
onUnmounted(() => { active = false; clearTimeout(membershipTimer); generation++; request?.abort(); searchRequest?.abort(); stopPhotoRequests() })
</script>

<style scoped>
/* The teacher drawer's card (no mode) sits under 每日学习量 and 教材 and shares their frame. It and the student
   catalog column are size containers, so the tiles, the form and the rows follow their own width, not the page's. */
.vocabulary-notebook { min-width: 0; display: flex; flex-direction: column; gap: 14px; padding: clamp(16px, 3vw, 22px); border: 1px solid var(--color-border); border-radius: var(--radius-xl); background: var(--color-surface-elevated); box-shadow: var(--shadow-rest); color: var(--color-text-primary); }
.is-panel, .inline-catalog { container: notebook / inline-size; }
.inline-catalog { padding: 0; border: 0; border-radius: 0; background: transparent; box-shadow: none; }

.notebook-head { display: flex; align-items: center; gap: 14px; }
.head-icon { flex: none; display: grid; place-items: center; width: 44px; height: 44px; border-radius: 14px; color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 10%, var(--paper-high)); box-shadow: inset 0 0 0 1px color-mix(in srgb, var(--color-brand) 16%, transparent); }
.head-icon svg, .tile-icon svg, .refresh svg, .search-field svg { fill: none; stroke: currentColor; stroke-linecap: round; stroke-linejoin: round; }
.head-icon svg { width: 22px; height: 22px; stroke-width: 1.7; }
.head-text { flex: 1; min-width: 0; display: grid; gap: 3px; }
.notebook-head h2 { margin: 0; font-family: var(--font-display); font-size: 19px; font-weight: 600; letter-spacing: .04em; line-height: 1.35; }
.head-summary { margin: 0; font-size: 13px; color: var(--color-text-secondary); font-variant-numeric: tabular-nums; }
button.refresh { display: inline-flex; align-items: center; gap: 6px; min-height: 38px; padding: 6px 14px; border-radius: var(--radius-full); color: var(--color-text-secondary); font-weight: 600; }
.refresh svg { width: 15px; height: 15px; stroke-width: 1.9; }
.refresh.busy svg { animation: notebook-spin .9s linear infinite; }

.search { display: flex; gap: 8px; }
.search-field { flex: 1; min-width: 0; display: flex; align-items: center; gap: 8px; padding: 0 12px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.search-field:hover { border-color: var(--color-border-hover); }
.search-field:focus-within { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.search-field svg { flex: none; width: 17px; height: 17px; stroke-width: 1.8; color: var(--color-text-tertiary); }
.search-field input { flex: 1; min-width: 0; min-height: 44px; padding: 0; border: 0; border-radius: 0; outline: 0; background: transparent; font-size: 16px; }
.search .primary, .submit .actions button { min-height: 44px; padding: 6px 20px; border-radius: var(--radius-full); }

.import-actions { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px; }
.import-actions > button { display: flex; align-items: center; gap: 12px; min-width: 0; min-height: 62px; padding: 10px 14px; text-align: left; border-color: var(--color-border-subtle); border-radius: var(--radius-lg); background: var(--color-surface); transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), transform .15s var(--ease-out-quart); }
.import-actions > button:hover { border-color: var(--color-border-hover); background: var(--paper-high); }
.import-actions > button:active { transform: scale(.98); }
.import-actions button[aria-expanded="true"] { border-color: var(--color-brand); }
.tile-icon { flex: none; display: grid; place-items: center; width: 38px; height: 38px; border-radius: 12px; color: var(--color-brand); background: color-mix(in srgb, var(--color-brand) 9%, var(--color-surface-elevated)); }
.tile-icon svg { width: 19px; height: 19px; stroke-width: 1.6; }
.tile-text { min-width: 0; display: grid; gap: 2px; }
.tile-text b { font-size: 14px; font-weight: 600; }
.tile-text small { font-size: 12px; color: var(--color-text-tertiary); }

input { font: inherit; font-size: 14px; padding: 9px 12px; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
.results, .submit { display: flex; flex-direction: column; gap: 10px; }
/* Catalog matches read like a dictionary: a headword with its phonetic, then one row per meaning. */
.results:not(.photo) { gap: 0; padding: 2px 16px 12px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-lg); background: var(--color-surface); }
.results:not(.photo):not(:has(.result)) { padding: 0; border: 0; background: none; }
.status.miss { padding: 12px 0 4px; color: var(--color-text-secondary); }
.result { padding: 12px 0 4px; }
.result + .result { border-top: 1px solid var(--color-border-subtle); }
.result h3 { display: flex; align-items: baseline; flex-wrap: wrap; gap: 2px 8px; margin: 0 0 2px; font: 600 17px/1.35 var(--font-sans); }
.result h3 small { font-size: 13px; font-weight: 400; color: var(--color-text-tertiary); }
.result ul, .items { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
.result ul { gap: 0; }
.result li { display: flex; align-items: center; gap: 12px; min-width: 0; padding: 8px 0; }
.result li + li { border-top: 1px dashed var(--color-border-subtle); }
.meaning, .item-text { flex: 1; min-width: 0; font-size: 14px; overflow-wrap: anywhere; }
.meaning { line-height: 1.5; }
.meaning b, .item-text i { margin-right: 2px; font-weight: 400; font-style: italic; color: var(--color-text-tertiary); }
.meaning small { display: block; margin-top: 1px; font-size: 12px; color: var(--color-text-tertiary); }
.item-text .review { display: block; margin-top: 2px; font-size: 12px; color: var(--color-accent-red); }
.item-text .revision { display: block; margin-top: 2px; font-size: 12px; color: var(--color-text-tertiary); }
button.add { display: inline-flex; align-items: center; gap: 5px; min-height: 36px; padding: 4px 14px 4px 11px; border-color: color-mix(in srgb, var(--color-brand) 32%, var(--color-border)); border-radius: var(--radius-full); color: var(--color-brand); font-weight: 600; transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart), border-color .2s var(--ease-out-quart); }
/* Plus and pencil glyphs are drawn, not written, so the buttons keep their plain names. */
button.add::before, button.add-new::before { content: ''; flex: none; width: 11px; height: 11px; background: linear-gradient(currentColor, currentColor) center / 100% 1.7px no-repeat, linear-gradient(currentColor, currentColor) center / 1.7px 100% no-repeat; }
button.add:hover:not(:disabled) { border-color: var(--color-brand); background: var(--color-brand); color: var(--paper-high); }
.result .badge.learned { padding-block: 3px; }
button.add-new { align-self: flex-start; display: inline-flex; align-items: center; gap: 7px; min-height: 40px; margin-top: 6px; padding: 6px 2px; border: 0; background: none; color: var(--color-brand); font-weight: 600; }
button.add-new::before { width: 13px; height: 13px; background: currentColor;
  -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M16.5 3.5a2.1 2.1 0 0 1 3 3L8 18l-4 1 1-4z'/%3E%3C/svg%3E") center / contain no-repeat;
  mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M16.5 3.5a2.1 2.1 0 0 1 3 3L8 18l-4 1 1-4z'/%3E%3C/svg%3E") center / contain no-repeat; }
button.add-new:hover { text-decoration: underline; text-underline-offset: 3px; }

.submit:not(.resubmit) { gap: 12px; padding: 16px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-lg); background: var(--color-surface); }
.submit h3 { margin: 0; font-size: 15px; font-weight: 600; }
.fields { display: grid; grid-template-columns: minmax(0, 1.3fr) minmax(0, 1fr); gap: 10px 12px; }
.fields .wide { grid-column: 1 / -1; }
.submit label { display: flex; flex-direction: column; gap: 5px; font-size: 12px; font-weight: 500; color: var(--color-text-secondary); }
.submit :is(input, select) { min-height: 42px; font-size: 16px; background: var(--color-surface-elevated); transition: border-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart); }
.submit :is(input, select):focus { outline: 0; border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.hint, .status { margin: 0; font-size: 13px; color: var(--color-text-tertiary); }
.note { display: flex; gap: 8px; padding: 10px 12px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-accent-blue) 7%, var(--color-surface-elevated)); font-size: 12px; line-height: 1.65; color: var(--color-text-secondary); }
.note::before { content: ''; flex: none; width: 14px; height: 14px; margin-top: 2px; background: var(--color-accent-blue);
  -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round'%3E%3Ccircle cx='12' cy='12' r='9'/%3E%3Cpath d='M12 11v5M12 7.5v.5'/%3E%3C/svg%3E") center / contain no-repeat;
  mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round'%3E%3Ccircle cx='12' cy='12' r='9'/%3E%3Cpath d='M12 11v5M12 7.5v.5'/%3E%3C/svg%3E") center / contain no-repeat; }
.status.error { color: var(--color-accent-red); }
.status.loading { display: inline-flex; align-items: center; gap: 8px; }
.status.loading::before { content: ''; flex: none; width: 13px; height: 13px; border: 2px solid var(--color-border); border-top-color: var(--color-brand); border-radius: 50%; animation: notebook-spin .7s linear infinite; }
.status.notice { display: flex; align-items: center; gap: 8px; padding: 9px 12px; border-radius: var(--radius-md); background: var(--color-accent-green-bg); color: var(--color-accent-green); font-weight: 500; }
.status.notice::before { content: ''; flex: none; width: 5px; height: 9px; margin: -2px 3px 0 2px; border: solid currentColor; border-width: 0 2px 2px 0; transform: rotate(45deg); }
@keyframes notebook-spin { to { transform: rotate(360deg); } }
.badges { display: flex; flex-shrink: 0; gap: 4px; }
.badge { padding: 1px 8px; font-size: 11px; white-space: nowrap; border-radius: var(--radius-full); color: var(--color-text-secondary); background: var(--color-surface-subtle); }
.badge.pending { color: var(--color-accent-orange); background: var(--color-accent-orange-bg); }
.badge.rejected { color: var(--color-accent-red); background: var(--color-accent-red-bg); }
.badge.learned { color: var(--color-accent-green); background: var(--color-accent-green-bg); }
.badge.teacher { color: var(--color-accent-blue); background: var(--color-accent-blue-bg); }
.actions { display: flex; align-items: center; gap: 8px; }
.resubmit { flex-basis: 100%; }
button { font: inherit; font-size: 13px; flex-shrink: 0; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 8px 14px; cursor: pointer; }
button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
button:disabled { opacity: 0.5; cursor: default; }
button.primary { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); font-weight: 600; }
button.primary:disabled { opacity: .42; }
button.quiet { border-color: transparent; background: transparent; color: var(--color-text-secondary); }
button.quiet:hover:not(:disabled) { background: var(--color-surface-subtle); }
button.link { align-self: flex-start; padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }

/* The teacher card's notebook: a disclosure row, then one hairline row per meaning. Words awaiting review or
   turned down carry a thin colour bar so they stand out in a long list. */
.notebook-list { border-top: 1px solid var(--color-border-subtle); }
.notebook-list summary { display: flex; align-items: center; gap: 8px; min-height: 44px; padding-top: 12px; font-size: 14px; font-weight: 600; cursor: pointer; list-style: none; transition: color .2s var(--ease-out-quart); }
.notebook-list summary::-webkit-details-marker { display: none; }
.notebook-list summary::after { content: ''; flex: none; width: 7px; height: 7px; margin: -4px 6px 0 auto; border: solid var(--color-text-secondary); border-width: 0 1.7px 1.7px 0; transform: rotate(45deg); transition: transform .25s var(--ease-out-quart), margin .25s var(--ease-out-quart); }
.notebook-list[open] > summary::after { margin-top: 4px; transform: rotate(225deg); }
.notebook-list summary:hover { color: var(--color-brand); }
.notebook-list summary:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; border-radius: var(--radius-sm); }
.notebook-list summary .badge { font-weight: 500; } .badge b { font-weight: 700; font-variant-numeric: tabular-nums; }
.summary-count { min-width: 22px; padding: 0 7px; border-radius: var(--radius-full); background: var(--color-surface-subtle); color: var(--color-text-secondary); font-size: 12px; font-weight: 600; line-height: 20px; text-align: center; font-variant-numeric: tabular-nums; }
.notebook-list > .status { padding: 8px 0 4px; }
.items:not(.paged) { gap: 0; margin-top: 4px; }
.items:not(.paged) > li { position: relative; display: grid; grid-template-columns: minmax(0, 1fr) auto; align-items: center; gap: 8px 14px; min-width: 0; padding: 12px 2px 12px 14px; border-bottom: 1px solid var(--color-border-subtle); }
.items:not(.paged) > li:last-child { border-bottom: 0; padding-bottom: 4px; }
.items:not(.paged) > li::before { content: ''; position: absolute; left: 0; top: 14px; bottom: 14px; width: 3px; border-radius: 2px; }
.items:not(.paged) > li.is-pending::before { background: var(--color-accent-orange); }
.items:not(.paged) > li.is-rejected::before { background: var(--color-accent-red); }
.items:not(.paged) > li:last-child::before { bottom: 6px; }
.items:not(.paged) .item-text { line-height: 1.55; color: var(--color-text-secondary); }
.items:not(.paged) .item-text > b { margin-right: 5px; font-size: 15px; font-weight: 600; color: var(--color-text-primary); }
.items:not(.paged) .entry-actions { display: flex; align-items: center; justify-content: flex-end; flex-wrap: wrap; gap: 4px 6px; }
.items:not(.paged) .badges { flex-wrap: wrap; justify-content: flex-end; }
.items:not(.paged) .badges:empty { display: none; }
.items:not(.paged) .link { min-height: 32px; padding: 4px 8px; border-radius: var(--radius-sm); font-size: 13px; font-weight: 600; color: var(--color-brand); }
.items:not(.paged) .link:hover:not(:disabled) { background: color-mix(in srgb, var(--color-brand) 8%, transparent); }
.items:not(.paged) .link[aria-label^="移除"] { font-weight: 400; color: var(--color-text-tertiary); }
.items:not(.paged) .link[aria-label^="移除"]:hover:not(:disabled) { color: var(--color-accent-red); background: var(--color-accent-red-bg); }
.items:not(.paged) .resubmit { grid-column: 1 / -1; padding: 14px; border-radius: var(--radius-md); background: var(--color-surface); }
/* Narrow cards (the phone drawer, the student catalog column): the badges and actions move under the text,
   so a long review reason keeps the full width. */
@container notebook (max-width: 460px) {
  .import-actions > button { flex-direction: column; justify-content: center; gap: 6px; padding: 12px 8px; text-align: center; }
  .fields { grid-template-columns: minmax(0, 1fr); }
  .items:not(.paged) > li { grid-template-columns: minmax(0, 1fr); gap: 6px; }
  .items:not(.paged) .entry-actions { justify-content: flex-start; }
  .items:not(.paged) .badges { margin-right: auto; justify-content: flex-start; }
  .items:not(.paged) .entry-actions:not(:has(.badge)) { margin-top: -4px; }
}
/* The student lookup results are not a notebook container; their resubmit form follows the viewport. */
@media (max-width: 480px) { .fields { grid-template-columns: minmax(0, 1fr); } }
@media (max-width: 360px) { .head-icon { display: none; } .notebook-head { gap: 10px; } }
@media (prefers-reduced-motion: reduce) { .refresh.busy svg, .status.loading::before { animation: none; } .import-actions > button, .notebook-list summary::after { transition: none; } }
.photo-button { position: relative; display: inline-flex; align-items: center; flex-shrink: 0; font-size: 13px; padding: 8px 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); cursor: pointer; }
.photo-dialog { box-sizing:border-box; width:min(540px, calc(100% - 24px)); max-height: min(84dvh, 740px); padding:0; margin:auto; border:1px solid var(--color-border); border-radius:16px; background:var(--color-surface-elevated); color:var(--color-text-primary); box-shadow:0 18px 60px rgb(0 0 0 / .18); }
.photo-dialog[open] { display:flex; flex-direction:column; }
.photo-dialog.show-preview { width:min(720px, calc(100% - 24px)); }
.photo-dialog::backdrop { background:rgb(30 32 27 / .38); }
.photo-dialog-head { flex:none; padding:6px 12px 6px 20px; border-bottom:1px solid var(--color-border); }
.photo-dialog-body { display:grid; grid-template-columns:minmax(0, 1fr); gap:12px; padding:20px; min-height:0; overflow:auto; overscroll-behavior:contain; overflow-wrap:anywhere; }
.photo-footer { flex:none; display:flex; justify-content:flex-end; gap:10px; padding:10px 20px; border-top:1px solid var(--color-border); }
.photo-footer button { min-height:44px; }
.photo-pick { display:grid; justify-items:center; gap:12px; padding:18px 8px; text-align:center; }
.photo-pick p { margin:0; font-size:15px; }
.photo-pick small,.elapsed { color:var(--color-text-secondary); font-size:13px; }
.photo-pick .photo-button { min-height:44px; padding:0 24px; color:var(--color-on-brand,white); background:var(--color-brand); font-weight:600; }
.elapsed { display:block; margin-bottom:6px; }
.photo-nav { display:flex; align-items:center; justify-content:space-between; gap:12px; border-bottom:1px solid var(--color-border-subtle); padding-bottom:8px; }
.photo-nav strong { font-size:13px; overflow-wrap:anywhere; text-align:right; }
.photo-nav .link { min-height:36px; font-size:14px; color:var(--color-brand); }
.photo-dialog .results { padding:0; border:0; background:transparent; }
.photo-button input { position: absolute; inset: 0; width: 100%; height: 100%; padding: 0; opacity: 0; cursor: inherit; }
.photo-feedback { display: flex; flex-wrap: wrap; align-items: center; gap: 12px; padding: 12px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-subtle); }
.photo-feedback-text { flex: 1 1 150px; min-width: 0; overflow-wrap: anywhere; }
.photo-feedback-text strong { display: block; font-size: 14px; margin-bottom: 4px; }
.photo-feedback .global-spinner { flex-shrink: 0; }
@media (prefers-reduced-motion: reduce) { .photo-feedback .global-spinner { animation: none; } }
.photo h3 { display:flex; align-items:baseline; flex-wrap:wrap; gap:4px 10px; font:600 16px/1.5 var(--font-sans); }
.photo h3 small { font-weight: 400; font-size: 12px; color: var(--color-text-tertiary); }
.candidates { list-style: none; margin: 0; padding: 0; display: flex; flex-direction: column; gap: 6px; }
.candidates li { display: flex; align-items: flex-start; gap: 10px; padding: 10px 12px; border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); background: var(--color-surface); }
.candidates li.failed { border-color: var(--color-accent-red); }
.candidate-frame { width:100%; min-width:0; }
.candidates li.saved { padding:0 12px; background:var(--color-accent-green-bg); }
.saved-summary { display:flex; align-items:center; gap:8px; min-height:44px; cursor:pointer; list-style:none; font-size:14px; }
.saved-summary::-webkit-details-marker { display:none; }
.saved-check { flex:none; color:var(--color-accent-green); font-weight:700; }
.saved-summary b { min-width:0; line-height:1.4; }
.saved-state { margin-left:auto; flex:none; font-size:12px; color:var(--color-text-secondary); }
.saved-summary::after { content:''; flex:none; width:6px; height:6px; margin:0 3px 3px; border:solid var(--color-text-secondary); border-width:0 1.5px 1.5px 0; transform:rotate(45deg); }
details[open] > .saved-summary::after { transform:rotate(225deg); margin-bottom:-3px; }
.saved .candidate, .saved-definition { margin:0; padding:0 0 12px 20px; font-size:14px; }
.candidate-bar { display:flex; align-items:center; justify-content:space-between; gap:8px; }
.candidate-head { min-width:0; display:flex; gap:8px; align-items:baseline; padding:4px 0; }
.candidate-title { display:flex; align-items:center; gap:4px 8px; flex-wrap:wrap; min-width:0; }
.candidate-head input { flex:none; width:18px; height:18px; margin:0; padding:0; align-self:flex-start; margin-top:2px; accent-color:var(--color-brand); }
.candidate-head b { min-width:0; font-size:16px; }
.candidate-bar .add-one { min-height:44px; padding:6px 12px; color:var(--color-brand); font-weight:600; }
label.candidate-head { cursor:pointer; }
.candidate-definition { line-height:1.55; }
.candidate { flex: 1; min-width: 0; display: flex; flex-direction: column; gap: 6px; font-size: 14px; overflow-wrap: anywhere; }
.candidate .revision { font-size: 12px; color: var(--color-text-tertiary); }
.candidate .review { font-size: 12px; color: var(--color-accent-red); }
.badge.matched { color: var(--color-text-secondary); background: var(--color-surface-subtle); }
.badge.choose { color: var(--color-accent-orange); background: var(--color-accent-orange-bg); }
.badge.new { color: var(--color-accent-blue); background: var(--color-accent-blue-bg); }
select { font: inherit; font-size: 13px; max-width: 100%; padding: 7px 10px; background: var(--color-surface); color: var(--color-text-primary); border: 1px solid var(--color-border); border-radius: var(--radius-sm); }
.candidate select, .edit-row :is(input, textarea) { width:100%; min-width:0; min-height:44px; }
/* WebKit can include the full option text in an ancestor's scroll area even when the select fits. */
.candidate select { contain:paint; text-overflow:ellipsis; }
.edit-row { display:grid; grid-template-columns:minmax(0, 1fr) minmax(0, .8fr) minmax(0, 1.4fr); gap:8px; }
.edit-row label { display:grid; align-content:start; gap:4px; color:var(--color-text-secondary); font-size:12px; }
.edit-row textarea { resize:vertical; padding:8px 12px; line-height:1.45; border:1px solid var(--color-border); border-radius:var(--radius-sm); background:var(--color-surface); }
@media (max-width:600px) {
  .photo-dialog-body { padding:14px; }
  .photo-footer { justify-content:space-between; padding:8px 14px; }
  .edit-row { grid-template-columns:minmax(0, 1fr) minmax(0, 1fr); }
  .edit-row label:last-child { grid-column:1 / -1; }
}
@media (max-width:360px) {
  .edit-row { grid-template-columns:minmax(0, 1fr); }
}
.entry-actions { display: contents; }
/* Student notebook lookup results: a compact dictionary list. Word, part of speech and meaning share
   one line, the added date sits at the right, and badges and actions follow underneath only when present. */
.query-results { gap: 8px; padding: 0; border: 0; background: transparent; }
.query-results .notebook-list { border-top: 0; }
.items.paged { gap: 0; }
.items.paged li { display: grid; grid-template-columns: minmax(0, 1fr) auto; grid-template-areas: "text date" "actions actions"; align-items: baseline; gap: 2px 12px; padding: 11px 2px; border: 0; border-bottom: 1px solid var(--color-border-subtle); border-radius: 0; background: transparent; }
.paged .item-text { grid-area: text; font-size: 14px; line-height: 1.55; color: var(--color-text-secondary); }
.paged .item-text > b { margin-right: 6px; font: 600 17px/1.35 var(--font-sans); color: var(--color-text-primary); }
.paged .item-text > i { margin-right: 2px; font-size: 13px; }
.paged .added-date { grid-area: date; color: var(--color-text-tertiary); font-size: 12px; white-space: nowrap; font-variant-numeric: tabular-nums; }
.paged .entry-actions { grid-area: actions; display: flex; align-items: center; flex-wrap: wrap; gap: 2px 8px; margin-top: 2px; }
.paged .entry-actions:not(:has(button, .badge)) { display: none; }
.paged .badges { flex-wrap: wrap; }
.paged .badges:empty { display: none; }
.paged .link { min-height: 32px; padding: 4px 8px; margin-left: -4px; border-radius: var(--radius-sm); font-size: 13px; font-weight: 600; color: var(--color-brand); }
.paged .link:hover:not(:disabled) { background: color-mix(in srgb, var(--color-brand) 8%, transparent); }
.paged .link[aria-label^="移除"] { font-weight: 400; color: var(--color-text-tertiary); }
.paged .link[aria-label^="移除"]:hover:not(:disabled) { color: var(--color-accent-red); background: var(--color-accent-red-bg); }
.paged .resubmit { grid-column: 1 / -1; margin-top: 8px; }
/* Two columns once the student notebook is wide enough. While an edit form is open the list returns to
   one column, so the form gets the full width without leaving a gap or reordering the words. */
@container (min-width: 760px) {
  .items.paged { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); column-gap: 32px; }
  .items.paged:has(li.editing) { grid-template-columns: minmax(0, 1fr); }
}
</style>
