import type { StudentLinkTarget } from '@shared/utils/studentLink'

/** One captured screen of a walkthrough. `spot` is the button to press, in percent of the screen: left, top, width, height. */
export interface GuideFrame {
  image: string
  title: string
  text: string
  spot: [number, number, number, number]
  /** The numbered step of the article this screen belongs to, starting at 1. */
  step: number
}

export interface Guide {
  href: string
  topic: string
  tone: 'brand' | 'blue'
  title: string
  summary: string
  intro: string
  /** Where the feature is in the student portal. */
  place: string[]
  action: string
  go: StudentLinkTarget
  gif: string
  frames: GuideFrame[]
}

const shot = (name: string) => `/guides/${name}.webp`

export const WORKSHEET_GUIDE: Guide = {
  href: '/guides/worksheet-upload.html',
  topic: '错题',
  tone: 'brand',
  title: '上传错题并收录到错题本',
  summary: '按页上传照片，核对识别出的题目，再收进错题本。',
  intro: '把同一份材料的照片一起上传。保存后就可以离开，原图会留在上传记录里。',
  place: ['收录', '错题本', '上传错题'],
  action: '去上传错题',
  go: 'worksheet-upload',
  gif: '/guides/worksheet-demo.gif',
  frames: [
    { image: shot('worksheet-1'), step: 1, spot: [2.56, 28.09, 92.31, 16.39], title: '点「上传错题」', text: '选好同一份材料的照片，一次最多 30 张。' },
    { image: shot('worksheet-2'), step: 2, spot: [26.15, 82.06, 64.36, 7.94], title: '检查顺序，提交', text: '用箭头调整页序，点图片可以放大检查。' },
    { image: shot('worksheet-3'), step: 3, spot: [3.85, 54.92, 89.74, 12.94], title: '打开「待审核」的记录', text: '识别完成后，上传记录会标出「待审核」。' },
    { image: shot('worksheet-4'), step: 3, spot: [55.9, 79.11, 31.79, 8.24], title: '核对题目，点「确认」', text: '不需要收录的题可以点「移除」，原图会保留。' },
    { image: shot('worksheet-5'), step: 3, spot: [13.59, 79.05, 24.1, 8.24], title: '点「确定收录」', text: '这道题就进了错题本，随时可以回来复习。' },
  ],
}

export const SCREENING_GUIDE: Guide = {
  href: '/guides/book-screening.html',
  topic: '背单词',
  tone: 'blue',
  title: '用单词筛查整理生词本',
  summary: '快速过一本词书，只把不熟的词加入生词本。',
  intro: '从一本词书里挑出还不熟的词，核对后再加入自己的生词本。',
  place: ['日常', '背单词', '学习计划', '生词本'],
  action: '去单词筛查',
  go: 'book-screening',
  gif: '/guides/screening-demo.gif',
  frames: [
    { image: shot('screening-1'), step: 1, spot: [11.79, 53.39, 73.85, 8.24], title: '点「选择词书，开始筛查」', text: '「单词筛查」卡片就在生词本里。' },
    { image: shot('screening-2'), step: 1, spot: [50.77, 65.54, 34.87, 8.24], title: '选一本书，点「开始筛查」', text: '每次筛查一本，进度会自动保存。' },
    { image: shot('screening-3'), step: 2, spot: [2.56, 89.12, 94.87, 9.71], title: '判断词义', text: '记得就选中文释义。这个例子点「想不起来」。' },
    { image: shot('screening-4'), step: 3, spot: [11.79, 58.28, 73.85, 9.41], title: '退出答题，查看待加入的词', text: '随时可以退出，下次点「继续筛查」接着答。' },
    { image: shot('screening-5'), step: 3, spot: [11.79, 58.87, 73.85, 8.24], title: '核对后，点「加入所选」', text: '勾选的词这时才会进入生词本。' },
  ],
}

export const GUIDES = [WORKSHEET_GUIDE, SCREENING_GUIDE]
export const stepCount = (guide: Guide) => new Set(guide.frames.map(frame => frame.step)).size
