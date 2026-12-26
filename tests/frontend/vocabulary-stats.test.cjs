const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const { emptyStateModule } = require('./empty-state-fixture.cjs')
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
  const imports=name=>name==='vue'?vue:name.endsWith('/EmptyState.vue')?emptyStateModule(vue):name.endsWith('/useVocabularyStats')?{useVocabularyStats:()=>state}:format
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
 assert.match(html,/词形词性<\/span>/,'the linked types count together in the type summary')
 assert.match(html,/4 次错 2 次/)
 h.dispose()
})
test('statistics display global/card coverage, true recorded lower bound and nullable rates without invented zeros',async()=>{const h=harness('useVocabularyStats',basic);await flush();const html=await render('VocabularyStats',{...h.state,...format});assert.match(html,/个已掌握的词/);assert.match(html,/已记录 2 次，总次数未知/);assert.match(html,/历史数据不足，可能还有易错词没有列出来/);assert.match(html,/历史数据不足，这个词早期的记忆记录有缺失/);assert.match(html,/暂无作答/);assert.match(html,/作答：无法确定<br>记忆状态：无法确定/);assert.match(html,/作答：无法确定；记忆状态：无法确定(?:<!--.*?-->)?。有 1 条记忆记录不完整/);assert.match(html,/释义不完整/);assert.match(html,/没有进行中的计划/);assert.match(html,/其他阶段来自全部学习历史/);assert.match(html,/<dt>错误率<\/dt><dd>暂无作答/);assert.doesNotMatch(html,/<dd>0%/);assert.doesNotMatch(html,/class="types"/,'nothing answered, so no type summary');await h.state.loadPage(2);const empty=await render('VocabularyStats',{...h.state,...format});assert.match(empty,/当前页没有易错词/);assert.match(empty,/历史数据不足/);assert.equal(h.state.errorProne.value.page,2);h.dispose()})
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
 assert.equal((html.match(/class="record-type" role="group"/g)||[]).length,3);assert.match(html,/3 次错 1 次/);assert.match(html,/5 次错 3 次/);assert.match(html,/错 <b>5<\/b>\/12/);assert.match(html,/41\.7%(?:<!--.*?-->)?（12 次错 5 次）/);assert.match(html,/释义不完整/);assert.match(html,/历史数据不足/)
 h.dispose()
})
for(const [name,value,text] of [['no attempts',{attempts:0,errors:0,correctRate:null},'暂无作答'],['all wrong',{attempts:4,errors:4,correctRate:0},'0%'],['all correct',{attempts:4,errors:0,correctRate:1},'100%']])test(`fill-letter ${name} keeps null distinct from zero`,async()=>{
 const data=prone();data.items=[{...item,fillLetters:value}];const h=harness('useVocabularyStats',url=>response(url.includes('/overview?')?overview:data));await flush()
 const html=await render('VocabularyStats',{...h.state,...format});assert.ok(html.includes(`aria-label="填字母：作答 ${value.attempts} 次，错误 ${value.errors} 次，正确率 ${text}"`));assert.equal(html.includes('填字母 暂无作答，'),!value.attempts);if(value.attempts)assert.ok(html.includes(`<b>${value.errors}</b>/${value.attempts}`));h.dispose()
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
test('each word marks the question types that go wrong, and the type summary adds them up',async()=>{
 const data=prone();data.items=[{...item,attemptCount:10,errorCount:4,errorRate:.4,englishToChinese:{attempts:5,errors:3,correctRate:.4},chineseToEnglish:{attempts:0,errors:0,correctRate:null},fillLetters:{attempts:5,errors:1,correctRate:.8},partOfSpeechChoice:{attempts:2,errors:0,correctRate:1}},{...item,wordKey:'other'}]
 const h=harness('useVocabularyStats',url=>response(url.includes('/overview?')?overview:data));await flush()
 const html=await render('VocabularyStats',{...h.state,...format})
 const first=html.slice(html.indexOf('class="word"'))
 assert.deepEqual([...first.matchAll(/class="cell ?(is-\w+)"/g)].map(match=>match[1]),['is-bad','is-none','is-some','is-none','is-none','is-none'])
 assert.match(html,/class="type is-worst"[^>]*><span class="type-name">英→中/,'the highest error share stands out')
 assert.doesNotMatch(html,/<span class="type-name">中→英/,'a type nobody answered is left out')
 h.dispose()
})
test('type grouping adds the linked types together and lists the most errors first',()=>{
 const of=(word,fill,extra={})=>({...item,word,fillLetters:{attempts:fill[0],errors:fill[1],correctRate:null},...extra})
 const items=[of('a',[4,1]),of('b',[3,3]),of('c',[6,3]),of('d',[2,0],{formChoice:{attempts:2,errors:1,correctRate:.5},relationChoice:{attempts:1,errors:0,correctRate:1},formFill:{attempts:1,errors:1,correctRate:0},partOfSpeechChoice:{attempts:3,errors:1,correctRate:2/3}})]
 const types=format.vocabularyErrorTypes(items)
 assert.deepEqual([...types].map(type=>[type.id,type.attempts,type.errors,type.words]),[['spelling',15,7,3],['forms',7,3,1]])
 assert.deepEqual([...format.vocabularyErrorsIn(items,'spelling')].map(row=>row.word),['b','c','a'])
 assert.deepEqual([...format.vocabularyErrorsIn(items,'forms')].map(row=>row.word),['d'])
 assert.deepEqual([...format.vocabularyErrorTypes([item])],[])
})
test('due reviews and an empty history lead to daily study; the read asks for the largest page',async()=>{
 let data=overview;const h=harness('useVocabularyStats',url=>url.includes('/overview?')?response(data):basic(url));await flush()
 assert.ok(h.requests.some(r=>/error-prone\?page=1&size=100$/.test(r.url)))
 assert.match(await render('VocabularyStats',{...h.state,...format}),/条释义已到复习时间[\s\S]*去今日学习/)
 data={...overview,dueReviews:0};await h.state.loadOverview();let html=await render('VocabularyStats',{...h.state,...format})
 assert.match(html,/复习都跟上了/);assert.doesNotMatch(html,/去今日学习/)
 data={...overview,vocabularySize:0,dueReviews:0,stages:{new:0,learning:0,familiar:0,mastered:0}};await h.state.loadOverview();html=await render('VocabularyStats',{...h.state,...format})
 assert.match(html,/还没有要复习的词/);assert.match(html,/去今日学习/);h.dispose()
})
