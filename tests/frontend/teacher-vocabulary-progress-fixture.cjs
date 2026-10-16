// Serve the actual Teacher dist with synthetic BFF responses on an isolated loopback port.
// No downstream services or real accounts are contacted.
const fs = require('node:fs'), path = require('node:path'), http = require('node:http')
const root = path.resolve(__dirname, '../..'), dist = path.join(root, 'src/teacher_portal/frontend/dist')
const students = [{ id: '22222222-2222-2222-2222-222222222222', name: 'Fixture Alice', isDefault: true }, { id: '33333333-3333-3333-3333-333333333333', name: 'Fixture Bob' }]
let scenario = 'Active', delay = 0, errorScenario = 'normal', errorDelay = 0, statsScenario = 'normal', stageDelay = '', stageWait = 0, homeworkScenario = 'vocabulary', mutationScenario = 'normal', unitScenario = 'normal', controller = 'Teacher', bobScenario = null, planReadScenario = 'normal', catalogScenario = 'normal', catalogDelay = 0
const requests = [], clientErrors = []
const identity = { userId: '11111111-1111-1111-1111-111111111111', id: '11111111-1111-1111-1111-111111111111', name: 'Fixture teacher', subjects: [3] }
const token = `e30.${Buffer.from(JSON.stringify({sub:identity.id,exp:4102444800})).toString('base64url')}.fixture`
const session = () => ({ success: true, accessToken: token, refreshToken: 'synthetic-refresh', userInfo: identity, students, isTeacher: true, hasStudent: true })
function plan(student, status) { return { id: student === students[1].id ? '55555555-5555-5555-5555-555555555555' : '44444444-4444-4444-4444-444444444444', studentId: student, bookId: 'fixture-book', unitIds: ['unit-1'], dailyNewWords: 20, controller, controllerTeacherId: controller === 'Teacher' ? identity.id : null, status, startDate: '2026-10-01', totalWords: 10, version: 2, createdAt: '2026-10-01T00:00:00Z', updatedAt: '2026-10-01T00:00:00Z' } }
// Bob may follow a different scenario (for example None) so assign can mix created and hasActivePlan.
const scenarioFor = (student, capture = scenario) => student === students[1].id && bobScenario ? bobScenario : capture
const server = http.createServer(async (req, res) => {
  const url = new URL(req.url, 'http://fixture'), pathname = url.pathname
  const json = (body, status = 200) => { if (res.destroyed) return; res.writeHead(status, {'Content-Type': 'application/json'}); res.end(JSON.stringify(body)) }
  if (pathname === '/__control') {
    let raw = ''; for await (const chunk of req) raw += chunk
    const body = JSON.parse(raw || '{}'); scenario = body.scenario ?? scenario; delay = body.delay ?? delay; errorScenario = body.errorScenario ?? errorScenario; errorDelay = body.errorDelay ?? errorDelay
    statsScenario = body.statsScenario ?? statsScenario; stageDelay = body.stageDelay ?? stageDelay; stageWait = body.stageWait ?? stageWait; homeworkScenario = body.homeworkScenario ?? homeworkScenario; mutationScenario = body.mutationScenario ?? mutationScenario; unitScenario = body.unitScenario ?? unitScenario; controller = body.controller ?? controller; bobScenario = body.bobScenario !== undefined ? body.bobScenario : bobScenario; planReadScenario = body.planReadScenario ?? planReadScenario; identity.subjects = body.authSubjects ?? identity.subjects
    catalogScenario = body.catalogScenario ?? catalogScenario; catalogDelay = body.catalogDelay ?? catalogDelay
    json({ scenario, delay }); return
  }
  if (pathname === '/__client-error' && req.method === 'POST') { let raw = ''; for await (const chunk of req) raw += chunk; clientErrors.push(JSON.parse(raw)); json({success:true}); return }
  if (pathname === '/__evidence') { json({ scenario, requests, clientErrors }); return }
  const api = pathname.replace(/^\/teacher/, '')
  if (api.startsWith('/api/')) {
    let raw = ''; for await (const chunk of req) raw += chunk
    requests.push({ path: pathname+url.search, method: req.method, body: raw ? JSON.parse(raw) : null })
    const captureStats=statsScenario, captureHomework=homeworkScenario, captureScenario=scenario
    if(stageWait && ((stageDelay==='homework' && api==='/api/homework') || (stageDelay==='batch-get' && api.endsWith('/batch-get')) || (stageDelay==='stats' && api.endsWith('/plans/stats')) || (stageDelay==='pending' && api.includes('/pending-items')) || (stageDelay==='mistake' && api==='/api/mistake/list'))) await new Promise(resolve=>setTimeout(resolve,stageWait))
    if(api==='/api/homework') { const student=url.searchParams.get('studentId');const kinds=captureHomework==='ordinary'?['Normal','PeriodicCheckIn']:['VocabularyPlan'];json({success:true,data:{items:kinds.map((kind,i)=>({id:kind+'-'+student,title:kind==='VocabularyPlan'?'Fixture assignment '+(student===students[1].id?'Bob':'Alice'):kind,studentId:student,subject:3,homeworkType:kind,planId:kind==='VocabularyPlan'?plan(student,'Active').id:null,createdAt:'2026-10-01T00:00:00Z'})),pageMeta:{totalCount:kinds.length,totalPages:2}}});return }
    if(api.endsWith('/plans/batch-get')){json({success:true,data:{plans:JSON.parse(raw).planIds.map(id=>plan(id.startsWith('5555')?students[1].id:students[0].id,captureScenario))}});return}
    if(api.endsWith('/plans/stats')){if(captureStats==='failure'){json({success:false,errorCode:'VOCAB_SERVICE_UNAVAILABLE'},503);return}const student=url.searchParams.get('studentId'),body=JSON.parse(raw);json({success:true,data:body.planIds.map(planId=>captureStats==='missing'?{planId,missing:true}:{planId,missing:false,studentId:student,status:captureScenario,totalWords:captureStats==='zero'?0:10,learnedWords:12,learningProgress:captureStats==='zero'?0:1.2,checkInDays:3,elapsedDays:2,checkInRate:1.5,previouslyLearnedWords:4})});return}
    if(mutationScenario==='conflict' && ((req.method==='PUT' && api.includes('/vocabulary/plans/')) || api.endsWith('/end'))){json({success:false,errorCode:'VOCAB_PLAN_VERSION_CONFLICT',message:'Fixture version conflict'},409);return}
    if(req.method==='PUT' && api.includes('/vocabulary/plans/')){json({success:true,data:{...plan(students[0].id,'Active'),...JSON.parse(raw)}});return}
    if(api.endsWith('/end')){scenario='Ended';json({success:true});return}
    if(api.endsWith('/vocabulary/assign')){const body=JSON.parse(raw);json({success:true,data:{operationId:body.operationId,results:body.studentIds.map(student=>{const name=students.find(s=>s.id===student)?.name??student;if(scenarioFor(student,captureScenario)==='Active')return{studentId:student,studentName:name,status:'hasActivePlan',planId:plan(student,'Active').id};return{studentId:student,studentName:name,status:'created',planId:plan(student,'Active').id,homeworkId:'hw-'+student}})}});return}
    if(api.endsWith('/revoke')){homeworkScenario='ordinary';json({success:true});return}
    if (api === '/api/auth/me' || api === '/api/auth/password-login' || api === '/api/auth/sms-login') { json(session()); return }
    if (api === '/api/enum-options') { json({ subjects: [{ value:3, displayName:'英语' },{ value:1, displayName:'语文' }], grades:[],uploadStatuses:[],reviewStatuses:[] }); return }
    const errorMatch = api.match(/\/vocabulary\/students\/([^/]+)\/error-prone/)
    if (errorMatch) {
      const capture=errorScenario, wait=errorDelay, student=errorMatch[1], page=Number(url.searchParams.get('page')||1), size=Number(url.searchParams.get('size')||20)
      if(wait) await new Promise(resolve=>setTimeout(resolve,wait))
      if(capture==='failure'){json({success:false,errorCode:'VOCAB_SERVICE_UNAVAILABLE'},503);return}
      const coverage={stateCoverageStart:null,answerCoverageStart:'2026-09-12T00:00:00Z',knownStateLogCount:2,unknownStateLogCount:1,historyInsufficient:true}
      const item={wordKey:'key-word',meaningKey:'key-meaning',word:student===students[1].id?'Bob word':page===1?'Fixture word':'Page two word',meaning:'Fixture meaning',snapshotIncomplete:true,attemptCount:4,errorCount:3,errorRate:.75,englishToChinese:{attempts:4,errors:3,correctRate:.25},chineseToEnglish:{attempts:0,errors:0,correctRate:null},fillLetters:{attempts:0,errors:0,correctRate:null},lastAnsweredAt:'2026-10-10T00:00:00Z',recordedForgetCount:2,forgetCount:null,...coverage,reasons:['high-error-rate','recorded-forgetting']}
      if(capture==='no-answers')Object.assign(item,{attemptCount:0,errorCount:0,errorRate:null,lastAnsweredAt:null,englishToChinese:{attempts:0,errors:0,correctRate:null},reasons:['recorded-forgetting']})
      json({success:true,data:{studentId:student,requestNow:'2026-10-11T00:00:00Z',windowStart:'2026-09-11T00:00:00Z',windowEnd:'2026-10-11T00:00:00Z',page,size,total:21,thresholds:{windowDays:30,minimumAttempts:3,errorRateThreshold:.4,minimumForgetCount:2},...coverage,items:capture==='empty'?[]:[item]}});return
    }
    const match = api.match(/\/vocabulary\/students\/([^/]+)\/(overview|plan)/)
    if (match) {
      const student = match[1], capture = scenarioFor(student), wait = delay
      if (wait) await new Promise(resolve => setTimeout(resolve, wait))
      if (capture === 'failure' || (match[2] === 'plan' && planReadScenario === 'failure')) { json({ success:false, errorCode:'VOCAB_SERVICE_UNAVAILABLE', message:'Fixture unavailable' },503); return }
      const active = capture === 'Active' ? plan(student, 'Active') : null
      if (match[2] === 'plan') { json({ success:true, data: { active, latestFinished:['Completed','Ended'].includes(capture)?plan(student,capture):null } }); return }
      const empty = capture === 'empty', bob = student === students[1].id
      json({ success:true, data: { studentId:student, requestNow:'2026-10-11T00:00:00Z', localDate:'2026-10-11', tzOffsetMinutes:Number(url.searchParams.get('tzOffsetMinutes')||0), vocabularySize:empty?0:bob?11:3, dueReviews:empty?0:8, stages:{new:active?7:0,learning:empty?0:2,familiar:empty?0:1,mastered:empty?0:bob?11:3},plan:active } }); return
    }
    if (api === '/api/mistake/pending-items' || api === '/api/mistake/list') { json({success:true,data:[],total:0,totalPages:0}); return }
    if (api.includes('/catalog/books')) {
      const captureCatalog = catalogScenario, waitCatalog = catalogDelay
      if (waitCatalog) await new Promise(resolve => setTimeout(resolve, waitCatalog))
      if (captureCatalog === 'failure') { json({success:false,errorCode:'VOCAB_SERVICE_UNAVAILABLE'},503); return }
      const unitBook = api.match(/\/catalog\/books\/([^/]+)\/units$/)?.[1]
      if (unitBook && unitScenario === 'failure') { json({success:false,errorCode:'VOCAB_SERVICE_UNAVAILABLE'},503); return }
      const units = unitBook === 'fixture-book-two' ? [{id:'unit-two-1',number:1,title:'Second book unit',wordCount:8,meaningCount:8}] : [{id:'unit-1',number:1,title:'Fixture unit',wordCount:10,meaningCount:10},{id:'unit-2',number:2,title:'Fixture unit two',wordCount:6,meaningCount:6}]
      json({success:true,data:{books:[{id:'fixture-book',bookName:'Fixture book'},{id:'fixture-book-two',bookName:'Fixture book two'}],units}}); return
    }
    json({ success: true, data: { items: [], totalCount: 0, total: 0, plans: [] }, items: [], jobs: [] }); return
  }
  const route = pathname.replace(/^\/teacher\/?/, '')
  const file = path.resolve(dist, route || 'index.html')
  if (!file.startsWith(dist + path.sep) && file !== path.join(dist,'index.html')) { res.writeHead(404); res.end(); return }
  if (!fs.existsSync(file) || !fs.statSync(file).isFile()) { res.writeHead(404); res.end(); return }
  const type = {'.html':'text/html; charset=utf-8','.js':'text/javascript','.css':'text/css','.svg':'image/svg+xml'}[path.extname(file)]||'application/octet-stream'
  res.writeHead(200,{'Content-Type':type})
  if (path.extname(file) === '.html') {
    // Observe uncaught errors without suppressing browser reporting or changing the app bundle.
    const observer = `<script>for(const kind of ['error','unhandledrejection']) window.addEventListener(kind,event=>{fetch('/__client-error',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({kind,message:String(event.message??event.reason),url:location.pathname})})})</script>`
    res.end(fs.readFileSync(file,'utf8').replace('<head>', '<head>'+observer))
  } else fs.createReadStream(file).pipe(res)
})
server.listen(0, '127.0.0.1', () => console.log(`Fixture: http://127.0.0.1:${server.address().port}/teacher/`))
process.on('SIGINT', () => server.close(() => process.exit(0)))
process.on('SIGTERM', () => server.close(() => process.exit(0)))
