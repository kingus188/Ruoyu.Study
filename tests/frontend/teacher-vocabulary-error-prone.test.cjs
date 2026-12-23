const { test } = require('node:test')
const { emptyStateModule } = require('./empty-state-fixture.cjs')
const assert = require('node:assert/strict')
const fs = require('node:fs')
const path = require('node:path')
const vm = require('node:vm')
const { createRequire } = require('node:module')
const root = path.resolve(__dirname, '../..')
const portal = createRequire(path.join(root, 'src/teacher_portal/frontend/package.json'))
const vue = portal('vue'), ts = portal('typescript'), compiler = portal('@vue/compiler-sfc')
const { renderToString } = portal('@vue/server-renderer')
const flush = async () => { for (let i = 0; i < 8; i++) { await new Promise(resolve => setImmediate(resolve)); await vue.nextTick() } }
const coverage = {stateCoverageStart:null,answerCoverageStart:'2026-09-12T00:00:00Z',knownStateLogCount:2,unknownStateLogCount:1,historyInsufficient:true}
const snapshot = (studentId='student-a', page=1) => ({studentId,page,size:20,total:21,requestNow:'2026-10-11T00:00:00Z',windowStart:'2026-09-11T00:00:00Z',windowEnd:'2026-10-11T00:00:00Z',thresholds:{windowDays:30,minimumAttempts:3,errorRateThreshold:.4,minimumForgetCount:2},...coverage,items:[{wordKey:'word',meaningKey:'meaning',word:'Word',meaning:'Meaning',snapshotIncomplete:true,attemptCount:8,errorCount:4,errorRate:.5,englishToChinese:{attempts:4,errors:3,correctRate:.25},chineseToEnglish:{attempts:0,errors:0,correctRate:null},fillLetters:{attempts:4,errors:1,correctRate:.75},lastAnsweredAt:'2026-10-10T00:00:00Z',recordedForgetCount:2,forgetCount:null,...coverage,reasons:['high-error-rate','recorded-forgetting']}]})
const response = (data, status = 200) => new Response(JSON.stringify({ success: status === 200, data }), { status })
function load(source, imports) {
  const exports = {}, context = vm.createContext({ console, AbortController, Date, Promise })
  const code = ts.transpileModule(source, { compilerOptions: { module: ts.ModuleKind.CommonJS, target: ts.ScriptTarget.ES2022 } }).outputText
  vm.runInContext(`(function(require,exports){${code}\n})`, context)(imports, exports)
  return exports
}
function harness(fetcher, { english = true, selected = true } = {}) {
  const requests = [], lifecycle = []
  const auth = { isLoggedIn: vue.ref(true), selectedStudent: vue.ref(selected ? { id: 'student-a', name: 'Alice' } : null), teacherSubjects: vue.ref(english ? [3] : [1]), apiFetch(url, options) { requests.push({ url, options }); return fetcher(url, options) } }
  const source = fs.readFileSync(path.join(root, 'src/teacher_portal/frontend/src/composables/useVocabularyErrorProne.ts'), 'utf8')
  const module = load(source, name => name === 'vue' ? { ...vue, onUnmounted: fn => lifecycle.push(fn) } : { useAuth: () => auth })
  const scope = vue.effectScope(), state = scope.run(() => module.useVocabularyErrorProne())
  return { requests, auth, state, dispose() { lifecycle.forEach(fn => fn()); scope.stop() } }
}
function basic(url) { const match=url.match(/students\/([^/]+)\/error-prone\?page=(\d+)/); return response(snapshot(match[1],Number(match[2]))) }
async function render(state) {
  const filename = path.join(root, 'src/teacher_portal/frontend/src/components/VocabularyErrorProne.vue')
  const descriptor = compiler.parse(fs.readFileSync(filename, 'utf8')).descriptor
  const script = compiler.compileScript(descriptor, { id: 'overview', inlineTemplate: true })
  const dateTime = load(fs.readFileSync(path.join(root, 'src/ruoyu.common/frontend/shared/utils/dateTime.ts'), 'utf8'), () => ({}))
  const module = load(script.content, name => name === 'vue' ? vue : name === '@shared/utils/dateTime' ? dateTime : name.endsWith('/EmptyState.vue') ? emptyStateModule(vue) : { useVocabularyErrorProne: () => state })
  return renderToString(vue.createSSRApp(module.default))
}

test('real template shows server reasons, thresholds, all three directions, nullable counts and both coverage levels',async()=>{
 const h=harness(basic);await flush();const html=await render(h.state)
 for(const text of ['高错误率','已记录真实遗忘','至少 3 次','40%','75%','25%','暂无作答','完整遗忘总数：未知','全局历史数据不足','本词义历史数据不足','无可验证起点','词义快照不完整','本页','21']) assert.ok(html.includes(text),text)
 assert.match(html,/填字母：4 次作答，1 次错误，正确率 75%/)
 assert.match(html,/aria-label="填字母正确率 75%"/)
 assert.equal((html.match(/class="direction tone-/g)||[]).length,3)
 assert.doesNotMatch(html,/\d\.0%/,'whole percentages drop the trailing .0')
 assert.equal(h.requests.length,1);assert.ok(h.requests[0].options.signal instanceof AbortSignal);h.dispose()
})
test('each card names its bars as correct rates and colours them by rate like the student statistics',async()=>{
 const h=harness(basic);await flush();const html=await render(h.state)
 assert.equal((html.match(/各题型正确率/g)||[]).length,1)
 assert.match(html,/class="direction tone-low"><span>英 → 中<\/span>/)
 assert.match(html,/class="direction tone-none"><span>中 → 英<\/span>/)
 assert.match(html,/class="direction tone-mid"><span>填字母<\/span>/)
 const source=fs.readFileSync(path.join(root,'src/teacher_portal/frontend/src/components/VocabularyErrorProne.vue'),'utf8')
 assert.match(source,/\.tone-high \{ --tone: var\(--color-accent-green\); \} \.tone-mid \{ --tone: var\(--gold\); \} \.tone-low \{ --tone: var\(--seal\); \}/)
 h.dispose()
})
test('review details show each attempted linked type',async()=>{
 const value=snapshot();Object.assign(value.items[0],{formChoice:{attempts:2,errors:1,correctRate:.5},relationChoice:{attempts:1,errors:0,correctRate:1},formFill:{attempts:1,errors:1,correctRate:0}})
 const h=harness(()=>response(value));await flush();const html=await render(h.state)
 assert.match(html,/变形选择：2 次作答，1 次错误，正确率 50%/)
 assert.match(html,/关系辨认：1 次作答，0 次错误，正确率 100%/)
 assert.match(html,/变形拼写：1 次作答，1 次错误，正确率 0%/)
 h.dispose()
})
test('forgottens with no answers remain selected and empty page keeps global insufficiency',async()=>{
 const value=snapshot();Object.assign(value.items[0],{attemptCount:0,errorCount:0,errorRate:null,lastAnsweredAt:null,englishToChinese:{attempts:0,errors:0,correctRate:null},fillLetters:{attempts:0,errors:0,correctRate:null},reasons:['recorded-forgetting']})
 const h=harness(()=>response(value));await flush();let html=await render(h.state);assert.match(html,/填字母：0 次作答，0 次错误，正确率 暂无作答/);assert.doesNotMatch(html.match(/aria-label="填字母正确率 暂无作答">([\s\S]*?)<\/div>/)[1],/<span/);assert.match(html,/已记录真实遗忘：2 次/)
 value.items=[];await h.state.load();html=await render(h.state);assert.match(html,/本页暂无易错词义/);assert.match(html,/全局历史数据不足/);h.dispose()
})
test('page and retry retain last snapshot with its own page and never clear independent overview',async()=>{
 let failed=false;const h=harness(url=>failed?response(null,503):basic(url));await flush()
 await h.state.load(2);assert.equal(h.state.snapshot.value.page,2);failed=true;await h.state.load(1)
 assert.equal(h.state.page.value,1);assert.equal(h.state.snapshot.value.page,2);assert.match(await render(h.state),/未刷新.*第 2 页/)
 failed=false;await h.state.load();assert.equal(h.state.snapshot.value.page,1);assert.equal(h.state.error.value,'');h.dispose()
})
for(const status of [403,404])test(`HTTP ${status} clears existing snapshot`,async()=>{
 let fail=false;const h=harness(url=>fail?response(null,status):basic(url));await flush();fail=true;await h.state.load();assert.equal(h.state.snapshot.value,null);assert.match(h.state.error.value,status===404?/学生不存在/:/无权查看/);h.dispose()
})
for(const invalid of ['owner','page','size'])test(`invalid ${invalid} is unavailable and preserves prior snapshot`,async()=>{
 let bad=false;const h=harness(url=>{const d=snapshot();if(bad)d[invalid==='owner'?'studentId':invalid]=invalid==='owner'?'other':999;return response(d)});await flush();bad=true;await h.state.load();assert.ok(h.state.error.value);assert.equal(h.state.snapshot.value.page,1);h.dispose()
})
for(const action of ['switch','logout','close','unmount','permission'])test(`${action} clears, resets page and rejects late responses`,async()=>{
 let delayed=false,resolve;const h=harness(url=>delayed?new Promise(r=>resolve=r):basic(url));await flush();await h.state.load(2)
 delayed=true;const old=h.state.load(2);const signal=h.requests.at(-1).options.signal;delayed=false
 if(action==='switch')h.auth.selectedStudent.value={id:'student-b',name:'Bob'}
 else if(action==='logout')h.auth.isLoggedIn.value=false
 else if(action==='permission')h.auth.teacherSubjects.value=[1]
 else h.dispose()
 assert.equal(h.state.snapshot.value,null);assert.equal(h.state.page.value,1);assert.equal(signal.aborted,true)
 resolve(response({...snapshot(),total:999}));await old;await flush();assert.notEqual(h.state.snapshot.value?.total,999)
 if(action==='switch'){assert.equal(h.state.snapshot.value.studentId,'student-b');assert.equal(h.state.snapshot.value.page,1)}
 if(!['close','unmount'].includes(action))h.dispose()
})
test('late page response cannot overwrite newer page or refresh',async()=>{
 let delayed=false,resolve;const h=harness(url=>delayed?new Promise(r=>resolve=r):basic(url));await flush()
 delayed=true;const old=h.state.load(2);delayed=false;await h.state.load(1);resolve(response(snapshot('student-a',2)));await old
 assert.equal(h.state.snapshot.value.page,1);h.dispose()
})
for(const options of [{english:false},{selected:false}])test(`no unauthorized request ${JSON.stringify(options)}`,async()=>{
 const h=harness(basic,options);await flush();assert.equal(h.requests.length,0);h.dispose()
})
