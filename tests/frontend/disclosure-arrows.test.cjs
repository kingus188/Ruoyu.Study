const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path')

const root = path.resolve(__dirname, '../..')
// Re-practice components keep no style block of their own: PracticeDialog loads practice.css unscoped
// for everything rendered in its `.rp` surface, so their rules live there.
const sharedSheets = [['src/ruoyu.common/frontend/shared/components/practice/', 'src/ruoyu.common/frontend/shared/components/practice/practice.css']]
const style = file => {
  file = file.split(path.sep).join('/')
  const source = fs.readFileSync(path.join(root, file), 'utf8')
  const own = source.includes('<style') ? source.slice(source.indexOf('<style')) : ''
  const sheet = sharedSheets.find(([dir]) => file.startsWith(dir))?.[1]
  return own + (sheet ? '\n' + fs.readFileSync(path.join(root, sheet), 'utf8') : '')
}
const sources = ['src/user_portal/frontend/src', 'src/teacher_portal/frontend/src', 'src/ruoyu.common/frontend/shared']
const vueFiles = dir => fs.readdirSync(dir, { withFileTypes: true }).flatMap(entry => {
  const full = path.join(dir, entry.name)
  return entry.isDirectory() ? vueFiles(full) : entry.name.endsWith('.vue') ? [full] : []
})

const sharedCss = fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/styles/ink-paper.css'), 'utf8').replace(/\r\n/g, '\n')

test('every portal disclosure hides the browser triangle', () => {
  assert.match(sharedCss, /^\.ip-disclosure::-webkit-details-marker \{ display: none; \}/m)
  assert.match(sharedCss, /^\.ip-disclosure:not\(#ip-disclosure\) \{[^}]*list-style: none;/m)
  const files = sources.flatMap(dir => vueFiles(path.join(root, dir)))
    .filter(file => fs.readFileSync(file, 'utf8').includes('<summary'))
  assert.ok(files.length >= 8)
  for (const file of files) {
    // A summary with the shared class takes both rules from ink-paper.css.
    const own = (fs.readFileSync(file, 'utf8').match(/<summary[^>]*>/g) ?? []).filter(tag => !tag.includes('ip-disclosure'))
    if (!own.length) continue
    const css = style(path.relative(root, file))
    assert.match(css, /summary::-webkit-details-marker[^{]*\{ ?display: ?none/, `${path.relative(root, file)} hides the WebKit marker`)
    assert.match(css, /summary[^{]*\{[^}]*list-style: ?none/, `${path.relative(root, file)} hides the list marker`)
  }
})

test('mistake review disclosures turn the same chevron as 查看题干', () => {
  const file = 'src/ruoyu.common/frontend/shared/components/data/EmendaWorkspace.vue'
  const source = fs.readFileSync(path.join(root, file), 'utf8')
  for (const tag of source.match(/<summary[^>]*>/g)) assert.match(tag, /class="ip-disclosure"/)
  assert.equal(source.match(/<span class="ip-chevron" aria-hidden="true">/g).length, 2, '查看题干 and 已确认')
  assert.match(sharedCss, /^\.ip-disclosure:not\(#ip-disclosure\)::after,\n\.ip-chevron \{[^}]*mask: var\(--ip-chevron-down\)/m)
  assert.match(sharedCss, /^details\[open\] > \.ip-disclosure:not\(#ip-disclosure\)::after,\n\[aria-expanded="true"\] > \.ip-chevron \{ transform: rotate\(180deg\); \}/m)
  assert.match(sharedCss, /^\.ip-disclosure:not\(#ip-disclosure\) \{[^}]*width: fit-content;/m, 'only the words and chevron take the click')
})

test('the vocabulary notebook list opens with the arrow its saved words use', () => {
  const css = style('src/ruoyu.common/frontend/shared/components/data/VocabularyNotebook.vue')
  assert.match(css, /^\.notebook-list > summary \{ display: flex;[^}]*list-style: none; \}/m)
  assert.match(css, /^\.notebook-list > summary::-webkit-details-marker \{ display: none; \}/m)
  assert.match(css, /^\.notebook-list > summary::after \{[^}]*margin: 0 3px 3px auto;[^}]*transform: rotate\(45deg\); \}/m)
  assert.match(css, /^\.notebook-list\[open\] > summary::after \{ transform: rotate\(225deg\);/m)
})
