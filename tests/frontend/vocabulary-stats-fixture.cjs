// Serve the actual User Portal build with synthetic statistics, homework and daily learning contracts, without upstream access.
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
let noPlan = false, expired = false, learned = 0, reviewed = 0, issued = 0, answerCount = 0, failToday = false, reviewRepeat = false; const scores = new Map()
let states = { [a]: { active: null, latestFinished: null }, [b]: { active: { ...teacher }, latestFinished: null } }, conflict = false, fail = false
let statsScenario = 'normal', delayStats = false, delayHomework = false
const coverage = () => ({stateCoverageStart: statsScenario === 'normal' ? '2026-08-01T00:00:00Z' : null,answerCoverageStart:'2026-08-02T00:00:00Z',knownStateLogCount:20,unknownStateLogCount:statsScenario === 'normal'?0:1,historyInsufficient:statsScenario !== 'normal'})
const requests = []
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture')
  let raw = ''; if (req.method !== 'GET') for await (const chunk of req) raw += chunk
  const body = raw ? JSON.parse(raw) : {}
  const json = (data, status = 200) => { res.statusCode = status; res.setHeader('Content-Type', 'application/json'); res.end(JSON.stringify(data)) }
  const ok = data => json({ success: true, data })
  if (url.pathname === '/__control') { statsScenario = body.statsScenario ?? statsScenario; delayStats = body.delayStats ?? delayStats; delayHomework = body.delayHomework ?? delayHomework; noPlan = body.noPlan ?? noPlan; expired = body.expired ?? expired; failToday = body.failToday ?? failToday; if (body.reset) { learned = 0; reviewed = 0; issued = 0; answerCount = 0; scores.clear(); noPlan = false; expired = false; failToday = false; reviewRepeat = false; states = { [a]: { active: null, latestFinished: null }, [b]: { active: { ...teacher }, latestFinished: null } }; requests.length = 0; conflict = false; fail = false } conflict = body.conflict ?? conflict; fail = body.fail ?? fail; ok({ conflict, fail }); return }
  if (url.pathname === '/__evidence') { ok({ states, requests, learned, reviewed, answerCount }); return }
  if (url.pathname.startsWith('/api/')) {
    requests.push({ path: url.pathname, method: req.method, fields: Object.keys(body) })
    if (url.pathname.endsWith('-login') || url.pathname === '/api/auth/me') {
      json({ success: true, accessToken: token, refreshToken: 'fixture-refresh', userInfo: { userId: 'fixture-account', username: 'fixture-account' }, students, hasStudent: true, isTeacher: false }); return
    }
    if (url.pathname === '/api/auth/check-teacher') { json({ isTeacher: false }); return }
    if (url.pathname === '/api/student/open-subjects') { ok([{ subject: 3, subjectName: '英语' }]); return }
    if (url.pathname === '/api/enum-options') { json({ success: true, subjects: [{ value: 3, label: '英语' }], grades: [] }); return }
    if (url.pathname === '/api/homework') {
      if(delayHomework)await new Promise(r=>setTimeout(r,1500))
      const selected=url.searchParams.get('studentId'),sid=selected===b?'乙':'甲'
      ok({items:[{id:'homework-normal',studentId:selected,subject:3,title:'普通作业'+sid,homeworkType:'Normal',status:1,detail:null},
        {id:'homework-periodic',studentId:selected,subject:3,title:'周期打卡'+sid,homeworkType:'PeriodicCheckIn',status:1,detail:null},
        ...['Active','Completed','Ended','missing'].map((status,i)=>({id:'hw-'+i,studentId:selected,subject:3,title:'背单词'+sid+'-'+status,homeworkType:'VocabularyPlan',planId:'plan-'+i,status:1,detail:null}))],pageMeta:{page:1,size:20,totalCount:6,totalPages:1}});return
    }
    if(url.pathname.startsWith('/api/homework/')){ok({id:'homework-normal',subject:3,title:'普通作业',homeworkType:'Normal',status:1,detail:null});return}
    if(url.pathname.includes('/calendar')){json({requiredDays:1,windowStart:'2026-10-11',windowEnd:'2026-10-11',submissions:[]});return}
    if (url.pathname.startsWith('/api/vocabulary/')) {
      if(url.pathname.endsWith('/overview')||url.pathname.endsWith('/error-prone')||url.pathname.endsWith('/plans/stats')){
        const selected=url.pathname.match(/students\/([^/]+)\//)?.[1]??url.searchParams.get('studentId')
        if(delayStats)await new Promise(r=>setTimeout(r,1500))
        if(statsScenario==='failure'){json({success:false,errorCode:'VOCAB_STATISTICS_UNAVAILABLE'},503);return}
        if(url.pathname.endsWith('/overview')){ok({studentId:selected,vocabularySize:selected===b?99:12,dueReviews:8,stages:{new:noPlan?0:7,learning:6,familiar:8,mastered:selected===b?99:12},plan:noPlan?null:{...teacher,studentId:selected}});return}
        if(url.pathname.endsWith('/plans/stats')){ok(body.planIds.map((planId,i)=>i===3?{planId,missing:true}:{planId,missing:false,studentId:selected,status:['Active','Completed','Ended'][i],totalWords:10,learnedWords:i===2?12:5,learningProgress:i===2?1.2:.5,previouslyLearnedWords:2,checkInDays:2,elapsedDays:3,checkInRate:2/3}));return}
        const page=Number(url.searchParams.get('page')||1)
        const insufficient=statsScenario==='insufficient'
        ok({...coverage(),studentId:selected,requestNow:'2026-10-11T06:00:00Z',windowStart:'2026-09-11T06:00:00Z',windowEnd:'2026-10-11T06:00:00Z',page,size:20,total:statsScenario==='empty'?0:21,thresholds:{windowDays:30,minimumAttempts:3,errorRateThreshold:.4,minimumForgetCount:2},items:statsScenario==='empty'||page>1?[]:[{...coverage(),wordKey:'hello',meaningKey:'你好',word:selected===b?'student-b-word':'hello',meaning:'你好',snapshotIncomplete:insufficient,attemptCount:insufficient?0:8,errorCount:insufficient?0:statsScenario==='zero'?6:3,errorRate:insufficient?null:statsScenario==='zero'?.75:.375,englishToChinese:{attempts:insufficient?0:4,errors:insufficient?0:2,correctRate:insufficient?null:.5},chineseToEnglish:{attempts:0,errors:0,correctRate:null},fillLetters:{attempts:insufficient?0:4,errors:insufficient?0:statsScenario==='zero'?4:1,correctRate:insufficient?null:statsScenario==='zero'?0:.75},lastAnsweredAt:insufficient?null:'2026-10-10T06:00:00Z',recordedForgetCount:2,forgetCount:insufficient?null:2,reasons:insufficient?['recorded-forgetting']:['high-error-rate','recorded-forgetting']}]});return
      }
      if (fail) { json({ success: false, errorCode: 'VOCAB_UNAVAILABLE' }, 503); return }
      if (url.pathname.endsWith('/catalog/books')) { ok(books.length ? { books } : { books: [] }); return }
      if (url.pathname.endsWith('/units')) { ok({ units }); return }
      const daily = () => ({planId:'33333333-3333-3333-3333-333333333333',localDate:'2026-10-11',newWords:{target:1,learned},review:{inScopeRequired:1,inScopeCompleted:reviewed,allDue:5-reviewed},dayCompleted:learned>=1&&reviewed>=1,completedAt:learned&&reviewed?'2026-10-11T12:00:00Z':null,canLearnExtra:learned>=1&&reviewed>=1})
      if (url.pathname.endsWith('/today')) { if(noPlan){json({success:false,errorCode:'VOCAB_PLAN_NOT_FOUND'},404);return} if(failToday){json({success:false,errorCode:'VOCAB_UNAVAILABLE'},503);return}ok(daily());return }
      if (url.pathname.endsWith('/questions/next')) {
        if(noPlan){json({success:false,errorCode:'VOCAB_PLAN_NOT_FOUND'},404);return}
        if(body.mode==='new'&&learned>=1){ok({status:'done',reason:'new-words-completed'});return}
        if(body.mode==='review'&&reviewed>=1&&!reviewRepeat){ok({status:'done',reason:'no-due-reviews'});return}
        const id=`question-${++issued}`,kind=body.mode==='review'?'Review':body.mode==='extra'?'Extra':'New'
        scores.set(id,{kind});ok({status:'question',question:{id,kind,direction:'EnglishToChinese',prompt:kind==='Review'?'hello（复习）':kind==='Extra'?'extra':'hello',options:[{optionId:'a',text:'你好'},{optionId:'b',text:'再见'},{optionId:'c',text:'学校'},{optionId:'d',text:'老师'}],expiresAt:'2030-01-01T12:00:00Z'}});return
      }
      if(url.pathname.endsWith('/answer')) {
        const id=url.pathname.split('/').at(-2),row=scores.get(id)
        if(expired){json({success:false,errorCode:'VOCAB_QUESTION_EXPIRED'},410);return}
        if(!row){json({success:false,errorCode:'VOCAB_QUESTION_NOT_FOUND'},404);return}
        if(!row.result){answerCount++;if(row.kind==='Review'){reviewed=1;reviewRepeat=!!body.unknown||body.optionId!=='a'}else learned++;row.result={questionId:id,result:body.unknown?'Unknown':body.optionId==='a'?'Correct':'Wrong',correctOptionId:'a',rating:body.optionId==='a'?'Good':'Again',dueAt:'2030-01-01T12:00:00Z'}}
        ok(row.result);return
      }
      const selected = url.pathname.match(/students\/([^/]+)\//)?.[1] ?? url.searchParams.get('studentId')
      const state = states[selected]
      if (!state) { json({ success: false }, 403); return }
      if (url.pathname.endsWith('/plan')) { ok(state); return }
      if (conflict && req.method === 'PUT') { conflict = false; state.active.version++; state.active.controller = 'Teacher'; json({ success: false, errorCode: 'VOCAB_PLAN_VERSION_CONFLICT' }, 409); return }
      if (url.pathname.endsWith('/plans')) {
        state.active = { id: '33333333-3333-3333-3333-333333333333', studentId: selected, ...body, controller: 'Student', status: 'Active', startDate: '2026-10-11', totalWords: 50, version: 1 }; ok(state.active); return
      }
      if (url.pathname.endsWith('/end')) { state.latestFinished = { ...state.active, status: 'Ended' }; state.active = null; ok(state.latestFinished); return }
      if (req.method === 'PUT') { state.active = { ...state.active, ...body, version: state.active.version + 1 }; ok(state.active); return }
    }
    json({ success: true, data: [], items: [], totalCount: 0 }); return
  }
  const requested = path.resolve(directory, '.' + url.pathname)
  if (!requested.startsWith(directory + path.sep) && requested !== directory) { res.statusCode = 403; res.end(); return }
  const filename = fs.existsSync(requested) && fs.statSync(requested).isFile() ? requested : path.join(directory, 'index.html')
  res.setHeader('Content-Type', ({ '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.woff2': 'font/woff2', '.woff': 'font/woff' })[path.extname(filename)] || 'application/octet-stream')
  if (path.extname(filename) === '.html' && url.searchParams.get('fixtureDark') === '1') {
    const darkTokens = '<style>:root{--color-surface:#1c1917;--color-surface-elevated:#292524;--color-surface-subtle:#44403c;--color-border:#57534e;--color-border-subtle:#44403c;--color-border-hover:#78716c;--color-text-primary:#fafaf9;--color-text-secondary:#e7e5e4;--color-text-tertiary:#d6d3d1;--color-text-muted:#a8a29e}</style>'
    res.end(fs.readFileSync(filename, 'utf8').replace('</head>', darkTokens + '</head>')); return
  }
  fs.createReadStream(filename).pipe(res)
})
server.listen(0, '127.0.0.1', () => console.log(`Vocabulary fixture: http://127.0.0.1:${server.address().port}`))
