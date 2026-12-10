// Serve the actual User Portal build with synthetic daily learning contracts, without upstream access.
const http = require('node:http')
const fs = require('node:fs')
const path = require('node:path')
const directory = path.resolve(__dirname, '../../src/user_portal/frontend/dist')
const token = `eyJhbGciOiJub25lIn0.${Buffer.from(JSON.stringify({ sub: 'fixture-account', exp: 4102444800 })).toString('base64url')}.fixture`
const a = '11111111-1111-1111-1111-111111111111', b = '22222222-2222-2222-2222-222222222222'
const students = [{ id: a, name: '验收学生甲', isDefault: true }, { id: b, name: '验收学生乙', isDefault: false }]
const books = [{ id: 'book-a', bookName: '验收词书甲', category: '基础', educationLevel: '小学', grade: 'Grade IV' }, { id: 'book-b', bookName: '验收词书乙', category: '进阶', educationLevel: '初中', grade: '七年级' }]
const units = [{ id: 'unit-a', number: 1, title: '问候', wordCount: 20, meaningCount: 24 }, { id: 'unit-b', number: 2, title: '学校', wordCount: 30, meaningCount: 35 }]
const teacher = { id: '44444444-4444-4444-4444-444444444444', studentId: b, bookId: 'book-b', unitIds: null, dailyNewWords: 20, controller: 'Teacher', status: 'Active', startDate: '2026-10-11', totalWords: 50, version: 1 }
let audioScenario = 'ready', audioDelay = 0, audioStub = false, directionOverride = null, answerDelay = 0;
const fillExamples = {
  single: { word: 'conversation', blanks: [2, 4, 6, 8, 10] },
  phrase: { word: 'look forward to', blanks: [1, 2, 6, 8, 10, 14] },
  five: { word: 'as a matter of fact', blanks: [1, 6, 8, 13, 16, 18] },
  apostrophe: { word: "don't give up", blanks: [1, 7, 9, 12] },
  hyphen: { word: 'part-time job', blanks: [1, 6, 11] },
  long: { word: 'environmentally friendly', blanks: [1, 3, 5, 8, 13, 17, 19, 22] },
  unicode: { word: "a𐐨-b\u00a0c'd", blanks: [1, 5] }
}
let fillExample = 'single'
function issuedQuestion(id, kind, direction) {
  if (direction === 'FormFill') {
    const pattern = ['w', null, null, null]
    scores.get(id).fill = { word: 'went', pattern }
    return { id, kind, direction, prompt: '去了', anchorWord: 'go', relationType: 'past_tense', pattern, expiresAt: '2030-01-01T12:00:00Z' }
  }
  if (direction === 'FormChoice' || direction === 'RelationChoice') {
    const form = direction === 'FormChoice'
    const choices = form ? ['went', 'gone', 'going', 'goes'] : ['past_tense', 'past_participle', 'ing_form', 'third_person_singular']
    return { id, kind, direction, prompt: form ? 'go' : 'went',
      ...(form ? { relationType: 'past_tense' } : { anchorWord: 'go' }),
      options: choices.map((text, index) => ({ optionId: ['a', 'b', 'c', 'd'][index], text })), expiresAt: '2030-01-01T12:00:00Z' }
  }
  if (direction === 'PartOfSpeechChoice') {
    return { id, kind, direction, prompt: '快乐地', anchorWord: 'happiness', partOfSpeech: 'adverb',
      options: ['happily', 'happy', 'cheerful', 'sadly'].map((text, index) => ({ optionId: ['a', 'b', 'c', 'd'][index], text })),
      expiresAt: '2030-01-01T12:00:00Z' }
  }
  if (direction === 'FillLetters') {
    const example = fillExamples[fillExample], pattern = Array.from(example.word).map((char, position) => example.blanks.includes(position) ? null : char)
    scores.get(id).fill = { word: example.word, pattern }
    return { id, kind, direction, prompt: fillExample === 'single' ? '交谈；会话' : '验收短语', pattern, expiresAt: '2030-01-01T12:00:00Z' }
  }
  return { id, kind, direction, prompt: direction === 'ChineseToEnglish' ? '你好' : kind === 'Review' ? 'greet' : kind === 'Extra' ? 'extra' : 'hello', options: direction === 'ChineseToEnglish' ? [{optionId:'a',text:'hello'},{optionId:'b',text:'bye'},{optionId:'c',text:'school'},{optionId:'d',text:'teacher'}] : [{optionId:'a',text:kind==='Review'?'问候':'你好'},{optionId:'b',text:'再见'},{optionId:'c',text:'学校'},{optionId:'d',text:'老师'}], expiresAt: '2030-01-01T12:00:00Z' }
}
let extraReviewBatch = null
let dailyTarget = 1, reviewsAllDue = 3, unlocatable = false, activeRace = false;
// teacherAdjustedAt: undefined omits the field (older Student), otherwise sent on today and the active plan.
let teacherAdjustedAt;
let noPlan = false, expired = false, learned = 0, reviewed = 0, issued = 0, answerCount = 0, failToday = false, reviewRepeat = false; const scores = new Map()
let states = { [a]: { active: null, latestFinished: null }, [b]: { active: { ...teacher }, latestFinished: null } }, conflict = false, fail = false
const requests = []
const tone = fs.readFileSync(path.join(__dirname, 'fixtures/textbook-audio/tone.mp3'))
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  let raw = ''; if (req.method !== 'GET') for await (const chunk of req) raw += chunk
  const body = raw ? JSON.parse(raw) : {}
  const json = (data, status = 200) => { res.statusCode = status; res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  const ok = data => json({ success: true, data })
  if (url.pathname === '/__control') {
    if (body.reset) extraReviewBatch = null
    dailyTarget = body.reset ? 1 : body.dailyTarget ?? dailyTarget
    learned = body.learned ?? learned
    reviewed = body.reviewed ?? reviewed
    if (Object.hasOwn(fillExamples, body.fillExample)) fillExample = body.fillExample; answerDelay = body.answerDelay ?? answerDelay; audioScenario = body.audioScenario ?? audioScenario; audioDelay = body.audioDelay ?? audioDelay; audioStub = body.audioStub ?? audioStub; directionOverride = body.direction ?? directionOverride; if ('teacherAdjustedAt' in body) teacherAdjustedAt = body.teacherAdjustedAt; if (typeof body.teacherAdjustedDaysAgo === 'number') teacherAdjustedAt = new Date(Date.now() - body.teacherAdjustedDaysAgo * 86400000).toISOString(); reviewsAllDue = body.reviewsAllDue ?? reviewsAllDue; unlocatable = body.unlocatable ?? unlocatable; activeRace = body.activeRace ?? activeRace; if(body.history) states[a] = {active:null, latestFinished:{...teacher,studentId:a,status:body.history}}; reviewRepeat = body.reviewRepeat ?? reviewRepeat; noPlan = body.noPlan ?? noPlan; expired = body.expired ?? expired; failToday = body.failToday ?? failToday; if (body.reset) { fillExample = 'single'; answerDelay = 0; audioScenario = 'ready'; audioDelay = 0; audioStub = false; directionOverride = null; teacherAdjustedAt = undefined; learned = 0; reviewed = 0; issued = 0; answerCount = 0; scores.clear(); reviewsAllDue = 3; unlocatable = false; activeRace = false; noPlan = false; expired = false; failToday = false; reviewRepeat = false; states = { [a]: { active: null, latestFinished: null }, [b]: { active: { ...teacher }, latestFinished: null } }; requests.length = 0; conflict = false; fail = false } conflict = body.conflict ?? conflict; fail = body.fail ?? fail; ok({ conflict, fail, teacherAdjustedAt: teacherAdjustedAt ?? null }); return }
  if (url.pathname === '/__evidence') { ok({ states, requests, learned, reviewed, answerCount, reviewsAllDue }); return }
  if (url.pathname.startsWith('/api/')) {
    requests.push({ path: url.pathname, ...(url.pathname.endsWith('/audio') ? { locale: url.searchParams.get('locale') } : {}), method: req.method, fields: Object.keys(body), ...(url.pathname.endsWith('/questions/next') ? { mode: body.mode } : {}) })
    if (url.pathname.endsWith('-login') || url.pathname === '/api/auth/me') {
      json({ success: true, accessToken: token, refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true, studentLookupConfirmed: true, isTeacher: false }); return
    }
    if (url.pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
    if (url.pathname === '/api/learning/clock') { ok({ today: '2026-10-11' }); return }
    if (url.pathname === '/api/student/open-subjects') { ok([{ subject: 3, subjectName: '英语' }]); return }
    if (url.pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 3, label: '英语' }], grades: [] }); return }
    if (url.pathname.startsWith('/api/vocabulary/')) {
      if (fail) { json({ success: false, errorCode: 'VOCAB_UNAVAILABLE' }, 503); return }
      if (url.pathname.endsWith('/catalog/books')) { ok(books.length ? { books } : { books: [] }); return }
      if (url.pathname.endsWith('/units')) { ok({ units }); return }
      const daily = () => {
        const dayCompleted = learned >= dailyTarget && reviewed >= dailyTarget
        return { planId: '33333333-3333-3333-3333-333333333333', localDate: '2026-10-11',
          newWords: { target: dailyTarget, learned },
          learning: { required: dailyTarget, completed: Math.min(learned, dailyTarget), fillReviewRequired: 0, fillReviewCompleted: 0 },
          review: { inScopeRequired: dailyTarget, inScopeCompleted: reviewed, allDue: Math.max(0, dailyTarget + 4 - reviewed) },
          extraReviewBatchSize: dailyTarget * 2, extraReviewBatch,
          dayCompleted, completedAt: dayCompleted ? '2026-10-11T12:00:00Z' : null, canLearnExtra: dayCompleted, teacherAdjustedAt }
      }
      if (url.pathname.endsWith('/audio')) {
        res.setHeader('Cache-Control', 'no-store')
        if (audioDelay) await new Promise(resolve => setTimeout(resolve, audioDelay))
        const row = scores.get(url.pathname.split('/').at(-2))
        if (!row) { json({success:false,errorCode:'VOCAB_QUESTION_NOT_FOUND'},404);return }
        if (!['EnglishToChinese', 'RelationChoice'].includes(row.direction) && !row.result || audioScenario === 'locked') { json({success:false,errorCode:'VOCAB_AUDIO_LOCKED'},409);return }
        if (audioScenario === 'failure') { json({success:false,errorCode:'VOCAB_AUDIO_UNAVAILABLE'},503);return }
        const status = audioScenario === 'missing' ? 'missing' : audioScenario === 'stale' ? 'stale' : 'ready'
        ok({locale:url.searchParams.get('locale'),status,url:status==='missing'?null:`http://${req.headers.host}/__audio/${audioScenario}`,expiresAt:status==='missing'?null:'2030-01-01T12:00:00Z'});return
      }
      if (url.pathname.endsWith('/today')) { if(noPlan){json({success:false,errorCode:'VOCAB_PLAN_NOT_FOUND'},404);return} if(failToday){json({success:false,errorCode:'VOCAB_UNAVAILABLE'},503);return}ok(daily());return }
      if (url.pathname.endsWith('/reviews')) {
        if(activeRace || !noPlan){noPlan=false;json({success:false,errorCode:'VOCAB_PLAN_ACTIVE_EXISTS'},409);return}
        if(failToday){json({success:false,errorCode:'VOCAB_UNAVAILABLE'},503);return}
        ok({studentId:url.pathname.split('/')[4],localDate:url.searchParams.get('localDate'),allDue:reviewsAllDue});return
      }
      if (url.pathname.endsWith('/reviews/next')) {
        if(activeRace || !noPlan){noPlan=false;json({success:false,errorCode:'VOCAB_PLAN_ACTIVE_EXISTS'},409);return}
        if(!reviewsAllDue||unlocatable){ok({status:'done',reason:unlocatable?'no-reviewable-due-cards':'no-due-reviews'});return}
        const id=`free-${++issued}`,direction=directionOverride ?? (issued%2?'EnglishToChinese':'ChineseToEnglish')
        scores.set(id,{kind:'Review',free:true,direction});ok({status:'question',question:issuedQuestion(id,'Review',direction)});return
      }
      if (url.pathname.endsWith('/questions/next')) {
        if(noPlan){json({success:false,errorCode:'VOCAB_PLAN_NOT_FOUND'},404);return}
        if(body.mode === 'extra-review') {
          if (learned < dailyTarget || reviewed < dailyTarget) { json({ success: false }, 409); return }
          if (!extraReviewBatch || extraReviewBatch.completedAt && extraReviewBatch.id !== body.extraBatchId) {
            extraReviewBatch = { id: body.extraBatchId, target: dailyTarget * 2, required: dailyTarget * 2, completed: 0, completedAt: null }
          }
          if (extraReviewBatch.completedAt) { ok({status: 'done', reason: 'extra-batch-completed', extraBatch: extraReviewBatch}); return }
          const id = 'batch-' + extraReviewBatch.id + '-' + extraReviewBatch.completed
          scores.set(id, { kind: 'Review', batch: extraReviewBatch, direction: 'EnglishToChinese' })
          ok({ status: 'question', question: issuedQuestion(id, 'Review', 'EnglishToChinese'), extraBatch: extraReviewBatch })
          return
        }
        if(body.mode==='new'&&learned>=dailyTarget){ok({status:'done',reason:'new-words-completed'});return}
        if(body.mode==='review'&&reviewed>=dailyTarget&&!reviewRepeat){ok({status:'done',reason:'no-due-reviews'});return}
        const id=`question-${++issued}`,direction=directionOverride ?? 'EnglishToChinese',kind=body.mode==='review'?'Review':body.mode==='extra'?'Extra':'New'
        scores.set(id,{kind,direction});ok({status:'question',question:issuedQuestion(id,kind,direction)});return
      }
      if(url.pathname.endsWith('/answer')) {
        const id=url.pathname.split('/').at(-2),row=scores.get(id)
        if(expired){json({success:false,errorCode:'VOCAB_QUESTION_EXPIRED'},410);return}
        if(!row){json({success:false,errorCode:'VOCAB_QUESTION_NOT_FOUND'},404);return}
        if(answerDelay) await new Promise(resolve => setTimeout(resolve, answerDelay))
        const correct = row.fill ? Array.isArray(body.letters) && body.letters.join('').toLowerCase() === row.fill.pattern.map((char, position) => char === null ? Array.from(row.fill.word)[position] : '').join('').toLowerCase() : body.optionId === 'a'
        if(!row.result){answerCount++;if(row.batch){row.batch.completed++;if(row.batch.completed===row.batch.required)row.batch.completedAt='2026-10-11T14:00:00Z'}else if(row.free){if(correct)reviewsAllDue=Math.max(0,reviewsAllDue-1)}else if(row.kind==='Review'){reviewed=Math.min(dailyTarget,reviewed+1);reviewRepeat=!!body.unknown||!correct}else learned++;row.result={questionId:id,result:body.unknown?'Unknown':correct?'Correct':'Wrong',correctOptionId:row.fill?null:'a',...(row.fill?{correctWord:row.fill.word}:{}),rating:correct?'Good':'Again',dueAt:'2030-01-01T12:00:00Z'}}
        ok(row.batch ? {...row.result,extraBatch:row.batch} : row.result);return
      }
      const selected = url.pathname.match(/students\/([^/]+)\//)?.[1] ?? url.searchParams.get('studentId')
      const state = states[selected]
      if (!state) { json({ success: false }, 403); return }
      if (url.pathname.endsWith('/check-ins')) {
        const checkedIn = learned >= dailyTarget && reviewed >= dailyTarget
        ok({ studentId: selected, today: '2026-10-11', firstPlanDate: '2026-10-11', totalCheckInDays: Number(checkedIn), currentStreak: Number(checkedIn),
          days: [{ date: '2026-10-11', state: checkedIn ? 'checkedIn' : 'pending' }] })
        return
      }
      if (url.pathname.endsWith('/plan')) { ok({ ...state, active: state.active && { ...state.active, teacherAdjustedAt } }); return }
      if (conflict && req.method === 'PUT') { conflict = false; state.active.version++; state.active.controller = 'Teacher'; json({ success: false, errorCode: 'VOCAB_PLAN_VERSION_CONFLICT' }, 409); return }
      if (url.pathname.endsWith('/plans')) {
        noPlan = false; state.active = { id: '33333333-3333-3333-3333-333333333333', studentId: selected, ...body, controller: 'Student', status: 'Active', startDate: '2026-10-11', totalWords: 50, version: 1 }; ok(state.active); return
      }
      if (url.pathname.endsWith('/end')) { state.latestFinished = { ...state.active, status: 'Ended' }; state.active = null; noPlan = true; ok(state.latestFinished); return }
      if (req.method === 'PUT') { state.active = { ...state.active, ...body, version: state.active.version + 1 }; ok(state.active); return }
    }
    json({ success: true, data: [], items: [], totalCount: 0 }); return
  }
  if (url.pathname === '/__audio/ready' || url.pathname === '/__audio/stale') {
    res.setHeader('Content-Type', 'audio/mpeg'); res.setHeader('Accept-Ranges', 'bytes'); res.setHeader('Cache-Control', 'no-store')
    const range = /^bytes=(\d+)-(\d*)$/.exec(req.headers.range || '')
    if (range) {
      const start = Number(range[1]), end = Math.min(Number(range[2] || tone.length - 1), tone.length - 1)
      if (start > end) { res.writeHead(416).end(); return }
      res.setHeader('Content-Range', `bytes ${start}-${end}/${tone.length}`); res.setHeader('Content-Length', end - start + 1)
      res.writeHead(206).end(tone.subarray(start, end + 1))
    } else { res.setHeader('Content-Length', tone.length); res.end(tone) }
    return
  }
  const requested = path.resolve(directory, '.' + url.pathname)
  if (!requested.startsWith(directory + path.sep) && requested !== directory) { res.statusCode = 403; res.end(); return }
  const filename = fs.existsSync(requested) && fs.statSync(requested).isFile() ? requested : path.join(directory, 'index.html')
  res.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2', '.woff': 'font/woff' })[path.extname(filename)] || 'application/octet-stream')
  if (audioStub && path.extname(filename) === '.html') {
    // This controlled-only media substitute records events, never playback URLs or credentials.
    const script = `<script>window.__audioEvidence=[];window.Audio=class{constructor(src){this.src=src;this.onerror=null}play(){window.__audioEvidence.push('play');if(this.src.endsWith('/play-rejected'))return Promise.reject(new DOMException('Fixture media policy','NotAllowedError'));if(this.src.endsWith('/media-error'))queueMicrotask(()=>this.onerror?.());return Promise.resolve()}pause(){window.__audioEvidence.push('pause')}removeAttribute(name){if(name==='src'){this.src='';window.__audioEvidence.push('clear')}}load(){window.__audioEvidence.push('load')}};<\/script>`
    res.end(fs.readFileSync(filename,'utf8').replace('<head>','<head>'+script));return
  }
  fs.createReadStream(filename).pipe(res)
})
server.listen(0, '127.0.0.1', () => console.log(`Vocabulary fixture: http://127.0.0.1:${server.address().port}`))
