// Detail dialogs open wide on desktop. BaseDrawer teleports to <body>, so a scoped
// :deep() rule in the component that uses it never reaches the drawer container.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const root = path.resolve(__dirname, '../..')
const details = [
  ['src/ruoyu.common/frontend/shared/components/data/RecordDetail.vue', 'detail-drawer'],
  ['src/ruoyu.common/frontend/shared/components/data/ReviewDetail.vue', 'review-detail-drawer'],
  ['src/ruoyu.common/frontend/shared/components/data/UploadRecordDetail.vue', 'detail-drawer'],
  ['src/user_portal/frontend/src/components/RecordDetail.vue', 'detail-drawer'],
]

for (const [file, drawerClass] of details) {
  const source = fs.readFileSync(path.join(root, file), 'utf8')
  const styles = [...source.matchAll(/<style( scoped)?>([\s\S]*?)<\/style>/g)]

  test(`${path.basename(file)} styles its drawer from an unscoped block`, () => {
    for (const [, scoped, css] of styles) {
      if (scoped) assert.doesNotMatch(css, /:deep\(\.drawer/, 'scoped :deep() cannot reach the teleported drawer')
    }
    const global = styles.filter(([, scoped]) => !scoped).map(([, , css]) => css).join('\n')
    assert.match(global, new RegExp(`\\.drawer-overlay > \\.drawer-container\\.${drawerClass} \\{`))
  })

  test(`${path.basename(file)} widens to two columns from 1024px`, () => {
    const global = styles.filter(([, scoped]) => !scoped).map(([, , css]) => css).join('\n')
    const desktop = global.slice(global.indexOf('@media (min-width: 1024px)'))
    assert.match(desktop, /width: min\(1100px, calc\(100vw - 48px\)\);\s*max-width: none;/)
  })
}
