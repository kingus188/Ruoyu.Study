const { test } = require('node:test')
const assert = require('node:assert/strict')
const fs = require('node:fs'), path = require('node:path'), vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..'), portal = createRequire(path.join(root,'src/user_portal/frontend/package.json'))
const ts = portal('typescript'), vue = portal('vue'), compiler = portal('@vue/compiler-sfc')
const { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for(let i=0;i<12;i++) { await new Promise(r=>setImmediate(r)); await vue.nextTick() } }
const response = (data,status=200,code='') => new Response(JSON.stringify({success:status===200,data,errorCode:code}),{status})
const snapshot = done => ({extraReviewBatchSize:2,planId:'plan',localDate:'2026-10-11',newWords:{target:1,learned:done?1:0},review:{inScopeRequired:1,inScopeCompleted:done?1:0,allDue:5},dayCompleted:!!done,completedAt:done?'2026-10-11T12:00:00Z':null,canLearnExtra:!!done})
const question = {id:'question',kind:'New',direction:'EnglishToChinese',prompt:'hello',options:[{optionId:'a',text:'你好'},{optionId:'b',text:'再见'},{optionId:'c',text:'学校'},{optionId:'d',text:'老师'}],expiresAt:'2030-01-01T12:00:00Z'}
const score = result => ({questionId:'question',result,correctOptionId:'a',rating:result==='Correct'?'Good':'Again',dueAt:'2030-01-01T12:00:00Z'})
function vocabularyModule(file) {
 const context=vm.createContext({exports:{},Date}),code=ts.transpileModule(fs.readFileSync(path.join(root,file),'utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 vm.runInContext(`(function(require,exports){${code}\n})`,context)(()=>({}),context.exports);return context.exports
}
const vocabularyTypes=()=>vocabularyModule('src/user_portal/frontend/src/types/vocabulary.ts')
function harness(fetcher, media = {}) {
 const lifecycle=[], requests=[]; const auth={isLoggedIn:vue.ref(true),selectedStudent:vue.ref({id:'student-a'}),apiFetch:(url,options)=>{requests.push({url,options});return fetcher(url,options)}}
 const audio=[], storage=[], logs=[], timers=new Map(),deadlines=new Map();let timerId=0
 class AudioStub {
  constructor(url){this.src=url;this.onerror=null;this.playCount=0;this.pauseCount=0;this.loadCount=0;audio.push(this)}
  play(){this.playCount++;return media.play ? media.play(this) : Promise.resolve()}
  pause(){this.pauseCount++}
  removeAttribute(name){if(name==='src')this.src=''}
  load(){this.loadCount++}
 }
 const captureStorage={setItem:(...args)=>storage.push(args),getItem:()=>null,removeItem:()=>{}}
 const context=vm.createContext({exports:{},crypto:Object.hasOwn(media,'crypto')?media.crypto:require('node:crypto').webcrypto,console:{log:(...args)=>logs.push(args),error:(...args)=>logs.push(args),warn:(...args)=>logs.push(args)},localStorage:captureStorage,sessionStorage:captureStorage,Audio:AudioStub,AbortController,URLSearchParams,Date,
  setInterval:()=>0,clearInterval:()=>{},
  // The audio message clears after 3 s; a request gives up after 20 s.
  setTimeout:(fn,ms)=>{assert.ok(ms===3000||ms===20000);(ms===3000?timers:deadlines).set(++timerId,fn);return timerId},clearTimeout:id=>{timers.delete(id);deadlines.delete(id)}})
 const ids={};const idsCode=ts.transpileModule(fs.readFileSync(path.join(root,'src/user_portal/frontend/src/utils/uuid.ts'),'utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 vm.runInContext(`(function(exports){${idsCode}\n})`,context)(ids)
 const hooks={...vue,onUnmounted:fn=>lifecycle.push(fn)}
 const audioModule={}
 const audioCode=ts.transpileModule(fs.readFileSync(path.join(root,'src/user_portal/frontend/src/composables/useQuestionAudio.ts'),'utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 vm.runInContext(`(function(require,exports){${audioCode}\n})`,context)(()=>hooks,audioModule)
 const deadline={};const deadlineCode=ts.transpileModule(fs.readFileSync(path.join(root,'src/user_portal/frontend/src/utils/requestDeadline.ts'),'utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 vm.runInContext(`(function(exports){${deadlineCode}\n})`,context)(deadline)
 const source=fs.readFileSync(path.join(root,'src/user_portal/frontend/src/composables/useVocabularyLearning.ts'),'utf8')
 const code=ts.transpileModule(source,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 vm.runInContext(`(function(require,exports){${code}\n})`,context)(name=>name==='vue'?hooks:name.endsWith('/useQuestionAudio')?audioModule:name.endsWith('/utils/uuid')?ids:name.endsWith('/utils/requestDeadline')?deadline:name.endsWith('/types/vocabulary')?vocabularyTypes():{useAuth:()=>auth},context.exports)
 const scope=vue.effectScope(),state=scope.run(()=>context.exports.useVocabularyLearning())
 return {state,auth,requests,audio,storage,logs,timers,deadlines, get unmountHookCount() { return lifecycle.length }, dispose(){lifecycle.forEach(fn=>fn());scope.stop()}}
}
const reviewSnapshot = count => ({studentId:'student-a',localDate:'2026-10-11',allDue:count})
const basic = (url,options) => response(url.includes('/reviews?')?reviewSnapshot(3):url.includes('/today?')?snapshot():url.includes('/questions/next?')?{status:'question',question}:score('Correct'))
test('keyboard shortcuts do not register additional audio cleanup hooks', async () => {
 const h = harness(basic)
 try {
  await flush()
  const hooksAtSetup = h.unmountHookCount
  for (const key of ['Escape', 'Enter', '1']) h.state.shortcut(key)
  assert.equal(h.unmountHookCount, hooksAtSetup)
 } finally {
  h.dispose()
 }
})
test('actual Vue learning component compiles and exposes options and correct answer only after scoring',()=>{
 const source=fs.readFileSync(path.join(root,'src/user_portal/frontend/src/components/VocabularyLearning.vue'),'utf8')
 const parsed=compiler.parse(source);assert.equal(parsed.errors.length,0);compiler.compileScript(parsed.descriptor,{id:'learning'})
 const template=compiler.compileTemplate({source:parsed.descriptor.template.content,filename:'VocabularyLearning.vue',id:'learning'});assert.equal(template.errors.length,0)
})
test('new words unknown/wrong, due review and extra obey server snapshots and modes',async()=>{
 let done=false, answers=0
 const h=harness((url,options)=>{
  if(url.includes('/today?'))return response(snapshot(done))
  if(url.includes('/questions/next?'))return response({status:'question',question:{...question,kind:JSON.parse(options.body).mode==='review'?'Review':'New'}})
  if(url.includes('/audio?'))return response(null,503)
  done=++answers>=2;return response(score(answers===1?'Unknown':'Wrong'))
 });await flush();assert.equal(h.state.today.value.review.allDue,5);assert.equal(h.state.today.value.review.inScopeRequired,1)
 await h.state.next('new');await h.state.answer(null);assert.equal(h.state.result.value.result,'Unknown');assert.equal(JSON.parse(h.requests.find(r=>r.url.includes('/answer?')).options.body).unknown,true)
 await h.state.next('review');await h.state.answer('b');assert.equal(h.state.result.value.result,'Wrong');assert.equal(h.state.today.value.dayCompleted,true)
 await h.state.next('extra');assert.equal(JSON.parse(h.requests.filter(r=>r.url.includes('/next?')).at(-1).options.body).mode,'extra-review')
 for(const r of h.requests.filter(r=>r.url.includes('/answer?'))) {const body=JSON.parse(r.options.body);assert.match(body.localDate,/^\d{4}-\d{2}-\d{2}$/);assert.ok(body.tzOffsetMinutes>=-720&&body.tzOffsetMinutes<=840);assert.ok(body.elapsedMs>=0)}
 h.dispose()
})
test('part-of-speech review displays its clue and answers by keyboard without revealing correctness early', async () => {
 const review = { ...question, kind: 'Review', direction: 'PartOfSpeechChoice', prompt: '快乐地',
  anchorWord: 'happiness', partOfSpeech: 'adverb',
  options: ['happy', 'happily', 'cheerful', 'sadly'].map((text, index) => ({ optionId: String(index), text })) }
 const h = harness((url, options) => {
  if (url.includes('/next?')) return response({ status: 'question', question: review })
  if (url.includes('/answer?')) return response({ ...score('Correct'), correctOptionId: '1' })
  return basic(url, options)
 })
 await flush()
 await h.state.start('review')
 const before = layer(await rendered(h.state))
 assert.match(before, /happiness[\s\S]*>adverb<[\s\S]*快乐地/)
 assert.doesNotMatch(before, /副词/)
 assert.doesNotMatch(before, /aria-label="播放英音"|aria-label="正确答案"/)
 assert.equal(h.state.shortcut('2'), true)
 await flush()
 const payload = JSON.parse(h.requests.find(request => request.url.includes('/answer?')).options.body)
 assert.equal(payload.optionId, '1')
 const after = layer(await rendered(h.state))
 assert.match(after, /happily[\s\S]*aria-label="正确答案"/)
 assert.match(after, />adverb<\/span><small>副词<\/small>/)
 assert.match(after, /aria-label="播放英音"/)
 h.dispose()
})
test('the word card names the daily group and the footer shows keycap shortcuts', async () => {
 let kind='New'
 const h=harness((url,options)=>url.includes('/next?')?response({status:'question',question:{...question,kind}}):basic(url,options))
 await flush();await h.state.start('new')
 let html=layer(await rendered(h.state))
 assert.match(html,/<span class="study-kind" data-kind="New">新词<\/span>/)
 assert.match(html.replace(/<!--[\s\S]*?-->/g,''),/<kbd>1–4<\/kbd>选择<\/span><span><kbd>Esc<\/kbd>退出/)
 assert.match(html,/aria-label="播放英音"><svg class="audio-icon"[\s\S]*?<span>英<\/span><\/button>/)
 await h.state.answer('a')
 assert.match(layer(await rendered(h.state)).replace(/<!--[\s\S]*?-->/g,''),/<kbd>Enter<\/kbd>继续<\/span><span><kbd>Esc<\/kbd>退出/)
 kind='Review';await h.state.next('review')
 html=layer(await rendered(h.state))
 assert.match(html,/<span class="study-kind" data-kind="Review">复习<\/span>/)
 h.dispose()
})
test('a new question displays the saved word-family hint before answering', async () => {
 const familyQuestion={...question,prompt:'went',familySource:{word:'go',relationType:'past_tense',direction:'outgoing'}}
 const h=harness((url,options)=>url.includes('/next?')?response({status:'question',question:familyQuestion}):basic(url,options))
 await flush();await h.state.start('new')
 const html=layer(await rendered(h.state))
 assert.match(html,/来自 <span lang="en">go<\/span> · 过去式/)
 assert.doesNotMatch(html,/aria-label="正确答案"/)
 h.dispose()
})
test('double submission sends once, network retry preserves original choice and idempotent question',async()=>{
 let resolve, failed=true;const pending=new Promise(r=>resolve=r)
 const h=harness((url,options)=>url.includes('/answer?')?(failed?pending:response(score('Correct'))):basic(url,options));await flush();await h.state.start('new')
 const first=h.state.answer('b'),second=h.state.answer('a');assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1)
 resolve(response(null,503));await Promise.all([first,second]);assert.ok(h.state.error.value);failed=false;await h.state.retry()
 const calls=h.requests.filter(r=>r.url.includes('/answer?'));assert.equal(calls.length,2);assert.equal(calls[0].options.body,calls[1].options.body);assert.equal(h.state.selectedOption.value,'b');assert.equal(h.state.result.value.correctOptionId,'a');h.dispose()
})
test('score survives failed today refresh and next failure, retry refresh does not rescore',async()=>{
 let refreshFails=false,nextFails=false;const h=harness((url,options)=>{
  if(url.includes('/today?')&&refreshFails)return response(null,503)
  if(url.includes('/next?')&&nextFails)return response(null,503)
  if(url.includes('/answer?'))refreshFails=true
  return basic(url,options)
 });await flush();await h.state.start('new');await h.state.answer('a');assert.equal(h.state.result.value.result,'Correct');assert.match(h.state.error.value,/答案已保存，最新进度没读到/)
 refreshFails=false;await h.state.retry();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1)
 nextFails=true;await h.state.next();assert.equal(h.state.result.value.result,'Correct');assert.equal(h.state.question.value.id,'question');h.dispose()
})
for(const [status,code] of [[410,'VOCAB_QUESTION_EXPIRED'],[404,'VOCAB_QUESTION_NOT_FOUND']])test(`question ${status} can fetch another without scoring`,async()=>{
 let failure=true;const h=harness((url,options)=>url.includes('/answer?')&&failure?response(null,status,code):basic(url,options));await flush();await h.state.start('new');await h.state.answer('a');assert.equal(h.state.expired.value,true);failure=false;await h.state.next();assert.equal(h.state.expired.value,false);assert.equal(h.state.result.value,null);h.dispose()
})
test('done reasons and unavailable reads are recoverable',async()=>{
 let fail=true;const h=harness((url,options)=>fail?Promise.reject(Error('private')):url.includes('/next?')?response({status:'done',reason:'no-due-reviews'}):response(snapshot(true)));await flush();assert.ok(h.state.error.value);fail=false;await h.state.retry();await h.state.start('review');assert.equal(h.state.finished.value,'no-due-reviews');assert.match(layer(await rendered(h.state)),/今日学习已完成/);h.dispose()
})
for(const phase of ['today','next','answer'])for(const action of ['switch','logout','dispose'])test(`${action} cancels ${phase}, late results cannot restore old student`,async()=>{
 let delay=phase==='today',resolve;const pending=new Promise(r=>resolve=r)
 const h=harness((url,options)=>delay&&url.includes(phase==='today'?'/today?':phase==='next'?'/next?':'/answer?')?pending:basic(url,options));
 if(phase!=='today')await flush();if(phase==='answer')await h.state.start('new');delay=true
 const operation=phase==='next'?h.state.next():phase==='answer'?h.state.answer('a'):Promise.resolve();await flush();delay=false
 if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose();await flush()
 resolve(response(phase==='today'?snapshot(true):phase==='next'?{status:'question',question:{...question,id:'old-question'}}:score('Wrong')));await operation;await flush()
 assert.ok(h.requests.some(r=>r.options.signal.aborted));assert.equal(h.state.question.value,null);assert.equal(h.state.result.value,null)
 if(action==='switch')assert.equal(h.state.today.value.dayCompleted,false);else assert.equal(h.state.today.value,null);h.dispose()
})

test('an expired question remains replaceable when an unrelated refresh also fails',async()=>{
 let failToday=false;const h=harness((url,options)=>url.includes('/answer?')?response(null,410,'VOCAB_QUESTION_EXPIRED'):url.includes('/today?')&&failToday?response(null,503):basic(url,options));await flush();await h.state.start('new');await h.state.answer('a');assert.equal(h.state.expired.value,true);failToday=true;await h.state.refresh();assert.equal(h.state.expired.value,true);failToday=false;await h.state.next();assert.equal(h.state.expired.value,false);h.dispose()
})

test('a wrong review may be issued again by Student and corrected without leaking a previous score',async()=>{
 let count=0;const h=harness((url,options)=>url.includes('/next?')?response({status:'question',question:{...question,id:'review-'+(++count),kind:'Review'}}):url.includes('/answer?')?response({...score(JSON.parse(options.body).optionId==='a'?'Correct':'Wrong'),questionId:'review-'+count}):response(snapshot()));await flush();await h.state.start('review');await h.state.answer('b');assert.equal(h.state.result.value.result,'Wrong');await h.state.next('review');assert.equal(h.state.question.value.prompt,'hello');assert.equal(h.state.question.value.id,'review-2');assert.equal(h.state.result.value,null);assert.equal(h.state.answerLocked.value,false);await h.state.answer('a');assert.equal(h.state.result.value.result,'Correct');assert.equal(h.state.result.value.questionId,'review-2');h.dispose()
})

// Render the production SFC (script and template) with the real composable state, including refresh races.
// Render the shared exit control in both the SSR view and the focusable test host.
const closeFile = path.join(root, 'src/ruoyu.common/frontend/shared/components/common/CloseButton.vue')
const closeScript = compiler.compileScript(compiler.parse(fs.readFileSync(closeFile, 'utf8')).descriptor, { id: 'learning-close', inlineTemplate: true })
const closeCode = ts.transpileModule(closeScript.content, { compilerOptions: { module: ts.ModuleKind.CommonJS } }).outputText
const closeModule = { exports: {} }
vm.runInNewContext(`(function(require,exports){${closeCode}})`, {})(() => vue, closeModule.exports)

async function rendered(state) {
 const source=fs.readFileSync(path.join(root,'src/user_portal/frontend/src/components/VocabularyLearning.vue'),'utf8')
 const parsed=compiler.parse(source);assert.equal(parsed.errors.length,0)
 const script=compiler.compileScript(parsed.descriptor,{id:'learning-ssr',inlineTemplate:true})
 const code=ts.transpileModule(script.content,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 const context=vm.createContext({exports:{}})
 const imports=name=>name==='vue'?vue:name.endsWith('/CloseButton.vue')?closeModule.exports:name.endsWith('/vocabularyFamily')
  ?vocabularyModule('src/ruoyu.common/frontend/shared/components/data/vocabularyFamily.ts')
  :name.endsWith('/vocabularyPartsOfSpeech')?vocabularyModule('src/ruoyu.common/frontend/shared/components/data/vocabularyPartsOfSpeech.ts')
  :{useBackToClose:()=>{},useRepeatedTapGuard:()=>{},useVocabularyLearning:()=>state,useUnitPractice:()=>({page:'closed'}),useMediaQuery:()=>vue.ref(false),DESKTOP_QUERY:'',usePortalSkin:()=>({skin:vue.ref('paper'),setSkin(){}})}
 vm.runInContext(`(function(require,exports){${code}\n})`,context)(imports,context.exports)
 const ssr={}
 const html=await renderToString(vue.createSSRApp(context.exports.default),ssr)
 return html+(ssr.teleports?.body??'')
}
// Include the body teleport after the inert today card; layer assertions use only its markup.
const layer = html => { const start=html.indexOf('class="study"');return start<0?'':html.slice(start) }
const correctMark = /aria-label="正确答案"/, banner = /答对了|答错了|已记录不认识/
for(const phase of ['after-answer','manual-refresh','next'])test(`scored answer remains rendered when plan ends during ${phase}`,async()=>{
 let ended=false
 const h=harness((url,options)=>ended&&(url.includes('/today?')||url.includes('/next?'))?response(null,404,'VOCAB_PLAN_NOT_FOUND'):basic(url,options))
 await flush();await h.state.start('new')
 assert.doesNotMatch(await rendered(h.state),correctMark)
 if(phase==='after-answer')ended=true
 await h.state.answer('a')
 if(phase==='manual-refresh'){ended=true;await h.state.refresh()}
 if(phase==='next'){ended=true;await h.state.next()}
 assert.equal(h.state.noPlan.value,true)
 const html=await rendered(h.state)
 assert.match(layer(html),correctMark);assert.doesNotMatch(html,banner);assert.match(html,/还没有背单词计划/)
 assert.match(layer(html),/>下一题<\/button>/)
 assert.doesNotMatch(layer(html),/class="modes-row"|>开始复习<|>再来一组<|>不认识<\/button>/)
 const count=h.requests.filter(r=>r.url.includes('/answer?')).length;await h.state.answer('b');assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,count)
 h.auth.selectedStudent.value={id:'student-b'};await flush()
 const switched=await rendered(h.state);assert.equal(h.state.studying.value,false);assert.doesNotMatch(switched,/aria-label="正确答案"|class="study"/)
 h.dispose()
})
test('ended plan hides an unanswered question and leaving clears the retained score',async()=>{
 let ended=false
 const h=harness((url,options)=>ended&&url.includes('/today?')?response(null,404,'VOCAB_PLAN_NOT_FOUND'):basic(url,options))
 await flush();await h.state.start('new');ended=true;await h.state.refresh()
 let html=layer(await rendered(h.state));assert.doesNotMatch(html,/>hello<|aria-label="正确答案"|>不认识<\/button>/);assert.match(html,/没有可作答的题目/);assert.match(html,/>返回今日<\/button>/)
 ended=false;await h.state.refresh();await h.state.answer('a');ended=true;await h.state.refresh()
 assert.match(layer(await rendered(h.state)),correctMark)
 h.dispose();assert.equal(h.state.result.value,null);assert.equal(h.state.question.value,null)
})

const free = (url, options) => url.includes('/today?') ? response(null,404,'VOCAB_PLAN_NOT_FOUND') : url.includes('/reviews?') ? response(reviewSnapshot(3)) : url.includes('/reviews/next?') ? response({status:'question',question:{...question,kind:'Review'}}) : response(score('Correct'))
for (const history of ['none','Completed','Ended']) test(`free review with ${history} history needs no plan or check-in`,async()=>{
 const h=harness(free); await flush();assert.equal(h.state.noPlan.value,true);assert.equal(h.state.reviews.value.allDue,3)
 let html=await rendered(h.state);assert.match(html,/data-recommended="true">开始复习<\/button>/);assert.match(html,/>去设置词书<\/button>/);assert.match(html,/<b>3<\/b>个词到了复习时间/);assert.doesNotMatch(html,/开始学习|再来一组|今天已打卡|计划范围内复习/)
 await h.state.start('new');assert.equal(h.state.freeQuestion.value,true);assert.equal(h.requests.find(r=>r.url.includes('/reviews/next?')).options.body,'{}');assert.equal(h.state.mode.value,'review')
 html=layer(await rendered(h.state));assert.match(html,/>hello</);assert.match(html,/>不认识<\/button>/);assert.match(html,/<span>自由复习<\/span><b>剩余 3 个词<\/b>/);assert.doesNotMatch(html,/正确答案|今日新词|再学一组/)
 await h.state.answer('a');html=layer(await rendered(h.state));assert.match(html,correctMark);assert.doesNotMatch(html,banner);assert.equal(h.state.today.value,null);h.dispose()
})
test('empty and unlocatable due cards are distinct',async()=>{
 let count=0;const h=harness((url,o)=>url.includes('/reviews?')?response(reviewSnapshot(count)):url.includes('/reviews/next?')?response({status:'done',reason:'no-reviewable-due-cards'}):free(url,o));await flush()
 let html=await rendered(h.state);assert.match(html,/暂无到期复习/);assert.doesNotMatch(html,/>开始复习<\/button>/);assert.match(html,/data-recommended="true">去设置词书<\/button>/)
 await h.state.start('review');assert.equal(h.state.studying.value,false);assert.equal(h.requests.filter(r=>r.url.includes('/reviews/next?')).length,0)
 count=3;await h.state.refresh();await h.state.start('review');html=layer(await rendered(h.state));assert.match(html,/暂时无法出题/);assert.match(html,/这些词现在还出不了题/);assert.doesNotMatch(html,/全部复习完毕|今天已打卡|继续 ·/);assert.match(html,/>返回今日<\/button>/);h.dispose()
})
for(const direction of ['EnglishToChinese','ChineseToEnglish'])test(`free ${direction} unknown/wrong may recur`,async()=>{
 let issued=0;const h=harness((url,o)=>url.includes('/reviews/next?')?response({status:'question',question:{...question,id:'review-'+(++issued),kind:'Review',direction}}):url.includes('/answer?')?response({...score(JSON.parse(o.body).unknown?'Unknown':'Wrong'),questionId:'review-'+issued}):free(url,o));await flush();await h.state.start('new');await h.state.answer(null)
 assert.equal(h.state.result.value.result,'Unknown');await h.state.next();assert.equal(h.state.result.value,null);await h.state.answer('b');assert.equal(h.state.result.value.result,'Wrong');assert.equal(issued,2);h.dispose()
})
for(const status of [503,404])test(`free scored answer survives ${status} snapshot/next`,async()=>{
 let fail=false;const h=harness((url,o)=>fail&&(url.includes('/reviews?')||url.includes('/reviews/next?'))?response(null,status,status===404?'VOCAB_STUDENT_NOT_FOUND':'VOCAB_CATALOG_UNAVAILABLE'):free(url,o));await flush();await h.state.start('new');fail=true;await h.state.answer('a');assert.equal(h.state.result.value.result,'Correct');assert.match(await rendered(h.state),/正确答案/);assert.ok(h.state.error.value)
 await h.state.next();assert.match(await rendered(h.state),/正确答案/);fail=false;await h.state.retry();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1);h.dispose()
})
for(const phase of ['snapshot','next'])test(`active race during free ${phase} refreshes daily flow`,async()=>{
 let active=false;const h=harness((url,o)=>url.includes('/today?')&&active?response(snapshot()):url.includes(phase==='snapshot'?'/reviews?':'/reviews/next?')?(active=true,response(null,409,'VOCAB_PLAN_ACTIVE_EXISTS')):free(url,o));await flush();if(phase==='next')await h.state.next()
 assert.equal(h.state.noPlan.value,false);assert.equal(h.state.today.value.planId,'plan');assert.equal(h.state.question.value,null);assert.match(h.state.notice.value,/已有进行中的计划/);h.dispose()
})
test('free question remains answerable after plan creation without planId or fake progress',async()=>{
 let active=false;const h=harness((url,o)=>active&&url.includes('/today?')?response(snapshot()):free(url,o));await flush();await h.state.start('new');active=true;await h.state.refresh();assert.equal(h.state.freeQuestion.value,true);assert.equal(h.state.noPlan.value,false)
 await h.state.answer(null);const payload=JSON.parse(h.requests.find(r=>r.url.includes('/answer?')).options.body);assert.equal(payload.unknown,true);assert.equal('planId' in payload,false);assert.equal(h.state.today.value.newWords.learned,0);assert.equal(h.state.today.value.dayCompleted,false);h.dispose()
})
for(const phase of ['reviews','next','answer'])for(const action of ['switch','logout','dispose'])test(`free ${action} cancels ${phase} ignoring late data`,async()=>{
 let delay=phase==='reviews',resolve;const pending=new Promise(r=>resolve=r);const target=phase==='reviews'?'/reviews?':phase==='next'?'/reviews/next?':'/answer?'
 const h=harness((url,o)=>delay&&url.includes(target)?pending:free(url,o));if(phase!=='reviews')await flush();if(phase==='answer')await h.state.start('new');delay=true
 const operation=phase==='next'?h.state.next():phase==='answer'?h.state.answer('a'):Promise.resolve();await flush();delay=false
 if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose();await flush()
 resolve(response(phase==='reviews'?reviewSnapshot(99):phase==='next'?{status:'question',question:{...question,id:'old'}}:score('Wrong')));await operation;await flush()
 assert.ok(h.requests.some(r=>r.options.signal.aborted));assert.equal(h.state.question.value,null);assert.equal(h.state.result.value,null);if(action==='switch')assert.equal(h.state.reviews.value.allDue,3);else assert.equal(h.state.reviews.value,null);h.dispose()
})
test('free expiry replacement and exact original answer retry',async()=>{
 let status=503;const h=harness((url,o)=>url.includes('/answer?')&&status!==200?response(null,status,status===410?'VOCAB_QUESTION_EXPIRED':'VOCAB_CATALOG_UNAVAILABLE'):free(url,o));await flush();await h.state.start('new');await h.state.answer('b');await h.state.retry();const calls=h.requests.filter(r=>r.url.includes('/answer?'));assert.equal(calls[0].options.body,calls[1].options.body)
 status=410;await h.state.retry();assert.equal(h.state.expired.value,true);status=200;await h.state.next();assert.equal(h.state.expired.value,false);await h.state.answer('a');assert.equal(h.state.result.value.result,'Correct');h.dispose()
})

test('one daily session crosses from learning into review, keeps the total and finishes before extra',async()=>{
 let learned=0,reviewed=0
 const h=harness((url,o)=>{
  if(url.includes('/today?'))return response({...snapshot(learned && reviewed),newWords:{target:1,learned},learning:{required:1,completed:learned,fillReviewRequired:0,fillReviewCompleted:0},review:{inScopeRequired:1,inScopeCompleted:reviewed,allDue:50}})
  if(isAudio(url))return response(audioResult('en-US','missing'))
  if(url.includes('/next?')){
   const mode=JSON.parse(o.body).mode
   return response(mode==='review' && reviewed ? {status:'done',reason:'daily-reviews-completed'}
    : {status:'question',question:{...question,id:mode,kind:mode==='review'?'Review':'New'}})
  }
  if(url.includes('/new/answer'))learned++;else reviewed++
  return response(score('Correct'))
 })
 await flush();await h.state.start('daily');await h.state.answer('a')
 assert.equal(h.state.dailyProgress.value.done,1);await h.state.next()
 assert.equal(h.state.question.value.id,'review');assert.equal(h.state.finished.value,null)
 assert.equal(h.state.answered.value,1);assert.equal(h.state.dailyProgress.value.total,2)
 await h.state.answer('a');await h.state.next()
 assert.equal(h.state.answered.value,2);assert.equal(h.state.dailyProgress.value.done,2)
 assert.equal(h.state.nextMode.value,'extra');assert.match(layer(await rendered(h.state)),/今日学习已完成/)
 assert.deepEqual(h.requests.filter(r=>r.url.includes('/next?')).map(r=>JSON.parse(r.options.body).mode),['new','review','review'])
 await h.state.start('extra');assert.equal(h.state.answered.value,0);h.dispose()
})
test('a stale learning queue hands off directly and retries the failed review request',async()=>{
 let exhausted=false,reviewAttempts=0
 const h=harness((url,o)=>{
  if(url.includes('/today?'))return response({...snapshot(),newWords:{target:1,learned:exhausted?1:0}})
  if(url.includes('/questions/next?')){
   if(JSON.parse(o.body).mode==='new'){exhausted=true;return response({status:'done',reason:'daily-learning-completed'})}
   if(++reviewAttempts===1)return response(null,503)
   return response({status:'question',question:{...question,id:'remaining-review',kind:'Review'}})
  }
  return basic(url,o)
 })
 await flush();await h.state.start('daily')
 assert.ok(h.state.error.value);assert.equal(h.state.finished.value,null);assert.equal(h.state.mode.value,'review')
 await h.state.retry();assert.equal(h.state.question.value.id,'remaining-review')
 assert.equal(h.state.dailyProgress.value.done,1);assert.equal(h.state.dailyProgress.value.total,2)
 assert.deepEqual(h.requests.filter(r=>r.url.includes('/next?')).map(r=>JSON.parse(r.options.body).mode),['new','review','review'])
 h.dispose()
})
test('free review completion offers only the return to today',async()=>{
 let left=1;const h=harness((url,o)=>url.includes('/reviews/next?')?response(left?{status:'question',question:{...question,kind:'Review'}}:{status:'done',reason:'no-due-reviews'}):url.includes('/answer?')?(left=0,response(score('Wrong'))):free(url,o));await flush()
 await h.state.start('review');await h.state.answer('b');await h.state.next();assert.equal(h.state.finished.value,'no-due-reviews');assert.equal(h.state.nextMode.value,null)
 const html=layer(await rendered(h.state));assert.match(html,/到期复习已完成/);assert.match(html,/<dt>答对<\/dt><dd><b>0<\/b>题<\/dd>/);assert.match(html,/aria-label="本轮正确率 0%"/);assert.doesNotMatch(html,/继续 ·|今天已打卡/);assert.match(html,/<button class="study-btn primary back">返回今日<\/button>/);h.dispose()
})
test('exit closes the layer at any time, never submits the unscored question and refreshes today',async()=>{
 let learned=0,hold=false,resolve;const pending=new Promise(r=>resolve=r)
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),newWords:{target:2,learned}}):hold&&url.includes('/answer?')?pending:basic(url,o));await flush();await h.state.start('new')
 let html=await rendered(h.state);assert.match(html,/<div class="today" inert>/);assert.match(layer(html),/role="dialog" aria-modal="true" aria-label="背单词"/);assert.match(layer(html),/aria-label="退出背单词"/)
 assert.match(layer(html),/<span>今日学习进度<\/span><b>0 \/ 3<\/b>/);assert.doesNotMatch(layer(html),/计划范围内复习|今日任务|不认识不扣分/)
 const todays=()=>h.requests.filter(r=>r.url.includes('/today?')).length,before=todays();learned=1
 await h.state.exit();assert.equal(h.state.studying.value,false);assert.equal(h.state.question.value,null);assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 assert.equal(todays(),before+1);assert.equal(h.state.today.value.newWords.learned,1)
 html=await rendered(h.state);assert.doesNotMatch(html,/role="dialog"|>hello</);assert.match(html,/<div class="today">/);assert.match(html,/<span>今日学习进度<\/span><b>1 \/ 3<\/b>/)
 assert.equal(h.state.shortcut('1'),false);await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 await h.state.start('new');hold=true;const op=h.state.answer('a');await flush();assert.equal(h.state.loading.value,true)
 await h.state.exit();assert.ok(h.requests.filter(r=>r.url.includes('/answer?')).at(-1).options.signal.aborted);assert.equal(h.state.loading.value,false)
 resolve(response(score('Correct')));await op;await flush();assert.equal(h.state.result.value,null);assert.equal(h.state.studying.value,false);assert.equal(h.state.answered.value,0);h.dispose()
})
test('layer header shows the current mode progress from server snapshots',async()=>{
 let inScope=1;const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),newWords:{target:5,learned:2},review:{inScopeRequired:3,inScopeCompleted:inScope,allDue:7},canLearnExtra:true}):basic(url,o));await flush()
 await h.state.start('new');assert.deepEqual({...h.state.progress.value[0]},{label:'今日学习进度',done:3,total:8})
 await h.state.start('review');assert.deepEqual({...h.state.progress.value[0]},{label:'今日学习进度',done:3,total:8});assert.match(layer(await rendered(h.state)),/<span>今日学习进度<\/span><b>3 \/ 8<\/b>/)
 inScope=3;await h.state.refresh();assert.deepEqual({...h.state.progress.value[0]},{label:'今日学习进度',done:5,total:8})
 await h.state.start('extra');assert.deepEqual({...h.state.progress.value[0]},{label:'本组复习进度',text:'已答 0'});await h.state.answer('a');assert.deepEqual({...h.state.progress.value[0]},{label:'本组复习进度',text:'已答 1'});h.dispose()
})
test('mode entries honor canLearnExtra, a background read locks nothing and issuing a question locks every action',async()=>{
 let hold=false,holdToday=false,resolve,resolveToday;const pending=new Promise(r=>resolve=r),pendingToday=new Promise(r=>resolveToday=r)
 const h=harness((url,o)=>holdToday&&url.includes('/today?')?pendingToday:hold&&url.includes('/next?')?pending:basic(url,o));await flush()
 let html=await rendered(h.state);assert.doesNotMatch(html,/<button[^>]*>(再来一组|开始复习)<\/button>/);assert.match(html,/完成今日任务后，还可以再来一组复习/)
 await h.state.start('extra');assert.equal(h.state.studying.value,false);assert.equal(h.requests.filter(r=>r.url.includes('/next?')).length,0)
 holdToday=true;const refreshing=h.state.refresh();await flush();html=await rendered(h.state)
 assert.equal(h.state.loading.value,true);assert.match(html,/<button type="button" data-recommended="true">开始学习<\/button>/);assert.doesNotMatch(html,/正在读取…/)
 holdToday=false;await h.state.start('new');assert.equal(h.state.studying.value,true)
 assert.ok(h.requests.filter(r=>r.url.includes('/today?')).at(-2).options.signal.aborted);resolveToday(response(snapshot()));await refreshing
 await h.state.answer('a');hold=true;const op=h.state.next();await flush();html=layer(await rendered(h.state))
 assert.match(html,/<button disabled[^>]*>下一题<\/button>/)
 const count=h.requests.length;await h.state.next('extra');await h.state.answer('b');assert.equal(h.requests.length,count)
 resolve(response({status:'question',question:{...question,id:'review-2',kind:'Review'}}));await op;h.dispose()
})
for(const mode of ['extra','review'])for(const phase of ['next','done-snapshot'])test(`${mode} ${phase} failure keeps scored feedback and retries the same mode`,async()=>{
 let fail=false,attempt=0
 const h=harness((url,o)=>{
  if(url.includes('/today?'))return response(fail&&phase==='done-snapshot'?null:snapshot(true),fail&&phase==='done-snapshot'?503:200)
  if(url.includes('/next?'))return fail?(phase==='next'?response(null,503):response({status:'done',reason:'no-due-reviews'})):response({status:'question',question:{...question,id:'q-'+(++attempt)}})
  return response(score('Correct'))
 });await flush();await h.state.start('new');await h.state.answer('a');fail=true;await h.state.next(mode)
 const html=layer(await rendered(h.state));assert.ok(h.state.error.value);assert.match(html,/>重试<\/button>/)
 if(phase==='next')assert.match(html,correctMark);else{assert.equal(h.state.finished.value,'no-due-reviews');assert.doesNotMatch(html,correctMark)}
 fail=false;await h.state.retry();const calls=h.requests.filter(r=>r.url.includes('/next?'))
 assert.equal(JSON.parse(calls.at(-1).options.body).mode,mode==='extra'?'extra-review':mode);assert.equal(h.state.question.value.id,'q-2');assert.equal(h.state.result.value,null)
 assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1);h.dispose()
})
test('today card highlights one server-derived next step and the layer has no mode switches',async()=>{
 let state={learned:0,completed:0,allDue:5,extra:false}
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),newWords:{target:1,learned:state.learned},review:{inScopeRequired:1,inScopeCompleted:state.completed,allDue:state.allDue},canLearnExtra:state.extra}):basic(url,o));await flush()
 assert.equal(h.state.recommended.value,'new');assert.match(await rendered(h.state),/<button type="button" data-recommended="true">开始学习<\/button>/)
 state.learned=1;await h.state.refresh();assert.equal(h.state.recommended.value,'review')
 state={learned:1,completed:1,allDue:0,extra:true};await h.state.refresh();assert.equal(h.state.recommended.value,'extra')
 state.extra=false;await h.state.refresh();assert.equal(h.state.recommended.value,null)
 state.extra=true;await h.state.refresh();await h.state.start('extra');assert.equal(h.state.recommended.value,null);await h.state.answer('a')
 const html=layer(await rendered(h.state));assert.doesNotMatch(html,/data-recommended|<button[^>]*>(再学一组|开始学习|开始复习)</);h.dispose()
})
test('keyboard shortcuts only act on the visible question card',async()=>{
 let ended=false
 const h=harness((url,o)=>ended&&url.includes('/today?')?response(null,404,'VOCAB_PLAN_NOT_FOUND'):basic(url,o));await flush();await h.state.start('new')
 ended=true;await h.state.refresh();assert.equal(h.state.questionVisible.value,false);assert.doesNotMatch(layer(await rendered(h.state)),/>hello</)
 for(const key of ['1','4','Enter'])assert.equal(h.state.shortcut(key),false)
 await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 ended=false;await h.state.refresh();assert.equal(h.state.questionVisible.value,true)
 for(const key of ['0','5','x','Enter'])assert.equal(h.state.shortcut(key),false)
 assert.equal(h.state.shortcut('2'),true);await flush()
 const answers=h.requests.filter(r=>r.url.includes('/answer?'));assert.equal(answers.length,1);assert.equal(JSON.parse(answers[0].options.body).optionId,'b')
 assert.equal(h.state.shortcut('1'),false);await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1)
 const nexts=h.requests.filter(r=>r.url.includes('/next?')).length;assert.equal(h.state.shortcut('Enter'),true);await flush();assert.equal(h.requests.filter(r=>r.url.includes('/next?')).length,nexts+1);h.dispose()
})
test('keyboard shortcuts answer a visible free review question',async()=>{
 const h=harness(free);await flush();await h.state.start('new');assert.equal(h.state.freeQuestion.value,true);assert.equal(h.state.questionVisible.value,true)
 assert.equal(h.state.shortcut('1'),true);await flush();assert.equal(h.state.result.value.result,'Correct');h.dispose()
})

// Teacher adjustment notice (IKLY0V): local date, 7-day client window, never on free review or for another student.
const daysAgo = days => new Date(Date.now()-days*86400000).toISOString()
const localDay = value => { const d=new Date(value); return `${d.getMonth()+1} 月 ${d.getDate()} 日` }
for(const [label,value,shown] of [['missing',undefined,false],['null',null,false],['6 days',daysAgo(6),true],['8 days',daysAgo(8),false],['future',daysAgo(-1),false],['.NET offset',daysAgo(1).replace('Z','0000+00:00'),true],['invalid text','not-a-date',false],['impossible date','2026-02-30T08:00:00Z',false],['number',1792044000000,false]])test(`daily notice with ${label} teacherAdjustedAt`,async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),...(value===undefined?{}:{teacherAdjustedAt:value})}):basic(url,o));await flush()
 const html=await rendered(h.state)
 assert.match(html,/今日任务/);assert.match(html,/今日学习/);assert.match(html,/<button type="button" data-recommended="true">开始学习<\/button>/)
 if(shown){assert.equal(h.state.teacherAdjusted.value,localDay(value));assert.ok(html.includes(`老师在 ${localDay(value)}调整了你的计划`))}
 else{assert.equal(h.state.teacherAdjusted.value,'');assert.doesNotMatch(html,/老师在|调整了你的计划/)}
 h.dispose()
})
test('daily notice uses the student local time zone and an inclusive 7-day window',async()=>{
 const original=process.env.TZ,day=new Date(Date.now()-2*86400000).toISOString().slice(0,10),value=`${day}T16:30:00Z`
 const [y,m,d]=day.split('-').map(Number),next=new Date(Date.UTC(y,m-1,d+1))
 try{
  process.env.TZ='Asia/Shanghai'
  const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),teacherAdjustedAt:value}):basic(url,o));await flush()
  assert.equal(h.state.teacherAdjusted.value,`${next.getUTCMonth()+1} 月 ${next.getUTCDate()} 日`)
  process.env.TZ='UTC';await h.state.refresh();assert.equal(h.state.teacherAdjusted.value,`${m} 月 ${d} 日`)
  assert.ok((await rendered(h.state)).includes(`老师在 ${m} 月 ${d} 日调整了你的计划`));h.dispose()
  const types=vocabularyTypes(),now=Date.parse('2026-10-15T00:00:00Z')
  assert.equal(types.teacherAdjustedDay('2026-10-08T00:00:00Z',7,now),'10 月 8 日');assert.equal(types.teacherAdjustedDay('2026-10-07T23:59:59Z',7,now),'')
  assert.equal(types.teacherAdjustedDay('2026-10-07T23:59:59Z',undefined,now),'10 月 7 日');assert.equal(types.teacherAdjustedDay('2026-10-15T08:00:00+08:00',7,now),'10 月 15 日')
 }finally{if(original===undefined)delete process.env.TZ;else process.env.TZ=original}
})
test('free review never shows the teacher notice',async()=>{
 const h=harness(free);await flush();const html=await rendered(h.state);assert.match(html,/自由复习/);assert.equal(h.state.teacherAdjusted.value,'');assert.doesNotMatch(html,/调整了你的计划/);h.dispose()
})
for(const action of ['switch','logout','dispose'])test(`teacher notice clears on ${action} and a late old-student snapshot cannot restore it`,async()=>{
 let hold=false,resolve;const pending=new Promise(r=>resolve=r)
 const h=harness((url,o)=>url.includes('/today?')?(hold?pending:response({...snapshot(),teacherAdjustedAt:url.includes('student-a')?daysAgo(1):null})):basic(url,o));await flush()
 assert.match(await rendered(h.state),/调整了你的计划/)
 hold=true;const op=h.state.refresh();await flush();hold=false
 if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose();await flush()
 resolve(response({...snapshot(),teacherAdjustedAt:daysAgo(1)}));await op;await flush()
 assert.equal(h.state.teacherAdjusted.value,'');assert.doesNotMatch(await rendered(h.state),/调整了你的计划/)
 if(action==='switch')assert.equal(h.state.today.value.teacherAdjustedAt,null);else assert.equal(h.state.today.value,null);h.dispose()
})


const audioResult = (locale='en-GB', status='ready') => ({locale,status,url:status==='missing'?null:'https://audio.invalid/pronunciation.mp3?signature=fixture-secret',expiresAt:status==='missing'?null:'2030-01-01T12:00:00Z'})
const isAudio = url => url.includes('/audio?')
for(const freeMode of [false,true])for(const direction of ['EnglishToChinese','ChineseToEnglish'])for(const outcome of ['Correct','Wrong','Unknown'])test(`audio ${freeMode?'free':'daily'} ${direction} ${outcome} once-only automatic and manual locale playback`,async()=>{
 const h=harness((url,o)=>isAudio(url)?response(audioResult(new URL('http://fixture'+url).searchParams.get('locale'))):url.includes('/next?')?response({status:'question',question:{...question,direction,kind:freeMode?'Review':'New'}}):url.includes('/answer?')?response(score(outcome)):(freeMode?free:basic)(url,o))
 // English prompts are read on display; Chinese prompts wait for the score.
 await flush();await h.state.start('new');assert.equal(h.requests.filter(r=>isAudio(r.url)).length,direction==='EnglishToChinese'?1:0)
 let html=await rendered(h.state)
 if(direction==='EnglishToChinese')assert.match(html,/aria-label="播放英音"/)
 else {assert.doesNotMatch(html,/播放英音|播放美音/);assert.match(html,/<div class="audio-row reserved" aria-hidden="true"><\/div>/);await h.state.playAudio('en-GB');assert.equal(h.requests.filter(r=>isAudio(r.url)).length,0)}
 await h.state.answer(outcome==='Unknown'?null:outcome==='Wrong'?'b':'a')
 html=await rendered(h.state);assert.match(html,/aria-label="播放英音"/);assert.doesNotMatch(html,/audio-row reserved/);assert.doesNotMatch(html,banner)
 if(outcome==='Wrong')assert.match(html,/aria-label="你的选择"/);else assert.doesNotMatch(html,/aria-label="你的选择"/)
 assert.equal(h.requests.filter(r=>isAudio(r.url)).length,1);assert.ok(h.requests.filter(r=>isAudio(r.url))[0].url.endsWith('locale=en-US'))
 const answers=h.requests.filter(r=>r.url.includes('/answer?')).length,nexts=h.requests.filter(r=>r.url.includes('/next?')).length
 for(const locale of ['en-GB','en-US','en-GB'])await h.state.playAudio(locale)
 assert.deepEqual(h.requests.filter(r=>isAudio(r.url)).map(r=>new URL('http://fixture'+r.url).searchParams.get('locale')),['en-US','en-GB','en-US','en-GB'])
 assert.equal(h.audio.length,4);assert.equal(h.audio[0].src,'');assert.equal(h.audio[0].pauseCount,1);assert.equal(h.audio[3].playCount,1)
 assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,answers);assert.equal(h.requests.filter(r=>r.url.includes('/next?')).length,nexts)
 assert.equal(h.storage.length,0);assert.equal(h.logs.length,0);h.dispose();assert.equal(h.audio[3].src,'')
})
test('English audio on display, before scoring and after expiry, stale playback, and the next prompt reads again',async()=>{
 const h=harness((url,o)=>isAudio(url)?response(audioResult(new URL('http://fixture'+url).searchParams.get('locale'),'stale')):url.includes('/answer?')?response(null,410,'VOCAB_QUESTION_EXPIRED'):basic(url,o));await flush();await h.state.start('new')
 assert.equal(h.audio[0].playCount,1);await h.state.playAudio('en-GB');assert.equal(h.audio[0].src,'');assert.equal(h.audio[1].playCount,1)
 await h.state.answer('b');assert.equal(h.state.expired.value,true);assert.match(await rendered(h.state),/播放英音/);await h.state.playAudio('en-GB');assert.equal(h.audio.length,3)
 await h.state.next();assert.equal(h.audio[2].src,'');assert.equal(h.requests.filter(r=>isAudio(r.url)).length,4);assert.ok(h.requests.filter(r=>isAudio(r.url)).at(-1).url.endsWith('locale=en-US'));h.dispose()
})
for(const failure of ['missing','409','503','404','network','play','media'])test(`audio ${failure} gives temporary accessible feedback without changing learning`,async()=>{
 const h=harness((url,o)=>isAudio(url)?failure==='network'?Promise.reject(Error('private')):response(audioResult('en-GB',failure==='missing'?'missing':'ready'),['409','503','404'].includes(failure)?Number(failure):200):basic(url,o),failure==='play'?{play:()=>Promise.reject(Error('NotAllowedError'))}:{})
 await flush();await h.state.start('new');await h.state.playAudio('en-GB');if(failure==='media')h.audio[0].onerror()
 assert.equal(h.state.audioMessage.value,failure==='missing'?'暂无发音':'发音暂不可用');assert.match(await rendered(h.state),/aria-live="polite"/)
 assert.equal(h.state.error.value,'');assert.equal(h.state.loading.value,false)
 assert.equal(h.timers.size,1);[...h.timers.values()][0]();assert.equal(h.state.audioMessage.value,'')
 await h.state.answer('a');await h.state.next();assert.equal(h.state.result.value,null);assert.equal(h.storage.length,0);assert.equal(h.logs.length,0);h.dispose()
})
for(const action of ['next','switch','logout','dispose'])test(`audio ${action} aborts pending response and releases player, ignores late callbacks`,async()=>{
 let resolve,delay=false;const pending=new Promise(r=>resolve=r)
 const h=harness((url,o)=>isAudio(url)?delay?pending:response(audioResult()):basic(url,o));await flush();await h.state.start('new');await h.state.playAudio('en-GB')
 const old=h.audio[0],lateError=old.onerror;delay=true;const op=h.state.playAudio('en-GB');await flush();const req=h.requests.filter(r=>isAudio(r.url)).at(-1)
 if(action==='next'){await h.state.answer('a');await h.state.next()}else if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose()
 await flush();assert.equal(req.options.signal.aborted,true);assert.equal(old.src,'');assert.ok(old.pauseCount);assert.ok(old.loadCount)
 resolve(response(audioResult()));await op;lateError();assert.equal(h.audio.length,1);assert.equal(h.state.audioMessage.value,'');h.dispose()
})
test('only last audio click plays; loading one locale keeps the other and learning enabled',async()=>{
 let firstResolve,answerResolve;const first=new Promise(r=>firstResolve=r),answer=new Promise(r=>answerResolve=r)
 const h=harness((url,o)=>isAudio(url)?url.endsWith('en-GB')?first:response(audioResult('en-US')):url.includes('/answer?')?answer:basic(url,o));await flush();await h.state.start('new')
 const op=h.state.playAudio('en-GB');await flush();assert.equal(h.state.loading.value,false);assert.equal(h.state.audioLoading.value,'en-GB')
 let html=await rendered(h.state);assert.match(html,/aria-label="播放英音" aria-disabled="true"/);assert.doesNotMatch(html,/aria-label="播放美音" aria-disabled|aria-label="播放.音" disabled/)
 const scoring=h.state.answer('a');await flush();assert.equal(h.state.loading.value,true)
 await h.state.playAudio('en-US');firstResolve(response(audioResult()));await op;assert.equal(h.audio.length,2);assert.equal(h.audio[0].src,'');assert.equal(h.requests.filter(r=>isAudio(r.url))[1].options.signal.aborted,true)
 answerResolve(response(score('Correct')));await scoring;await h.state.next();assert.equal(h.audio[1].src,'');h.dispose()
})
for(const action of ['click','next','switch','logout','dispose'])test(`late play rejection after ${action} cannot show obsolete feedback`,async()=>{
 let reject;const play=new Promise((_,r)=>reject=r);let held=true
 const h=harness((url,o)=>isAudio(url)?response(audioResult(new URL('http://fixture'+url).searchParams.get('locale'))):basic(url,o),{play:()=>held?play:Promise.resolve()})
 await flush();await h.state.start('new');const pending=h.state.playAudio('en-GB');await flush();held=false
 if(action==='click')await h.state.playAudio('en-US');else if(action==='next'){await h.state.answer('a');await h.state.next()}else if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose()
 await flush();reject(Error('private signed media failure'));await pending;assert.equal(h.state.audioMessage.value,'');assert.equal(h.logs.length,0);h.dispose()
})
test('audio during next is stopped when new question replaces the still-visible scored card',async()=>{
 let resolve,delay=false;const pending=new Promise(r=>resolve=r)
 const h=harness((url,o)=>isAudio(url)?response(audioResult(new URL('http://fixture'+url).searchParams.get('locale'))):delay&&url.includes('/next?')?pending:basic(url,o));await flush();await h.state.start('new');await h.state.answer('a');delay=true
 const next=h.state.next();await flush();await h.state.playAudio('en-GB');assert.equal(h.audio.length,2)
 resolve(response({status:'question',question:{...question,id:'replacement'}}));await next;assert.equal(h.audio[1].src,'');h.dispose()
})

// Mount the real SFC on a small in-memory host. Vue owns the refs, render updates and
// lifecycle; only native element focus/selection/scroll and browser events are replaced.
function learningUI(h) {
 const document={activeElement:null},listeners=new Map(),viewport=new Map(),scrolls=[]
 const browser={addEventListener:(name,fn)=>listeners.set(name,fn),removeEventListener:name=>listeners.delete(name),visualViewport:{height:667,offsetTop:0,addEventListener:(name,fn)=>viewport.set(name,fn),removeEventListener:name=>viewport.delete(name)}}
 const source=fs.readFileSync(path.join(root,'src/user_portal/frontend/src/components/VocabularyLearning.vue'),'utf8')
 // This renderer has no HTML parser, so static blocks must stay ordinary nodes instead of one inserted string.
 const parsed=compiler.parse(source),script=compiler.compileScript(parsed.descriptor,{id:'learning-input',inlineTemplate:true,templateOptions:{compilerOptions:{hoistStatic:false}}})
 const code=ts.transpileModule(script.content,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 const context=vm.createContext({exports:{},setTimeout,clearTimeout,window:browser,document,console:{warn:(...v)=>h.logs.push(v),error:(...v)=>h.logs.push(v),log:(...v)=>h.logs.push(v)}})
 vm.runInContext(`(function(require,exports){${code}\n})`,context)(name=>name==='vue'?vue:name.endsWith('/CloseButton.vue')?closeModule.exports:{useBackToClose:()=>{},useRepeatedTapGuard:()=>{},useVocabularyLearning:()=>h.state,useUnitPractice:()=>({page:'closed'}),useMediaQuery:()=>vue.ref(false),DESKTOP_QUERY:'',usePortalSkin:()=>({skin:vue.ref('paper'),setSkin(){}})},context.exports)
 const make=(tag,text='')=>vue.markRaw({tag,text,props:{},children:[],parent:null,value:'',selected:0,focus(){if(this.props.disabled)return;document.activeElement=this;this.props.onFocus?.({target:this})},blur(){if(document.activeElement===this)document.activeElement=null},select(){this.selected++},scrollIntoView(options){scrolls.push({tag:this.tag,options})},contains(node){return this===node||this.children.some(child=>child.contains(node))}})
 const body=make('body')
 const renderer=vue.createRenderer({
  createElement:tag=>make(tag),createText:text=>make('#text',text),createComment:text=>make('#comment',text),
  setText:(node,text)=>node.text=text,setElementText:(node,text)=>{node.text=text;node.children=[]},
  patchProp:(node,key,old,value)=>{node.props[key]=value;if(key==='value')node.value=value},
  insert:(node,parent,anchor=null)=>{if(node.parent){const i=node.parent.children.indexOf(node);if(i>=0)node.parent.children.splice(i,1)}node.parent=parent;const i=anchor?parent.children.indexOf(anchor):-1;if(i<0)parent.children.push(node);else parent.children.splice(i,0,node)},
  remove:node=>{const i=node.parent?.children.indexOf(node);if(i>=0)node.parent.children.splice(i,1);node.parent=null},
  parentNode:node=>node.parent,nextSibling:node=>node.parent?.children[node.parent.children.indexOf(node)+1]??null,
  querySelector:selector=>selector==='body'?body:null,
 })
 const container=make('app');body.children.push(container);container.parent=body
 const app=renderer.createApp(context.exports.default);app.mount(container)
 const all=()=>{const out=[];const visit=node=>{out.push(node);node.children.forEach(visit)};visit(body);return out}
 const text=node=>node.text+node.children.map(text).join('')
 const event=(node,extra={})=>({target:node,isComposing:false,preventDefault(){this.prevented=true},stopPropagation(){this.stopped=true},...extra})
 return {body,container,document,listeners,viewport,visual:browser.visualViewport,scrolls,all,text,inputs:()=>all().filter(node=>node.tag==='input'),button:label=>all().find(node=>node.tag==='button'&&text(node)===label),
  input(index,value,extra={}){const node=this.inputs()[index];node.value=value;node.props.onInput(event(node,extra))},
  paste(index,value){const node=this.inputs()[index],e=event(node,{clipboardData:{getData:()=>value}});node.props.onPaste(e);return e},
  key(index,key,extra={}){const node=this.inputs()[index],e=event(node,{key,...extra});node.props.onKeydown(e);return e},
  start(index){const node=this.inputs()[index];node.props.onCompositionstart(event(node))},
  end(index,value,data=value){const node=this.inputs()[index];node.value=value;node.props.onCompositionend(event(node,{data}))},
  click(label){const node=this.button(label);assert.ok(node,label);if(!node.props.disabled)return node.props.onClick()},
  global(key,extra={}){const e=event(null,{key,...extra});listeners.get('keydown')?.(e);return e},
  dispose(){app.unmount()}}
}
const fillQuestion={id:'fill-question',kind:'Review',direction:'FillLetters',prompt:'交谈；会话',pattern:['c','o',null,'v',null,'r',null,'a',null,'i',null,'n'],expiresAt:'2030-01-01T12:00:00Z'}
const fillScore=(result='Correct',word='conversation')=>({questionId:fillQuestion.id,result,correctOptionId:null,correctWord:word,rating:result==='Correct'?'Good':'Again',dueAt:'2030-01-01T12:00:00Z'})
const fillFetch=(url,o)=>isAudio(url)?response(audioResult(new URL('http://fixture'+url).searchParams.get('locale'))):url.includes('/next?')?response({status:'question',question:fillQuestion}):url.includes('/answer?')?response(fillScore(JSON.parse(o.body).unknown?'Unknown':'Correct')):basic(url,o)
for(const direction of ['EnglishToChinese','ChineseToEnglish','FillLetters'])test(`${direction} layer escapes the portal container; next and exit work, unmount clears the overlay`,async()=>{
 let issued=0
 const h=harness((url,o)=>url.includes('/next?')?response({status:'question',question:{...(direction==='FillLetters'?fillQuestion:question),direction,id:`question-${++issued}`}}):url.includes('/answer?')?response(direction==='FillLetters'?fillScore('Unknown'):score('Unknown')):basic(url,o))
 const ui=learningUI(h),study=()=>ui.all().find(node=>node.props.class==='study')
 await flush();assert.equal(study(),undefined)
 await h.state.start('review');await flush()
 const overlay=study();assert.equal(overlay.parent===ui.body,true);assert.equal(ui.container.contains(overlay),false)
 const exit=ui.all().find(node=>node.props['aria-label']==='退出背单词')
 assert.ok(overlay.contains(exit));assert.ok(overlay.contains(ui.button('不认识')))
 await ui.click('不认识');await flush();assert.ok(overlay.contains(ui.button('下一题')))
 await ui.click('下一题');await flush();assert.equal(h.state.question.value.id,'question-2');assert.equal(study()===overlay,true)
 exit.props.onClick();await flush();assert.equal(study(),undefined);assert.equal(overlay.parent,null)
 await h.state.start('review');await flush();assert.equal(study().parent===ui.body,true)
 ui.dispose();assert.equal(study(),undefined);assert.equal(ui.body.children.length,1);assert.equal(h.logs.length,0);h.dispose()
})
test('fill real SFC renders visible scalar pattern, blank accessibility and initial focus; submit starts disabled',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush()
 assert.match(ui.text(ui.all()[0]),/填写缺少的字母|交谈；会话/);assert.equal(ui.inputs().length,5);assert.equal(ui.document.activeElement,ui.inputs()[0]);assert.ok(ui.inputs()[0].selected)
 for(const [index,input] of ui.inputs().entries()){
  assert.equal(input.props['aria-label'],`第 1 个词，第 ${index+1} 个空，共 5 个`)
  for(const key of ['autocomplete','autocapitalize','autocorrect'])assert.equal(input.props[key],'off')
  assert.equal(input.props.spellcheck,false);assert.equal(input.props.inputmode,'text');assert.equal(input.props.enterkeyhint,'done');assert.equal('maxlength' in input.props,false)
 }
 assert.equal(ui.button('提交').props.disabled,true);assert.equal(ui.all().find(n=>n.tag==='h3').props.lang,'zh')
 assert.doesNotMatch(ui.text(ui.all()[0]),/conversation|正确单词|不认识不扣分/);assert.equal(ui.scrolls.length,0)
 assert.ok(ui.button('不认识').props.class.includes('half'));assert.ok(ui.all().some(n=>n.props.class==='audio-row reserved'))
 ui.dispose();h.dispose()
})
test('fill typing, nonletters, supplementary scalar, empty backspace and paste use actual input handlers',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush()
 ui.input(0,'1-🦊');await flush();assert.equal(h.state.letters.value[0],'');assert.equal(ui.inputs()[0].value,'')
 ui.input(0,'𐐨');await flush();assert.equal(h.state.letters.value[0],'𐐨');assert.equal(ui.document.activeElement,ui.inputs()[1]);assert.equal(ui.inputs()[0].value,'𐐨')
 const back=ui.key(1,'Backspace');await flush();assert.equal(back.prevented,true);assert.equal(h.state.letters.value[0],'');assert.equal(ui.document.activeElement,ui.inputs()[0])
 const paste=ui.paste(0,'N1 E-𐐨🦊To!overflow');await flush();assert.equal(paste.prevented,true);assert.deepEqual([...h.state.letters.value],['N','E','𐐨','T','o']);assert.equal(ui.document.activeElement,ui.inputs()[4]);assert.equal(ui.button('提交').props.disabled,false)
 ui.input(2,'');await flush();assert.equal(ui.button('提交').props.disabled,true);ui.key(2,'Enter');await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 ui.dispose();h.dispose()
})
test('fill composition defers input and suppresses Enter, shortcuts and unknown until compositionend',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush();ui.paste(0,'Nesto');await flush()
 ui.start(0);ui.input(0,'拼音',{isComposing:true});ui.key(0,'Enter',{isComposing:true});ui.global('Enter',{isComposing:true});ui.global('1');await h.state.answer(null);await h.state.submitLetters();await flush()
 assert.equal(h.state.composing.value,true);assert.equal(h.state.letters.value[0],'N');assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 ui.end(0,'𐐨');await flush();assert.equal(h.state.composing.value,false);assert.equal(h.state.letters.value[0],'𐐨');assert.equal(ui.inputs()[0].value,'𐐨');assert.equal(ui.document.activeElement,ui.inputs()[1])
 ui.key(1,'Enter',{keyCode:229});ui.global('Enter',{keyCode:229});await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 ui.dispose();h.dispose()
})
test('fill leaves a composing Latin keystroke in its blank until compositionend; typing over a letter replaces it',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush()
 // Moving focus mid-composition made WeChat commit the same keystroke into the next blank too.
 ui.start(0);ui.input(0,'n',{isComposing:true});await flush()
 assert.equal(h.state.letters.value[0],'');assert.equal(h.state.composing.value,true);assert.equal(ui.document.activeElement,ui.inputs()[0])
 ui.end(0,'n');await flush();assert.deepEqual([...h.state.letters.value],['n','','','','']);assert.equal(h.state.composing.value,false);assert.equal(ui.document.activeElement,ui.inputs()[1])
 ui.inputs()[0].focus();ui.input(0,'nx',{data:'x'});await flush();assert.equal(h.state.letters.value[0],'x');assert.equal(ui.inputs()[0].value,'x');assert.equal(ui.document.activeElement,ui.inputs()[1])
 ui.dispose();h.dispose()
})
test('fill exact original-case request, duplicate click and network retry preserve the complete immutable action',async()=>{
 let resolve,hold=true;const pending=new Promise(r=>resolve=r)
 const h=harness((url,o)=>url.includes('/answer?')&&hold?pending:fillFetch(url,o)),ui=learningUI(h);await flush();await h.state.start('new');await flush();ui.paste(0,'NeStO');await flush()
 const op=ui.click('提交');await ui.click('提交');await h.state.submitLetters();await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1);assert.ok(ui.inputs().every(n=>n.props.disabled));assert.equal(ui.button('提交').props.disabled,true);assert.equal(ui.button('不认识').props.disabled,true)
 ui.input(0,'x');resolve(response(null,503));await op;await flush();hold=false;await h.state.retry();await flush()
 const calls=h.requests.filter(r=>r.url.includes('/answer?')),body=JSON.parse(calls[0].options.body)
 assert.deepEqual(Object.keys(body).sort(),['elapsedMs','letters','localDate','tzOffsetMinutes']);assert.deepEqual(body.letters,['N','e','S','t','O']);assert.match(body.localDate,/^\d{4}-\d{2}-\d{2}$/);assert.ok(body.elapsedMs>=0&&body.elapsedMs<=86400000);assert.ok(body.tzOffsetMinutes>=-720&&body.tzOffsetMinutes<=840);assert.equal(calls[0].options.body,calls[1].options.body)
 assert.equal(h.state.result.value.result,'Correct');assert.ok(ui.inputs().every(n=>n.props.disabled));assert.equal(ui.inputs().filter(n=>n.props.class.includes('correct')).length,5);assert.match(ui.text(ui.all()[0]),/正确单词：conversation/);assert.doesNotMatch(ui.text(ui.all()[0]),banner)
 assert.equal(h.storage.length,0);assert.equal(h.logs.length,0);ui.dispose();h.dispose()
})
for(const [typed,expected,equal] of [['𐐨','𐐀',true],['ᾀ','ᾈ',true],['ß','ẞ',false],['ß','ß',true],['ı','I',false],['ſ','S',true]])test(`fill scalar marking ${typed}/${expected} matches invariant simple uppercase`,async()=>{
 const q={...fillQuestion,pattern:['a',null,'-','𐐀',' ',"'"]}
 const h=harness((url,o)=>url.includes('/next?')?response({status:'question',question:q}):url.includes('/answer?')?response(fillScore(equal?'Correct':'Wrong',`a${expected}-𐐀 '`)):fillFetch(url,o)),ui=learningUI(h)
 await flush();await h.state.start('new');await flush();assert.equal(ui.inputs().length,1);assert.equal(ui.all().filter(n=>n.props.class?.split(' ').includes('visible-letter')).map(ui.text).join(''),"a-𐐀'")
 ui.input(0,typed);await flush();await ui.click('提交');await flush();assert.ok(ui.inputs()[0].props.class.includes(equal?'correct':'wrong'));assert[equal&&typed===expected?'doesNotMatch':'match'](ui.text(ui.all()[0]),/正确单词：/);assert.doesNotMatch(ui.text(ui.all()[0]),banner)
 ui.dispose();h.dispose()
})
test('an exactly correct fill shows no separate correct word, a case-only difference still does',async()=>{
 for(const [typed,shown] of [['nesto',false],['NESTO',true]]){
  const h=harness((url,o)=>url.includes('/answer?')?response(fillScore('Correct')):fillFetch(url,o)),ui=learningUI(h)
  await flush();await h.state.start('new');await flush();ui.paste(0,typed);await flush();await ui.click('提交');await flush()
  assert.equal(h.state.result.value.result,'Correct');assert.ok(ui.button('下一题'))
  assert[shown?'match':'doesNotMatch'](ui.text(ui.all()[0]),/正确单词：conversation/)
  ui.dispose();h.dispose()
 }
})
for(const freeMode of [false,true])for(const result of ['Correct','Wrong','Unknown'])test(`fill ${freeMode?'free':'daily'} ${result}: unknown action, audio unlock and result remain server owned`,async()=>{
 const h=harness((url,o)=>url.includes('/today?')&&freeMode?response(null,404,'VOCAB_PLAN_NOT_FOUND'):url.includes('/answer?')?response(fillScore(result)):fillFetch(url,o)),ui=learningUI(h)
 await flush();await h.state.start('new');await flush();await h.state.playAudio('en-GB');assert.equal(h.requests.filter(r=>isAudio(r.url)).length,0);assert.doesNotMatch(ui.text(ui.all()[0]),/正确答案读音/)
 if(result==='Unknown'){ui.paste(0,'Nesto');await flush();await ui.click('不认识')}else{ui.paste(0,result==='Wrong'?'Xesto':'Nesto');await flush();await ui.click('提交')}await flush()
 if(result==='Unknown')assert(h.state.letters.value.every(letter=>letter===''))
 assert.equal(JSON.parse(h.requests.find(r=>r.url.includes('/answer?')).options.body).unknown,result==='Unknown'?true:undefined)
 assert.match(ui.text(ui.all()[0]),/正确单词：conversation/);assert.ok(ui.button('下一题'));assert.equal(ui.button('提交'),undefined);assert.equal(h.state.result.value.result,result)
 assert.equal(h.audio.length,1);assert.equal(h.audio[0].playCount,1);assert.ok(h.requests.filter(r=>isAudio(r.url))[0].url.endsWith('locale=en-US'));await h.state.playAudio('en-GB');assert.equal(h.audio.length,2);assert.equal(h.audio[1].playCount,1)
 assert.equal(h.storage.length,0);assert.equal(h.logs.length,0);ui.dispose();h.dispose();assert.equal(h.audio[0].src,'')
})
test('fill number shortcuts are inert; Enter on a full input submits once and scored Enter gets a clear new question',async()=>{
 let issued=0;const h=harness((url,o)=>url.includes('/next?')?response({status:'question',question:{...fillQuestion,id:'fill-'+(++issued)}}):fillFetch(url,o)),ui=learningUI(h)
 await flush();await h.state.start('new');await flush();for(const key of ['1','2','3','4']){assert.equal(h.state.shortcut(key),false);ui.global(key)}ui.global('Enter');await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 ui.paste(0,'Nesto');await flush();const enter=ui.key(4,'Enter');assert.equal(enter.prevented,true);assert.equal(enter.stopped,true);await flush();assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1)
 ui.global('Enter');await flush();assert.equal(issued,2);assert.deepEqual([...h.state.letters.value],['','','','','']);assert.equal(h.state.result.value,null);assert.equal(ui.document.activeElement,ui.inputs()[0]);ui.dispose();h.dispose()
})
for(const action of ['switch','logout','dispose'])test(`fill ${action} clears letters/composition and refuses a late scored word`,async()=>{
 let resolve;const pending=new Promise(r=>resolve=r);const h=harness((url,o)=>url.includes('/answer?')?pending:fillFetch(url,o)),ui=learningUI(h)
 await flush();await h.state.start('new');await flush();ui.paste(0,'NeStO');await flush();const op=ui.click('提交');await flush()
 if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else{ui.dispose();h.dispose()}await flush()
 assert.deepEqual([...h.state.letters.value],[]);assert.equal(h.state.composing.value,false);resolve(response(fillScore('Wrong','STALEWORDCANARY')));await op;await flush();assert.equal(h.state.result.value,null);assert.doesNotMatch(ui.text(ui.all()[0]),/STALEWORDCANARY/);assert.equal(h.storage.length,0);assert.equal(h.logs.length,0);ui.dispose();h.dispose()
})
test('fill layer follows the visual viewport so the fixed submit stays above the keyboard; listeners removed on unmount',async()=>{
 let issued=0;const h=harness((url,o)=>url.includes('/next?')?response({status:'question',question:++issued===1?fillQuestion:{...question,id:'choice'}}):fillFetch(url,o)),ui=learningUI(h);await flush()
 await h.state.start('new');await flush();const study=()=>ui.all().find(n=>n.props.class==='study')
 assert.deepEqual({...study().props.style},{top:'0px',bottom:'auto',height:'667px'})
 assert.equal(study().props['data-compact-fill'],undefined)
 ui.visual.height=380;ui.visual.offsetTop=120;ui.viewport.get('resize')();await flush();assert.deepEqual({...study().props.style},{top:'120px',bottom:'auto',height:'380px'})
 assert.equal(study().props['data-compact-fill'],true)
 ui.visual.offsetTop=60;ui.viewport.get('scroll')();await flush();assert.equal(study().props.style.top,'60px');assert.equal(ui.scrolls.length,0)
 await ui.click('不认识');await flush();await ui.click('下一题');await flush();assert.equal(h.state.question.value.id,'choice');assert.equal(study().props.style,undefined)
 assert.equal(study().props['data-compact-fill'],undefined)
 ui.dispose();assert.equal(ui.viewport.size,0);assert.equal(ui.listeners.size,0);h.dispose()
})
test('Esc exits from the layer and from a letter input; numbers and Enter stay inert in inputs',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush()
 const todays=h.requests.filter(r=>r.url.includes('/today?')).length,esc=ui.global('Escape');assert.equal(esc.prevented,true);await flush()
 assert.equal(h.state.studying.value,false);assert.equal(ui.all().some(n=>n.props.class==='study'),false);assert.equal(h.requests.filter(r=>r.url.includes('/today?')).length,todays+1);assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,0)
 await h.state.start('new');await flush();ui.global('Escape',{isComposing:true});await flush();assert.equal(h.state.studying.value,true)
 ui.all().find(n=>n.props['aria-label']==='退出背单词').props.onClick();await flush();assert.equal(h.state.studying.value,false);ui.dispose();h.dispose()
})

for (const free of [false, true]) test(`phrase ${free ? 'free' : 'daily'} keeps blank order and original scoring positions across words`, async () => {
 const word='look forward to',positions=[1,2,6,8,10,14],q={...fillQuestion,pattern:Array.from(word).map((letter,index)=>positions.includes(index)?null:letter)}
 const h=harness((url,o)=>url.includes('/today?')&&free?response(null,404,'VOCAB_PLAN_NOT_FOUND'):url.includes('/next?')?response({status:'question',question:q}):url.includes('/answer?')?response(fillScore('Correct',word)):fillFetch(url,o)),ui=learningUI(h)
 await flush();await h.state.start('review');await flush()
 const groups=ui.all().filter(node=>node.props.class==='letter-group')
 assert.equal(groups.length,3);assert.deepEqual(groups.map(node=>node.props['aria-label']),['第 1 个词','第 2 个词','第 3 个词'])
 assert.doesNotMatch(ui.text(ui.all()[0]),/填写缺少的字母|短语 ·|每组是一个词/)
 assert.equal(ui.inputs()[2].props['aria-label'],'第 2 个词，第 1 个空，共 3 个')
 ui.input(0,'O');ui.input(1,'o');await flush();assert.equal(ui.document.activeElement,ui.inputs()[2])
 ui.key(2,'Backspace');await flush();assert.equal(h.state.letters.value[1],'');assert.equal(ui.document.activeElement,ui.inputs()[1])
 ui.paste(0,'O o O w R o');await flush();await ui.click('提交');await flush()
 assert.deepEqual(JSON.parse(h.requests.find(row=>row.url.includes('/answer?')).options.body).letters,['O','o','O','w','R','o'])
 assert.equal(ui.inputs().filter(node=>node.props.class.includes('correct')).length,6)
 assert.match(ui.text(ui.all()[0]),/正确单词：look forward to/)
 ui.dispose();h.dispose()
})
test('phrase whitespace grouping preserves punctuation, supplementary letters and original pattern positions',async()=>{
 const word=" \ta𐐨-b\u00a0don't  ",positions=[3,8],q={...fillQuestion,pattern:Array.from(word).map((letter,index)=>positions.includes(index)?null:letter)}
 const h=harness((url,o)=>url.includes('/next?')?response({status:'question',question:q}):url.includes('/answer?')?response(fillScore('Correct',word)):fillFetch(url,o)),ui=learningUI(h)
 await flush();await h.state.start('review');await flush()
 const groups=ui.all().filter(node=>node.props.class==='letter-group');assert.equal(groups.length,2)
 assert.equal(ui.text(groups[0]),'a-b');assert.equal(ui.text(groups[1]),"dn't")
 ui.paste(0,'𐐀O');await flush();await ui.click('提交');await flush()
 assert.equal(ui.inputs().filter(node=>node.props.class.includes('correct')).length,2)
 ui.dispose();h.dispose()
})

// Scored pronunciation shares the production manual player but never owns its feedback.
const audioCalls = h => h.requests.filter(r=>isAudio(r.url))
const readyAudio = url => response(audioResult(new URL('http://fixture'+url).searchParams.get('locale')))
const blocked = () => Promise.reject(Object.assign(Error('blocked'),{name:'NotAllowedError'}))
// Chinese prompts keep pronunciation until the score, so they exercise the scored attempt.
const scoredQuestion = {...question,direction:'ChineseToEnglish'}
const scoredBasic = (url,o) => url.includes('/questions/next?')?response({status:'question',question:scoredQuestion}):basic(url,o)
test('English prompt reads en-US once on display; scoring retries only a browser refusal, once',async()=>{
 for(const outcome of ['played','missing','refused']){
  const h=harness((url,o)=>isAudio(url)?response(audioResult('en-US',outcome==='missing'?'missing':'ready')):basic(url,o),{play:()=>outcome==='refused'?blocked():Promise.resolve()})
  await flush();await h.state.start('new');await flush()
  assert.equal(audioCalls(h).length,1,outcome);assert.ok(audioCalls(h)[0].url.endsWith('locale=en-US'));assert.equal(h.state.result.value,null);assert.equal(h.state.audioMessage.value,'')
  if(outcome!=='missing')assert.equal(h.audio[0].playCount,1)
  await h.state.answer('a');await flush();assert.equal(audioCalls(h).length,outcome==='refused'?2:1,outcome)
  await h.state.refresh();await flush();assert.equal(audioCalls(h).length,outcome==='refused'?2:1,outcome);assert.equal(h.state.audioMessage.value,'');assert.equal(h.timers.size,0)
  assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1);h.dispose()
 }
})
test('answering during a pending English prompt keeps it playing without a second request',async()=>{
 for(const phase of ['link','play']){
  let settle;const pending=new Promise(r=>settle=r)
  const h=harness((url,o)=>isAudio(url)?phase==='link'?pending:readyAudio(url):basic(url,o),{play:()=>phase==='play'?pending:Promise.resolve()})
  await flush();await h.state.start('new');await flush();const prompt=audioCalls(h)[0]
  await h.state.answer('a');await flush();assert.equal(audioCalls(h).length,1);assert.equal(prompt.options.signal.aborted,false);assert.equal(h.state.result.value.result,'Correct')
  settle(phase==='link'?readyAudio(prompt.url):undefined);await flush()
  assert.equal(h.audio.length,1);assert.equal(h.audio[0].playCount,1);assert.notEqual(h.audio[0].src,'');assert.equal(audioCalls(h).length,1);h.dispose()
 }
})
test('a prompt refusal settling after the score retries once; a later failed manual click adds no automatic play',async()=>{
 let refuse;const pending=new Promise((_,r)=>refuse=r)
 const h=harness((url,o)=>isAudio(url)?url.endsWith('en-GB')?response(null,503):readyAudio(url):basic(url,o),{play:audio=>h.audio.indexOf(audio)===0?pending:Promise.resolve()})
 await flush();await h.state.start('new');await flush();await h.state.answer('a');await flush();assert.equal(audioCalls(h).length,1)
 refuse(Object.assign(Error('blocked'),{name:'NotAllowedError'}));await flush()
 assert.equal(audioCalls(h).length,2);assert.ok(audioCalls(h)[1].url.endsWith('locale=en-US'));assert.equal(h.audio[1].playCount,1);assert.equal(h.state.audioMessage.value,'')
 await h.state.playAudio('en-GB');await flush();assert.equal(h.state.audioMessage.value,'发音暂不可用');assert.equal(audioCalls(h).length,3)
 assert.deepEqual(audioCalls(h).map(r=>new URL('http://fixture'+r.url).searchParams.get('locale')),['en-US','en-US','en-GB']);h.dispose()
})
for(const name of ['NotSupportedError','AbortError'])test(`a prompt play rejection of ${name} is not an autoplay refusal and gets no scored retry`,async()=>{
 const h=harness((url,o)=>isAudio(url)?readyAudio(url):basic(url,o),{play:audio=>h.audio.indexOf(audio)===0?Promise.reject(Object.assign(Error('media'),{name})):Promise.resolve()})
 await flush();await h.state.start('new');await flush();assert.equal(audioCalls(h).length,1)
 await h.state.answer('a');await flush();assert.equal(audioCalls(h).length,1);assert.equal(h.state.audioMessage.value,'');assert.equal(h.timers.size,0);h.dispose()
})
test('automatic request begins at committed score before snapshot, and snapshot/failed next retries neither play nor rescore',async()=>{
 let resolveSnapshot,hold=false,failNext=false;const pending=new Promise(r=>resolveSnapshot=r)
 const h=harness((url,o)=>isAudio(url)?readyAudio(url):hold&&url.includes('/today?')?pending:failNext&&url.includes('/next?')?response(null,503):scoredBasic(url,o))
 await flush();await h.state.start('new');hold=true;const scoring=h.state.answer('a');await flush()
 assert.equal(h.state.result.value.result,'Correct');assert.equal(h.state.loading.value,true);assert.equal(audioCalls(h).length,1);assert.equal(h.audio[0].playCount,1)
 resolveSnapshot(response(null,503));await scoring;assert.ok(h.state.error.value);hold=false;await h.state.retry()
 failNext=true;await h.state.next();await h.state.retry();await h.state.answer('a');await flush()
 assert.equal(audioCalls(h).length,1);assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1)
 failNext=false;await h.state.next();assert.equal(audioCalls(h).length,1);await h.state.answer(null);await flush();assert.equal(audioCalls(h).length,2);h.dispose()
})
for(const locale of ['en-GB','en-US'])test(`successful manual ${locale} after a refused prompt suppresses the scored retry for this scope only`,async()=>{
 const h=harness((url,o)=>isAudio(url)?readyAudio(url):basic(url,o),{play:audio=>h.audio.indexOf(audio)===0?blocked():Promise.resolve()});await flush();await h.state.start('new');await flush();assert.equal(audioCalls(h).length,1)
 await h.state.playAudio(locale);await h.state.answer('a');await flush();assert.equal(audioCalls(h).length,2)
 await h.state.playAudio(locale);assert.equal(audioCalls(h).length,3);await h.state.next();await flush();assert.equal(audioCalls(h).length,4)
 assert.ok(audioCalls(h).at(-1).url.endsWith('locale=en-US'));assert.equal(h.audio.at(-1).playCount,1);await h.state.answer(null);await flush();assert.equal(audioCalls(h).length,4);h.dispose()
})
for(const phase of ['link','play'])for(const succeeds of [false,true])test(`after a refused prompt, pending manual ${phase} ${succeeds?'success':'failure'} retains priority over the scored retry`,async()=>{
 let settle;const pending=new Promise((resolve,reject)=>settle=value=>succeeds?resolve(value):phase==='link'?resolve(response(null,503)):reject(Error('NotAllowedError')))
 const h=harness((url,o)=>isAudio(url)?phase==='link'&&audioCalls(h).length===2?pending:readyAudio(url):basic(url,o),{play:audio=>{const index=h.audio.indexOf(audio);return index===0?blocked():phase==='play'&&index===1?pending:Promise.resolve()}})
 await flush();await h.state.start('new');await flush();const manual=h.state.playAudio('en-GB');await flush();const original=audioCalls(h)[1]
 await h.state.answer('a');await flush();assert.equal(audioCalls(h).length,2);assert.equal(original.options.signal.aborted,false);assert.equal(h.state.loading.value,false)
 settle(phase==='link'?response(audioResult('en-GB')):undefined);await manual;await flush()
 assert.equal(audioCalls(h).length,succeeds?2:3);assert.equal(original.options.signal.aborted,false)
 if(!succeeds){assert.equal(h.state.audioMessage.value,'发音暂不可用');assert.equal(h.timers.size,1);assert.ok(audioCalls(h)[2].url.endsWith('locale=en-US'))}
 assert.equal(h.state.error.value,'');h.dispose()
})
for(const phase of ['link','play'])test(`manual click replaces pending automatic ${phase}; its late completion cannot reclaim playback or feedback`,async()=>{
 let settle;const pending=new Promise(r=>settle=r)
 const h=harness((url,o)=>isAudio(url)?phase==='link'&&url.endsWith('en-US')?pending:readyAudio(url):scoredBasic(url,o),{play:audio=>phase==='play'&&h.audio.indexOf(audio)===0?pending:Promise.resolve()})
 await flush();await h.state.start('new');await h.state.answer('a');await flush();const automatic=audioCalls(h)[0],old=h.audio[0],late=old?.onerror
 await h.state.playAudio('en-GB');assert.equal(automatic.options.signal.aborted,true);const manual=h.audio.at(-1)
 settle(phase==='link'?response(audioResult('en-US')):undefined);await flush();late?.()
 assert.equal(h.audio.at(-1),manual);assert.equal(manual.playCount,1);assert.notEqual(manual.src,'');assert.equal(h.state.audioMessage.value,'');assert.equal(h.timers.size,0)
 assert.equal(audioCalls(h).length,2);h.dispose()
})
for(const failure of ['missing','http','network','invalid','play','media'])test(`silent automatic ${failure} preserves existing manual live text and the original three-second timer`,async()=>{
 // A refused English prompt leaves room for a manual announcement before the scored retry.
 let count=0
 const h=harness((url,o)=>isAudio(url)?++count===1?readyAudio(url):count===2?response(audioResult('en-GB','missing')):failure==='network'?Promise.reject(Error('private')):failure==='http'?response(null,503):failure==='invalid'?response({...audioResult('en-US'),url:'javascript:invalid'}):response(audioResult('en-US',failure==='missing'?'missing':'ready')):basic(url,o),{play:audio=>h.audio.indexOf(audio)===0||failure==='play'?blocked():Promise.resolve()})
 await flush();await h.state.start('new');await flush();assert.equal(h.state.audioMessage.value,'');await h.state.playAudio('en-GB');assert.equal(h.state.audioMessage.value,'暂无发音')
 const [timer,callback]=[...h.timers][0],before=await rendered(h.state)
 await h.state.answer('a');await flush();if(failure==='media')h.audio.at(-1).onerror()
 assert.equal(h.state.audioMessage.value,'暂无发音');assert.equal(h.timers.size,1);assert.equal(h.timers.get(timer),callback);assert.match(before,/aria-live="polite">暂无发音/);assert.match(await rendered(h.state),/aria-live="polite">暂无发音/)
 assert.equal(h.state.error.value,'');assert.equal(h.state.loading.value,false);assert.equal(audioCalls(h).length,3);callback();assert.equal(h.state.audioMessage.value,'')
 await h.state.refresh();assert.equal(audioCalls(h).length,3);await h.state.playAudio('en-GB');assert.equal(audioCalls(h).length,4);assert.equal(h.storage.length,0);assert.equal(h.logs.length,0);h.dispose()
})
for(const failure of ['missing','http','network','invalid','play','media'])test(`silent automatic ${failure} never creates a live announcement or timer; manual fallback still works`,async()=>{
 const h=harness((url,o)=>isAudio(url)?url.endsWith('en-GB')?readyAudio(url):failure==='network'?Promise.reject(Error('private')):failure==='http'?response(null,503):failure==='invalid'?response(null):response(audioResult('en-US',failure==='missing'?'missing':'ready')):scoredBasic(url,o),{play:audio=>failure==='play'&&h.audio.indexOf(audio)===0?Promise.reject(Object.assign(Error('blocked'),{name:'NotAllowedError'})):Promise.resolve()})
 await flush();await h.state.start('new');await h.state.answer('a');await flush();if(failure==='media')h.audio[0].onerror()
 assert.equal(h.state.audioMessage.value,'');assert.equal(h.timers.size,0);assert.match(await rendered(h.state),/aria-live="polite"><\/span>/);assert.equal(h.state.error.value,'')
 await h.state.playAudio('en-GB');assert.equal(h.audio.at(-1).playCount,1);assert.equal(h.state.audioMessage.value,'');assert.equal(audioCalls(h).length,2);h.dispose()
})
for(const phase of ['link','json','play'])for(const action of ['next','exit','switch','logout','dispose','hidden'])test(`automatic ${phase} cancels on ${action}; stale completion and media callback stay inert`,async()=>{
 let settle;const pending=new Promise(r=>settle=r)
 const h=harness((url,o)=>isAudio(url)?phase==='link'?pending:phase==='json'?{ok:true,json:()=>pending}:readyAudio(url):scoredBasic(url,o),{play:()=>phase==='play'?pending:Promise.resolve()})
 await flush();await h.state.start('new');await h.state.answer('a');await flush();const original=audioCalls(h)[0],old=h.audio[0],late=old?.onerror
 if(action==='next')await h.state.next();else if(action==='exit')await h.state.exit();else if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else if(action==='hidden'){h.state.noPlan.value=true;h.state.result.value=null}else h.dispose()
 await flush();assert.equal(original.options.signal.aborted,true);if(old){assert.equal(old.src,'');assert.ok(old.pauseCount);assert.ok(old.loadCount)}
 settle(phase==='link'?response(audioResult('en-US')):phase==='json'?{success:true,data:audioResult('en-US')}:undefined);await flush();late?.()
 assert.equal(h.audio.length,phase==='play'?1:0);assert.equal(h.state.audioMessage.value,'');assert.equal(h.timers.size,0);assert.equal(h.logs.length,0);h.dispose()
})
test('real SFC numeric choice and fill-input Enter both start only post-score en-US playback',async()=>{
 for(const fill of [false,true]){
  const h=harness((url,o)=>isAudio(url)?readyAudio(url):fill?fillFetch(url,o):scoredBasic(url,o)),ui=learningUI(h)
  await flush();await h.state.start('new');await flush();assert.equal(audioCalls(h).length,0)
  if(fill){ui.paste(0,'Nesto');await flush();ui.key(4,'Enter')}else ui.global('1')
  await flush();assert.equal(audioCalls(h).length,1);assert.ok(audioCalls(h)[0].url.endsWith('locale=en-US'));assert.equal(h.audio[0].playCount,1)
  ui.dispose();h.dispose()
 }
})

// ===== ADR-0019 continuous plans: an exhausted scope keeps reviewing and prompts to expand =====
const exhausted = (reviews = 0, done = false) => ({...snapshot(done),newWords:{target:20,learned:0,exhausted:true},review:{inScopeRequired:reviews,inScopeCompleted:done?reviews:0,allDue:reviews},canLearnExtra:done})
test('no new words and no in-scope review: the day shows the expand prompt and new words are not recommended',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response(exhausted()):basic(url,o));await flush()
 assert.equal(h.state.recommended.value,null);assert.equal(h.state.nextMode.value,null)
 const html=await rendered(h.state)
 assert.ok(html.includes('计划范围内的新词已经学完，今天也没有范围内的到期复习'));assert.ok(html.includes('在「学习计划」追加词书或单元'))
 assert.doesNotMatch(html,/计划已完成|完成今日新词与范围内复习即可打卡/)
 h.dispose()
})
test('exhausted scope with in-scope reviews recommends review without check-in instructions',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response(exhausted(5)):basic(url,o));await flush()
 assert.equal(h.state.recommended.value,'review')
 const html=await rendered(h.state)
 assert.match(html,/<button type="button" data-recommended="true">开始学习<\/button>/);assert.doesNotMatch(html,/即可打卡|去追加词书或单元/)
 h.dispose()
})
test('scope-exhausted finish keeps the plan running and links to expanding the scope',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response(snapshot()):url.includes('/questions/next?')?response({status:'done',reason:'scope-exhausted'}):basic(url,o));await flush()
 await h.state.start('new');await flush()
 assert.equal(h.state.finished.value,'scope-exhausted')
 const html=layer(await rendered(h.state))
 for(const text of ['计划范围内的新词已学完','计划仍在进行，复习会每天分批安排','去追加词书或单元'])assert.ok(html.includes(text),text)
 assert.doesNotMatch(html,/计划已完成|创建新计划/)
 h.dispose()
})

test('two bounded daily groups show concise tasks without inflating new progress or recommending the backlog',async()=>{
 let learningDone=false,reviewDone=false
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),
  newWords:{target:20,learned:3,exhausted:true},
  learning:{required:20,completed:learningDone?20:3,fillReviewRequired:17,fillReviewCompleted:learningDone?17:0},
  review:{inScopeRequired:20,inScopeCompleted:reviewDone?20:0,allDue:100},
  dayCompleted:learningDone&&reviewDone,canLearnExtra:learningDone&&reviewDone}):basic(url,o))
 await flush();assert.equal(h.state.recommended.value,'new')
 let html=await rendered(h.state)
 assert.match(html,/今日学习进度<\/span><b>3 \/ 40/);assert.match(html,/新词 3 个 · 复习 37 个/)
 assert.match(html,/>继续学习<\/button>/);assert.doesNotMatch(html,/>开始复习<\/button>/)
 assert.doesNotMatch(html,/今日已学新词|复习补位|即可打卡|全部到期复习|以后分批复习|开始今日学习|开始今日复习/)
 await h.state.start('new')
 assert.deepEqual(Array.from(h.state.progress.value, item => ({...item})), [
  {label:'今日学习进度',done:3,total:40},
 ])
 learningDone=true;await h.state.exit();await flush();assert.equal(h.state.recommended.value,'review')
 html=await rendered(h.state);assert.match(html,/今日学习进度<\/span><b>20 \/ 40/)
 await h.state.start('review');assert.deepEqual({...h.state.progress.value[0]},{label:'今日学习进度',done:20,total:40})
 reviewDone=true;await h.state.exit();await flush();assert.equal(h.state.recommended.value,'extra')
 html=await rendered(h.state);assert.match(html,/<span>今日学习进度<\/span><b>40 \/ 40<\/b>/)
 assert.equal(h.state.today.value.newWords.learned,3);assert.equal(h.state.today.value.review.allDue,100)
 await h.state.start('new');assert.equal(h.state.nextMode.value,'extra');h.dispose()
})

test('today card explains the actual new and review allocation below a single word count',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),
  newWords:{target:20,learned:2,exhausted:false},
  learning:{required:20,completed:2,fillReviewRequired:15,fillReviewCompleted:0},
  review:{inScopeRequired:20,inScopeCompleted:0,allDue:40},canLearnExtra:true}):basic(url,o))
 await flush()
 const html=await rendered(h.state)
 assert.match(html,/今日学习进度<\/span><b>2 \/ 40/)
 assert.match(html,/新词 5 个 · 复习 35 个/)
 h.dispose()
})

test('new words and fill reviews advance the same study header counter', async () => {
 let learned = 2
 let fillCompleted = 0
 const h = harness((url, options) => {
  if (url.includes('/today?')) return response({...snapshot(),
   newWords:{target:30,learned},
   learning:{required:30,completed:learned+fillCompleted,fillReviewRequired:27,fillReviewCompleted:fillCompleted},
  })
  if (url.includes('/questions/next?')) return response({
   status:'question',question:learned < 3 ? question : {...question,id:'fill-review',kind:'Review'},
  })
  if (isAudio(url)) return response(audioResult('en-US','missing'))
  if (url.includes('/answer?')) {
   if (learned < 3) learned++
   else fillCompleted++
   return response({...score('Correct'),questionId:url.includes('fill-review')?'fill-review':'question'})
  }
  return basic(url, options)
 })
 await flush()
 await h.state.start('new')
 const header = async () => layer(await rendered(h.state)).split('</header>', 1)[0]
 const initial = await header()
 assert.match(initial, /今日学习进度<\/span><b>2 \/ 31/)
 assert.doesNotMatch(initial, /本题|2 \/ 30/)
 await h.state.answer('a')
 assert.match(await header(), /今日学习进度<\/span><b>3 \/ 31/)
 await h.state.next()
 assert.equal(h.state.mode.value, 'new')
 assert.match(await header(), /今日学习进度<\/span><b>3 \/ 31/)
 await h.state.answer('a')
 const scored = await header()
 assert.doesNotMatch(scored, /复习旧词/)
 assert.match(scored, /今日学习进度<\/span><b>4 \/ 31/)
 h.dispose()
})

test('both daily completion responses use the daily session summary',async()=>{
 for(const [mode,reason,title] of [['new','daily-learning-completed','今日学习已完成'],['review','daily-reviews-completed','今日学习已完成']]) {
  const h=harness((url,o)=>url.includes('/questions/next?')?response({status:'done',reason}):url.includes('/today?')?response({...snapshot(true),learning:{required:20,completed:20,fillReviewRequired:17,fillReviewCompleted:17}}):basic(url,o))
  await flush();await h.state.start(mode);assert.match(layer(await rendered(h.state)),new RegExp(title));h.dispose()
 }
})

test('daily completion unlocks review batches even when new words are exhausted',async()=>{
 for(const mode of ['new','review']) {
  const h=harness((url,o)=>url.includes('/today?')?response({...exhausted(20,true),
   learning:{required:20,completed:20,fillReviewRequired:20,fillReviewCompleted:20},extraReviewBatchSize:20})
   :url.includes('/questions/next?')?response({status:'done',reason:mode==='new'?'daily-learning-completed':'daily-reviews-completed'}):basic(url,o))
  await flush();await h.state.start(mode)
  assert.equal(h.state.nextMode.value,'extra')
  const html = layer(await rendered(h.state))
  assert.doesNotMatch(html,/继续 · 新词已学完/)
  if (mode === 'new') {
   assert.doesNotMatch(html, /新学单词|复习旧词/)
   assert.match(html, /今日学习进度<\/span><b>40 \/ 40/)
   assert.match(html, /今日学习已完成/)
  }
  h.dispose()
 }
})

test('a legacy new-word batch cannot enable or resume extra review',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(true),extraReviewBatchSize:undefined,
  extraBatchSize:25,extraBatch:{id:'old-new-batch',target:25,required:25,completed:3,completedAt:null}}):basic(url,o))
 await flush();assert.equal(h.state.canStartExtra.value,false)
 await h.state.start('extra');assert.equal(h.requests.some(r=>r.url.includes('/next?')),false)
 h.dispose()
})
test('a learner without reviewable words sees the empty review result and can return to Today',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response(snapshot(true)):
  url.includes('/next?')?response({status:'done',reason:'no-reviewable-words',extraBatch:{id:'empty',target:50,required:0,completed:0,completedAt:'2026-10-26T12:00:00Z'}}):basic(url,o))
 await flush();await h.state.start('extra');const html=layer(await rendered(h.state))
 assert.match(html,/暂无可复习的词/);assert.match(html,/>返回今日</)
 assert.doesNotMatch(html,/去追加词书或单元|>再来一组</);h.dispose()
})
test('extra batches resume server word progress, stop at twenty and require an explicit new round',async()=>{
 let batch={id:'55555555-5555-4555-8555-555555555555',target:20,required:20,completed:7,completedAt:null},issued=0
 const h=harness((url,o)=>{
  if(isAudio(url))return response(audioResult('en-US','missing'))
  if(url.includes('/today?'))return response({...snapshot(true),newWords:{target:20,learned:20},extraReviewBatchSize:20,extraReviewBatch:{...batch}})
  if(url.includes('/questions/next?')){
   const requested=JSON.parse(o.body).extraBatchId
   if(batch.completedAt&&requested!==batch.id)batch={id:requested,target:20,required:20,completed:0,completedAt:null}
   return response(batch.completedAt?{status:'done',reason:'extra-batch-completed',extraBatch:{...batch}}
    :{status:'question',question:{...question,id:'extra-'+(++issued),kind:'Review'},extraBatch:{...batch}})
  }
  batch.completed++;if(batch.completed===20)batch.completedAt='2026-10-26T12:00:00Z'
  return response({...score('Correct'),questionId:'extra-'+issued,extraBatch:{...batch}})
 });await flush();assert.equal(h.state.canStartExtra.value,true)
 await h.state.start('extra');assert.deepEqual({...h.state.progress.value[0]},{label:'本组复习进度',done:7,total:20})
 await h.state.answer('a');assert.equal(h.state.progress.value[0].done,8)
 assert.equal(h.requests.filter(r=>r.url.includes('/today?')).length,1)
 await h.state.exit();await h.state.start('extra');assert.equal(h.state.progress.value[0].done,8)
 while(batch.completed<20){await h.state.answer('a');if(batch.completed<20)await h.state.next()}
 assert.equal(h.state.progress.value[0].done,20);assert.match(layer(await rendered(h.state)),/>查看小结<\/button>/)
 await h.state.next();assert.equal(h.state.finished.value,'extra-batch-completed')
 let html=layer(await rendered(h.state));assert.match(html,/本组复习已完成/);assert.match(html,/20 \/ 20/)
 assert.equal(h.state.nextMode.value,'extra');assert.match(html,/>再来一组</)
 const before=issued;await h.state.next('extra');assert.equal(issued,before)
 const completedId=batch.id;await h.state.start('extra');assert.notEqual(batch.id,completedId)
 assert.deepEqual({...h.state.progress.value[0]},{label:'本组复习进度',done:0,total:20});h.dispose()
})

test('a mismatched answer batch falls back to Today and a refresh failure still allows the next word', async () => {
 const batch = {id:'batch-1',target:2,required:2,completed:0,completedAt:null}
 let scored = false
 const h = harness((url, options) => {
  if (url.includes('/today?')) return scored ? response(null,503) : response({...snapshot(true),extraReviewBatch:batch})
  if (url.includes('/next?')) return response({status:'question',question:{...question,id:scored?'q2':'q1'},extraBatch:{...batch,completed:scored?1:0}})
  if (url.includes('/answer?')) { scored = true; return response({...score('Correct'),questionId:'q1',extraBatch:{...batch,id:'another-batch'}}) }
  return basic(url, options)
 })
 await flush(); await h.state.start('extra'); await h.state.answer('a')
 assert.match(h.state.error.value,/答案已保存/)
 assert.equal(h.state.extraBatch.value.id,batch.id)
 await h.state.next()
 assert.equal(h.state.question.value.id,'q2')
 assert.equal(h.state.extraBatch.value.completed,1)
 assert.equal(h.requests.filter(r=>r.url.includes('/answer?')).length,1)
 assert.equal(h.requests.filter(r=>r.url.includes('/today?')).length,2)
 h.dispose()
})

test('extra issuance retry keeps the same batch request id and server progress',async()=>{
 let fail=true,firstId
 const batch={id:'55555555-5555-4555-8555-555555555555',target:20,required:20,completed:4,completedAt:null}
 const h=harness((url,o)=>{
  if(url.includes('/today?'))return response({...snapshot(true),extraReviewBatchSize:20,extraReviewBatch:batch})
  if(url.includes('/questions/next?')){
   const id=JSON.parse(o.body).extraBatchId
   if(fail){firstId=id;fail=false;return response(null,503)}
   assert.equal(id,firstId);return response({status:'question',question:{...question,kind:'Review'},extraBatch:batch})
  }
  return response(score('Correct'))
 });await flush();await h.state.start('extra');assert.ok(h.state.error.value)
 await h.state.retry();assert.deepEqual({...h.state.progress.value[0]},{label:'本组复习进度',done:4,total:20})
 h.dispose()
})

test('short review batches show their actual word count with no scope expansion',async()=>{
 const batch={id:'55555555-5555-4555-8555-555555555555',target:20,required:3,completed:2,completedAt:null}
 const h=harness((url,o)=>{
  if(url.includes('/today?'))return response({...snapshot(true),newWords:{target:20,learned:20,exhausted:true},learning:{required:20,completed:20,fillReviewRequired:0,fillReviewCompleted:0},extraReviewBatchSize:20,extraReviewBatch:{...batch}})
  if(url.includes('/next?'))return response(batch.completedAt?{status:'done',reason:'extra-batch-completed',extraBatch:{...batch}}:{status:'question',question:{...question,kind:'Review'},extraBatch:{...batch}})
  if(url.includes('/answer?')){batch.completed++;batch.completedAt='2026-10-26T12:00:00Z';return response(score('Correct'))}
  return basic(url,o)
 })
 await flush();assert.equal(h.state.canStartExtra.value,true)
 await h.state.start('extra');assert.deepEqual({...h.state.progress.value[0]},{label:'本组复习进度',done:2,total:3})
 await h.state.answer('a');await h.state.next()
 assert.equal(h.state.canStartExtra.value,true)
 assert.deepEqual({...h.state.progress.value[0]},{label:'本组复习进度',done:3,total:3})
 assert.doesNotMatch(layer(await rendered(h.state)),/去追加词书或单元/)
 assert.equal(h.state.nextMode.value,'extra')
 assert.equal(h.state.finished.value,'extra-batch-completed');h.dispose()
})

test('plain HTTP can start an extra batch without crypto.randomUUID',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(true),extraReviewBatchSize:20}):basic(url,o),{crypto:undefined})
 await flush();await h.state.start('extra')
 const id=JSON.parse(h.requests.find(r=>r.url.includes('/next?')).options.body).extraBatchId
 assert.match(id,/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/)
 assert.equal(h.state.error.value,'');h.dispose()
})

test('daily practice moves the same counter and bar on each answer while group totals stay unchanged', async () => {
 let counted = 0
 const h = harness((url, options) => {
  if (url.includes('/today?')) return response({ ...snapshot(), dailyWords: { counted, target: 125 } })
  if (url.includes('/next?')) return response({ status: 'question', question: { ...question, id: 'repeat-' + counted } })
  if (url.includes('/answer?')) return response(score(['Wrong', 'Unknown', 'Correct'][counted++]))
  return basic(url, options)
 })
 try {
  await flush()
  await h.state.start('daily')
  for (const [index, choice] of ['b', null, 'a'].entries()) {
   if (index) await h.state.next()
   await h.state.answer(choice)
   const html = layer(await rendered(h.state))
   assert.ok(html.includes((index + 1) + ' / 125'))
   assert.ok(html.includes('width:' + ((index + 1) * 100 / 125) + '%'))
  }
  await h.state.exit()
  await flush()
  assert.match(await rendered(h.state), /今日学习进度<\/span><b>3 \/ 125<\/b>/)
  assert.equal(h.state.today.value.newWords.learned, 0)
 } finally { h.dispose() }
})

test('the daily word count comes from dailyWords, keeps rising past the target and leaves unfinished words optional',async()=>{
 const modes=[]
 const h=harness((url,o)=>{
  if(url.includes('/today?'))return response({...snapshot(),
   newWords:{target:25,learned:5,exhausted:false},
   learning:{required:25,completed:5,fillReviewRequired:0,fillReviewCompleted:0},
   review:{inScopeRequired:25,inScopeCompleted:0,allDue:40},
   dailyWords:{counted:80,target:50},dayCompleted:true,completedAt:'2026-10-11T10:00:00Z',canLearnExtra:true})
  if(url.includes('/questions/next?'))modes.push(JSON.parse(o.body).mode)
  return basic(url,o)
 })
 await flush()
 assert.deepEqual({...h.state.dailyProgress.value},{label:'今日学习进度',done:80,total:50})
 assert.equal(h.state.dailyAvailable.value,true);assert.equal(h.state.recommended.value,'extra')
 const html=await rendered(h.state)
 assert.match(html,/今日学习进度<\/span><b>80 \/ 50<\/b>/);assert.match(html,/width:100%/)
 assert.match(html,/今天已打卡/);assert.match(html,/目标已达成，<\/span>还有词没学完/)
 assert.match(html,/<button type="button">继续学习<\/button>/);assert.match(html,/<button type="button" data-recommended="true">再来一组<\/button>/)
 await h.state.start('daily');assert.deepEqual(modes,['new']);h.dispose()
})

test('older snapshots without dailyWords keep the group counter and close daily work after the check-in',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(true),
  learning:{required:1,completed:1,fillReviewRequired:0,fillReviewCompleted:0}}):basic(url,o))
 await flush()
 assert.deepEqual({...h.state.dailyProgress.value},{label:'今日学习进度',done:2,total:2})
 assert.equal(h.state.dailyAvailable.value,false)
 assert.doesNotMatch(await rendered(h.state),/目标已达成/);h.dispose()
})

test('a day without assigned words or without dailyWords gives unit practice no count of its own',async()=>{
 let words={counted:12,target:0}
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),newWords:{target:0,learned:0},review:{inScopeRequired:0,inScopeCompleted:0,allDue:0},
  dailyWords:words}):basic(url,o))
 await flush()
 assert.deepEqual({...h.state.dailyProgress.value},{label:'今日学习进度',done:0,total:0});assert.equal(h.state.dailyWords.value,null)
 words=undefined;await h.state.refresh();assert.equal(h.state.dailyWords.value,null)
 words={counted:3,target:2};await h.state.refresh();assert.deepEqual({...h.state.dailyWords.value},{done:3,total:2,checkedIn:false});h.dispose()
})

test('unit practice re-reads today when its summary opens and after it closes, after any read in flight',async()=>{
 let hold=null
 const h=harness((url,o)=>url.includes('/today?')&&hold?hold.then(()=>basic(url,o)):basic(url,o))
 await flush()
 const reads=()=>h.requests.filter(r=>r.url.includes('/today?')).length
 const page=vue.ref('closed');h.state.followPractice(()=>page.value)
 const before=reads()
 page.value='pick';await flush();page.value='answer';await flush();assert.equal(reads(),before)
 page.value='summary';await flush();assert.equal(reads(),before+1)
 page.value='closed';await flush();assert.equal(reads(),before+2)
 // The summary opens while the periodic read is in flight; a second read follows it.
 let release;hold=new Promise(r=>release=r)
 void h.state.refresh();await flush();assert.equal(reads(),before+3)
 page.value='pick';await flush();page.value='summary';await flush();assert.equal(reads(),before+3)
 hold=null;release();await flush();assert.equal(reads(),before+4);h.dispose()
})

test('optional daily work after the check-in names the reason it stopped',async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),review:{inScopeRequired:1,inScopeCompleted:0,allDue:5},
  dailyWords:{counted:3,target:2},dayCompleted:true,canLearnExtra:true}):url.includes('/questions/next?')?response({status:'done',reason:'no-reviewable-due-cards'}):basic(url,o))
 await flush();await h.state.start('daily')
 assert.equal(h.state.finished.value,'no-reviewable-due-cards')
 const html=layer(await rendered(h.state))
 assert.match(html,/<h2[^>]*>暂时无法出题<\/h2>/);assert.doesNotMatch(html,/今日学习已完成/);h.dispose()
})

test('the unit practice summary shows today\'s word count and the check-in only when today is known',async()=>{
 const source=fs.readFileSync(path.join(root,'src/user_portal/frontend/src/components/UnitPracticePanel.vue'),'utf8')
 const parsed=compiler.parse(source);assert.equal(parsed.errors.length,0)
 const script=compiler.compileScript(parsed.descriptor,{id:'practice-ssr',inlineTemplate:true})
 const code=ts.transpileModule(script.content,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 const context=vm.createContext({exports:{}})
 vm.runInContext(`(function(require,exports){${code}\n})`,context)(name=>name==='vue'?vue:{practiceModes:[]},context.exports)
 const p=vue.reactive({page:'summary',books:[],busy:false,error:'',retryAction:null,outstanding:0,membershipReady:true,added:new Set(),unavailable:new Set(),
  modeLabel:()=>'选择',unitLabel:()=>'Unit 1',open(){},close(){},
  session:{bookId:'book',unitId:'one',mode:'choice',round:1,total:3,firstPassCorrect:3,mistakes:[],roundAnswered:3,roundTotal:3}})
 const render=daily=>renderToString(vue.createSSRApp(context.exports.default,{p,daily}))
 assert.match(await render({done:32,total:50,checkedIn:false}),/今日已背 32 \/ 50 词<\/small>/)
 assert.match(await render({done:52,total:50,checkedIn:true}),/今日已背 52 \/ 50 词 · ✓ 今日已打卡<\/small>/)
 assert.doesNotMatch(await render(null),/今日已背/)
})
test('the unit practice summary shows the first-pass rate and groups missed words by state, and unit tiles show word counts',async()=>{
 const source=fs.readFileSync(path.join(root,'src/user_portal/frontend/src/components/UnitPracticePanel.vue'),'utf8')
 const script=compiler.compileScript(compiler.parse(source).descriptor,{id:'practice-ssr-2',inlineTemplate:true})
 const code=ts.transpileModule(script.content,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 const context=vm.createContext({exports:{}})
 vm.runInContext(`(function(require,exports){${code}\n})`,context)(name=>name==='vue'?vue:{practiceModes:[]},context.exports)
 const miss=(word,corrected)=>({target:{word,meaningId:'m-'+word,meaning:'释义',partOfSpeech:'n.'},corrected})
 const base={books:[],busy:false,error:'',retryAction:null,membershipReady:true,added:new Set(['m-two']),unavailable:new Set(),confirming:false,ready:true,
  modeLabel:()=>'混合',unitLabel:()=>'Unit 2',open(){},close(){}}
 const render=p=>renderToString(vue.createSSRApp(context.exports.default,{p:vue.reactive({...base,...p})}))
 const summary=await render({page:'summary',outstanding:1,session:{bookId:'book',unitId:'u',mode:'mixed',round:1,total:28,firstPassCorrect:23,roundAnswered:28,roundTotal:28,
  mistakes:[miss('one',false),miss('two',true)]}})
 assert.equal(summary.match(/<strong>/g).length,1,'the cover keeps a single strong score')
 assert.match(summary,/<strong>23<\/strong> \/ 28 题/)
 assert.match(summary,/class="score-rate">82<small>%<\/small>/)
 assert.match(summary,/class="miss-group"><h4>待订正<span>1<\/span>.*?one.*?\+ 生词本.*?class="miss-group corrected"><h4>已订正<span>1<\/span>.*?two.*?is-added[^>]*>\s*已加入\s*</s,'words still to correct come first')
 const pick=await render({page:'pick',session:null,selectedUnitId:'b',units:[{id:'a',number:1,title:'问候',wordCount:20},{id:'b',number:2,title:'',wordCount:0}]})
 assert.match(pick,/<label class="unit"><input type="radio"[^>]*>.*?问候.*?20 词/s)
 assert.match(pick,/<label class="unit selected"><input type="radio"[^>]*checked[^>]*>.*?Unit 2<\/span><span class="unit-meta"><!--v-if--><!--v-if--><\/span>/s,'a unit without words shows no count')
 assert.doesNotMatch(pick,/ip-tag/)
 const session=(nextQuestion)=>({bookId:'book',unitId:'b',mode:'choice',round:1,total:28,firstPassCorrect:9,roundAnswered:12,roundTotal:28,nextQuestion,mistakes:[]})
 const units=[{id:'a',number:1,title:'问候',wordCount:20},{id:'b',number:2,title:'学校',wordCount:30}]
 const open=await render({page:'pick',bookId:'book',selectedUnitId:'a',confirming:true,units,session:session({questionId:'q'})})
 assert.match(open,/学校.*?class="ip-tag" data-tone="orange">未完成</s,'the unfinished session\'s unit is marked')
 assert.match(open,/上次练习还没做完.*?上次：Unit 2 · 混合 · 12 \/ 28 题.*?改练：.*?替换并开始/s)
 const failed=await render({page:'pick',units:[],session:null,error:'单元突击暂时不可用，请重试',retryAction(){}})
 assert.match(failed,/class="ip-alert".*?重试.*?<footer>/s,'a failed read stands where the units would be')
 assert.equal(failed.match(/role="alert"/g).length,1)
 const waiting=await render({page:'pick',units:[],session:null,busy:true})
 assert.match(waiting,/is-bone/);assert.match(waiting,/role="status">正在读取…/)
 const starting=await render({page:'pick',units,session:null,selectedUnitId:'a',busy:true})
 assert.equal(starting.match(/role="status">正在读取…/g).length,1,'a wait with units on screen is announced once')
 const done=await render({page:'pick',bookId:'book',selectedUnitId:'',units,session:session(null)})
 assert.match(done,/class="ip-tag">上次练习</)
 assert.doesNotMatch(await render({page:'pick',bookId:'other',selectedUnitId:'',units,session:session(null)}),/ip-tag/,'another book shows no marker')
})
// The Today header shows the server learning date (ADR-0025) and the capped percentage; a malformed date shows no subtitle.
for (const [localDate, subtitle] of [['2026-10-11','10 月 11 日 · 周日'],['2026-03-02','3 月 2 日 · 周一'],['not-a-date',null]]) test(`Today header date for ${localDate}`,async()=>{
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),localDate}):basic(url,o));await flush()
 const html=await rendered(h.state)
 if(subtitle)assert.ok(html.includes(`<small class="card-date">${subtitle}</small>`),subtitle);else assert.doesNotMatch(html,/class="card-date"/)
 assert.match(html,/class="card-percent"[^>]*>0<small>%<\/small>/);h.dispose()
})

test('the next word can be requested while the scored answer is still refreshing the progress',async()=>{
 let hold=false,resolve;const pending=new Promise(r=>resolve=r)
 const h=harness((url,o)=>hold&&url.includes('/today?')?pending:basic(url,o));await flush();await h.state.start('new')
 hold=true;const answering=h.state.answer('b');await flush()
 assert.equal(h.state.result.value.result,'Correct');assert.equal(h.state.loading.value,true);assert.equal(h.state.busy.value,false)
 const read=h.requests.filter(r=>r.url.includes('/today?')).at(-1);hold=false
 await h.state.next();assert.ok(read.options.signal.aborted);assert.equal(h.state.result.value,null);assert.equal(h.state.question.value.id,'question')
 // The replaced read reports nothing, even when it fails after all.
 resolve(response(null,503));await answering;await flush()
 assert.equal(h.state.error.value,'');assert.equal(h.state.question.value.id,'question');h.dispose()
})
test('the round summary lists each word that was not answered correctly once',async()=>{
 const asked=[
  [{...question,id:'q1'},{...score('Wrong'),questionId:'q1'}],
  [{...question,id:'q2'},{...score('Unknown'),questionId:'q2'}],
  [{...question,id:'q3',direction:'ChineseToEnglish',prompt:'学校',options:[{optionId:'a',text:'school'},{optionId:'b',text:'home'},{optionId:'c',text:'class'},{optionId:'d',text:'desk'}]},{...score('Wrong'),questionId:'q3'}],
  [{...question,id:'q4',direction:'FormChoice',prompt:'go',relationType:'past_tense',options:[{optionId:'a',text:'went'},{optionId:'b',text:'gone'},{optionId:'c',text:'goes'},{optionId:'d',text:'going'}]},{...score('Unknown'),questionId:'q4'}],
  [{id:'q5',kind:'New',direction:'FillLetters',prompt:'老师',pattern:['t',null,'a'],expiresAt:question.expiresAt},{...score('Unknown'),questionId:'q5',correctOptionId:null,correctWord:'tea'}],
  [{...question,id:'q6',prompt:'right'},{...score('Correct'),questionId:'q6'}]]
 let at=-1
 const h=harness((url,o)=>url.includes('/next?')?(++at,response(at<asked.length?{status:'question',question:asked[at][0]}:{status:'done',reason:'daily-learning-completed'}))
  :url.includes('/answer?')?response(asked[at][1]):basic(url,o))
 await flush();await h.state.start('new');for(let i=0;i<asked.length;i++){await h.state.answer(null);await h.state.next()}
 const html=layer(await rendered(h.state)).replace(/<!--[\s\S]*?-->/g,'')
 assert.match(html,/再看一眼没答对的词<small>4 个<\/small>/)
 assert.deepEqual([...html.matchAll(/<li><b lang="en">(.*?)<\/b><span>(.*?)<\/span><\/li>/g)].map(match=>match.slice(1)),
  [['hello','你好'],['school','学校'],['went','go 的过去式'],['tea','老师']])
 await h.state.exit();assert.equal(h.state.missed.value.length,0);h.dispose()
})
test('a round without answers shows neither counts nor a list, and a day without tasks leads to the plan',async()=>{
 const h=harness((url,o)=>url.includes('/next?')?response({status:'done',reason:'scope-exhausted'}):basic(url,o))
 await flush();await h.state.start('new');assert.doesNotMatch(layer(await rendered(h.state)),/本轮作答|没答对的词/);h.dispose()
 const idle=harness((url,o)=>url.includes('/today?')?response({...snapshot(),learning:{required:0,completed:0,fillReviewRequired:0,fillReviewCompleted:0},review:{inScopeRequired:0,inScopeCompleted:0,allDue:0}}):basic(url,o))
 await flush();const html=await rendered(idle.state)
 assert.match(html,/今天暂无任务/);assert.match(html,/data-recommended="true">去追加词书或单元<\/button>/)
 assert.doesNotMatch(html,/>(开始学习|再来一组)<\/button>|class="meter"/);idle.dispose()
})
test('waiting for the first question draws its outline and a failed submission offers only the retry',async()=>{
 let resolve,fail=false;const pending=new Promise(r=>resolve=r)
 const h=harness((url,o)=>url.includes('/next?')?pending:fail&&url.includes('/answer?')?response(null,503):basic(url,o));await flush()
 const starting=h.state.start('new');await flush();let html=layer(await rendered(h.state))
 assert.match(html,/class="study-main choice is-waiting" aria-hidden="true"/);assert.match(html,/正在读取…/);assert.doesNotMatch(html,/>不认识<\/button>/)
 resolve(response({status:'question',question}));await starting;fail=true;await h.state.answer('b');html=layer(await rendered(h.state))
 assert.match(html,/答案还没有提交成功，请重试/);assert.match(html,/>重试<\/button>/);assert.doesNotMatch(html,/>(不认识|下一题)<\/button>|<kbd>/)
 fail=false;await h.state.retry();html=layer(await rendered(h.state));assert.match(html,/aria-live="polite">回答正确</);assert.match(html,/>(下一题)<\/button>/);h.dispose()
})
test('a progress read that fails under a new question stays silent and the next score reads it again',async()=>{
 let fail=false,counted=3
 const h=harness((url,o)=>url.includes('/today?')?fail?response(null,503):response({...snapshot(),dailyWords:{target:9,counted}}):basic(url,o))
 await flush();fail=true;await h.state.start('new')
 assert.equal(h.state.question.value.id,'question');assert.equal(h.state.error.value,'');assert.equal(h.state.busy.value,false)
 fail=false;counted=4;await h.state.answer('a');assert.equal(h.state.dailyProgress.value.done,4);h.dispose()
})
test('a next step that fails after a score leaves its retry as the only button and names the step',async()=>{
 let fail=true,done=false
 const h=harness((url,o)=>url.includes('/next?')&&fail&&h.state.result.value?response(null,503)
  :url.includes('/today?')&&done?response({...snapshot(true),learning:{required:1,completed:1}}):basic(url,o))
 await flush();await h.state.start('new');await h.state.answer('a');await h.state.next()
 let html=layer(await rendered(h.state));assert.match(html,/题目没有读取成功，请重试/);assert.match(html,/>重试<\/button>/);assert.doesNotMatch(html,/>(下一题|查看小结)<\/button>/)
 fail=false;await h.state.retry();assert.equal(h.state.result.value,null)
 done=true;await h.state.answer('a');assert.equal(h.state.roundOver.value,true);fail=true;await h.state.next()
 assert.equal(h.state.error.value,'小结没有读取成功，请重试');h.dispose()
})
test('a request without an answer gives up after its deadline and keeps the original payload for the retry',async()=>{
 let hang=false
 const h=harness((url,o)=>hang&&url.includes('/answer?')?new Promise((_,reject)=>o.signal.addEventListener('abort',()=>reject(new Error('aborted')))):basic(url,o))
 await flush();await h.state.start('new');assert.equal(h.deadlines.size,0,'finished requests leave no timer')
 hang=true;const answering=h.state.answer('b');await flush();assert.equal(h.state.busy.value,true);assert.equal(h.deadlines.size,1)
 ;[...h.deadlines.values()][0]();await answering
 assert.equal(h.state.error.value,'答案还没有提交成功，请重试');assert.equal(h.state.busy.value,false)
 hang=false;await h.state.retry();const sent=h.requests.filter(r=>r.url.includes('/answer?'))
 assert.equal(sent.length,2);assert.equal(sent[0].options.body,sent[1].options.body);assert.equal(h.state.result.value.result,'Correct');h.dispose()
})
test('leaving a half-done batch shows its new count before the day is read again',async()=>{
 const batch=completed=>({id:'batch',target:50,required:50,completed,completedAt:null});let hold=false
 const h=harness((url,o)=>url.includes('/today?')?hold?new Promise(()=>{}):response({...snapshot(true),extraReviewBatch:batch(18)})
  :url.includes('/next?')?response({status:'question',question:{...question,kind:'Extra'},extraBatch:batch(18)})
   :url.includes('/answer?')?response({...score('Correct'),extraBatch:batch(19)}):basic(url,o))
 await flush();await h.state.start('extra');await h.state.answer('a');hold=true;void h.state.exit();await flush()
 assert.match(await rendered(h.state),/上次复习到 19 \/ 50/);h.dispose()
})
test('the header says when the day is checked in while assigned words remain',async()=>{
 let counted=49
 const h=harness((url,o)=>url.includes('/today?')?response({...snapshot(),learning:{required:60,completed:counted},dailyWords:{target:50,counted},dayCompleted:counted>=50}):basic(url,o))
 await flush();await h.state.start('new');assert.doesNotMatch(layer(await rendered(h.state)),/已打卡/)
 counted=50;await h.state.answer('a');assert.match(layer(await rendered(h.state)),/已打卡，可以随时退出<\/span><b>50 \/ 50/);h.dispose()
})

for(const status of [400,403,404,409,422])test(`an answer refused with ${status} gives way to the next question instead of a retry that cannot succeed`,async()=>{
 let refuse=true;const h=harness((url,o)=>url.includes('/answer?')&&refuse?response(null,status,'VOCAB_INVALID_REQUEST'):basic(url,o))
 await flush();await h.state.start('new');await h.state.answer('b')
 const html=layer(await rendered(h.state))
 assert.match(html,status===403?/无权访问该学生的学习记录/:/这道题不能作答了，请做下一题/);assert.match(html,/>下一题<\/button>/);assert.doesNotMatch(html,/>重试<\/button>|完成今日学习后/)
 refuse=false;await h.state.next();assert.equal(h.state.expired.value,false);await h.state.answer('a');assert.equal(h.state.result.value.result,'Correct');h.dispose()
})
test('refused letters stay editable and are sent again as they are typed then',async()=>{
 let refuse=true;const h=harness((url,o)=>url.includes('/answer?')&&refuse?response(null,400,'VOCAB_LETTERS_INVALID'):fillFetch(url,o))
 await flush();await h.state.start('new');h.state.letters.value=['n','e','s','t','x'];await h.state.submitLetters()
 let html=layer(await rendered(h.state));assert.match(html,/填入的字母无效，请检查后重试/);assert.doesNotMatch(html,/>重试<\/button>/)
 assert.equal(h.state.answerLocked.value,false);assert.equal(h.state.expired.value,false)
 refuse=false;h.state.letters.value=['n','e','s','t','o'];await h.state.submitLetters()
 assert.deepEqual(JSON.parse(h.requests.filter(r=>r.url.includes('/answer?'))[1].options.body).letters,['n','e','s','t','o']);assert.equal(h.state.result.value.result,'Correct');h.dispose()
})
test('an expired question says the answer did not count and a next step that fails afterwards can be retried',async()=>{
 let fail=false;const h=harness((url,o)=>url.includes('/answer?')?response(null,410,'VOCAB_QUESTION_EXPIRED'):url.includes('/next?')&&fail?response(null,503):basic(url,o))
 await flush();await h.state.start('new');await h.state.answer('a');assert.match(layer(await rendered(h.state)),/题目已过期，这次作答没有计入/)
 fail=true;await h.state.next();const html=layer(await rendered(h.state))
 assert.match(html,/题目没有读取成功，请重试/);assert.match(html,/>重试<\/button>/);assert.doesNotMatch(html,/>下一题<\/button>/)
 fail=false;await h.state.retry();assert.equal(h.state.expired.value,false);assert.equal(h.state.question.value.id,'question');h.dispose()
})
test('the minute refresh leaves the page alone when it fails and clears an earlier message once it succeeds',async()=>{
 let fail=false,hold=null;const h=harness((url,o)=>url.includes('/today?')&&hold?hold:url.includes('/today?')&&fail?response(null,503):basic(url,o))
 await flush();fail=true;await h.state.refresh(true);assert.equal(h.state.error.value,'','progress is still on screen')
 await h.state.refresh();assert.equal(h.state.error.value,'今日任务没有读取成功，请重试')
 let release;hold=new Promise(resolve=>release=resolve);const reading=h.state.refresh(true);await flush()
 assert.equal(h.state.error.value,'今日任务没有读取成功，请重试','the message does not blink during the read')
 release(response(snapshot()));await reading;assert.equal(h.state.error.value,'');h.dispose()
})
test('a pressed 查看小结 keeps its name while the summary is read',async()=>{
 let release,done=false;const h=harness((url,o)=>url.includes('/next?')&&done?new Promise(resolve=>release=resolve):url.includes('/today?')&&done?response({...snapshot(true),learning:{required:1,completed:1}}):basic(url,o))
 await flush();await h.state.start('new');done=true;await h.state.answer('a');const ending=h.state.next();await flush()
 const html=layer(await rendered(h.state));assert.match(html,/>查看小结<\/button>/);assert.doesNotMatch(html,/>下一题<\/button>/)
 release(response({status:'done',reason:'daily-learning-completed'}));await ending;h.dispose()
})
test('scored blanks say how they went and a pressed pronunciation button stays focusable',async()=>{
 const h=harness((url,o)=>isAudio(url)?new Promise(()=>{}):url.includes('/answer?')?response(fillScore('Wrong')):fillFetch(url,o));await flush();await h.state.start('new')
 h.state.letters.value=['n','x','s','t','o'];await h.state.submitLetters()
 const html=layer(await rendered(h.state));assert.match(html,/aria-label="第 1 个词，第 1 个空，共 5 个，正确"/);assert.match(html,/aria-label="第 1 个词，第 2 个空，共 5 个，错误"/)
 assert.match(html,/正确答案是 <span lang="en">conversation<\/span>/);h.dispose()
})
test('every vocabulary request of the study flows and the check-in strip has the shared deadline',()=>{
 const read=name=>fs.readFileSync(path.join(root,`src/user_portal/frontend/src/composables/${name}.ts`),'utf8')
 for(const name of ['useVocabularyLearning','useUnitPractice','useBookScreening','useVocabularyCheckIns'])assert.match(read(name),/withDeadline\((signal|controller\.signal), /,name)
})
test('the deadline ends the request without aborting the caller, and leaves no timer behind',async()=>{
 const timers=new Map();let id=0
 const source=ts.transpileModule(fs.readFileSync(path.join(root,'src/user_portal/frontend/src/utils/requestDeadline.ts'),'utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
 const context=vm.createContext({exports:{},AbortController,setTimeout:(fn,ms)=>{assert.equal(ms,20000);timers.set(++id,fn);return id},clearTimeout:key=>timers.delete(key)})
 vm.runInContext(source,context);const {withDeadline}=context.exports
 const hang=signal=>new Promise((_,reject)=>signal.addEventListener('abort',()=>reject(new Error('ended'))))
 const caller=new AbortController(),late=withDeadline(caller.signal,hang);[...timers.values()][0]()
 await assert.rejects(late,/ended/);assert.equal(caller.signal.aborted,false);assert.equal(timers.size,0)
 const left=withDeadline(caller.signal,hang);caller.abort();await assert.rejects(left,/ended/);assert.equal(timers.size,0)
 assert.equal(await withDeadline(new AbortController().signal,async()=>'data'),'data');assert.equal(timers.size,0)
})

test('letters committed together by an input method fill the following blanks, and a retyped blank is replaced',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush()
 ui.start(0);ui.end(0,"ne'st");await flush();assert.deepEqual([...h.state.letters.value],['n','e','s','t','']);assert.equal(ui.document.activeElement,ui.inputs()[4])
 // An input method that picks up the letter already in the blank hands back both; only the new one counts.
 ui.start(1);ui.end(1,'ex');await flush();assert.deepEqual([...h.state.letters.value],['n','x','s','t',''])
 ui.start(4);ui.end(4,'oabc');await flush();assert.deepEqual([...h.state.letters.value],['n','x','s','t','o'],'letters beyond the last blank are dropped');ui.dispose();h.dispose()
})
test('Chinese characters never fill a blank; the page asks for English input instead',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush()
 const hint=()=>ui.text(ui.all().find(node=>String(node.props.class).includes('typing-hint')))
 ui.input(0,'n');ui.start(1);ui.end(1,'中');await flush()
 assert.deepEqual([...h.state.letters.value],['n','','','','']);assert.equal(ui.inputs()[1].value,'');assert.equal(hint(),'请切换到英文输入')
 ui.start(1);ui.end(1,'中国人民');await flush();assert.deepEqual([...h.state.letters.value],['n','','','','']);assert.equal(hint(),'请切换到英文输入')
 ui.input(1,'e');await flush();assert.equal(h.state.letters.value[1],'e');assert.equal(hint(),'')
 ui.paste(2,'中s国t');await flush();assert.deepEqual([...h.state.letters.value],['n','e','s','t','']);ui.dispose();h.dispose()
})

const counted=(value,localDate='2026-10-11')=>({...snapshot(),localDate,dailyWords:{counted:value,target:125}})
test('each daily answer moves the counter at once, even when the next step cancels the progress read',async()=>{
 let slow=false;const h=harness((url,options)=>{
  if(url.includes('/today?')&&slow)return new Promise((_,reject)=>options.signal.addEventListener('abort',()=>reject(Error('aborted'))))
  return url.includes('/today?')?response(counted(38)):basic(url,options)
 });await flush();await h.state.start('new');assert.equal(h.state.dailyProgress.value.done,38)
 slow=true
 for(const expected of [39,40]){void h.state.answer('a');await flush();assert.equal(h.state.dailyProgress.value.done,expected);void h.state.next();await flush();assert.equal(h.state.result.value,null)}
 slow=false;await h.state.exit();assert.equal(h.state.dailyProgress.value.done,38,'the server has the last word');h.dispose()
})
test('an extra review answer leaves the daily counter to the server',async()=>{
 const batch={id:'batch',completed:0,required:2,completedAt:null}
 const h=harness((url,options)=>{
  if(url.includes('/today?'))return response({...counted(125),...snapshot(true),dailyWords:{counted:125,target:125},extraReviewBatch:batch})
  if(url.includes('/questions/next?'))return response({status:'question',question:{...question,kind:'Extra'},extraBatch:batch})
  return url.includes('/answer?')?response({...score('Correct'),extraBatch:{...batch,completed:1}}):basic(url,options)
 });await flush();await h.state.start('extra');await h.state.answer('a');assert.equal(h.state.result.value.result,'Correct');assert.equal(h.state.today.value.dailyWords.counted,125);h.dispose()
})
test('a session that runs into the next day says why it closed',async()=>{
 let tomorrow=false;const h=harness((url,options)=>url.includes('/today?')?response(tomorrow?counted(0,'2026-10-12'):counted(38))
  :url.includes('/questions/next?')&&tomorrow?response({status:'done',reason:'new-words-completed'}):basic(url,options))
 await flush();await h.state.start('new');await h.state.answer('a');tomorrow=true;await h.state.next()
 assert.equal(h.state.studying.value,false);assert.equal(h.state.notice.value,'已经是新的一天，这是今天的任务');h.dispose()
})

test('full-width letters become the usual ones, typed, composed or pasted',async()=>{
 const h=harness(fillFetch),ui=learningUI(h);await flush();await h.state.start('new');await flush()
 ui.input(0,'ｎ');await flush();ui.start(1);ui.end(1,'ｅｓ');await flush();ui.paste(3,'ｔｏ');await flush()
 assert.deepEqual([...h.state.letters.value],['n','e','s','t','o']);ui.dispose();h.dispose()
})

test('a day that turns while a question is on screen ends the session with an explanation',async()=>{
 let tomorrow=false;const h=harness((url,options)=>url.includes('/today?')?response(tomorrow?counted(0,'2026-10-12'):counted(38)):basic(url,options))
 await flush();await h.state.start('new');await h.state.answer('a');tomorrow=true;await h.state.next()
 assert.equal(h.state.studying.value,false);assert.equal(h.state.question.value,null);assert.equal(h.state.notice.value,'已经是新的一天，这是今天的任务')
 tomorrow=false;await h.state.refresh();await h.state.start('new');tomorrow=true;await h.state.answer('a')
 assert.equal(h.state.result.value.result,'Correct');assert.equal(h.state.notice.value,'已经是新的一天，进度重新计算')
 const asked=h.requests.filter(item=>item.url.includes('/questions/next?')).length;await h.state.next()
 assert.equal(h.requests.filter(item=>item.url.includes('/questions/next?')).length,asked,'the next step closes without asking for a question')
 assert.equal(h.state.studying.value,false);assert.equal(h.state.notice.value,'已经是新的一天，这是今天的任务');h.dispose()
})
