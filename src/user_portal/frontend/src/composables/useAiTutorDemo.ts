import { computed, onScopeDispose, ref, watch, type Ref } from 'vue'

export const tutorExample = {
  title: '长方形的长和宽',
  subject: '七年级数学 · 一元一次方程',
  question: '一个长方形的周长是 34 cm，长比宽多 5 cm。求这个长方形的长和宽。',
}

export type TutorPhase = 'idle' | 'recognizing' | 'thinking' | 'guiding'
export interface TutorMessage { id: number; role: 'student' | 'teacher'; text: string }
export interface TutorPreview { url: string; name: string }

const opening = '我们先不急着算答案。已知周长 34 cm，长比宽多 5 cm。设宽为 x cm，你能用 x 表示长吗？'
const fullSolution = '① 设未知数：设宽为 x cm，则长为 (x + 5) cm。\n② 列方程：2(x + x + 5) = 34。\n③ 解方程：2x + 5 = 17，2x = 12，x = 6。\n④ 求长并验算：长为 6 + 5 = 11 cm；2 × (11 + 6) = 34，11 − 6 = 5，两个条件都满足。\n答：长 11 cm，宽 6 cm。记住：先设未知数，再用等量关系列方程。'
const suggestions = ['长是 x + 5', '2(x + x + 5) = 34', '宽是 6 cm，长是 11 cm', '为什么周长要除以 2？']
const hints = [
  '先设宽为 x cm。“长比宽多 5 cm”，意味着长 = 宽 + 5，所以长可以写成 x + 5。试着把这个关系写出来。',
  '周长是两条长加两条宽。先取一半：长 + 宽 = 34 ÷ 2 = 17。再把长换成 x + 5，你能列出方程吗？',
  '把方程整理为 2x + 5 = 17。两边先减 5，再除以 2。算出的 x 是宽，长需要在宽的基础上再加 5。',
]

// This explicit demo has no network, persistence, OCR or general-purpose solver.
export function useAiTutorDemo(sessionKey: Ref<string | null>) {
  const phase = ref<TutorPhase>('idle')
  const questionReady = ref(false)
  const step = ref(0)
  const completed = ref(false)
  const busy = ref(false)
  const draft = ref('')
  const messages = ref<TutorMessage[]>([])
  const preview = ref<TutorPreview | null>(null)
  const error = ref('')
  const announcement = ref('')
  let timer: ReturnType<typeof setTimeout> | undefined
  let generation = 0, messageId = 0, hintCount = 0
  let objectUrl: string | null = null
  const disposed = ref(false)

  const available = computed(() => !disposed.value && !!sessionKey.value)
  const canSend = computed(() => available.value && !busy.value && !!draft.value.trim())
  const suggestion = computed(() => questionReady.value && !busy.value ? suggestions[Math.min(step.value, 3)] : '')
  const status = computed(() => phase.value === 'recognizing' ? '正在识别题目，提取已知条件…'
    : phase.value === 'thinking' ? '题目已识别，正在整理等量关系…'
      : busy.value ? '若愚老师正在逐字回复…'
        : completed.value ? '本题已完成 · 还可以继续追问'
          : questionReady.value ? '轮到你想一想 · 可以回答，也可以要一个提示'
            : '准备好了 · 从示例题、图片或文字开始')

  function releasePreview() {
    if (objectUrl) URL.revokeObjectURL(objectUrl)
    objectUrl = null
    preview.value = null
  }

  function reset() {
    generation++
    clearTimeout(timer)
    timer = undefined
    releasePreview()
    phase.value = 'idle'; questionReady.value = false; completed.value = false
    step.value = 0; hintCount = 0; busy.value = false
    draft.value = ''; messages.value = []; error.value = ''; announcement.value = ''
  }

  function schedule(action: () => void, delay: number) {
    const ticket = generation, owner = sessionKey.value
    timer = setTimeout(() => {
      if (available.value && ticket === generation && owner === sessionKey.value) action()
    }, delay)
  }

  function student(text: string) { messages.value.push({ id: ++messageId, role: 'student', text }) }

  function reply(text: string, finish = false) {
    busy.value = true
    const id = ++messageId, characters = Array.from(text)
    messages.value.push({ id, role: 'teacher', text: '' })
    let index = 0
    function type() {
      const message = messages.value.find(item => item.id === id)
      if (!message) return
      message.text += characters[index++]
      if (index < characters.length) schedule(type, 24)
      else { busy.value = false; completed.value = completed.value || finish; announcement.value = `若愚老师：${text}` }
    }
    schedule(type, 24)
  }

  function begin(text: string) {
    student(text)
    error.value = ''; busy.value = true; phase.value = 'recognizing'
    schedule(() => {
      questionReady.value = true; phase.value = 'thinking'
      schedule(() => { phase.value = 'guiding'; reply(opening) }, 1000)
    }, 1000)
  }

  function hint(addStudentMessage = true) {
    if (!available.value || busy.value || !questionReady.value) return
    if (addStudentMessage) student('给我提示')
    reply(hints[Math.min(step.value + hintCount++, 2)]!)
  }

  function solution(addStudentMessage = true) {
    if (!available.value || busy.value || !questionReady.value) return
    if (addStudentMessage) student('查看完整解答')
    step.value = 3
    reply(fullSolution, true)
  }

  function send(text = draft.value) {
    if (!available.value || busy.value || !text.trim()) return
    text = text.trim().slice(0, 1000)
    draft.value = ''
    if (!questionReady.value) { begin(text); return }
    student(text)
    const normalized = text.toLowerCase().replace(/\s/g, '').replace(/＋/g, '+').replace(/（/g, '(').replace(/）/g, ')').replace(/[×*]/g, '')
    if (/完整|解答|答案/.test(text)) { solution(false); return }
    if (/提示|不会|不懂/.test(text)) { hint(false); return }
    if (/为什么|为何|除以|÷/.test(text)) {
      reply('周长把两条长和两条宽都加了一遍，所以 34 ÷ 2 = 17 表示一条长加一条宽。再把长写成 x + 5，就得到 x + (x + 5) = 17。试着用这个等量关系列方程吧。')
    } else if (step.value === 0) {
      if (/(?:x\+5|x加5|宽\+5|宽加5)(?!\d)/.test(normalized)) {
        step.value = 1; hintCount = 0
        reply('对，长是 (x + 5) cm。接下来用周长公式：周长 = 2 × (长 + 宽)。把已知的 34、宽 x 和长 x + 5 代进去，你会列出什么方程？')
      } else reply('再看“长比宽多 5 cm”：宽设为 x，长就要在 x 的基础上加 5。可以试着回答“长是 x + 5”，再继续列方程。')
    } else if (step.value === 1) {
      if (/2\(x\+x\+5\)=34|2\(x\+5\+x\)=34|2\(x\+\(x\+5\)\)=34|x\+\(?x\+5\)?=17|2x\+5=17|4x\+10=34/.test(normalized)) {
        step.value = 2; hintCount = 0
        reply('方程列对了！2(x + x + 5) = 34。两边同时除以 2，得 2x + 5 = 17；再两边减 5，得 2x = 12。最后 x 等于多少？长又是多少？')
      } else reply('周长有两条长、两条宽，别漏掉外面的 2。把条件代入：2(x + x + 5) = 34；也可以先取周长的一半，写成 2x + 5 = 17。试着写出其中一个方程。')
    } else if (step.value === 2) {
      const width = normalized.match(/(?:宽|x)(?:是|为|=)?(-?\d+(?:\.\d+)?)/)?.[1] ?? normalized.match(/^(-?\d+(?:\.\d+)?)(?:cm|厘米)?$/)?.[1]
      if (width !== undefined && Number(width) === 6) {
        step.value = 3
        reply('算对了，x = 6，所以宽是 6 cm，长是 11 cm。一起验算：2 × (11 + 6) = 34，11 − 6 = 5。两个条件都满足！这一题的关键是把文字条件转成等量关系。', true)
      } else reply('先从 2x = 12 出发，两边同时除以 2。注意 x 表示宽，长还要再加 5。你可以先算出宽，再回到题目检查两个条件。')
    } else reply('本题长 11 cm、宽 6 cm。你可以用“周长的一半为 17，长比宽多 5”再次验算。想重走步骤就点“开始新题”，也可以继续问为什么要这样列方程。')
  }

  function example() {
    if (!available.value || busy.value) return
    reset(); begin(tutorExample.question)
  }

  function samplePhoto() {
    if (!available.value || busy.value) return
    reset()
    const svg = '<svg xmlns="http://www.w3.org/2000/svg" width="580" height="320"><rect width="580" height="320" fill="#fffdf8"/><g fill="#263a2e" font-family="sans-serif" font-size="20"><text x="30" y="45">数学 · 一元一次方程</text><text x="30" y="88">长方形周长为 34 cm，长比宽多 5 cm。</text><text x="30" y="122">求长方形的长和宽。</text><text x="260" y="172">长 = x + 5</text><text x="432" y="232">宽 = x</text></g><rect x="150" y="190" width="260" height="95" fill="none" stroke="#37634f" stroke-width="2"/></svg>'
    preview.value = { url: 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg), name: '示例题 · 拍照演示' }
    begin('请帮我看看照片里这道长方形题，先给我一点思路。')
  }

  function selectImage(file: File | undefined) {
    if (!available.value || busy.value || !file) return
    if (!/^image\//.test(file.type) || file.size > 15 * 1024 * 1024) {
      error.value = '请选择 15 MB 以内的图片文件。'
      return
    }
    reset()
    try {
      objectUrl = URL.createObjectURL(file)
      preview.value = { url: objectUrl, name: file.name }
      begin(`已选择图片：${file.name}。请用固定示例题演示识别与辅导。`)
    } catch { error.value = '图片暂时无法预览，请重新选择，或使用示例题。' }
  }

  function previewFailed(url: string) {
    if (preview.value?.url !== url) return
    releasePreview()
    error.value = '图片暂时无法预览；辅导仍使用固定示例题，也可以开始新题后重新选择图片。'
  }

  watch(sessionKey, reset, { flush: 'sync' })
  onScopeDispose(() => { reset(); disposed.value = true })

  return { phase, questionReady, step, completed, busy, draft, messages, preview, error, announcement,
    available, canSend, suggestion, status, reset, send, hint, solution, example, samplePhoto, selectImage, previewFailed }
}
