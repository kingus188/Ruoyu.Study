// Run against the built teacher portal with synthetic students and grade-scoped archive responses.
const assert = require('node:assert/strict')
const { test } = require('node:test')
const fs = require('node:fs')
const path = require('node:path')
const { pathToFileURL } = require('node:url')
const { chromium } = require('playwright')
const { createFixture } = require('./emenda-fixture.cjs')

const gradeLabels = ['小一', '小二', '小三', '小四', '小五', '小六', '初一', '初二', '初三', '高一', '高二', '高三']
for (const [device, viewport] of Object.entries({ mobile: { width: 390, height: 844 }, desktop: { width: 1440, height: 900 } })) {
  test(`teacher archive grade selection and subject totals on ${device}`, t => verifyArchive(t, device, viewport))
}

async function verifyArchive(t, device, viewport) {
  const { server } = createFixture()
  await new Promise(resolve => server.listen(0, '127.0.0.1', resolve))
  t.after(() => server.close())
  const browser = await chromium.launch()
  t.after(() => browser.close())
  const page = await browser.newPage({ viewport, isMobile: device === 'mobile', hasTouch: device === 'mobile', reducedMotion: 'reduce', locale: 'zh-CN' })
  page.setDefaultTimeout(8000)
  const paper = await browser.newPage()
  await paper.goto(pathToFileURL(path.join(__dirname, 'fixtures/emenda-worksheet.html')).href)
  const crop = await paper.locator('#question-12').screenshot()
  await paper.close()
  await page.route('**/grade-worksheet.png', route => route.fulfill({ contentType: 'image/png', body: crop }))

  const names = ['一年级', '二年级', '三年级', '四年级', '五年级', '六年级', '初一', '初二', '初三', '高一', '高二', '高三']
  const subjects = [{ value: 2, displayName: '数学' }, { value: 3, displayName: '英语' }]
  const students = [
    { id: 'student-a', name: '林知夏', grade: 8, gradeName: '初二', isDefault: true },
    { id: 'student-b', name: '陈星宇', grade: 9, gradeName: '初三' },
    { id: 'student-c', name: '郑明轩' },
  ]
  await page.route(/\/api\/auth\/(password-login|me|refresh)$/, async route => {
    const data = await (await route.fetch()).json()
    data.students = students
    Object.assign(data.userInfo, { displayName: '周老师', subjects: [2, 3], subjectsName: '数学、英语' })
    await route.fulfill({ json: data })
  })
  await page.route('**/api/enum-options', route => route.fulfill({ json: {
    subjects, grades: names.map((displayName, i) => ({ value: i + 1, displayName })), reviewStatuses: [], uploadStatuses: [],
  } }))
  const rows = [
    [8, 2, '移项时漏改符号，代入原方程后左右两边不相等。'],
    [8, 2, '去括号时，括号内每一项都需要乘以括号外的系数。'],
    [8, 3, '一般过去时需与句中的时间状语一致。'],
    [7, 2, '解一元一次方程时，常数项也要乘以括号外的系数。'],
  ].map(([grade, subject, description], i) => ({
    id: 'mistake-' + i, studentId: students[0].id, grade, gradeName: names[grade - 1],
    subject, subjectName: subjects.find(s => s.value === subject).displayName, description,
    imageCount: 1, thumbnailUrl: '/grade-worksheet.png', createdAt: new Date(Date.UTC(2026, grade === 8 ? 10 : 4, 20 - i)).toISOString(),
  }))
  for (let i = 0; i < 21; i++) {
    rows.push({ ...rows[0], id: 'primary-' + i, grade: 6, gradeName: '六年级', description: '分数四则运算练习 ' + (i + 1) })
  }
  const reads = []
  await page.route('**/api/mistake/list?*', async route => {
    const params = new URL(route.request().url()).searchParams
    reads.push(params)
    const grade = Number(params.get('grade'))
    const results = rows.filter(row => row.studentId === params.get('studentId') && row.subject === Number(params.get('subject')) && (!grade || row.grade === grade))
    const size = Number(params.get('pageSize')), offset = (Number(params.get('page')) - 1) * size
    await route.fulfill({ json: { success: true, data: results.slice(offset, offset + size), total: results.length, totalPages: Math.ceil(results.length / size) } })
  })
  await page.goto('http://127.0.0.1:' + server.address().port + '/teacher/')
  await page.locator('.login-landing-btn').click()
  await page.getByLabel('账号', { exact: true }).fill('fixture')
  await page.getByLabel('密码', { exact: true }).fill('fixture')
  await page.locator('button[type=submit]').click()
  const gradeSelect = page.getByRole('button', { name: /^年级 / })
  const menu = page.getByRole('listbox', { name: '年级' })
  async function chooseGrade(grade) {
    await gradeSelect.click()
    await menu.getByRole('option', { name: gradeLabels[grade - 1], exact: true }).click()
  }
  async function visibleGrades() {
    return menu.evaluate(el => [...el.children]
      .filter(option => option.offsetTop >= el.scrollTop && option.offsetTop < el.scrollTop + el.clientHeight)
      .map(option => option.textContent.trim()))
  }
  const counts = page.locator('.subject-tag-count')
  async function verify(student, grade, totals) {
    await page.waitForFunction(expected => [...document.querySelectorAll('.subject-tag-count')].map(el => el.textContent.trim()).join(',') === expected, totals.join(','))
    assert.equal((await gradeSelect.innerText()).trim(), gradeLabels[grade - 1])
    assert.ok(reads.length >= 3)
    for (const query of reads) {
      assert.equal(query.get('studentId'), student)
      assert.equal(query.get('grade'), String(grade))
      assert.equal(query.get('page'), '1')
    }
    assert.deepEqual(await counts.allTextContents(), totals.map(String))
    reads.length = 0
  }
  async function capture(name) {
    const folder = process.env.MISTAKE_GRADE_SCREENSHOTS
    if (!folder) return
    fs.mkdirSync(folder, { recursive: true })
    await page.waitForLoadState('networkidle')
    await page.waitForFunction(() => !document.querySelector('.content-fade-enter-active, .list-enter-active'))
    await page.evaluate(async () => { await document.fonts.ready; await Promise.all([...document.images].map(img => img.decode().catch(() => {}))) })
    await page.screenshot({ path: path.join(folder, device + '-' + name + '.png'), animations: 'disabled' })
  }
  async function chooseStudent(name) {
    await page.locator('.student-switch').click()
    const picker = page.getByRole('dialog', { name: '切换学生' })
    await picker.getByRole('button', { name: new RegExp(name) }).click()
    await picker.getByRole('button', { name: '确认选择' }).click()
  }
  await verify('student-a', 8, [2, 1])
  const initialWidth = (await gradeSelect.boundingBox()).width
  await page.getByText(rows[0].description).waitFor()
  await capture('default-grade')
  await gradeSelect.click()
  assert.deepEqual(await visibleGrades(), ['初二', '初一', '小六'])
  assert.deepEqual((await menu.getByRole('option').allTextContents()).map(label => label.trim()), [...gradeLabels].reverse())
  assert.equal(await menu.getByRole('option', { selected: true }).innerText(), '初二')
  const overlayThumb = page.locator('.scroll-track span')
  const usesOverlay = await menu.evaluate(el => el.clientWidth === el.offsetWidth)
  if (usesOverlay) {
    assert(await overlayThumb.isVisible())
    assert(await overlayThumb.evaluate(el => el.offsetTop > 0 && el.offsetHeight < el.parentElement.clientHeight))
  }
  await capture('grade-menu')
  await page.keyboard.press('Home')
  assert.deepEqual(await visibleGrades(), ['高三', '高二', '高一'])
  if (usesOverlay) await page.waitForFunction(() => document.querySelector('.scroll-track span')?.offsetTop === 0)
  await page.keyboard.press('Escape')
  assert.equal(await gradeSelect.getAttribute('aria-expanded'), 'false')
  assert.equal(await gradeSelect.innerText(), '初二')
  await chooseGrade(7)
  await verify('student-a', 7, [1, 0])
  await page.getByText(rows[3].description).waitFor()
  await capture('previous-grade')
  await chooseGrade(6)
  await verify('student-a', 6, [21, 0])
  assert.equal((await gradeSelect.boundingBox()).width, initialWidth)
  await page.getByRole('navigation', { name: '错题分页' }).getByRole('button', { name: '第 2 页', exact: true }).click()
  await page.getByText('分数四则运算练习 21', { exact: true }).waitFor()
  await page.waitForLoadState('networkidle')
  reads.length = 0
  await chooseGrade(7)
  await verify('student-a', 7, [1, 0])
  await chooseStudent(students[1].name)
  await verify('student-b', 9, [0, 0])
  await chooseStudent(students[2].name)
  await page.getByText('请选择年级', { exact: true }).waitFor()
  await page.waitForLoadState('networkidle')
  assert.deepEqual(reads, [])
  await chooseGrade(1)
  await verify('student-c', 1, [0, 0])
  await gradeSelect.click()
  assert.deepEqual(await visibleGrades(), ['小三', '小二', '小一'])
  await page.getByRole('heading', { name: '数学' }).click()
  assert.equal(await gradeSelect.getAttribute('aria-expanded'), 'false')
}
