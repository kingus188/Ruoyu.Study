// The student switch in the portal top bar names the current student and a short line under it.
const test = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')

const shell = fs.readFileSync(path.resolve(__dirname, '../../src/ruoyu.common/frontend/shared/components/layout/PortalShell.vue'), 'utf8')
const switchMarkup = shell.slice(shell.indexOf('class="student-switch"'), shell.indexOf('</button>', shell.indexOf('class="student-switch"')))
const subtitleExpression = switchMarkup.match(/<small>\{\{ (.+?) \}\}<\/small>/)[1]
const subtitle = (studentName, studentSub) => new Function('studentName', 'studentSub', `return ${subtitleExpression}`)(studentName, studentSub)

test('the student switch shows the grade, or says the grade is missing, once a student is selected', () => {
  assert.equal(subtitle('陈语', '八年级'), '八年级')
  // A selected student without a grade must not be told to select a student first.
  assert.equal(subtitle('陈语', ''), '年级未设置')
})

test('the student switch asks for a student only while none is selected', () => {
  assert.equal(subtitle('', ''), '选择学生后开始')
})

// On a phone the account entry is the avatar alone in both portals, so the student's name has the room.
test('a phone top bar with a student switch drops the account text in both portals', () => {
  const rule = shell.match(/@media \(max-width: 600px\) \{\s*\.portal-topbar:has\(\.student-switch\) :is\(([^)]+)\) \{ display: none; \}/)
  assert.ok(rule, 'the account text hides beside a student switch')
  assert.deepEqual(rule[1].split(',').map(name => name.trim()).sort(), ['.account-site-label', '.teacher-identity'])
})
