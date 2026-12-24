// Everything the signed-in pages need, built as one chunk that the sign-in page does not wait for.
// App.vue renders these through `part`; import one of them there directly and it returns to the entry bundle.
export { default as ProfilePanel } from '@shared/components/layout/ProfilePanel.vue'
export { default as RecordList } from './components/RecordList.vue'
export { default as CollectionHeader } from '@shared/components/data/CollectionHeader.vue'
export { default as AgentQuestions } from '@shared/components/AgentQuestions.vue'
export { default as AnalysisReports } from '@shared/components/data/AnalysisReports.vue'
export { default as ExerciseAssignment } from './components/ExerciseAssignment.vue'
export { default as ExamAnnotationEditor } from './components/ExamAnnotationEditor.vue'
export { default as ExamBrowser } from '@shared/components/data/ExamBrowser.vue'
export { default as MistakeBook } from '@shared/components/data/MistakeBook.vue'
export { default as DailyBoard } from './components/DailyBoard.vue'
export { default as RizhiPageHead } from '@shared/components/layout/RizhiPageHead.vue'
