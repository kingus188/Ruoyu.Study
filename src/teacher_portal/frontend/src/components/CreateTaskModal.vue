<template>
  <BaseDrawer :visible="visible" :dialog-label="vocabularyLabel" :max-width="taskType === 'vocabulary' ? '680px' : '960px'" :drawer-class="taskType === 'vocabulary' ? 'teacher-task-drawer create-task-drawer vocab-settings-drawer' : 'teacher-task-drawer create-task-drawer homework-form-drawer homework-create-drawer'" :dismissal-locked="isSubmitting || attachmentDraft.busy || showHandBack || handingBack" @close="handleClose">
    <template #header>
      <div v-if="taskType !== 'vocabulary'" class="hw-form-header">
        <h2 class="dialog-title">新建任务</h2>
        <p v-if="homeworkStudentId" class="hw-form-sub">
          <span class="hw-sub-avatar" aria-hidden="true">{{ studentName(homeworkStudentId).slice(0, 1) }}</span>
          <span>布置给 <b>{{ studentName(homeworkStudentId) }}</b></span>
          <span v-if="studentGradeLabel" class="hw-sub-meta">{{ studentGradeLabel }}</span>
        </p>
        <p v-else class="hw-form-sub hw-form-sub--warn">请先在页面顶部选择学生</p>
      </div>
      <div v-else class="hw-form-header">
        <h2 class="dialog-title">{{ studentTabs ? studentName(vocabSingle!) : vocabTitle }}</h2>
        <p>{{ studentTabs ? studentSubtitle : '按顺序选择教材，设置每组词数' }}</p>
      </div>
      <CloseButton variant="quiet" :aria-label="studentTabs && studentView === 'status' ? '关闭学习情况' : taskType === 'vocabulary' ? '关闭学习计划' : '关闭新建任务'" :disabled="isSubmitting || attachmentDraft.busy || showHandBack || handingBack" @click="handleClose" />
    </template>

    <!-- Daily roster: one student's vocabulary in one drawer, the settings form being one of its tabs. -->
    <nav v-if="studentTabs" ref="studentTabsNav" v-glide class="segmented-bar" role="tablist" aria-label="学生背单词" @keydown="navigateVocabularyTabs">
      <button
        v-for="tab in STUDENT_TABS"
        :key="tab.id"
        type="button"
        role="tab"
        class="segmented-btn"
        :class="{ active: studentView === tab.id }"
        :aria-selected="studentView === tab.id"
        :tabindex="studentView === tab.id ? 0 : -1"
        :data-initial-focus="studentView === tab.id ? '' : undefined"
        :disabled="isSubmitting || handingBack"
        @click="studentView = tab.id"
      >{{ tab.label }}</button>
    </nav>
    <VocabularyLearningStatus v-if="studentTabs && visitedStatus" v-show="studentView === 'status'" :key="`status:${vocabSingle!}`" :student-id="vocabSingle!" :initial-view="initialStatusView" :initial-counts="statusCounts" />
    <!-- A word lookup must not unmount an unfinished count or textbook edit. -->
    <template v-if="showSettings || editingScope || editingCount">

    <!-- Result panel: kept under the title so it is visible without scrolling. -->
    <div v-if="resultPanel && showSettings" class="result-panel" :class="{ 'result-panel--inset': taskType !== 'vocabulary', success: resultPanel.success, fail: !resultPanel.success && !resultPanel.notice, notice: !resultPanel.success && !!resultPanel.notice }">
      <div class="result-header">
        <div class="result-icon">
          <svg v-if="resultPanel.success" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <polyline points="20 6 9 17 4 12"/>
          </svg>
          <svg v-else-if="resultPanel.notice" width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <line x1="12" y1="8" x2="12" y2="13"/>
            <line x1="12" y1="16.5" x2="12" y2="16.5"/>
          </svg>
          <svg v-else width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5">
            <circle cx="12" cy="12" r="10"/>
            <line x1="15" y1="9" x2="9" y2="15"/>
            <line x1="9" y1="9" x2="15" y2="15"/>
          </svg>
        </div>
        <span class="result-title">{{ resultPanel.success ? (savesSettings ? `已保存 ${resultPanel.createdCount} 名学生的设置` : `已给 ${resultPanel.createdCount} 名学生创建任务`) : resultPanel.notice || (savesSettings ? '保存失败' : '创建失败') }}</span>
      </div>

      <div v-if="resultPanel.success || resultPanel.notice" class="result-list">
        <div v-for="(item, idx) in resultPanel.results" :key="idx" class="result-item">
          <span class="result-student-name">{{ item.studentName }}</span>
          <div class="result-item-right">
            <span v-if="item.statusLabel" class="result-status-label">{{ item.statusLabel }}</span>
            <span v-else-if="item.success" class="result-homework-id">{{ item.homeworkId }}</span>
            <span v-else class="result-error-text">{{ item.errorMessage || '创建失败' }}</span>
          </div>
        </div>
      </div>

      <div v-else class="result-error-detail">
        {{ resultPanel.errorMessage }}
      </div>
    </div>


    <!-- Vocabulary: settings apply only to the student the drawer was opened for. -->
    <div v-if="taskType === 'vocabulary' && !studentTabs" class="form-section" :class="{ divided: !studentTabs }">
      <div class="section-label">
        <span>学生</span>
        <span v-if="selectedStudentIds.length > 1" class="section-count">共 {{ selectedStudentIds.length }} 人</span>
      </div>
      <div v-if="vocabTargets.length === 0" class="empty-hint">请先选择学生</div>
      <ul v-else-if="selectedStudentIds.length > 0" class="vocab-target-list" aria-label="设置的学生">
        <li v-for="id in selectedStudentIds" :key="id" class="vocab-target">
          <span class="student-name-text">{{ studentName(id) }}</span>
          <span v-if="vocabPlanStates[id] === 'hasPlan' && !vocabPrefill" class="plan-state-badge has-plan">已有计划</span>
          <span v-else-if="vocabPlanStates[id] === 'loading'" class="plan-state-badge">查询中</span>
          <span v-else-if="vocabPlanStates[id] === 'error'" class="plan-state-badge plan-state-error">计划状态未获取</span>
        </li>
      </ul>
    </div>

    <!-- Homework: the form, with a live preview and readiness check beside it on wide screens. -->
    <div v-if="taskType !== 'vocabulary'" class="task-compose">
      <div class="task-compose-main">
        <div v-if="initialTaskType !== 'vocabulary'" class="task-type-cards" role="group" aria-label="作业类型">
          <button
            v-for="option in TASK_TYPE_OPTIONS"
            :key="option.id"
            type="button"
            class="task-type-card"
            :class="{ active: taskType === option.id }"
            :aria-pressed="taskType === option.id"
            :aria-label="option.label"
            :disabled="isSubmitting || attachmentDraft.busy"
            @click="switchTaskType(option.id)"
          >
            <span class="task-type-icon" aria-hidden="true">
              <svg v-if="option.id === 'normal'" viewBox="0 0 24 24"><path d="M7 3.5h7.5L19 8v12.5H7z"/><path d="M14.5 3.5V8H19"/><path d="M10 12.5h6M10 16h4"/><path d="M4.5 6.5v14a1 1 0 0 0 1 1H16"/></svg>
              <svg v-else viewBox="0 0 24 24"><rect x="3.5" y="5" width="17" height="15.5" rx="2.5"/><path d="M3.5 10h17M8 3v4M16 3v4"/><path d="m9 15 2 2 4-4"/></svg>
            </span>
            <span class="task-type-copy">
              <strong>{{ option.label }}</strong>
              <small><span v-for="part in option.hint" :key="part">{{ part }}</span></small>
            </span>
            <span class="task-type-check" aria-hidden="true"><svg viewBox="0 0 24 24"><path d="m6 12.5 4 4 8-9"/></svg></span>
          </button>
        </div>

        <section class="task-section" aria-labelledby="task-section-basics">
          <header class="task-section-head">
            <span class="task-section-index" aria-hidden="true">01</span>
            <h3 id="task-section-basics">基本信息</h3>
          </header>
          <div v-if="teacherSubjects.length > 1" class="hw-field">
            <label for="new-homework-subject" class="hw-label"><span>学科 <span class="required-mark">*</span></span></label>
            <select id="new-homework-subject" v-model="selectedSubjectValue" class="hw-input ip-select" :disabled="isSubmitting">
              <option :value="null" disabled>请选择学科</option>
              <option v-for="subj in teacherSubjects" :key="subj" :value="subj">{{ getSubjectName(subj) }}</option>
            </select>
          </div>
          <div class="hw-field">
            <div class="hw-label">
              <label for="new-homework-title">作业标题 <span class="required-mark">*</span></label>
              <span class="hw-count" :class="{ near: title.length >= 90 }" aria-hidden="true">{{ title.length }} / 100</span>
            </div>
            <input id="new-homework-title" v-model="title" type="text" class="hw-input hw-input--title" :placeholder="taskType === 'normal' ? '例如：Unit 3 阅读理解练习' : '例如：每日英语朗读 15 分钟'" maxlength="100" autocomplete="off" :disabled="isSubmitting" />
          </div>

          <div v-if="taskType === 'normal'" class="hw-field">
            <div class="hw-label">
              <label for="new-homework-deadline">截止日期<span class="hw-optional">可选</span></label>
            </div>
            <div class="date-line">
              <input id="new-homework-deadline" v-model="deadline" type="date" :data-empty="!deadline || undefined" class="hw-input hw-input--date" :disabled="isSubmitting" aria-describedby="new-homework-deadline-hint" />
              <div class="date-chips" role="group" aria-label="常用日期">
                <button
                  v-for="preset in deadlinePresets"
                  :key="preset.label"
                  type="button"
                  class="date-chip"
                  :class="{ active: deadline === preset.value }"
                  :aria-pressed="deadline === preset.value"
                  :title="preset.value ? longDate(preset.value) : '不设截止日期'"
                  :disabled="isSubmitting"
                  @click="deadline = preset.value"
                >{{ preset.label }}</button>
              </div>
            </div>
            <p id="new-homework-deadline-hint" class="hw-help hw-when" :class="{ warn: deadlinePast }">
              <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/></svg>
              <span>{{ deadlineHint }}</span>
            </p>
          </div>

          <template v-else>
            <div class="hw-field">
              <label for="new-homework-start" class="hw-label">开始日期</label>
              <div class="date-line">
                <input id="new-homework-start" v-model="startDate" type="date" :data-empty="!startDate || undefined" class="hw-input hw-input--date" :disabled="isSubmitting" />
                <div class="date-chips" role="group" aria-label="常用开始日期">
                  <button
                    v-for="preset in startPresets"
                    :key="preset.label"
                    type="button"
                    class="date-chip"
                    :class="{ active: startDate === preset.value }"
                    :aria-pressed="startDate === preset.value"
                    :title="longDate(preset.value)"
                    :disabled="isSubmitting"
                    @click="startDate = preset.value"
                  >{{ preset.label }}</button>
                </div>
              </div>
            </div>
            <div class="hw-field">
              <label for="new-homework-days" class="hw-label">打卡天数</label>
              <div class="date-line">
                <div class="day-stepper">
                  <button type="button" class="day-step" aria-label="减少一天" :disabled="isSubmitting || !(periodDays > 1)" @click="stepDays(-1)">
                    <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M6 12h12"/></svg>
                  </button>
                  <input id="new-homework-days" v-model.number="periodDays" type="number" min="1" inputmode="numeric" class="hw-input day-input" placeholder="如 10" :disabled="isSubmitting" />
                  <span class="day-unit" aria-hidden="true">天</span>
                  <button type="button" class="day-step" aria-label="增加一天" :disabled="isSubmitting" @click="stepDays(1)">
                    <svg viewBox="0 0 24 24" aria-hidden="true"><path d="M12 6v12M6 12h12"/></svg>
                  </button>
                </div>
                <div class="date-chips" role="group" aria-label="常用天数">
                  <button
                    v-for="days in DAY_PRESETS"
                    :key="days"
                    type="button"
                    class="date-chip"
                    :class="{ active: periodDays === days }"
                    :aria-pressed="periodDays === days"
                    :disabled="isSubmitting"
                    @click="periodDays = days"
                  >{{ days }} 天</button>
                </div>
              </div>
              <p class="hw-help hw-when" :class="{ warn: !periodRange }">
                <svg viewBox="0 0 24 24" aria-hidden="true"><rect x="4" y="5.5" width="16" height="14.5" rx="2.5"/><path d="M4 10h16M8.5 3.5v4M15.5 3.5v4"/></svg>
                <span>{{ periodRange ? `${periodRange.from} 至 ${periodRange.to}，共 ${periodRange.days} 天` : '请选择开始日期并填写至少 1 天' }}</span>
              </p>
            </div>
          </template>
        </section>

        <section class="task-section" aria-labelledby="task-section-content">
          <header class="task-section-head">
            <span class="task-section-index" aria-hidden="true">02</span>
            <h3 id="task-section-content">内容与材料</h3>
            <span class="task-section-note">均为可选</span>
          </header>
          <div class="hw-field">
            <label for="new-homework-instructions" class="hw-label"><span>详情及要求<span class="hw-optional">可选</span></span></label>
            <textarea id="new-homework-instructions" v-model="assignmentInstructions" class="hw-input" :placeholder="taskType === 'normal' ? '写下练习范围和完成要求，例如：完成第 1–5 题，写出解题过程' : '写下每天需要完成和提交的内容，例如：朗读课文并上传录音截图'" maxlength="2000" rows="3" :disabled="isSubmitting"></textarea>
            <div class="hw-counter">{{ assignmentInstructions.length }} / 2000</div>
          </div>
          <WorksheetPicker ref="worksheetPicker" v-if="visible && taskType==='normal' && homeworkStudentId" :key="homeworkStudentId+':'+selectedSubjectValue"
            :student-id="homeworkStudentId" :student-name="studentName(homeworkStudentId)" :student-grade="selectedStudent?.grade || selectedStudent?.gradeName"
            :subject="selectedSubjectValue ?? 0" :subject-name="getSubjectName(selectedSubjectValue ?? 0)" :title="title" :disabled="isSubmitting"
            @change="(count,id)=>{worksheetCount=count;worksheetId=id}" />
          <AssignmentAttachmentEditor v-if="visible" :key="homeworkStudentId" v-model="attachmentDraft" :disabled="isSubmitting" />
        </section>

        <section v-if="taskType === 'normal'" class="task-section task-section--grading" aria-labelledby="task-section-grading">
          <header class="task-section-head">
            <span class="task-section-index" aria-hidden="true">03</span>
            <h3 id="task-section-grading">批阅方式</h3>
            <span class="task-section-note">学生提交前可见</span>
          </header>
          <HomeworkGradingFields v-model:grading-type="gradingType" v-model:max-score="maxScore" :disabled="isSubmitting" />
        </section>
      </div>

      <aside class="task-compose-aside" aria-label="任务预览">
        <div class="aside-sticky">
        <p class="aside-eyebrow"><span>预览</span><em>PREVIEW</em></p>
        <article class="preview-card" :class="`preview-card--${taskType}`">
          <div class="preview-top">
            <span class="preview-type ip-tag" :data-tone="taskType === 'normal' ? 'brand' : 'green'">{{ taskType === 'normal' ? '作业' : '打卡' }}</span>
            <span v-if="previewSubject" class="preview-subject">{{ previewSubject }}</span>
            <span class="preview-status ip-tag" data-tone="yellow">待提交</span>
          </div>
          <h4 class="preview-title" :class="{ placeholder: !title.trim() }">{{ title.trim() || '作业标题' }}</h4>
          <p class="preview-meta">
            <svg viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/></svg>
            {{ previewWhen }}
          </p>
          <p v-if="assignmentInstructions.trim()" class="preview-desc">{{ assignmentInstructions.trim() }}</p>
          <ul v-if="previewMaterials.length" class="preview-materials">
            <li v-for="item in previewMaterials" :key="item">{{ item }}</li>
          </ul>
          <div class="preview-foot">
            <span>{{ homeworkStudentId ? studentName(homeworkStudentId) : '未选择学生' }}</span>
            <span>{{ previewGrading }}</span>
          </div>
        </article>

        <div class="readiness" :class="{ ready: !missingItems.length }">
          <p class="readiness-title">
            <span class="readiness-dot" aria-hidden="true"></span>
            {{ missingItems.length ? `发布前还需 ${missingItems.length} 项` : '可以发布了' }}
          </p>
          <ul v-if="missingItems.length">
            <li v-for="item in missingItems" :key="item.label">
              <button v-if="item.field" type="button" class="readiness-link" @click="focusField(item.field)">{{ item.label }}</button>
              <span v-else>{{ item.label }}</span>
            </li>
          </ul>
          <p v-else>创建后立即出现在{{ studentName(homeworkStudentId) }}的{{ taskType === 'normal' ? '作业' : '打卡' }}列表。</p>
        </div>
        </div>
      </aside>
    </div>

    <!-- Vocabulary: 背单词计划参数 -->
    <template v-else>
      <div v-if="!hasEnglishSubject" class="empty-hint vocab-subject-hint">
        背单词任务需要英语学科权限，当前账号未授权英语学科
      </div>
      <template v-else>
        <VocabularyPlanCount v-if="studentTabs && scopeReadable" v-show="showSettings" :value="vocabPrefill?.dailyNewWords ?? initialCount"
          :persisted="!!vocabPrefill" :save="saveCount" @editing="editingCount = $event"
          :disabled="isSubmitting || handingBack || (!!vocabPrefill && editingScope)"
          :note="!vocabPrefill ? '选好词书并创建计划后生效。' : vocabPrefill.controller === 'Student' ? '保存后，计划转为由你管理，学习和打卡记录保留。' : undefined" />
        <component :is="studentTabs ? VocabularyPlanScope : 'section'" v-show="showSettings" :editing="editingScope"
          :action="studentTabs && scopeReadable ? (editingScope ? '取消调整' : vocabPrefill ? '调整范围' : '选择词书') : undefined"
          :disabled="isSubmitting || handingBack || editingCount" @toggle="editingScope = !editingScope">
          <p v-if="!vocabEditorReady" class="empty-hint ip-loading ip-loading--center" role="status">正在读取当前设置…</p>
          <p v-else-if="studentTabs && !scopeReadable" class="ip-alert" role="alert">词书范围读取失败。<button type="button" @click="loadVocabPlanStates">重试</button></p>
          <div v-else-if="studentTabs && !editingScope" class="scope-summary">
            <template v-if="vocabPrefill">
              <p>{{ vocabPrefill.controller === 'Teacher' ? '老师安排' : '学生管理' }}</p>
              <ul><li v-for="(segment, index) in vocabPrefill.segments" :key="segment.bookId">
                <span class="ip-book-cover" :data-tone="Math.max(0, vocabBooks.findIndex(book => book.id === segment.bookId)) % 5" aria-hidden="true"><b>{{ index + 1 }}</b></span>
                <strong>{{ vocabBooks.find(book => book.id === segment.bookId)?.bookName || '已选词书' }}</strong>
                <span>{{ segment.unitIds?.length ? segment.unitIds.length + ' 个单元' : '整本书' }}</span>
              </li></ul>
              <p v-if="!vocabPrefill.segments.length">尚未选择词书</p>
            </template>
            <p v-else>选择词书和单元，为学生开启日常背单词。</p>
          </div>
          <template v-else>
            <p v-if="vocabPrefill" v-show="vocabPrefill.controller === 'Student'" class="vocab-plan-notice" role="note">
              {{ studentName(vocabSingle!) }} 的设置原本由学生自己管理，保存后转为由你管理；学习和打卡记录保留。
            </p>
            <p v-else-if="savesSettings && selectedWithPlan.length > 0" class="vocab-plan-notice" role="note">
              {{ selectedWithPlan.join('、') }} 已有学习设置，保存后改为这里的设置；学生自己管理的设置会转为由你管理，学习和打卡记录保留。
            </p>
            <p v-else-if="!props.updateExisting && vocabStudentsWithPlan.length > 0" class="vocab-plan-notice" role="note">
              {{ vocabStudentsWithPlan.join('、') }} 已有进行中的背单词计划，不能再指派。可在背单词概览中直接调整。
            </p>
            <div class="form-section vocab-parameters">
              <VocabScopeEditor
                :key="vocabEditorKey"
                :scope-only="studentTabs"
                :disabled="isSubmitting || handingBack"
                :books="vocabBooks"
                :books-loading="vocabBooksLoading"
                :books-error="vocabBooksError"
                :initial-segments="vocabPrefill?.segments ?? null"
                :initial-daily="vocabPrefill?.dailyNewWords ?? null"
                @change="vocabScope = $event"
                @retry-books="loadVocabBooks"
              />
              <button v-if="studentTabs" class="task-button task-button--primary scope-save" type="button" :disabled="!canSubmit || isSubmitting || editingCount || (vocabPrefill?.controller === 'Teacher' && !vocabScope?.scopeChanged)" @click="handleSubmit">{{ isSubmitting ? '保存中…' : vocabPrefill?.controller === 'Student' && vocabScope && !vocabScope.scopeChanged ? '接管当前计划' : '保存教材' }}</button>
            </div>
            <section v-if="studentTabs && vocabPrefill && vocabPrefill.controller === 'Teacher'" class="task-secondary-action">
              <div><h3>交还学生管理</h3><p>撤销指派后，学习和打卡记录会保留。</p></div>
              <button type="button" class="task-button task-button--danger task-button--compact" :disabled="handingBack || isSubmitting" @click="showHandBack = true">
                <svg viewBox="0 0 24 24" aria-hidden="true"><path d="m9 10-4 4 4 4M5 14h10a5 5 0 0 0 0-10"/></svg>
                撤销指派
              </button>
            </section>
          </template>
        </component>
        <VocabularyNotebook v-if="studentTabs && showSettings" :key="`${userInfo?.userId}:${vocabSingle}`" :student-id="vocabSingle!" :fetcher="apiFetch" teacher />
      </template>
    </template>
    </template>

    <ConfirmDialog
      :visible="showHandBack"
      title="撤销指派"
      description="将学习设置的控制权交还学生，学习和打卡记录保留。是否继续？"
      icon="warning"
      :confirm-disabled="handingBack"
      :cancel-disabled="handingBack"
      managed-focus
      :confirm-loading-text="'撤销中…'"
      confirm-text="撤销指派"
      confirm-btn-class="danger"
      dialog-class="teacher-action-confirm"
      icon-type="warning"
      @confirm="executeHandBack"
      @cancel="cancelHandBack"
    />

    <template v-if="!studentTabs" #footer>
      <p v-if="taskType !== 'vocabulary'" class="task-footer-hint" :class="{ ready: !missingItems.length }" aria-live="polite">
        <span class="task-footer-dot" aria-hidden="true"></span>
        <span>{{ footerHint }}</span>
      </p>
      <button type="button" class="task-button task-button--secondary" :disabled="isSubmitting || attachmentDraft.busy || handingBack" @click="handleClose">取消</button>
      <button type="button" class="task-button task-button--primary" :disabled="!canSubmit || isSubmitting || handingBack" :aria-busy="isSubmitting" @click="handleSubmit">
        <span v-if="isSubmitting" class="task-button-spinner" aria-hidden="true"></span>
        <svg v-else-if="savesSettings" viewBox="0 0 24 24" aria-hidden="true"><path d="m5 12 4 4L19 6"/></svg>
        <svg v-else width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m22 2-7 20-4-9-9-4Z"/><path d="M22 2 11 13"/></svg>
        <span>{{ savesSettings ? (isSubmitting ? '保存中…' : '保存设置') : isSubmitting ? '创建中…' : worksheetId && taskType==='normal' ? '布置作业' : '创建任务' }}</span>
      </button>
    </template>
  </BaseDrawer>
</template>

<script setup lang="ts">
import AssignmentAttachmentEditor, { type AssignmentDraft } from './AssignmentAttachmentEditor.vue'

import { ref, computed, defineAsyncComponent, h, watch, onUnmounted } from 'vue'
import { vGlide } from '@shared/utils/glide'
import { useAuth } from '@/composables/useAuth'
import { useEnumOptions } from '@/composables/useEnumOptions'
import HomeworkGradingFields from './HomeworkGradingFields.vue'
import { isValidMaxScore, useHomework, type GradingType, type TaskType } from '@/composables/useHomework'
import {
  useVocabulary,
  getVocabErrorMessage,
  type VocabCatalogBook,
  planSegments,
  type VocabPlanSegment,
  type VocabScopeValue,
  type VocabAssignStatus,
} from '@/composables/useVocabulary'
import { useToast } from '@shared/composables/useToast'
import BaseDrawer from '@shared/components/data/BaseDrawer.vue'
import CloseButton from '@shared/components/common/CloseButton.vue'
import VocabScopeEditor from './VocabScopeEditor.vue'
import VocabularyPlanCount from '@shared/components/data/VocabularyPlanCount.vue'
import VocabularyPlanScope from '@shared/components/data/VocabularyPlanScope.vue'
import VocabularyNotebook from '@shared/components/data/VocabularyNotebook.vue'
import VocabularyLearningStatus from './VocabularyLearningStatus.vue'
import { navigateVocabularyTabs } from '@/utils/vocabularyTabs'
import type { LearningStatusView } from '@/types/vocabularyWords'
import ConfirmDialog from '@shared/components/common/ConfirmDialog.vue'

// Load the catalog and its math renderer only when the normal assignment form opens.
const WorksheetPicker = defineAsyncComponent({
  loader: () => import('./WorksheetPicker.vue'),
  loadingComponent: () => h('p', { role: 'status' }, '正在加载题库…'),
  errorComponent: () => h('p', { role: 'alert' }, '题库加载失败，请刷新页面后重试'),
})

const props = defineProps<{
  visible: boolean
  /** 打开时切到的任务类型（背单词概览“去新建任务”入口传 vocabulary）。 */
  initialTaskType?: TaskType
  /** Daily vocabulary targets; homework always uses the current page student. */
  initialStudentIds?: string[]
  /** 背单词：已有设置的学生也可选，保存时改为同一设置（教师调整后转为教师控制）。 */
  updateExisting?: boolean
  /** Daily roster opening one student: the drawer has 学习计划 and 学习情况 tabs and starts on this one. */
  initialView?: StudentView
  /** Which list the 学习情况 tab opens on: mastered, due or error-prone. */
  initialStatusView?: LearningStatusView
  /** Roster numbers shown on the 学习情况 sub-tabs until the lists report their own. */
  statusCounts?: { mastered?: number | null; due?: number | null; errorProne?: number | null }
  /** 学生名下的副标题（年级等）。 */
  studentSub?: string
}>()

const emit = defineEmits<{
  close: []
  created: []
}>()

const { students, teacherSubjects, selectedStudent, apiFetch, userInfo } = useAuth()
const { enumOptions } = useEnumOptions()
const { showToast } = useToast()
const { createNormalHomework, createPeriodicTask } = useHomework()
const {
  fetchStudentPlan,
  fetchCatalogBooks,
  assignVocabularyPlans,
  updateVocabPlan,
  revokeVocabAssignment,
} = useVocabulary()

type StudentView = 'settings' | 'status'
const STUDENT_TABS: { id: StudentView; label: string }[] = [
  { id: 'settings', label: '学习计划' },
  { id: 'status', label: '学习情况' },
]
const studentView = ref<StudentView>('settings')
const visitedStatus = ref(false)
watch(studentView, view => { if (view === 'status') visitedStatus.value = true })
const studentTabsNav = ref<HTMLElement | null>(null)
// Each tab starts at the top of the drawer rather than where the previous tab was scrolled to.
watch(studentView, () => { studentTabsNav.value?.closest('.drawer-body')?.scrollTo({ top: 0 }) })
const initialCount = ref(20)
const editingCount = ref(false)
const editingScope = ref(false)
const showHandBack = ref(false)
const handingBack = ref(false)

const taskType = ref<TaskType>('normal')
const homeworkStudentId = computed(() => students.value.find(student => student.id === selectedStudent.value?.id)?.id ?? '')
let homeworkGeneration = 0
const attachmentDraft = ref<AssignmentDraft>({ images: [], links: [] })
// Daily vocabulary settings keep their own target selection.
const selectedStudentIds = ref<string[]>([])
const worksheetPicker = ref<InstanceType<typeof WorksheetPicker>>()
const worksheetCount = ref(0), worksheetId = ref('')
const selectedSubjectValue = ref<number | null>(null)
const title = ref('')
const assignmentInstructions = ref('')
const deadline = ref('')
const gradingType = ref<GradingType>('Points')
const maxScore = ref<number>(100)

// Periodic fields
const periodDays = ref<number>(7)
const startDate = ref('')

// Vocabulary fields
const vocabBooks = ref<VocabCatalogBook[]>([])
const vocabBooksLoading = ref(false)
const vocabBooksLoaded = ref(false)
const vocabBooksError = ref('')
// The settings form's current content; null until it reports.
const vocabScope = ref<VocabScopeValue | null>(null)
// Restarts the form on each open so a closed draft never carries over.
const vocabEditorEpoch = ref(0)
const vocabOperationId = ref('')
const vocabAttemptFailed = ref(false)

// 背单词：列表中每名学生的进行中计划状态（只在切到背单词或学生列表变化时读取）。
// hasPlan 的学生不能被选中；读取失败（error）的学生仍可选，最终以 BFF 结果为准。
type VocabPlanState = 'loading' | 'none' | 'hasPlan' | 'error'
const vocabPlanStates = ref<Record<string, VocabPlanState>>({})
// 背单词：本次打开所针对的学生（日常名单的学生），弹窗内不能改选。
const vocabTargets = ref<string[]>([])
// updateExisting：已有设置学生的计划 ID 与版本，保存时据此修改。
// 单名学生调整时，表单从其当前设置（segments / dailyNewWords）开始。
interface VocabPlanRef { id: string; version: number; controller: string; segments: VocabPlanSegment[]; dailyNewWords: number }
const vocabPlanRefs = ref<Record<string, VocabPlanRef>>({})
const savesSettings = computed(() => taskType.value === 'vocabulary' && !!props.updateExisting)
// One student with settings: adjust them. Several students start from an empty form (统一设置).
const vocabSingle = computed(() => vocabTargets.value.length === 1 ? vocabTargets.value[0]! : null)
const vocabPrefill = computed(() => savesSettings.value && vocabSingle.value ? vocabPlanRefs.value[vocabSingle.value] ?? null : null)
const vocabEditorReady = computed(() => !savesSettings.value || !vocabSingle.value
  || ['none', 'hasPlan', 'error'].includes(vocabPlanStates.value[vocabSingle.value] ?? ''))
const scopeReadable = computed(() => vocabEditorReady.value && !!vocabSingle.value && vocabPlanStates.value[vocabSingle.value] !== 'error')
const vocabEditorKey = computed(() => `${vocabEditorEpoch.value}:${vocabTargets.value.join('|')}:${vocabPrefill.value?.id ?? ''}`)
const studentTabs = computed(() => !!props.initialView && taskType.value === 'vocabulary' && !!vocabSingle.value)
// The roster keeps the drawer mounted between students. Keep modal focus management enabled on close too.
const vocabularyLabel = computed(() => props.initialTaskType === 'vocabulary'
  ? (studentTabs.value ? `${studentName(vocabSingle.value!)}的背单词` : '背单词')
  : undefined)
const showSettings = computed(() => !studentTabs.value || studentView.value === 'settings')
const studentSubtitle = computed(() => ['背单词', props.studentSub].filter(Boolean).join(' · '))
const vocabTitle = computed(() => vocabPrefill.value ? '调整背单词设置' : '开启背单词')
const VOCAB_PLAN_READ_CONCURRENCY = 4
let vocabPlanGeneration = 0
let vocabPlanController: AbortController | null = null
let disposed = false

const hasEnglishSubject = computed(() => teacherSubjects.value.includes(3))

const newOperationId = (): string =>
  (typeof crypto !== 'undefined' && 'randomUUID' in crypto)
    ? crypto.randomUUID()
    : `${Date.now()}-${Math.random().toString(16).slice(2)}`

const todayDateString = (): string => {
  const d = new Date()
  const y = d.getFullYear()
  const m = String(d.getMonth() + 1).padStart(2, '0')
  const day = String(d.getDate()).padStart(2, '0')
  return `${y}-${m}-${day}`
}

const endOfLocalDayIso = (date: string): string => {
  const [year, month, day] = date.split('-').map(Number)
  return new Date(year, month - 1, day, 23, 59, 59, 999).toISOString()
}

// ---- Homework form helpers: dates, presets, preview and readiness ----

// Each hint is two phrases, so a narrow card wraps between them rather than inside one.
const TASK_TYPE_OPTIONS: { id: 'normal' | 'periodic'; label: string; hint: [string, string] }[] = [
  { id: 'normal', label: '通用作业', hint: ['一次提交，', '可设截止与评分'] },
  { id: 'periodic', label: '打卡任务', hint: ['按天提交，', '连续打卡若干天'] },
]
const DAY_PRESETS = [7, 14, 21, 30]
const WEEKDAYS = ['日', '一', '二', '三', '四', '五', '六']

// Today's local date, refreshed whenever the drawer opens so presets never go stale overnight.
const today = ref(todayDateString())

const parseDate = (value: string): Date | null => {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value)
  return match ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])) : null
}
const dateKey = (d: Date): string =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`
const addDays = (value: string, days: number): string => {
  const d = parseDate(value) ?? new Date()
  d.setDate(d.getDate() + days)
  return dateKey(d)
}
const daysBetween = (from: string, to: string): number => {
  const a = parseDate(from), b = parseDate(to)
  return a && b ? Math.round((b.getTime() - a.getTime()) / 86_400_000) : 0
}
const shortDate = (value: string): string => {
  const d = parseDate(value)
  return d ? `${d.getMonth() + 1}月${d.getDate()}日` : value
}
const longDate = (value: string): string => {
  const d = parseDate(value)
  if (!d) return value
  const sameYear = d.getFullYear() === (parseDate(today.value)?.getFullYear() ?? d.getFullYear())
  return `${sameYear ? '' : `${d.getFullYear()}年`}${d.getMonth() + 1}月${d.getDate()}日（周${WEEKDAYS[d.getDay()]}）`
}

const deadlinePresets = computed(() => {
  const weekday = parseDate(today.value)?.getDay() ?? 0
  const candidates = [
    { label: '明天', value: addDays(today.value, 1) },
    { label: '本周日', value: addDays(today.value, weekday === 0 ? 7 : 7 - weekday) },
    { label: '下周一', value: addDays(today.value, ((8 - weekday) % 7) || 7) },
    { label: '一周后', value: addDays(today.value, 7) },
  ]
  // Two names for the same day would light up together; keep the first.
  const seen = new Set<string>()
  const unique = candidates.filter(item => !seen.has(item.value) && seen.add(item.value))
  return [...unique, { label: '不限', value: '' }]
})

const startPresets = computed(() => {
  const weekday = parseDate(today.value)?.getDay() ?? 0
  return [
    { label: '今天', value: today.value },
    { label: '明天', value: addDays(today.value, 1) },
    { label: '下周一', value: addDays(today.value, ((8 - weekday) % 7) || 7) },
  ].filter((item, index, all) => all.findIndex(other => other.value === item.value) === index)
})

const deadlinePast = computed(() => !!deadline.value && daysBetween(today.value, deadline.value) < 0)
const deadlineHint = computed(() => {
  if (!deadline.value) return '不设截止日期，学生随时可以提交。选定日期后当天 23:59 截止。'
  const left = daysBetween(today.value, deadline.value)
  if (left < 0) return `${longDate(deadline.value)} 已经过去，请确认日期。`
  const relative = left === 0 ? '今天截止' : left === 1 ? '明天截止' : `还有 ${left} 天`
  return `${longDate(deadline.value)}23:59 截止 · ${relative}`
})

// The API takes whole days; v-model.number leaves '' or a fraction when the field holds one.
const validPeriodDays = (days: unknown): days is number => Number.isInteger(days) && (days as number) >= 1

function stepDays(delta: number) {
  const current = Number.isFinite(periodDays.value) && periodDays.value >= 1 ? Math.floor(periodDays.value) : 0
  periodDays.value = Math.max(1, current + delta)
}

const periodRange = computed(() => {
  const days = periodDays.value
  if (!parseDate(startDate.value) || !validPeriodDays(days)) return null
  return { from: shortDate(startDate.value), to: shortDate(addDays(startDate.value, days - 1)), days }
})

const studentGradeLabel = computed(() => {
  const student = students.value.find(s => s.id === homeworkStudentId.value)
  return student?.gradeName || ''
})
const previewSubject = computed(() => {
  const subject = selectedSubjectValue.value ?? (teacherSubjects.value.length === 1 ? teacherSubjects.value[0] : null)
  return subject == null ? '' : getSubjectName(subject)
})
const previewWhen = computed(() => {
  if (taskType.value === 'periodic') {
    return periodRange.value ? `${periodRange.value.from} 起，连续打卡 ${periodRange.value.days} 天` : '打卡日期待定'
  }
  return deadline.value ? `${shortDate(deadline.value)} 周${WEEKDAYS[parseDate(deadline.value)?.getDay() ?? 0]} 23:59 截止` : '不限截止日期'
})
const previewMaterials = computed(() => {
  const items: string[] = []
  if (taskType.value === 'normal' && worksheetCount.value) items.push(`题单 ${worksheetCount.value} 题`)
  const images = attachmentDraft.value.images.length
  if (images) items.push(`${images} 张图片`)
  const links = attachmentDraft.value.links.filter(link => /^https?:\/\/\S+$/i.test(link.trim())).length
  if (links) items.push(`${links} 个链接`)
  return items
})
const previewGrading = computed(() => {
  if (taskType.value === 'periodic') return '每日提交打卡'
  if (gradingType.value === 'Points') return isValidMaxScore(maxScore.value) ? `${maxScore.value} 分制` : '分数制'
  return gradingType.value === 'Percentage' ? '按正确率批阅' : '只写评语，不计分'
})

// What still blocks 创建任务, in form order; mirrors canSubmit for the homework types.
// `field` is the control the readiness list moves focus to.
const missingItems = computed(() => {
  if (taskType.value === 'vocabulary') return []
  const items: { label: string; field?: string }[] = []
  if (!students.value.some(student => student.id === homeworkStudentId.value)) items.push({ label: '在页面顶部选择学生' })
  if (teacherSubjects.value.length > 1 && selectedSubjectValue.value === null) items.push({ label: '选择学科', field: '#new-homework-subject' })
  if (!title.value.trim()) items.push({ label: '填写作业标题', field: '#new-homework-title' })
  if (taskType.value === 'periodic') {
    if (!startDate.value) items.push({ label: '选择开始日期', field: '#new-homework-start' })
    if (!validPeriodDays(periodDays.value)) items.push({ label: '填写打卡天数（整数）', field: '#new-homework-days' })
  }
  if (taskType.value === 'normal' && worksheetCount.value && !worksheetId.value) items.push({ label: '等待题单生成' })
  if (attachmentDraft.value.busy) items.push({ label: '等待图片上传完成' })
  const badLink = attachmentDraft.value.links.findIndex(link => !/^https?:\/\/\S+$/i.test(link.trim()))
  if (badLink >= 0) items.push({ label: '修正参考链接，需以 http(s):// 开头', field: `[aria-label="参考链接 ${badLink + 1}"]` })
  if (taskType.value === 'normal' && gradingType.value === 'Points' && !isValidMaxScore(maxScore.value)) items.push({ label: '填写有效的满分', field: '.max-score-field input' })
  return items
})
const footerHint = computed(() => {
  if (isSubmitting.value) return '正在创建…'
  const [first] = missingItems.value
  if (first) return missingItems.value.length > 1 ? `还需${first.label}等 ${missingItems.value.length} 项` : `还需${first.label}`
  return `将布置给 ${studentName(homeworkStudentId.value)}`
})
function focusField(selector: string) {
  const field = document.querySelector<HTMLElement>(`.homework-create-drawer ${selector}`)
  if (!field) return
  const reduce = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches
  field.scrollIntoView({ block: 'center', behavior: reduce ? 'auto' : 'smooth' })
  field.focus({ preventScroll: true })
}

const isSubmitting = ref(false)
const resultPanel = ref<{
  success: boolean
  createdCount: number
  results: { studentName: string; success: boolean; homeworkId?: string; errorMessage?: string; statusLabel?: string }[]
  errorMessage?: string
  /** 没有失败也没有指派成功（例如学生都已有计划）时的标题。 */
  notice?: string
} | null>(null)

const VOCAB_STATUS_LABELS: Record<VocabAssignStatus, string> = {
  created: '已新建计划',
  hasActivePlan: '已有计划，未指派',
  alreadyAssigned: '已指派（作业已存在）',
  failed: '',
}

// Auto-fill subject when only one subject
watch(teacherSubjects, (subjects) => {
  if (subjects.length === 1) {
    selectedSubjectValue.value = subjects[0]
  }
}, { immediate: true })

const getSubjectName = (subj: number): string => {
  const option = enumOptions.value.subjects.find(s => s.value === subj)
  return option?.displayName || `学科 ${subj}`
}

watch([homeworkStudentId,selectedSubjectValue,taskType,()=>props.visible],()=>{worksheetCount.value=0;worksheetId.value=''}, {flush:'sync'})
const canSubmit = computed(() => {
  if (!props.visible) return false
  if (taskType.value === 'vocabulary') {
    if (selectedStudentIds.value.length === 0) return false
    // 背单词固定为英语学科，教师须有英语授权；学科选择器不适用。
    if (!hasEnglishSubject.value) return false
    if (!vocabScope.value?.ready || !vocabScope.value.segments.length) return false
    return true
  }
  if (taskType.value==='normal' && worksheetCount.value && !worksheetId.value) return false
  if (!students.value.some(student => student.id === homeworkStudentId.value)) return false
  if (!title.value.trim() || attachmentDraft.value.busy) return false
  if (attachmentDraft.value.links.some(link => !/^https?:\/\/\S+$/i.test(link.trim()))) return false
  if (teacherSubjects.value.length > 1 && selectedSubjectValue.value === null) return false
  if (taskType.value === 'normal' && gradingType.value === 'Points' && !isValidMaxScore(maxScore.value)) return false
  if (taskType.value === 'periodic') {
    if (!validPeriodDays(periodDays.value)) return false
    if (!startDate.value) return false
  }
  return true
})

const switchTaskType = (type: TaskType) => {
  if (isSubmitting.value || attachmentDraft.value.busy || showHandBack.value || handingBack.value) return
  taskType.value = type
  resultPanel.value = null
}

const studentName = (studentId: string): string =>
  students.value.find(s => s.id === studentId)?.name || studentId

const selectedWithPlan = computed(() =>
  selectedStudentIds.value.filter(id => vocabPlanRefs.value[id]).map(studentName)
)

const vocabStudentsWithPlan = computed(() =>
  vocabTargets.value.filter(id => vocabPlanStates.value[id] === 'hasPlan').map(studentName)
)

// 背单词：懒加载词书列表（首次切到该类型时）；失败后可在表单中重试。
const loadVocabBooks = () => {
  if (vocabBooksLoading.value) return
  vocabBooksLoading.value = true
  vocabBooksError.value = ''
  fetchCatalogBooks()
    .then((result) => {
      if (result.success) vocabBooks.value = result.data ?? []
      else vocabBooksError.value = result.message || '词书列表加载失败'
    })
    .catch(() => { vocabBooksError.value = '词书列表加载失败' })
    .finally(() => {
      vocabBooksLoading.value = false
      vocabBooksLoaded.value = true
    })
}
watch(taskType, (type) => {
  if (type === 'vocabulary' && !vocabBooksLoaded.value) loadVocabBooks()
})

// 背单词：取消进行中的计划状态读取；迟到的结果按代次丢弃，不写回。
const cancelVocabPlanReads = () => {
  vocabPlanGeneration++
  vocabPlanController?.abort()
  vocabPlanController = null
}

const clearVocabPlanStates = () => {
  cancelVocabPlanReads()
  vocabPlanStates.value = {}
  vocabPlanRefs.value = {}
}

// 背单词：读取本次设置对象的进行中计划（最多 4 个并发）。不修改已有设置时，已有计划的学生自动移出并提示。
const loadVocabPlanStates = () => {
  cancelVocabPlanReads()
  const generation = vocabPlanGeneration
  const controller = new AbortController()
  vocabPlanController = controller
  const current = () =>
    !disposed && generation === vocabPlanGeneration && !controller.signal.aborted &&
    props.visible && taskType.value === 'vocabulary'
  const queue = vocabTargets.value.slice()
  vocabPlanStates.value = Object.fromEntries(queue.map(id => [id, 'loading' as VocabPlanState]))
  const deselected: string[] = []

  const worker = async () => {
    while (queue.length > 0) {
      const studentId = queue.shift()!
      let state: VocabPlanState
      try {
        const result = await fetchStudentPlan(studentId, controller.signal)
        state = result.success ? (result.data?.active ? 'hasPlan' : 'none') : 'error'
        const active = result.data?.active
        if (active && current()) {
          vocabPlanRefs.value = { ...vocabPlanRefs.value, [studentId]: { id: active.id, version: active.version, controller: active.controller, segments: planSegments(active), dailyNewWords: active.dailyNewWords } }
        } else if (state === 'none' && current()) {
          const refs = { ...vocabPlanRefs.value }
          delete refs[studentId]
          vocabPlanRefs.value = refs
        }
      } catch {
        state = 'error'
      }
      if (!current()) return
      vocabPlanStates.value = { ...vocabPlanStates.value, [studentId]: state }
      if (state === 'hasPlan' && !props.updateExisting && selectedStudentIds.value.includes(studentId)) {
        selectedStudentIds.value = selectedStudentIds.value.filter(id => id !== studentId)
        deselected.push(studentName(studentId))
      }
    }
  }

  const workers = Array.from({ length: Math.min(VOCAB_PLAN_READ_CONCURRENCY, queue.length) }, () => worker())
  void Promise.all(workers).then(() => {
    if (current() && deselected.length > 0) {
      showToast(`${deselected.join('、')} 已有进行中的计划，已取消选择；可在背单词概览中直接调整`, 'warning')
    }
  })
}

// Reset form when modal opens. This reads several props, so it runs after the parent has applied all of
// them in this update (a pre-flush watcher, still before this drawer renders) rather than synchronously
// on `visible`, which may change before `initialView` or the targets of the same update arrive.
// Pre-flush watchers run in registration order: this one must stay above the plan-state watcher below,
// which reads the targets and task type it sets.
watch(() => props.visible, (newVal) => {
  if (newVal) {
    today.value = todayDateString()
    editingScope.value = false
    editingCount.value = false
    initialCount.value = 20
    studentView.value = props.initialView ?? 'settings'
    visitedStatus.value = studentView.value === 'status'
    showHandBack.value = false
    // Vocabulary is only opened for given students; a homework open never resumes it.
    if (props.initialTaskType) taskType.value = props.initialTaskType
    else if (taskType.value === 'vocabulary') taskType.value = 'normal'
    // Preset targets belong only to Daily vocabulary settings.
    const current = selectedStudent.value?.id
    const known = (id: string) => students.value.some(student => student.id === id)
    if (taskType.value === 'vocabulary') {
      // Vocabulary settings apply only to the given students, or the student being viewed; no draft carries over.
      selectedStudentIds.value = props.initialStudentIds?.length
        ? props.initialStudentIds.filter(known)
        : current && known(current) ? [current] : []
      vocabTargets.value = selectedStudentIds.value.slice()
      vocabEditorEpoch.value++
    }
    resultPanel.value = null
    isSubmitting.value = false
    vocabAttemptFailed.value = false
    vocabOperationId.value = newOperationId()
    if (!startDate.value) {
      startDate.value = todayDateString()
    }
  }
})

// 只在打开背单词、设置对象或学生列表变化时读取；离开背单词、关闭弹窗或卸载时取消并清空。
watch(
  () => [props.visible, taskType.value, students.value.map(s => s.id).join('|'), vocabTargets.value.join('|')] as const,
  ([visible, type, studentIds, targets], previous) => {
    if (previous && visible === previous[0] && type === previous[1] && studentIds === previous[2] && targets === previous[3]) return
    if (visible && type === 'vocabulary') loadVocabPlanStates()
    else clearVocabPlanStates()
  }
)
onUnmounted(() => {
  disposed = true
  clearVocabPlanStates()
})

// 背单词：失败后修改任何参数都会改变重放内容，需要新的 operationId；纯重试保持原值。
watch(
  () => [
    selectedStudentIds.value.slice(),
    JSON.stringify(vocabScope.value ? [vocabScope.value.segments, vocabScope.value.dailyNewWords] : null),
    title.value,
    assignmentInstructions.value,
  ] as const,
  () => {
    if (vocabAttemptFailed.value) {
      vocabOperationId.value = newOperationId()
    }
  },
  { deep: false }
)

const handleClose = () => {
  if (isSubmitting.value || attachmentDraft.value.busy || showHandBack.value || handingBack.value) return
  emit('close')
}

// Clear the draft so the next open starts empty instead of repeating what was just created.
const resetForm = () => {
  attachmentDraft.value = { images: [], links: [] }
  selectedStudentIds.value = []
  vocabTargets.value = []
  title.value = ''
  assignmentInstructions.value = ''
  deadline.value = ''
  gradingType.value = 'Points'
  maxScore.value = 100
  periodDays.value = 7
  startDate.value = todayDateString()
  vocabScope.value = null
  vocabAttemptFailed.value = false
  resultPanel.value = null
}

// A draft and its uploads belong to the student being viewed, never the next one.
watch(homeworkStudentId, () => {
  homeworkGeneration++
  if (taskType.value !== 'vocabulary') {
    resetForm()
    isSubmitting.value = false
  }
}, { flush: 'sync' })

// Fully successful creation closes the drawer, so a second click can no longer
// resubmit the same draft and produce duplicate tasks.
const finishWithSuccess = (message: string) => {
  showToast(message, 'success')
  emit('created')
  resetForm()
  emit('close')
}

// Hand the settings back to the student (the old plan detail's 撤销指派); the drawer closes like a save.
const cancelHandBack = () => { if (!handingBack.value) showHandBack.value = false }
const executeHandBack = async () => {
  const plan = vocabPrefill.value
  if (!plan || handingBack.value || isSubmitting.value) return
  handingBack.value = true
  try {
    const result = await revokeVocabAssignment(plan.id)
    if (result.success) {
      showHandBack.value = false
      finishWithSuccess('已撤销指派，学习设置交还学生管理')
    } else {
      showToast(getVocabErrorMessage(result.errorCode, result.message || '撤销失败，请重试'), 'warning')
    }
  } catch {
    showToast('操作失败，请重试', 'warning')
  } finally {
    handingBack.value = false
  }
}

// Opening or closing invalidates in-flight homework work at once, before anything else in the same tick.
watch(() => props.visible, (open) => {
  homeworkGeneration++
  if (!open && taskType.value !== 'vocabulary') {
    attachmentDraft.value = { ...attachmentDraft.value, busy: false }
    isSubmitting.value = false
  }
}, { flush: 'sync' })


async function saveCount(count: number) {
  const id = vocabSingle.value
  if (!id || !scopeReadable.value || isSubmitting.value || handingBack.value || !Number.isInteger(count) || count < 1 || count > 200) return false
  const plan = vocabPrefill.value
  if (!plan) { initialCount.value = count; return true }
  isSubmitting.value = true
  const epoch = vocabEditorEpoch.value
  const current = () => !disposed && props.visible && epoch === vocabEditorEpoch.value && id === vocabSingle.value
  try {
    const result = await updateVocabPlan(plan.id, { version: plan.version, dailyNewWords: count })
    if (!current()) return false
    if (!result.success) {
      showToast(getVocabErrorMessage(result.errorCode, result.message || '词数保存失败，请重试'), 'warning')
      if (result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT') { editingCount.value = false; loadVocabPlanStates() }
      return false
    }
    if (result.data) vocabPlanRefs.value = { ...vocabPlanRefs.value, [id]: { ...plan, controller: result.data.controller, version: result.data.version, dailyNewWords: result.data.dailyNewWords } }
    else loadVocabPlanStates()
    showToast('每日学习量已保存', 'success')
    emit('created')
    return true
  } catch {
    if (current()) showToast('词数保存失败，请重试', 'warning')
    return false
  } finally {
    if (current()) isSubmitting.value = false
  }
}

// 日常名单：没有设置的学生新开启，已有设置的学生改为同一设置；逐人返回结果，失败的保留选择以便重试。
const submitVocabularySettings = async () => {
  isSubmitting.value = true
  resultPanel.value = null
  const selected = selectedStudentIds.value.slice()
  const existing = selected.filter(id => vocabPlanRefs.value[id])
  const fresh = selected.filter(id => !vocabPlanRefs.value[id])
  const results: { studentName: string; success: boolean; statusLabel?: string; errorMessage?: string }[] = []
  const saved: string[] = []
  try {
    if (fresh.length > 0) {
      const operationId = vocabOperationId.value || newOperationId()
      const result = await assignVocabularyPlans({
        studentIds: fresh,
        segments: vocabScope.value!.segments,
        dailyNewWords: studentTabs.value ? initialCount.value : vocabScope.value!.dailyNewWords,
        operationId,
      })
      if (result.operationId) vocabOperationId.value = result.operationId
      if (!result.success) {
        for (const id of fresh) results.push({ studentName: studentName(id), success: false, errorMessage: result.message || '开启失败，请重试' })
      }
      for (const item of result.results) {
        if (item.status === 'created' || item.status === 'alreadyAssigned') {
          saved.push(item.studentId)
          results.push({ studentName: studentName(item.studentId), success: true, statusLabel: '已开启' })
        } else {
          results.push({
            studentName: studentName(item.studentId),
            success: false,
            errorMessage: item.status === 'hasActivePlan'
              ? '刚刚已有了学习设置，请关闭后重新打开再保存'
              : item.message || getVocabErrorMessage(item.errorCode, '开启失败，请重试'),
          })
        }
      }
    }
    const { segments, dailyNewWords, scopeChanged } = vocabScope.value!
    for (const id of existing) {
      const plan = vocabPlanRefs.value[id]
      // Adjusting one student without touching the books sends only the group size, so the scope is not
      // re-read and the "new words exhausted" mark stays.
      const keepScope = vocabPrefill.value?.id === plan.id && !scopeChanged
      const changes = keepScope ? { dailyNewWords: studentTabs.value ? plan.dailyNewWords : dailyNewWords }
        : studentTabs.value ? { segments } : { segments, dailyNewWords }
      const result = await updateVocabPlan(plan.id, { version: plan.version, ...changes })
      if (result.success) {
        saved.push(id)
        if (result.data) vocabPlanRefs.value = { ...vocabPlanRefs.value, [id]: { ...plan, version: result.data.version, controller: result.data.controller, segments: planSegments(result.data), dailyNewWords: result.data.dailyNewWords } }
        results.push({ studentName: studentName(id), success: true, statusLabel: plan.controller === 'Student' ? '已修改，转为由你管理' : '已修改' })
      } else {
        results.push({ studentName: studentName(id), success: false, errorMessage: getVocabErrorMessage(result.errorCode, result.message || '保存失败，请重试') })
        if (studentTabs.value && result.errorCode === 'VOCAB_PLAN_VERSION_CONFLICT') {
          editingScope.value = false
          loadVocabPlanStates()
        }
      }
    }
    if (results.length > 0 && results.every(item => item.success)) {
      if (studentTabs.value) {
        editingScope.value = false
        showToast(existing.length && !scopeChanged ? '已接管当前计划' : '教材已保存', 'success')
        if (fresh.length) loadVocabPlanStates()
        emit('created')
      } else {
        finishWithSuccess(`已保存 ${saved.length} 名学生的背单词设置`)
      }
      return
    }
    vocabAttemptFailed.value = true
    selectedStudentIds.value = selected.filter(id => !saved.includes(id))
    resultPanel.value = { success: saved.length > 0, createdCount: saved.length, results, errorMessage: results.find(item => !item.success)?.errorMessage }
    if (saved.length > 0) emit('created')
    showToast(`${results.length - saved.length} 名学生没有保存成功，可重试`, 'warning')
  } catch {
    resultPanel.value = { success: false, createdCount: 0, results: [], errorMessage: '保存失败，请稍后重试' }
    showToast('保存失败，请稍后重试', 'warning')
  } finally {
    isSubmitting.value = false
  }
}

const handleSubmit = async () => {
  if (!canSubmit.value || isSubmitting.value || handingBack.value) return
  if (savesSettings.value) {
    await submitVocabularySettings()
    return
  }

  isSubmitting.value = true
  resultPanel.value = null

  const subject = selectedSubjectValue.value ?? teacherSubjects.value[0] ?? 0
  const isHomework = taskType.value !== 'vocabulary'
  const generation = homeworkGeneration
  const currentHomework = () => !disposed && props.visible && generation === homeworkGeneration

  try {
    if (isHomework) {
      const studentId = homeworkStudentId.value
      const taskLabel = taskType.value === 'normal' ? '作业' : '打卡任务'
      const common = {
        studentId,
        subject,
        title: title.value.trim(),
        assignmentInstructions: assignmentInstructions.value.trim() || undefined,
        assignmentImagePartIds: attachmentDraft.value.images.flatMap(image => image.partId ? [image.partId] : []),
        assignmentLinks: attachmentDraft.value.links.map(link => link.trim()),
      }
      const result = taskType.value === 'normal'
        ? await createNormalHomework({
          ...common,
          worksheetId: worksheetId.value || undefined,
          gradingType: gradingType.value,
          maxScore: gradingType.value === 'Points' ? maxScore.value : undefined,
          deadline: deadline.value ? endOfLocalDayIso(deadline.value) : undefined,
        })
        : await createPeriodicTask({
          ...common,
          periodDays: periodDays.value,
          startDate: startDate.value,
        })

      if (!currentHomework()) return
      if (result.success) {
        finishWithSuccess(`已给 ${studentName(studentId)} 创建${taskLabel}`)
      } else {
        if (result.errorCode === 'WORKSHEET_EXPIRED') worksheetPicker.value?.invalidate()
        const message = result.message || `创建${taskLabel}失败`
        resultPanel.value = {
          success: false,
          createdCount: 0,
          results: [{ studentName: studentName(studentId), success: false, errorMessage: message }],
          errorMessage: message,
        }
        showToast(message, 'warning')
      }
    } else {
      // Create daily settings through Student; vocabulary never creates homework.
      const operationId = vocabOperationId.value || newOperationId()
      const result = await assignVocabularyPlans({
        studentIds: selectedStudentIds.value,
        segments: vocabScope.value!.segments,
        dailyNewWords: vocabScope.value!.dailyNewWords,
        operationId,
      })
      if (result.operationId) {
        vocabOperationId.value = result.operationId
      }

      const isAssigned = (status: string) => status === 'created' || status === 'alreadyAssigned'
      const results = result.results.map(item => ({
        studentName: item.studentName,
        success: isAssigned(item.status),
        homeworkId: item.homeworkId,
        statusLabel: item.status === 'failed'
          ? undefined
          : VOCAB_STATUS_LABELS[item.status] || `未知结果（${String(item.status)}）`,
        errorMessage: item.status === 'failed'
          ? item.message || getVocabErrorMessage(item.errorCode, '指派失败，请重试')
          : undefined,
      }))

      const successCount = results.filter(r => r.success).length
      const failedCount = result.results.filter(item => item.status === 'failed').length
      // hasActivePlan（及未知状态）既不算失败也没有指派：保留面板让教师看到原因。
      const skippedCount = result.results.length - successCount - failedCount

      // 已有计划（含刚指派成功）的学生在本次弹窗中标为“已有计划”，不能再选。
      const nowWithPlan = result.results
        .filter(item => isAssigned(item.status) || item.status === 'hasActivePlan')
        .map(item => item.studentId)
      if (nowWithPlan.length > 0) {
        vocabPlanStates.value = {
          ...vocabPlanStates.value,
          ...Object.fromEntries(nowWithPlan.map(id => [id, 'hasPlan' as VocabPlanState])),
        }
      }

      if (failedCount === 0 && skippedCount === 0 && results.length > 0) {
        vocabAttemptFailed.value = false
        finishWithSuccess(`已给 ${successCount} 名学生指派背单词任务`)
      } else if (results.length === 0) {
        vocabAttemptFailed.value = true
        resultPanel.value = {
          success: false,
          createdCount: 0,
          results: [],
          errorMessage: result.message || '指派失败，请稍后重试',
        }
        showToast(result.message || '指派失败，请稍后重试', 'warning')
      } else {
        // 保留面板展示逐学生结果；只保留失败的学生以便重试（已指派、已有计划的学生移出选择）。
        vocabAttemptFailed.value = failedCount > 0
        selectedStudentIds.value = selectedStudentIds.value.filter(id => {
          const item = result.results.find(r => r.studentId === id)
          return !item || item.status === 'failed'
        })

        resultPanel.value = {
          success: successCount > 0,
          createdCount: successCount,
          results,
          notice: successCount === 0 && failedCount === 0 ? '已有计划，未指派' : undefined,
        }

        const parts: string[] = []
        if (skippedCount > 0) parts.push(`${skippedCount} 名已有计划未指派`)
        if (failedCount > 0) parts.push(`${failedCount} 名失败`)
        if (successCount > 0) {
          showToast(`已指派 ${successCount} 名学生，${parts.join('，')}`, 'warning')
          emit('created')
        } else if (failedCount === 0) {
          showToast('所选学生已有进行中的计划，未指派；可在背单词概览中直接调整', 'warning')
        } else {
          showToast(results.find(r => r.errorMessage)?.errorMessage || '指派失败，请重试', 'warning')
        }
      }
    }
  } catch {
    if (isHomework && !currentHomework()) return
    resultPanel.value = {
      success: false,
      createdCount: 0,
      results: [],
      errorMessage: '创建失败，请稍后重试',
    }
    showToast('创建失败，请稍后重试', 'warning')
  } finally {
    if (!isHomework || currentHomework()) isSubmitting.value = false
  }
}
</script>

<style scoped>
.vocab-parameters { margin: 12px 0 8px; }
.plan-count { margin-bottom: 14px; }
.scope-save { margin-top: 14px; }
.scope-summary p { margin: 8px 0; font-size: 14px; color: var(--color-text-secondary); }
.scope-summary ul { list-style: none; padding: 0; margin: 0; }
.scope-summary li { display: grid; grid-template-columns: auto minmax(0, 1fr); align-items: center; gap: 2px 16px; padding: 12px 0; overflow-wrap: anywhere; }
.scope-summary li:last-child { padding-bottom: 0; }
.scope-summary li + li { border-top: 1px solid var(--color-border-subtle); }
.scope-summary li .ip-book-cover { grid-row: 1 / 3; }
.scope-summary li strong { align-self: end; font-size: 15px; font-weight: 600; }
.scope-summary li > :last-child { align-self: start; font-size: 13px; color: var(--color-text-tertiary); }
.vocabulary-notebook { margin-top: 14px; }
.vocabulary-notebook :deep(:is(button, input, summary)) { scroll-margin-block: 8px; }

:global(.drawer-overlay > .drawer-container.create-task-drawer) {
  width: min(560px, 100%);
  height: min(760px, 90vh);
}

@media (min-width: 768px) {
  /* Specific enough to beat BaseDrawer's desktop width: auto, which shrank the form to its minimum. */
  :global(.drawer-overlay > .drawer-container.create-task-drawer) {
    width: min(560px, calc(100vw - 48px));
  }
  /* The vocabulary form lays book and unit cards out in two columns. */
  :global(.drawer-overlay > .drawer-container.create-task-drawer.vocab-settings-drawer) {
    width: min(680px, calc(100vw - 48px));
    height: min(860px, 92vh);
  }
}

.form-section.divided {
  padding: 16px 0;
  border-top: 1px dashed var(--color-border);
  border-bottom: 1px dashed var(--color-border);
}

.segmented-bar {
  display: flex;
  gap: 2px;
  padding: 3px;
  background: color-mix(in srgb, var(--color-surface-subtle) 80%, transparent);
  border-radius: var(--radius-full);
  box-shadow: inset 0 0 0 1px var(--color-border-subtle);
  margin-bottom: 20px;
  --glide-shadow: 0 1px 2px rgba(32, 43, 38, 0.08), 0 0 0 1px color-mix(in srgb, var(--color-brand) 14%, transparent);
}

.segmented-bar.segmented-sm {
  margin-bottom: 0;
}
nav.segmented-bar[role="tablist"] { margin-bottom: 12px; }
nav.segmented-bar[role="tablist"] .segmented-btn { min-height: 40px; }

/* Leave room for the first response without scrolling the active tab off a landscape phone. */
@media (max-height: 400px) {
  :global(.drawer-overlay > .drawer-container.create-task-drawer.vocab-settings-drawer) {
    height: calc(100dvh - 6px);
    max-height: calc(100dvh - 6px);
  }
  :global(.teacher-task-drawer.drawer-container.vocab-settings-drawer > .drawer-header) {
    min-height: 52px;
    padding-block: 4px;
  }
  :global(.vocab-settings-drawer .hw-form-header) {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    column-gap: 12px;
  }
  nav.segmented-bar[role="tablist"] { margin-bottom: 6px; }
}

.segmented-btn {
  flex: 1;
  padding: 8px 12px;
  border: none;
  background: transparent;
  border-radius: var(--radius-full);
  font-size: 14px;
  font-weight: 500;
  color: var(--color-text-secondary);
  cursor: pointer;
  transition: color var(--glide-duration, .2s) var(--ease-out-expo), background-color 0.2s var(--ease-out-quart);
  white-space: nowrap;
}

.segmented-btn:hover { color: var(--color-text-primary); }

.segmented-btn.active {
  background: var(--color-surface-elevated);
  color: var(--color-brand);
  font-weight: 600;
}

/* The raised paper glides to the chosen tab (ink-paper.css). */
.segmented-bar[data-glide] .segmented-btn.active { background: transparent; }

.segmented-sm .segmented-btn {
  padding: 6px 10px;
  font-size: 13px;
}

.form-section {
  margin-bottom: 16px;
}

.section-label {
  display: flex;
  align-items: center;
  justify-content: space-between;
  font-size: 13px;
  font-weight: 500;
  color: var(--color-text-secondary);
  margin-bottom: 8px;
}

.section-count {
  font-size: 12px;
  color: var(--color-accent-blue);
  font-weight: 400;
}

.section-hint {
  font-size: 12px;
  color: var(--color-text-muted);
  font-weight: 400;
}

.required-mark {
  color: var(--color-accent-red);
}

.empty-hint {
  font-size: 13px;
  color: var(--color-text-muted);
  padding: 16px 12px;
  text-align: center;
  background: var(--color-surface);
  border-radius: var(--radius-md);
  border: 1px dashed var(--color-border);
}

.vocab-target-list {
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
}

.vocab-target {
  display: inline-flex;
  align-items: center;
  gap: 8px;
  padding: 8px 12px;
  background: var(--color-surface);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-sm);
}

.student-name-text {
  font-size: 14px;
  color: var(--color-text-primary);
  flex: 1;
}

.plan-state-badge {
  font-size: 11px;
  color: var(--color-text-muted);
  background: var(--color-surface-subtle);
  padding: 2px 8px;
  border-radius: var(--radius-full);
  flex-shrink: 0;
}

.plan-state-badge.has-plan {
  color: var(--color-accent-yellow);
  background: var(--color-accent-yellow-bg);
  border: 1px solid var(--color-accent-yellow-border);
}

.plan-state-badge.plan-state-error {
  color: var(--color-accent-orange);
  background: var(--color-accent-orange-bg);
}

.vocab-plan-notice {
  margin: 8px 0 0;
  padding: 8px 12px;
  font-size: 12px;
  line-height: 1.6;
  color: var(--color-accent-yellow);
  background: var(--color-accent-yellow-bg);
  border: 1px solid var(--color-accent-yellow-border);
  border-radius: var(--radius-sm);
  overflow-wrap: anywhere;
}

.vocab-subject-hint {
  text-align: left;
  color: var(--color-accent-orange);
  border-color: var(--color-accent-orange-border);
  background: var(--color-accent-orange-bg);
}







.result-panel {
  margin-bottom: 16px;
  padding: 16px;
  border-radius: var(--radius-md);
  border: 1px solid;
}

.result-panel.success {
  background: var(--color-accent-green-bg);
  border-color: var(--color-accent-green-border);
}

.result-panel.fail {
  background: var(--color-accent-red-bg);
  border-color: var(--color-accent-red-border);
}

.result-panel.notice {
  background: var(--color-accent-yellow-bg);
  border-color: var(--color-accent-yellow-border);
}

.result-header {
  display: flex;
  align-items: center;
  gap: 8px;
  margin-bottom: 12px;
}

.result-icon {
  display: flex;
  align-items: center;
  justify-content: center;
  width: 28px;
  height: 28px;
  border-radius: 50%;
  flex-shrink: 0;
}

.result-panel.success .result-icon {
  background: var(--color-accent-green);
  color: var(--color-surface-elevated);
}

.result-panel.fail .result-icon {
  background: var(--color-accent-red);
  color: var(--color-surface-elevated);
}

.result-panel.notice .result-icon {
  background: var(--color-accent-yellow);
  color: var(--color-surface-elevated);
}

.result-title {
  font-size: 15px;
  font-weight: 600;
  color: var(--color-text-primary);
}

.result-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.result-item {
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 8px 12px;
  background: var(--color-surface-elevated);
  border-radius: var(--radius-sm);
  border: 1px solid var(--color-border-subtle);
}

.result-student-name {
  font-size: 14px;
  color: var(--color-text-primary);
  font-weight: 500;
}

.result-item-right {
  display: flex;
  align-items: center;
  gap: 8px;
}

.result-homework-id {
  font-size: 12px;
  color: var(--color-text-muted);
  font-family: monospace;
}

.result-status-label {
  font-size: 12px;
  color: var(--color-accent-green);
  font-weight: 500;
}

.result-panel.notice .result-status-label {
  color: var(--color-accent-yellow);
}

.result-error-text {
  font-size: 12px;
  color: var(--color-accent-red);
}

.result-error-detail {
  font-size: 13px;
  color: var(--color-accent-red);
  padding: 8px 0;
}

/* ---------- Homework creation: header context ---------- */
.hw-form-sub {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 4px 8px;
}
.hw-form-sub b { color: var(--color-text-primary); font-weight: 600; }
.hw-sub-avatar {
  width: 20px;
  height: 20px;
  flex: none;
  display: inline-grid;
  place-items: center;
  border-radius: 50%;
  background: color-mix(in srgb, var(--color-brand) 13%, var(--color-surface-elevated));
  color: var(--color-brand);
  font-size: 11px;
  font-weight: 600;
}
.hw-sub-meta {
  padding: 0 8px;
  border-radius: var(--radius-full);
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  font-size: 12px;
  line-height: 20px;
}
.hw-form-sub--warn { color: var(--color-accent-orange); }

/* ---------- Task type cards ---------- */
.task-type-cards {
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 10px;
  margin: 0 0 26px;
}
.task-type-card {
  position: relative;
  display: flex;
  align-items: flex-start;
  gap: 12px;
  min-width: 0;
  padding: 14px;
  border: 1px solid var(--color-border);
  border-radius: 14px;
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: border-color .2s var(--ease-out-quart), background-color .2s var(--ease-out-quart), box-shadow .2s var(--ease-out-quart), transform .2s var(--ease-out-quart);
}
.task-type-card:hover:not(:disabled):not(.active) {
  border-color: var(--color-border-hover);
  box-shadow: var(--shadow-hover);
  transform: translateY(-1px);
}
.task-type-card:active:not(:disabled) { transform: translateY(0); }
.task-type-card.active {
  border-color: color-mix(in srgb, var(--color-brand) 60%, transparent);
  background: color-mix(in srgb, var(--color-brand) 6%, var(--color-surface-elevated));
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 10%, transparent);
}
.task-type-card:disabled { opacity: .6; }
.task-type-icon {
  width: 38px;
  height: 38px;
  flex: none;
  display: grid;
  place-items: center;
  border-radius: 10px;
  background: var(--color-surface-subtle);
  color: var(--color-text-secondary);
  transition: background-color .2s var(--ease-out-quart), color .2s var(--ease-out-quart);
}
.task-type-card.active .task-type-icon { background: var(--color-brand); color: var(--color-surface-elevated); }
.task-type-icon svg,
.task-type-check svg,
.hw-when svg,
.day-step svg,
.preview-meta svg {
  fill: none;
  stroke: currentColor;
  stroke-linecap: round;
  stroke-linejoin: round;
}
.task-type-icon svg { width: 20px; height: 20px; stroke-width: 1.6; }
.task-type-copy {
  display: flex;
  flex-direction: column;
  gap: 3px;
  min-width: 0;
  padding-right: 18px;
}
.task-type-copy strong { color: var(--color-text-primary); font-size: 15px; font-weight: 600; line-height: 1.4; }
.task-type-copy small { color: var(--color-text-tertiary); font-size: 12px; line-height: 1.5; }
.task-type-copy small span { white-space: nowrap; }
.task-type-check {
  position: absolute;
  top: 10px;
  right: 10px;
  width: 18px;
  height: 18px;
  display: grid;
  place-items: center;
  box-sizing: border-box;
  border: 1.5px solid var(--color-border);
  border-radius: 50%;
  color: var(--color-surface-elevated);
  transition: background-color .2s var(--ease-out-quart), border-color .2s var(--ease-out-quart);
}
.task-type-check svg { width: 12px; height: 12px; stroke-width: 2.8; opacity: 0; transform: scale(.6); transition: opacity .2s, transform .25s var(--ease-out-quart); }
.task-type-card.active .task-type-check { border-color: var(--color-brand); background: var(--color-brand); }
.task-type-card.active .task-type-check svg { opacity: 1; transform: none; }

/* ---------- Sections ---------- */
.task-section + .task-section {
  margin-top: 4px;
  padding-top: 24px;
  border-top: 1px solid var(--color-border-subtle);
}
.task-section-head {
  display: flex;
  align-items: center;
  gap: 10px;
  margin: 0 0 16px;
}
.task-section-index {
  padding: 2px 6px;
  border-radius: 6px;
  background: color-mix(in srgb, var(--color-brand) 9%, transparent);
  color: var(--color-brand);
  font-variant-numeric: tabular-nums;
  font-size: 10.5px;
  font-weight: 600;
  letter-spacing: .08em;
  line-height: 1.5;
}
.task-section-head h3 {
  margin: 0;
  color: var(--color-text-primary);
  font-size: 15px;
  font-weight: 600;
  letter-spacing: .02em;
}
.task-section-note { margin-left: auto; color: var(--color-text-muted); font-size: 12px; }
.task-section--grading .hw-grading { margin-bottom: 0; padding-top: 0; border-top: 0; }
/* Inside 内容与材料 the picker and attachments are parts of one section, not sections of their own. */
.task-section .worksheet-entry { margin-top: 4px; padding-top: 0; border-top: 0; }
.task-section .attachment-editor { margin: 26px 0 4px; padding-top: 0; border-top: 0; }
.task-section--grading :deep(.hw-grading > .hw-label) { display: none; }

/* ---------- Fields ---------- */
.hw-count {
  color: var(--color-text-muted);
  font-size: 11px;
  font-weight: 400;
  font-variant-numeric: tabular-nums;
}
.hw-count.near { color: var(--color-accent-orange); }
.hw-field .hw-input.hw-input--title { font-size: 16px; font-weight: 500; }

.date-line {
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 10px 12px;
}
.hw-field .date-line > .hw-input.hw-input--date { flex: 0 1 196px; width: auto; }
.date-chips {
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  min-width: 0;
}
.date-chip {
  min-height: 36px;
  padding: 0 14px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  background: var(--color-surface-elevated);
  color: var(--color-text-secondary);
  font: inherit;
  font-size: 13px;
  white-space: nowrap;
  cursor: pointer;
  transition: border-color .18s var(--ease-out-quart), background-color .18s var(--ease-out-quart), color .18s var(--ease-out-quart);
}
.date-chip:hover:not(:disabled):not(.active) { border-color: var(--color-border-hover); color: var(--color-text-primary); }
.date-chip.active {
  border-color: color-mix(in srgb, var(--color-brand) 70%, transparent);
  background: color-mix(in srgb, var(--color-brand) 10%, var(--color-surface-elevated));
  color: var(--color-brand);
  font-weight: 600;
}
.date-chip:disabled { opacity: .6; }

.hw-when {
  display: flex;
  align-items: flex-start;
  gap: 7px;
  margin-top: 10px;
  padding: 8px 12px;
  border-radius: 10px;
  background: color-mix(in srgb, var(--color-brand) 5%, var(--color-surface));
  color: var(--color-text-secondary);
}
.hw-when svg { width: 15px; height: 15px; flex: none; margin-top: 2px; color: var(--color-brand); stroke-width: 1.8; }
.hw-when.warn { background: var(--color-accent-orange-bg); color: var(--color-accent-orange); }
.hw-when.warn svg { color: currentColor; }

.day-stepper {
  display: inline-flex;
  flex: none;
  align-items: center;
  height: 46px;
  box-sizing: border-box;
  border: 1px solid var(--color-border);
  border-radius: 10px;
  background: var(--color-surface);
  overflow: hidden;
  transition: border-color .15s, box-shadow .15s;
}
.day-stepper:focus-within {
  border-color: var(--color-brand);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 12%, transparent);
}
.day-step {
  width: 42px;
  height: 100%;
  display: grid;
  place-items: center;
  border: 0;
  background: transparent;
  color: var(--color-text-secondary);
  cursor: pointer;
}
.day-step:hover:not(:disabled) { background: var(--color-surface-subtle); color: var(--color-text-primary); }
.day-step:disabled { opacity: .35; }
.day-step svg { width: 16px; height: 16px; stroke-width: 2; }
.hw-field .day-stepper .hw-input.day-input {
  width: 52px;
  min-height: 0;
  height: 100%;
  padding: 0 2px;
  border: 0;
  border-radius: 0;
  background: transparent;
  box-shadow: none;
  font-size: 17px;
  font-weight: 600;
  text-align: center;
  font-variant-numeric: tabular-nums;
  -moz-appearance: textfield;
  appearance: textfield;
}
.day-input::-webkit-inner-spin-button,
.day-input::-webkit-outer-spin-button { -webkit-appearance: none; margin: 0; }
.day-unit { padding-right: 4px; color: var(--color-text-secondary); font-size: 13px; }

/* ---------- Preview and readiness (wide screens only) ---------- */
.task-compose-aside { display: none; }
.aside-eyebrow {
  display: flex;
  align-items: baseline;
  gap: 8px;
  margin: 0;
  color: var(--color-text-secondary);
  font-size: 12px;
  font-weight: 600;
  letter-spacing: .06em;
}
.aside-eyebrow em {
  color: var(--color-text-muted);
  font-family: var(--font-mono);
  font-size: 9.5px;
  font-style: normal;
  font-weight: 500;
  letter-spacing: .16em;
}
.preview-card {
  position: relative;
  padding: 16px 16px 14px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 14px;
  background: var(--color-surface-elevated);
  box-shadow: var(--shadow-hover);
}
.preview-top { display: flex; flex-wrap: wrap; align-items: center; gap: 6px 8px; }
.preview-subject { color: var(--color-text-tertiary); font-size: 12px; }
.preview-status { margin-left: auto; }
.preview-title {
  display: -webkit-box;
  margin: 10px 0 0;
  overflow: hidden;
  color: var(--color-text-primary);
  font-size: 16px;
  font-weight: 600;
  line-height: 1.45;
  overflow-wrap: anywhere;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 2;
}
.preview-title.placeholder { color: var(--color-text-muted); font-weight: 500; }
.preview-meta {
  display: flex;
  align-items: center;
  gap: 6px;
  margin: 8px 0 0;
  color: var(--color-text-secondary);
  font-size: 12.5px;
}
.preview-meta svg { width: 14px; height: 14px; flex: none; stroke-width: 1.8; }
.preview-desc {
  display: -webkit-box;
  margin: 10px 0 0;
  padding: 8px 10px;
  overflow: hidden;
  border-radius: 8px;
  background: var(--color-surface);
  color: var(--color-text-secondary);
  font-size: 12.5px;
  line-height: 1.6;
  white-space: pre-line;
  overflow-wrap: anywhere;
  -webkit-box-orient: vertical;
  -webkit-line-clamp: 3;
}
.preview-materials { display: flex; flex-wrap: wrap; gap: 6px; margin: 10px 0 0; padding: 0; list-style: none; }
.preview-materials li {
  padding: 1px 8px;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-full);
  color: var(--color-text-secondary);
  font-size: 11.5px;
  line-height: 1.7;
}
.preview-foot {
  display: flex;
  justify-content: space-between;
  gap: 8px;
  margin-top: 14px;
  padding-top: 10px;
  border-top: 1px dashed var(--color-border);
  color: var(--color-text-tertiary);
  font-size: 12px;
}
.readiness {
  padding: 14px 16px;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: var(--color-surface-elevated);
  transition: background-color .25s var(--ease-out-quart), border-color .25s var(--ease-out-quart);
}
.readiness.ready { border-color: var(--color-accent-green-border); background: var(--color-accent-green-bg); }
.readiness-title {
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0;
  color: var(--color-text-primary);
  font-size: 13px;
  font-weight: 600;
}
.readiness-dot {
  width: 8px;
  height: 8px;
  flex: none;
  border-radius: 50%;
  background: var(--color-accent-orange);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-accent-orange) 16%, transparent);
}
.readiness.ready .readiness-dot {
  background: var(--color-accent-green);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-accent-green) 18%, transparent);
}
.readiness ul { display: grid; gap: 6px; margin: 10px 0 0; padding: 0; list-style: none; }
.readiness li {
  position: relative;
  padding-left: 16px;
  color: var(--color-text-secondary);
  font-size: 12.5px;
  line-height: 1.55;
}
.readiness li::before {
  content: "";
  position: absolute;
  top: .5em;
  left: 1px;
  width: 7px;
  height: 7px;
  box-sizing: border-box;
  border: 1.5px solid var(--color-text-muted);
  border-radius: 50%;
}
.readiness-link {
  padding: 0;
  border: 0;
  background: none;
  color: inherit;
  font: inherit;
  text-align: left;
  text-decoration: underline;
  text-decoration-color: color-mix(in srgb, currentColor 35%, transparent);
  text-underline-offset: 3px;
  cursor: pointer;
}
.readiness-link:hover { color: var(--color-brand); text-decoration-color: currentColor; }
.readiness > p:not(.readiness-title) { margin: 6px 0 0; color: var(--color-text-secondary); font-size: 12.5px; line-height: 1.6; }

/* ---------- Footer status ---------- */
.task-footer-hint { display: none; }
.task-footer-dot {
  width: 7px;
  height: 7px;
  flex: none;
  border-radius: 50%;
  background: var(--color-accent-orange);
}
.task-footer-hint.ready .task-footer-dot {
  background: var(--color-accent-green);
  box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-accent-green) 18%, transparent);
}
.task-footer-hint span:last-child { overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }

@media (min-width: 768px) {
  .task-footer-hint {
    display: flex;
    align-items: center;
    gap: 8px;
    min-width: 0;
    margin: 0 auto 0 0;
    color: var(--color-text-secondary);
    font-size: 13px;
  }
}

@media (min-width: 1024px) {
  .task-compose {
    display: grid;
    grid-template-columns: minmax(0, 1fr) 300px;
    min-height: 100%;
  }
  .task-compose-main { min-width: 0; padding: 26px 32px 32px; }
  .task-compose-aside {
    display: block;
    border-left: 1px solid var(--color-border-subtle);
    background: color-mix(in srgb, var(--color-surface) 65%, var(--color-surface-elevated));
  }
  .aside-sticky {
    position: sticky;
    top: 0;
    display: grid;
    gap: 14px;
    padding: 26px 24px 28px;
  }
  .result-panel--inset { margin: 22px 32px 0; }
}

@media (max-width: 767px) {
  .task-type-cards { gap: 8px; margin-bottom: 22px; }
  /* Icon and name share the first line; the hint takes the card's full width below. */
  .task-type-card {
    display: grid;
    grid-template-columns: auto minmax(0, 1fr);
    align-items: center;
    gap: 8px 10px;
    padding: 12px;
  }
  .task-type-icon { width: 32px; height: 32px; border-radius: 9px; }
  .task-type-icon svg { width: 18px; height: 18px; }
  .task-type-copy { display: contents; }
  .task-type-copy strong { padding-right: 20px; }
  .task-type-copy small { grid-column: 1 / -1; font-size: 11.5px; }
  .hw-field .date-line > .hw-input.hw-input--date { flex: 1 1 100%; }
  /* One even row of quick picks under the input, never a lone chip on a second line. */
  .date-chips {
    display: grid;
    flex: 1 1 100%;
    grid-auto-columns: minmax(0, 1fr);
    grid-auto-flow: column;
  }
  .date-chip { min-height: 40px; padding: 0 4px; }
  .day-stepper + .date-chips { flex-basis: 100%; }
}

@media (max-width: 359px) {
  .task-type-card { grid-template-columns: minmax(0, 1fr); }
  .task-type-icon { display: none; }
}

@media (prefers-reduced-motion: reduce) {
  .task-type-card,
  .task-type-check svg,
  .date-chip,
  .readiness { transition: none; }
  .task-type-card:hover:not(:disabled):not(.active) { transform: none; }
}
</style>

<style src="../styles/homework-form.css"></style>
