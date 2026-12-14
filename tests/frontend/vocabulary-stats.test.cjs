const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const {createRequire}=require('node:module'),root=path.resolve(__dirname,'../..'),portal=createRequire(path.join(root,'src/user_portal/frontend/package.json'))
const vue=portal('vue'),ts=portal('typescript'),compiler=portal('@vue/compiler-sfc'),{renderToString}=portal('@vue/server-renderer')
const flush=async()=>{for(let i=0;i<12;i++){await new Promise(r=>setImmediate(r));await vue.nextTick()}}
const response=(data,status=200)=>new Response(JSON.stringify({success:status===200,data}),{status})
const coverage={stateCoverageStart:null,answerCoverageStart:null,knownStateLogCount:2,unknownStateLogCount:1,historyInsufficient:true}
const item={...coverage,wordKey:'word',meaningKey:'meaning',word:'word',meaning:'释义',snapshotIncomplete:true,attemptCount:0,errorCount:0,errorRate:null,englishToChinese:{attempts:0,errors:0,correctRate:null},chineseToEnglish:{attempts:0,errors:0,correctRate:null},fillLetters:{attempts:0,errors:0,correctRate:null},lastAnsweredAt:null,recordedForgetCount:2,forgetCount:null,reasons:['recorded-forgetting']}
const prone=(page=1)=>({...coverage,studentId:'student-a',requestNow:'2026-10-11T06:00:00Z',windowStart:'2026-09-11T06:00:00Z',windowEnd:'2026-10-11T06:00:00Z',page,size:20,total:21,thresholds:{windowDays:30,minimumAttempts:3,errorRateThreshold:.4,minimumForgetCount:2},items:page===1?[item]:[]})
const overview={studentId:'student-a',vocabularySize:3,stages:{new:7,learning:2,familiar:1,mastered:3},dueReviews:8,plan:null}
function load(file,imports){const context=vm.createContext({exports:{},console,AbortController,URLSearchParams,Date,Intl});const code=ts.transpileModule(fs.readFileSync(path.join(root,file),'utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText;vm.runInContext(`(function(require,exports){${code}\n})`,context)(imports,context.exports);return context.exports}
function harness(kind,fetcher){const lifecycle=[],requests=[],auth={isLoggedIn:vue.ref(true),selectedStudent:vue.ref({id:'student-a'}),apiFetch:(url,options)=>{requests.push({url,options});return fetcher(url,options)}}
 const imports=name=>name==='vue'?{...vue,onUnmounted:fn=>lifecycle.push(fn)}:name.includes('useAuth')?{useAuth:()=>auth}:name.endsWith('/homeworkDates')?load('src/user_portal/frontend/src/utils/homeworkDates.ts',imports):name.includes('useHomeworkBadge')?load('src/user_portal/frontend/src/composables/useHomeworkBadge.ts',imports):name.includes('useHomework')?load('src/user_portal/frontend/src/composables/useHomework.ts',imports):{}
 const module=load(`src/user_portal/frontend/src/composables/${kind}.ts`,imports),scope=vue.effectScope(),state=scope.run(()=>module[kind]());return{state,auth,requests,dispose(){lifecycle.forEach(fn=>fn());scope.stop()}}}
const basic=url=>response(url.includes('/overview?')?overview:prone(Number(new URL(url,'http://fixture').searchParams.get('page')||1)))
async function render(component,state){const descriptor=compiler.parse(fs.readFileSync(path.join(root,`src/user_portal/frontend/src/components/${component}.vue`),'utf8')).descriptor
 if(component==='VocabularyStats'){
  const script=compiler.compileScript(descriptor,{id:component,inlineTemplate:true})
  const context=vm.createContext({exports:{}}),code=ts.transpileModule(script.content,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText
  const imports=name=>name==='vue'?vue:name.endsWith('/useVocabularyStats')?{useVocabularyStats:()=>state}:format
  vm.runInContext(`(function(require,exports){${code}\n})`,context)(imports,context.exports)
  return renderToString(vue.createSSRApp(context.exports.default))
 }
 const template=compiler.compileTemplate({source:descriptor.template.content,filename:component+'.vue',id:component});assert.equal(template.errors.length,0)
 const context=vm.createContext({exports:{}}),code=ts.transpileModule(template.code,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText;vm.runInContext(`(function(require,exports){${code}\n})`,context)(()=>vue,context.exports)
 return renderToString(vue.createSSRApp({setup:()=>state,render:context.exports.render}))}
const dateTime=load('src/ruoyu.common/frontend/shared/utils/dateTime.ts',()=>({})),format=load('src/user_portal/frontend/src/types/vocabularyStats.ts',name=>name==='@shared/utils/dateTime'?dateTime:{})
test('statistics shows attempted linked types with their individual counts',async()=>{
 const data=prone();data.items=[{...item,formChoice:{attempts:2,errors:1,correctRate:.5},relationChoice:{attempts:1,errors:0,correctRate:1},formFill:{attempts:1,errors:1,correctRate:0}}]
 const h=harness('useVocabularyStats',url=>response(url.includes('/overview?')?overview:data));await flush()
 const html=await render('VocabularyStats',h.state)
 assert.match(html,/变形选择：作答 2 次，错误 1 次，正确率 50%/)
 assert.match(html,/关系辨认：作答 1 次，错误 0 次，正确率 100%/)
 assert.match(html,/变形拼写：作答 1 次，错误 1 次，正确率 0%/)
 h.dispose()
})
test('statistics display global/card coverage, true recorded lower bound and nullable rates without invented zeros',async()=>{const h=harness('useVocabularyStats',basic);await flush();const html=await render('VocabularyStats',{...h.state,...format});assert.match(html,/我的统计|已掌握的词/);assert.match(html,/已记录 2 次/);assert.match(html,/窗口总次数 未知（历史数据不足）/);assert.match(html,/暂无作答/);assert.match(html,/暂无可验证起点/);assert.match(html,/快照不完整/);assert.match(html,/没有进行中的计划/);assert.match(html,/其他阶段来自全部学习历史/);assert.doesNotMatch(html,/错误率 0%/);await h.state.loadPage(2);const empty=await render('VocabularyStats',{...h.state,...format});assert.match(empty,/当前页没有符合条件/);assert.match(empty,/历史数据不足/);assert.equal(h.state.errorProne.value.page,2);h.dispose()})
test('overview failure does not block error-prone history, retry keeps same-student data',async()=>{let fail=true;const h=harness('useVocabularyStats',url=>url.includes('/overview?')&&fail?response(null,503):basic(url));await flush();assert.equal(h.state.overview.value,null);assert.equal(h.state.errorProne.value.total,21);assert.ok(h.state.overviewError.value);fail=false;await h.state.loadOverview();assert.equal(h.state.overview.value.vocabularySize,3);fail=true;await h.state.loadOverview();assert.equal(h.state.overview.value.vocabularySize,3);h.dispose()})
test('newer page wins over an aborted older page and failed page keeps committed page',async()=>{let resolve,delay=false,fail=false;const h=harness('useVocabularyStats',url=>delay&&url.includes('page=2')?new Promise(r=>resolve=r):fail?response(null,503):basic(url));await flush();delay=true;const old=h.state.loadPage(2);await flush();await h.state.loadPage(3);resolve(response(prone(2)));await old;assert.equal(h.state.errorProne.value.page,3);fail=true;await h.state.loadPage(4);assert.equal(h.state.errorProne.value.page,3);assert.ok(h.state.errorProneError.value);h.dispose()})
for(const phase of ['overview','error-prone'])for(const action of ['switch','logout','dispose'])test(`${action} clears statistics and rejects late ${phase}`,async()=>{let delayed=true,resolve;const h=harness('useVocabularyStats',url=>delayed&&url.includes('/'+phase+'?')?new Promise(r=>resolve=r):basic(url));await flush();delayed=false;if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose();await flush();resolve(response(phase==='overview'?{...overview,vocabularySize:999}:prone(7)));await flush();assert.ok(h.requests.some(r=>r.options.signal.aborted));if(action==='switch'){assert.notEqual(h.state.overview.value?.vocabularySize,999);assert.notEqual(h.state.errorProne.value?.page,7)}else{assert.equal(h.state.overview.value,null);assert.equal(h.state.errorProne.value,null)}h.dispose()})
const homework=types=>({items:types.map((type,i)=>({id:'hw'+i,studentId:'student-a',subject:3,homeworkType:type,planId:type==='VocabularyPlan'?'plan':null,status:1,createdAt:'2026-10-11',detail:null})),pageMeta:{page:1,size:20,totalCount:types.length,totalPages:1}})
test('homework reads only ordinary/check-in data and rejects retired task types without statistics calls',async()=>{
 let types=['Normal','PeriodicCheckIn'];const h=harness('useHomeworkList',url=>response(url.includes('/calendar')?{requiredDays:3,windowStart:'2026-10-01',windowEnd:'2026-10-03',submissions:[]}:homework(types)))
 await flush();assert.equal(h.state.allItems.value.length,2);assert.equal(h.requests.some(r=>r.url.includes('/plans/stats')),false)
 types=['VocabularyPlan'];await h.state.loadList();assert.equal(h.state.allItems.value.length,0);assert.ok(h.state.listError.value);assert.equal(h.requests.some(r=>r.url.includes('/plans/stats')),false);h.dispose()
})
for(const action of ['switch','logout','dispose'])test(`${action} cancels homework reads and rejects late cards`,async()=>{
 let delayed=true,resolve;const h=harness('useHomeworkList',url=>delayed&&url.startsWith('/api/homework?')?new Promise(r=>resolve=r):response(homework(['Normal'])));await flush();delayed=false
 if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose();await flush();resolve(response(homework(['PeriodicCheckIn'])));await flush()
 assert.ok(h.requests.some(r=>r.options.signal.aborted));if(action==='switch')assert.equal(h.state.allItems.value[0].homeworkType,'Normal');else assert.equal(h.state.allItems.value.length,0);h.dispose()
})
test('homework cards retain ordinary/check-in actions without vocabulary progress',async()=>{
 const state={item:{homeworkType:'Normal',title:'练习'},subjectName:'英语',statusLabel:'待提交',statusKey:'pending',headTime:'今天',deadlineText:'不限截止',gradingText:'分数制',overdue:false,scoreText:'',submissionText:'尚未提交',getSubjectClass:()=>'',handleClick:()=>{},calendar:null,checkedToday:false,inWindowToday:false}
 let html=await render('HomeworkCard',state);assert.match(html,/练习|去提交/);assert.doesNotMatch(html,/背单词|学习进度|进入每日学习/)
 html=await render('HomeworkCard',{...state,item:{homeworkType:'PeriodicCheckIn'}});assert.match(html,/打卡任务|查看日历/);assert.doesNotMatch(html,/进入每日学习/)
})
test('all three accuracy rows preserve exact server counts, fractional rates and accessible labels',async()=>{
 const data=prone();data.items=[{...item,attemptCount:12,errorCount:5,errorRate:5/12,englishToChinese:{attempts:3,errors:1,correctRate:2/3},chineseToEnglish:{attempts:5,errors:3,correctRate:.4},fillLetters:{attempts:4,errors:1,correctRate:.75}}]
 const h=harness('useVocabularyStats',url=>response(url.includes('/overview?')?overview:data));await flush()
 const html=await render('VocabularyStats',{...h.state,...format})
 for(const [label,attempts,errors,rate] of [['英→中',3,1,'66.7%'],['中→英',5,3,'40%'],['填字母',4,1,'75%']])assert.ok(html.includes(`aria-label="${label}：作答 ${attempts} 次，错误 ${errors} 次，正确率 ${rate}"`))
 assert.equal((html.match(/role="group"/g)||[]).length,3);assert.match(html,/width:67%/);assert.match(html,/width:40%/);assert.match(html,/width:75%/);assert.match(html,/填字母 4 次作答、错误 1 次/);assert.match(html,/错 5\/12/);assert.match(html,/快照不完整/);assert.match(html,/历史数据不足/)
 h.dispose()
})
for(const [name,value,text] of [['no attempts',{attempts:0,errors:0,correctRate:null},'暂无作答'],['all wrong',{attempts:4,errors:4,correctRate:0},'0%'],['all correct',{attempts:4,errors:0,correctRate:1},'100%']])test(`fill-letter ${name} keeps null distinct from zero`,async()=>{
 const data=prone();data.items=[{...item,fillLetters:value}];const h=harness('useVocabularyStats',url=>response(url.includes('/overview?')?overview:data));await flush()
 const html=await render('VocabularyStats',{...h.state,...format});assert.ok(html.includes(`aria-label="填字母：作答 ${value.attempts} 次，错误 ${value.errors} 次，正确率 ${text}"`));assert.ok(html.includes(`<span>填字母</span><div class="rate" aria-hidden="true"><i style="width:${value.correctRate===1?100:0}%;"></i></div><b>${text}</b>`));h.dispose()
})
test('failed statistics refresh preserves the committed fill-letter row and retry replaces it',async()=>{
 let fail=false;const data=prone();data.items=[{...item,fillLetters:{attempts:4,errors:1,correctRate:.75}}];const h=harness('useVocabularyStats',url=>url.includes('/overview?')?response(overview):fail?response(null,503):response(data));await flush()
 fail=true;await h.state.loadPage();let html=await render('VocabularyStats',{...h.state,...format});assert.match(html,/已显示的数据未刷新/);assert.match(html,/填字母：作答 4 次，错误 1 次，正确率 75%/)
 fail=false;data.items[0].fillLetters={attempts:5,errors:1,correctRate:.8};await h.state.loadPage();html=await render('VocabularyStats',{...h.state,...format});assert.match(html,/填字母：作答 5 次，错误 1 次，正确率 80%/);assert.doesNotMatch(html,/已显示的数据未刷新/);h.dispose()
})
test('a first statistics read that fails does not mention data that was never shown',async()=>{
 const h=harness('useVocabularyStats',url=>url.includes('/overview?')?response(overview):response(null,503));await flush()
 const html=await render('VocabularyStats',{...h.state,...format});assert.match(html,/易错词统计暂时不可用，请重试/);assert.doesNotMatch(html,/已显示的数据未刷新/);assert.match(html,/class="ip-alert"/);h.dispose()
})
for(const action of ['switch','logout','dispose'])test(`populated fill-letter counts cannot return after ${action}`,async()=>{
 let delay=false,resolve;const data=prone();data.items=[{...item,fillLetters:{attempts:777,errors:111,correctRate:.857}}]
 const h=harness('useVocabularyStats',url=>delay&&url.includes('/error-prone?')?new Promise(r=>resolve=r):basic(url));await flush();delay=true;const pending=h.state.loadPage();await flush();delay=false
 if(action==='switch')h.auth.selectedStudent.value={id:'student-b'};else if(action==='logout')h.auth.isLoggedIn.value=false;else h.dispose();await flush();resolve(response(data));await pending;await flush()
 const html=await render('VocabularyStats',{...h.state,...format});assert.doesNotMatch(html,/作答 777 次|错误 111 次|85.7%/);if(action!=='switch')assert.equal(h.state.errorProne.value,null);h.dispose()
})
test('accuracy rows carry a tone from the correct rate and the error ring only renders with a rate',async()=>{
 const data=prone();data.items=[{...item,attemptCount:10,errorCount:4,errorRate:.4,englishToChinese:{attempts:5,errors:3,correctRate:.4999},chineseToEnglish:{attempts:0,errors:0,correctRate:null},fillLetters:{attempts:5,errors:1,correctRate:.8},partOfSpeechChoice:{attempts:2,errors:1,correctRate:.5}},{...item,wordKey:'other'}]
 const h=harness('useVocabularyStats',url=>response(url.includes('/overview?')?overview:data));await flush()
 const html=await render('VocabularyStats',{...h.state,...format})
 for(const [tone,label] of [['tone-low','英→中'],['tone-none','中→英'],['tone-high','填字母'],['tone-mid','词性选择']])assert.match(html,new RegExp(`class="${tone}" role="group" aria-label="${label}：`))
 assert.equal((html.match(/class="error-rate has-rate" style="--rate:0.4;"/g)||[]).length,1);assert.equal((html.match(/class="error-rate"[^>]*><strong>—<\/strong>/g)||[]).length,1)
 h.dispose()
})

test('a failed page target is cleared on success and cannot follow a student switch', async () => {
  let fail = true
  const h = harness('useVocabularyStats', url =>
    fail && url.includes('page=2') ? response(null, 503) : basic(url))
  try {
    await flush()
    await h.state.loadPage(2)
    assert.equal(h.state.failedPage.value, 2)
    assert.equal(h.state.errorProne.value.page, 1)
    fail = false
    await h.state.loadPage(h.state.failedPage.value)
    assert.equal(h.state.failedPage.value, undefined)
    assert.equal(h.state.errorProne.value.page, 2)
    fail = true
    await h.state.loadPage(2)
    h.auth.selectedStudent.value = { id: 'student-b' }
    assert.equal(h.state.failedPage.value, undefined)
    await flush()
    assert.equal(h.state.errorProne.value.page, 1)
  } finally { h.dispose() }
})
