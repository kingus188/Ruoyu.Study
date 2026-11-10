import { computed, ref, watch } from 'vue'
import { useToast } from '@shared/composables/useToast'
import { copyText, currentShareContext, openSms, openWeChat, shareText } from '@shared/utils/shareActions'
import type { ShareContext } from '@shared/utils/shareText'
import { buildStudentLink, type StudentLink } from '@shared/utils/studentLink'
import { beijingDate, readNudgeMarks } from '@/utils/nudge'
import { useAuth } from './useAuth'

export interface NudgeRequest {
  /** From `nudgeKey`; marks 今天已催 for this target. */
  key: string
  studentName: string
  text: string
}

/** The open reminder panel and today's marks are shared by every 催一下 button. */
const sheet = ref<{ request: NudgeRequest; context: ShareContext } | null>(null)
const marks = ref(new Set<string>())
const marksDate = ref('')
const marksOwner = ref('')

const STORAGE_PREFIX = 'teacherNudgeMarks:'

export function studentLink(link: StudentLink): string {
  return buildStudentLink(globalThis.location?.origin ?? '', link)
}

export function useNudge() {
  const { userInfo } = useAuth()
  const { showToast } = useToast()
  // Marks stay in this browser only (no server record), per teacher account and Beijing day.
  const storageKey = computed(() => `${STORAGE_PREFIX}${userInfo.value?.userId ?? ''}`)

  const refreshMarks = () => {
    const today = beijingDate(new Date())
    if (marksDate.value === today && marksOwner.value === storageKey.value) return
    let raw: string | null = null
    try { raw = localStorage.getItem(storageKey.value) } catch { /* Storage can be unavailable. */ }
    marks.value = readNudgeMarks(raw, today)
    marksDate.value = today
    marksOwner.value = storageKey.value
  }

  refreshMarks()
  watch(storageKey, refreshMarks)

  /** Read-only so it can run while rendering; marks from an earlier day no longer count. */
  const isNudged = (key: string) => marksDate.value === beijingDate(new Date())
    && marksOwner.value === storageKey.value && marks.value.has(key)

  const mark = (key: string) => {
    refreshMarks()
    const next = new Set(marks.value).add(key)
    marks.value = next
    try { localStorage.setItem(storageKey.value, JSON.stringify({ date: marksDate.value, keys: [...next] })) } catch { /* The mark still shows until reload. */ }
  }

  /**
   * A computer copies at once. A phone, in a browser or inside WeChat, opens the panel so the teacher
   * sees the text and confirms the copy or picks an app; WeChat's panel only offers copying.
   */
  const nudge = async (request: NudgeRequest) => {
    const context = currentShareContext()
    if (context.environment !== 'desktop') {
      sheet.value = { request, context }
      return
    }
    if (await copyText(request.text)) {
      mark(request.key)
      showToast('已复制，切到微信粘贴即可', 'success', 2500)
      return
    }
    // Copying was refused: the panel shows the text so it can be selected by hand.
    sheet.value = { request, context }
  }

  const closeSheet = () => { sheet.value = null }

  const copyFromSheet = async () => {
    const current = sheet.value
    if (!current) return
    if (await copyText(current.request.text)) {
      mark(current.request.key)
      closeSheet()
      showToast(current.context.environment === 'wechat' ? '已复制，回到聊天粘贴即可' : '已复制，粘贴到聊天里即可', 'success', 2500)
    } else {
      showToast('无法自动复制，请长按文字手动复制', 'warning')
    }
  }

  const sendByWeChat = async () => {
    const current = sheet.value
    if (!current) return
    if (!await copyText(current.request.text)) {
      showToast('无法自动复制，请长按文字手动复制', 'warning')
      return
    }
    mark(current.request.key)
    closeSheet()
    showToast('已复制，在微信里选择聊天后粘贴', 'success', 2500)
    openWeChat(() => showToast('没能打开微信，文案已复制，请手动打开微信粘贴', 'info', 4000))
  }

  const sendBySms = () => {
    const current = sheet.value
    if (!current) return
    mark(current.request.key)
    closeSheet()
    openSms(current.context, current.request.text)
  }

  const sendByShareSheet = async () => {
    const current = sheet.value
    if (!current) return
    const result = await shareText(current.request.text)
    if (result === 'shared') {
      mark(current.request.key)
      closeSheet()
    } else if (result === 'failed') {
      showToast('系统分享不可用，请改用复制', 'warning')
    }
  }

  return { sheet, nudge, isNudged, closeSheet, copyFromSheet, sendByWeChat, sendBySms, sendByShareSheet }
}
