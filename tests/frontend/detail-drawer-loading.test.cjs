// Detail drawers in both portals hold their loaded shape while the record loads: a content-shaped
// skeleton instead of a bare spinner or "加载中..." line, so the sheet opens at its working size.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const root = path.resolve(__dirname, '../..')
const read = file => fs.readFileSync(path.join(root, file), 'utf8')
const drawers = [
  ['src/ruoyu.common/frontend/shared/components/data/RecordDetail.vue', true],
  ['src/ruoyu.common/frontend/shared/components/data/UploadRecordDetail.vue', true],
  ['src/user_portal/frontend/src/components/RecordDetail.vue', true],
  ['src/user_portal/frontend/src/components/HomeworkDetail.vue', false],
  ['src/teacher_portal/frontend/src/components/TaskProgressModal.vue', false],
  ['src/teacher_portal/frontend/src/components/NormalHomeworkReviewModal.vue', false],
]

for (const [file, media] of drawers) {
  test(`${file.split('/src/').pop()} loads with the detail skeleton`, () => {
    const template = read(file).split('<script')[0]
    const skeleton = template.match(/<SkeletonCard v-if="loading" variant="detail"([^>]*)\/>/)
    assert(skeleton, 'the loading branch renders the detail skeleton')
    assert.equal(/\bmedia\b/.test(skeleton[1]), media, media ? 'photo-led drawers lead with a photo block' : 'text drawers have no photo block')
    assert.doesNotMatch(template, /加载中\.\.\./, 'no bare loading line remains')
  })
}

test('the detail skeleton announces itself and mirrors the gallery split', () => {
  const source = read('src/ruoyu.common/frontend/shared/components/common/SkeletonCard.vue')
  assert.match(source, /variant === 'detail'" class="skeleton-detail"[^>]*role="status" aria-label="正在加载"/)
  assert.match(source, /\.skeleton-detail--media \{\s*display: grid;\s*grid-template-columns: repeat\(2, minmax\(0, 1fr\)\);/)
  const gallery = read('src/ruoyu.common/frontend/shared/components/data/RecordPhotoGallery.vue')
  assert.match(gallery, /:not\(\.legacy-upload\):has\(\.skeleton-detail--media\)\) \{\s*width: min\(1100px, calc\(100vw - 48px\)\);/,
    'a loading photo drawer opens at the gallery width')
})

test('on phones the photo skeleton keeps each drawer\'s loaded photo frame and order', () => {
  const source = read('src/ruoyu.common/frontend/shared/components/common/SkeletonCard.vue')
  assert.match(source, /\.bone-media \{[^}]*aspect-ratio: 1\.9;[^}]*max-height: 38svh;/, 'mistake photos sit above the recap at 1.9:1')
  assert.match(source, /\.skeleton-detail--media \{ gap: 14px; padding-top: 0; \}/)
  const upload = read('src/ruoyu.common/frontend/shared/components/data/UploadRecordDetail.vue')
  const phone = upload.slice(upload.indexOf('@media (max-width: 767px)'))
  assert.match(phone, /\.legacy-upload \.detail-info \{ order: -1;/)
  assert.match(phone, /\.skeleton-detail--media :deep\(\.bone-media\) \{ order: 1;[^}]*height: calc\(38dvh \+ 32px\);/,
    'the legacy upload drawer loads with its details above the photo, as it renders')
})

test('the student homework drawer centres its close target on the heading, like the Teacher drawers', () => {
  const css = read('src/user_portal/frontend/src/components/HomeworkDetail.vue')
  assert.match(css, /\.homework-detail-drawer > \.drawer-header \{\s*display: flex;\s*align-items: center;/)
  assert.match(read('src/teacher_portal/frontend/src/styles/task-dialog.css'), /\.teacher-task-drawer\.drawer-container > \.drawer-header \{[^}]*align-items: center;/)
})
