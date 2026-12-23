<template>
  <section class="rp-paper" :class="{ 'is-compact': !prominent }" aria-label="试卷文件">
    <div v-if="prominent" class="rp-cover" :class="{ 'is-stacked': task.pageCount > 1 }" aria-hidden="true">
      <img v-if="cover" :src="cover" alt="" />
      <div v-else class="rp-cover-blank"><b>{{ task.title }}</b><i v-for="n in 5" :key="n"></i></div>
      <span>PDF</span>
    </div>
    <div v-if="prominent" class="rp-paper-text">
      <strong>正式试卷</strong>
      <p class="rp-muted">每页页眉带专属二维码，拍照交卷时自动识别页码。</p>
    </div>
    <div class="rp-paper-foot">
      <div class="rp-row rp-paper-actions">
        <button v-if="active" :class="prominent ? 'rp-primary' : 'rp-soft'" :disabled="!!working" @click="forward">
          <i v-if="working === 'forward'" class="global-spinner" aria-hidden="true"></i
          ><PracticeIcon v-else name="wechat" />转发到微信
        </button>
        <button v-if="active && desktop" :disabled="!!working" @click="print">
          <i v-if="working === 'print'" class="global-spinner" aria-hidden="true"></i
          ><PracticeIcon v-else name="print" />打印
        </button>
        <button :disabled="!!working" @click="download">
          <i v-if="working === 'download'" class="global-spinner" aria-hidden="true"></i
          ><PracticeIcon v-else name="download" />下载 PDF
        </button>
      </div>
      <p v-if="error" class="rp-paper-note rp-warning" role="alert">{{ error }}</p>
      <p v-else class="rp-paper-note" :class="{ 'is-good': good }" role="status">
        <PracticeIcon v-if="good" name="check" />{{ working ? '正在准备试卷文件…' : note }}
      </p>
    </div>

    <PracticeDialog v-if="guide" title="转发到微信" sheet @close="guide = ''">
      <div v-if="guide !== 'wechat'" class="rp-file">
        <span class="rp-file-icon" aria-hidden="true">PDF</span>
        <div class="rp-grow">
          <strong>{{ fileName }}</strong>
          <p class="rp-saved">
            <PracticeIcon name="check" />已下载{{ size ? ' · ' + size : '' }}<button class="rp-flat" @click="save">重新下载</button>
          </p>
        </div>
      </div>
      <ol class="rp-steps">
        <li v-for="(step, i) in steps" :key="step.title">
          <i aria-hidden="true">{{ i + 1 }}</i>
          <div>
            <strong>{{ step.title }}</strong>
            <p class="rp-muted">{{ step.text }}</p>
          </div>
        </li>
      </ol>
      <div v-if="guide !== 'wechat'" class="rp-message">
        <div class="rp-row">
          <strong class="rp-grow">附一句说明 <span class="rp-muted">可选</span></strong>
          <button class="rp-flat" @click="copy(words)">
            <PracticeIcon :name="copied ? 'check' : 'copy'" />{{ copied ? '已复制' : '复制' }}
          </button>
        </div>
        <p>{{ words }}</p>
      </div>
      <p v-if="hint" class="rp-paper-note rp-warning" role="alert">{{ hint }}</p>
      <template #footer>
        <button v-if="guide === 'wechat'" class="rp-primary rp-grow" @click="copy(address())">
          <PracticeIcon :name="copied ? 'check' : 'copy'" />{{ copied ? '网址已复制' : '复制网址' }}
        </button>
        <button v-else class="rp-primary rp-grow" @click="launch"><PracticeIcon name="wechat" />打开微信</button>
      </template>
    </PracticeDialog>
  </section>
</template>
<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef } from 'vue'
import { canShareFile, copyText, currentShareContext, openWeChat, shareFile } from '@shared/utils/shareActions'
import PracticeDialog from './PracticeDialog.vue'
import PracticeIcon from './PracticeIcon.vue'
import { message, send, type Context, type Summary } from './practice'
/**
 * The official paper file: forward it to WeChat, print it or keep it. `prominent` is the state in which
 * getting the paper out is the next thing to do; otherwise only the actions show.
 */
const props = defineProps<Context & { task: Summary; prominent?: boolean; cover?: string }>()
const context = currentShareContext()
const desktop = context.environment === 'desktop'
/** A canceled paper can still be looked up, but nobody should be handed it. */
const active = computed(() => props.task.state !== 'canceled')
const file = shallowRef<File>()
const working = ref<'' | 'forward' | 'print' | 'download'>('')
const error = ref(''),
  note = ref(''),
  good = ref(false),
  hint = ref(''),
  copied = ref(false)
/** Where the file has to be sent by hand: a computer, a phone without file sharing, or inside WeChat itself. */
const guide = ref<'' | 'desktop' | 'mobile' | 'wechat'>('')
let loading: Promise<File> | undefined,
  link = '',
  copyTimer: number | undefined,
  disposed = false

const fileName = computed(() => (props.task.title.trim() || '错题重练').replace(/[\\/:*?"<>|]/g, '_') + '.pdf')
const size = computed(() => {
  const bytes = file.value?.size || 0
  return !bytes ? '' : bytes < 1048576 ? Math.max(1, Math.round(bytes / 1024)) + ' KB' : (bytes / 1048576).toFixed(1) + ' MB'
})
const steps = computed(() => {
  if (guide.value === 'wechat')
    return [
      { title: '点右上角「···」', text: '微信内置的浏览器不能直接发送文件。' },
      { title: '选择「在浏览器打开」', text: '也可以复制网址，粘贴到手机浏览器。' },
      { title: '打开这份作业，再点「转发到微信」', text: '首次打开可能需要重新登录。' },
    ]
  return [
    { title: '打开微信，进入要发送的聊天', text: '不急着转发，可以先发给「文件传输助手」。' },
    guide.value === 'desktop'
      ? { title: '把 PDF 拖进聊天窗口', text: '文件在浏览器的「下载」文件夹里，拖入后按回车发送。' }
      : { title: '点「＋」，选择「文件」', text: '找到刚下载的 PDF 并发送。' },
  ]
})
/** Plain dates only: the message is read later than it is written, so 今天 or 明天 would mislead. */
const words = computed(() => {
  const due = props.task.deadline ? new Date(props.task.deadline) : undefined
  return (
    '《' + props.task.title + '》共 ' + props.task.total + ' 道题、' + props.task.pageCount + ' 页，请用 A4 纸打印，在纸上作答。' +
    '做完后扫页眉二维码，拍照提交' +
    (due ? '，' + (due.getMonth() + 1) + ' 月 ' + due.getDate() + ' 日截止。' : '。')
  )
})
const address = () => window.location.origin + window.location.pathname

/** The published paper never changes, so one download serves every action. */
function load() {
  loading ??= send(props, 'file', { id: props.task.id })
    .then((response) => response.blob())
    .then((blob) => (file.value = new File([blob], fileName.value, { type: 'application/pdf' })))
    .catch((cause) => {
      loading = undefined
      throw cause
    })
  return loading
}
// A share sheet only opens right after a tap, so a phone gets the file ready before it is asked for.
onMounted(() => {
  if (props.prominent && context.canShare) load().catch(() => {})
})
onBeforeUnmount(() => {
  disposed = true
  clearTimeout(copyTimer)
  // A tab opened for printing may still be reading the file.
  const url = link
  if (url) setTimeout(() => URL.revokeObjectURL(url), 60000)
})
const url = () => (link ||= URL.createObjectURL(file.value!))
function save() {
  const a = document.createElement('a')
  a.href = url()
  a.download = fileName.value
  a.click()
}
function say(text: string, success = false) {
  note.value = text
  good.value = success
}
async function run(kind: 'forward' | 'print' | 'download', fn: () => void | Promise<void>) {
  if (working.value) return
  error.value = ''
  say('')
  try {
    if (!file.value) {
      working.value = kind
      await load()
    }
    if (!disposed) await fn()
  } catch (cause) {
    error.value = message(cause)
  } finally {
    working.value = ''
  }
}
function open(kind: 'desktop' | 'mobile' | 'wechat') {
  hint.value = ''
  copied.value = false
  guide.value = kind
}
function forward() {
  if (context.environment === 'wechat') return open('wechat')
  return run('forward', async () => {
    if (canShareFile(file.value!)) {
      const result = await shareFile(file.value!)
      if (result === 'shared') return say('已发送到所选应用', true)
      if (result === 'cancelled') return
      if (result === 'blocked') return say('文件已准备好，请再点一次「转发到微信」')
    }
    save()
    open(desktop ? 'desktop' : 'mobile')
  })
}
function download() {
  return run('download', () => {
    save()
    say('已开始下载', true)
  })
}
/** The tab opens inside the click, before the file is there, so the browser does not block it. */
function print() {
  const direct = !!file.value
  const tab = window.open(direct ? url() : '', '_blank')
  return run('print', () => {
    if (!tab) {
      save()
      return say('浏览器拦截了新窗口，已改为下载，请打开 PDF 打印')
    }
    if (!direct) tab.location.href = url()
    say('已在新标签页打开，可直接打印', true)
  }).then(() => {
    if (error.value || (disposed && !direct)) tab?.close()
  })
}
function launch() {
  hint.value = ''
  openWeChat(() => (hint.value = '没能打开微信，请手动打开后发送。'))
}
async function copy(text: string) {
  hint.value = ''
  copied.value = await copyText(text)
  if (!copied.value) return (hint.value = '复制失败，请长按文字手动复制。')
  clearTimeout(copyTimer)
  copyTimer = window.setTimeout(() => (copied.value = false), 2200)
}
</script>
