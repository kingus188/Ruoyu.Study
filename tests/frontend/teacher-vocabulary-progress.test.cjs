const {test}=require('node:test'), assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path'),{createRequire}=require('node:module')
const root=path.resolve(__dirname,'../..'),frontend=root+'/src/teacher_portal/frontend',portal=createRequire(frontend+'/package.json')
const vue=portal('vue'),ts=portal('typescript'),compiler=portal('@vue/compiler-sfc'),{renderToString}=portal('@vue/server-renderer')
const settle=async()=>{for(let i=0;i<8;i++){await new Promise(r=>setImmediate(r));await vue.nextTick()}}
const student='22222222-2222-2222-2222-222222222222',other='44444444-4444-4444-4444-444444444444',planId='33333333-3333-3333-3333-333333333333'
const plan=(owner=student)=>({id:planId,studentId:owner,bookId:'fixture-book',unitIds:[],dailyNewWords:20,controller:'Teacher',status:'Active',version:1,totalWords:10})
const stats=(owner=student)=>({planId,missing:false,studentId:owner,status:'Active',totalWords:10,learnedWords:12,learningProgress:1.2,checkInDays:3,elapsedDays:2,checkInRate:1.5,previouslyLearnedWords:4})
const response=(data,status=200)=>new Response(JSON.stringify({success:status===200,data,total:1,totalPages:1}),{status})
function harness({realEnums=false,realLogin=false}={}){
 const values=new Map(), requests=[], lifecycle=[],toasts=[], cache=new Map()
 const storage={getItem:k=>values.get(k)||null,setItem:(k,v)=>values.set(k,v),removeItem:k=>values.delete(k)}
 let auth,handler
 const context=vm.createContext({console,localStorage:storage,atob,FormData,Response,URLSearchParams,AbortController,DOMException,setTimeout,clearTimeout,crypto:require('node:crypto').webcrypto,window:{addEventListener(){},removeEventListener(){}},fetch:async(url,init={})=>{requests.push({url,init});return handler(url,init)}})
 const runtime={...vue,provide(){},onMounted(){},onUnmounted:fn=>lifecycle.push(fn)}
 function load(source){const exports={};const code=ts.transpileModule(source,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText;vm.runInContext('(function(require,exports){'+code+'\n})',context)(resolve,exports);return exports}
 function resolve(name){
  if(name==='vue')return runtime
  if(name==='@shared/utils/url')return {apiUrl:u=>u,resolveImageUrl:u=>u}
  if(name==='@shared/utils/login')return realLogin?load(fs.readFileSync(root+'/src/ruoyu.common/frontend/shared/utils/login.ts','utf8')):{requestLogin:async()=>{throw new Error('Unused login')}}
  if(name==='@shared/utils/portalSwitch'||name==='@shared/utils/sessionRefresh'){if(!cache.has(name))cache.set(name,load(fs.readFileSync(root+'/src/ruoyu.common/frontend/shared/'+name.slice(8)+'.ts','utf8')));return cache.get(name)}
  if(name==='@shared/composables/useStudentContext')return {STUDENT_CONTEXT_KEY:'fixture'}
  if(name==='@shared/composables/useToast')return {useToast:()=>({showToast:(...args)=>toasts.push(args)})}
  if(name==='@shared/utils/record')return {formatTime:()=>'',getSubjectClass:()=>''}
  if(name==='@shared/composables/useLazyImage')return {useLazyImage:()=>({state:{loading:vue.ref(false),shouldLoad:vue.ref(false)},onLoad(){},onError(){}})}
  if(!realEnums && name==='@/composables/useEnumOptions')return {useEnumOptions:()=>({enumOptions:vue.ref({subjects:[]}),loadEnumOptions:async()=>{},getSubjectName:()=> '英语'})}
  if(name==='@/composables/useReanalyzePolling')return {useReanalyzePolling:()=>({onJobDone:()=>()=>{},loadActiveOnMount:async()=>{},getStatusForItem:()=>null})}
  if(name==='./useAuth')return {useAuth:()=>auth}
  if(name==='@/composables/useAuth')return {useAuth:()=>auth}
  if(name.startsWith('@/composables/')){if(!cache.has(name))cache.set(name,load(fs.readFileSync(frontend+'/src/'+name.slice(2)+'.ts','utf8')));return cache.get(name)}
  if(name.endsWith('VocabularyPlanStatistics.vue')){const file=frontend+'/src/components/VocabularyPlanStatistics.vue';const d=compiler.parse(fs.readFileSync(file,'utf8'),{filename:file}).descriptor;return load(compiler.compileScript(d,{id:'real-statistics',inlineTemplate:true}).content)}
  if(name.endsWith('.vue'))return {default:{render:()=>null}}
  throw new Error('Unexpected import '+name)
 }
 auth=load(fs.readFileSync(frontend+'/src/composables/useAuth.ts','utf8')).useAuth();auth.isLoggedIn.value=true;auth.selectedStudent.value={id:student,name:'Alice'};auth.selectedSubject.value=3;auth.teacherSubjects.value=[3]
 storage.setItem('teacherAuthToken','e30.'+Buffer.from(JSON.stringify({exp:4102444800})).toString('base64')+'.fixture')
 handler=(url,init)=>{if(url.includes('/plans/stats?'))return response([stats(new URL(url,'http://fixture').searchParams.get('studentId'))]);if(url.endsWith('/batch-get'))return response({plans:[plan(auth.selectedStudent.value?.id)]});if(url.startsWith('/api/homework?'))return response({items:[{id:'task',homeworkType:'VocabularyPlan',planId,studentId:auth.selectedStudent.value?.id,subject:3,title:'Fixture assignment'}],pageMeta:{totalCount:1,totalPages:2}});return response([])}
 const scope=vue.effectScope()
 function component(name,props={}){const filename=frontend+'/src/components/'+name+'.vue',descriptor=compiler.parse(fs.readFileSync(filename,'utf8'),{filename}).descriptor,script=compiler.compileScript(descriptor,{id:name});return scope.run(()=>load(script.content).default.setup(props,{expose(){},emit(){}}))}
 function composable(name,args){return scope.run(()=>resolve('@/composables/'+name)[name](...args))}
 return {auth,requests,toasts,storage,component,composable,setHandler:fn=>handler=fn,basic:()=>handler,dispose(){lifecycle.forEach(fn=>fn());scope.stop()}}
}
for(const category of ['pending','mistake','homework'])test(`real auth logout ${category}: zero unhandled, no new fetch and cleared old detail`,async()=>{
 const h=harness(),state=h.component('RecordList');state.activeCategory.value=category;await state.loadRecords();const before=h.requests.length;state.showVocabPlanDetail.value=true;state.vocabPlanId.value=planId
 const errors=[],listener=e=>errors.push(e);process.on('unhandledRejection',listener)
 try{h.auth.logout();await settle();assert.deepEqual(errors,[]);assert.equal(h.requests.length,before);assert.equal(state.recordList.value.length,0);assert.equal(state.showVocabPlanDetail.value,false)}finally{process.off('unhandledRejection',listener);h.dispose()}
})
for(const stage of ['homework','batch-get','stats'])for(const action of ['switch','logout','refresh','unmount'])test(`outer ${stage} ${action}: cancel signal, reject late data and stop old enrichment`,async()=>{
 const h=harness(),state=h.component('RecordList');state.activeCategory.value='homework';const basic=h.basic();let release,delayed=true
 h.setHandler((url,init)=>delayed&&url.includes(stage==='homework'?'/api/homework?':stage==='stats'?'/plans/stats?':'/batch-get')?new Promise(r=>release=()=>r(stage==='homework'?response({items:[{id:'late',homeworkType:'VocabularyPlan',planId,subject:3}],pageMeta:{totalCount:1,totalPages:1}}):stage==='stats'?response([stats()]):response({plans:[plan()]}))):basic(url,init))
 const pending=state.loadRecords();await settle();const held=h.requests.at(-1);assert.equal(typeof release,'function');delayed=false
 if(action==='switch')h.auth.selectedStudent.value={id:other,name:'Bob'};else if(action==='logout')h.auth.logout();else if(action==='refresh')await state.loadRecords();else h.dispose()
 const requestsAfter=h.requests.length;assert.equal(held.init.signal.aborted,true);release();await pending;await settle()
 assert.ok(!state.recordList.value.some(x=>x.id==='late'));if(action!=='switch')assert.equal(h.requests.length,requestsAfter)
 if(action==='switch')assert.ok(state.recordList.value.every(x=>!x.vocabStats||x.vocabStats.missing||x.vocabStats.studentId===other))
 if(action!=='unmount')h.dispose()
})
test('no vocabulary row makes zero batch/stats calls; ordinary and periodic retain their detail routes',async()=>{
 const h=harness(),state=h.component('RecordList');state.activeCategory.value='homework';h.setHandler(()=>response({items:[{id:'normal',homeworkType:'Normal',subject:3},{id:'periodic',homeworkType:'PeriodicCheckIn',subject:3}],pageMeta:{totalCount:2,totalPages:1}}));await state.loadRecords()
 // The 作业 card reads the periodic task's own progress in the background; nothing vocabulary-related is requested.
 assert.equal(h.requests.filter(r=>/batch-get|plans\/stats/.test(r.url??r.path??String(r))).length,0);assert.equal(h.requests.filter(r=>/\/api\/homework\?/.test(r.url??r.path??String(r))).length,1)
 state.handleCardClick(state.recordList.value[0]);assert.equal(state.showNormalHomework.value,true);state.handleCardClick(state.recordList.value[1]);assert.equal(state.showTaskProgress.value,true);h.dispose()
})
test('list stats failure preserves same-plan successful snapshot with explicit retry, missing stays missing',async()=>{
 const h=harness(),state=h.component('RecordList');state.activeCategory.value='homework';await state.loadRecords();assert.equal(state.recordList.value[0].vocabStats.learningProgress,1.2);const basic=h.basic();h.setHandler((url,init)=>url.includes('/plans/stats?')?response(null,503):basic(url,init));await state.loadRecords();assert.match(state.recordList.value[0].vocabStatsError,/统计暂不可用/);assert.equal(state.recordList.value[0].vocabStats.learningProgress,1.2)
 h.setHandler((url,init)=>url.includes('/plans/stats?')?response([{planId,missing:true}]):basic(url,init));await state.loadRecords();assert.equal(state.recordList.value[0].vocabStats.missing,true);assert.equal(state.recordList.value[0].vocabStatsError,'');h.dispose()
})
for(const error of ['no-token','401','abort','unknown'])test(`shared auth/error boundary ${error} never becomes unhandled or fake successful empty data`,async()=>{
 const h=harness(),state=h.component('RecordList');state.activeCategory.value='mistake';if(error==='no-token')h.storage.removeItem('teacherAuthToken');else h.setHandler(()=>{if(error==='401')return response(null,401);throw error==='abort'?new DOMException('Aborted','AbortError'):new Error('Unexpected failure')});await state.loadRecords();await settle();assert.equal(state.isLoading.value,false);assert.equal(state.listError.value,error==='unknown'?'列表暂不可用，请重试':'');if(['no-token','401'].includes(error))assert.equal(h.auth.isLoggedIn.value,false);h.dispose()
})
for(const action of ['switch','logout','close','unmount','replace-plan'])test(`detail ${action} rejects late plan and cancels stats`,async()=>{
 const h=harness(),props=vue.reactive({visible:false,planId,studentId:student}),state=h.component('VocabPlanDetailModal',props);const basic=h.basic();let release
 h.setHandler((url,init)=>url.endsWith('/batch-get')?new Promise(r=>release=()=>r(response({plans:[plan()]}))):basic(url,init));props.visible=true;await settle();const held=h.requests.find(r=>r.url.endsWith('/batch-get'))
 h.setHandler(basic);const releaseOriginal=release
 if(action==='switch'){props.studentId=other;h.auth.selectedStudent.value={id:other}}else if(action==='logout')h.auth.logout();else if(action==='close')props.visible=false;else if(action==='replace-plan')props.planId='new-plan';else h.dispose()
 assert.equal(held.init.signal.aborted,true);releaseOriginal();await settle();assert.notEqual(state.plan.value?.studentId,student);if(action!=='unmount')h.dispose()
})
test('true statistics template displays statuses, zero denominators and unclamped ratios',async()=>{
 const file=frontend+'/src/components/VocabularyPlanStatistics.vue',d=compiler.parse(fs.readFileSync(file,'utf8')).descriptor,template=compiler.compileTemplate({source:d.template.content,filename:file,id:'statistics'}),exports={};const code=ts.transpileModule(template.code,{compilerOptions:{module:ts.ModuleKind.CommonJS}}).outputText;vm.runInNewContext('(function(require,exports){'+code+'})')(()=>vue,exports)
 for(const status of ['Active','Completed','Ended']){const value={...stats(),status,totalWords:0};const html=await renderToString(vue.createSSRApp({setup:()=>({stats:value,error:'',loading:false,percentage:v=>`${v*100}%`,vocabPlanStatusLabel:realStatusLabel()}),render:exports.render}));for(const text of ['12 / 0','120%','150%','已在其他计划中学过 4 个',status==='Active'?'新词已学完 · 复习中':status==='Completed'?'已完成':'已结束'])assert.ok(html.includes(text),text)}
})
// The real status helper: an Active plan whose scope is learned reads "新词已学完 · 复习中", never "已完成".
function realStatusLabel(){const exports={},code=ts.transpileModule(fs.readFileSync(frontend+'/src/composables/useVocabulary.ts','utf8'),{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText;vm.runInNewContext('(function(require,exports){'+code+'})')(()=>({useAuth:()=>({})}),exports);return exports.vocabPlanStatusLabel}
test('continuous plan status labels distinguish a learned scope from a historical completion',()=>{
 const label=realStatusLabel()
 assert.equal(label('Active',0.5),'进行中');assert.equal(label('Active',1),'新词已学完 · 复习中');assert.equal(label('Active',null),'进行中')
 assert.equal(label('Completed',1),'已完成');assert.equal(label('Ended',0.2),'已结束')
})

for(const action of ['switch','logout','disable','unmount','retry'])test(`statistics composable ${action} cancels and rejects late snapshot`,async()=>{
 const h=harness(),id=vue.ref(planId),enabled=vue.ref(true),basic=h.basic();let release,delay=true
 h.setHandler((url,init)=>delay&&url.includes('/plans/stats?')?new Promise(r=>release=()=>r(response([stats()]))):basic(url,init))
 const state=h.composable('useVocabularyPlanStats',[id,enabled]);await settle();const held=h.requests.at(-1);delay=false
 if(action==='switch')h.auth.selectedStudent.value={id:other};else if(action==='logout')h.auth.logout();else if(action==='disable')enabled.value=false;else if(action==='unmount')h.dispose();else await state.refresh()
 assert.equal(held.init.signal.aborted,true);release();await settle();if(action==='switch')assert.equal(state.stats.value.studentId,other);else if(action==='retry')assert.equal(state.stats.value.studentId,student);else assert.equal(state.stats.value,null)
 if(action!=='unmount')h.dispose()
})

for(const status of [403,404])test(`statistics ${status} clears previously authorized snapshot`,async()=>{const h=harness(),state=h.composable('useVocabularyPlanStats',[vue.ref(planId),vue.ref(true)]);await settle();assert.ok(state.stats.value);h.setHandler(()=>response(null,status));await state.refresh();assert.equal(state.stats.value,null);assert.match(state.error.value,status===403?/无权/:/计划不存在/);h.dispose()})
for(const operation of ['saveEdit','executeEnd','executeRevoke'])test(`detail ${operation} logout during HTTP failure is safely contained`,async()=>{
 const h=harness(),props=vue.reactive({visible:true,planId,studentId:student}),state=h.component('VocabPlanDetailModal',props);await settle();assert.ok(state.plan.value)
 const basic=h.basic();let release
 h.setHandler((url,init)=>init.method==='PUT'||url.endsWith('/end')||url.endsWith('/revoke')?new Promise(r=>release=()=>r(response(null,401))):basic(url,init))
 const pending=state[operation]();await settle();assert.equal(typeof release,'function');h.auth.logout();release();await pending;await settle();assert.equal(state.plan.value,null);assert.equal(state.saving.value,false);assert.equal(state.actionBusy.value,false);h.dispose()
})
test('category failure cannot reveal rows from the previous category',async()=>{const h=harness(),state=h.component('RecordList');state.setCategory('homework');await settle();await new Promise(r=>setTimeout(r,260));assert.equal(state.recordList.value.length,1);h.setHandler(()=>{throw new Error('Unknown failure')});state.setCategory('mistake');await settle();assert.equal(state.recordList.value.length,0);assert.equal(state.listError.value,'列表暂不可用，请重试');h.dispose()})
test('VocabularyPlan without planId and null detail never request parameters or statistics',async()=>{const h=harness(),state=h.component('RecordList');state.activeCategory.value='homework';h.setHandler(()=>response({items:[{id:'missing-reference',homeworkType:'VocabularyPlan',planId:null,subject:3}],pageMeta:{totalCount:1,totalPages:1}}));await state.loadRecords();assert.equal(h.requests.length,1);const detail=h.component('VocabPlanDetailModal',vue.reactive({visible:true,planId:null,studentId:student}));await settle();assert.equal(h.requests.length,1);assert.equal(detail.plan.value,null);h.dispose()})

for(const operation of ['saveEdit','executeEnd'])test(`detail ${operation} conflict reload unlocks controls and permits retry`,async()=>{
 const h=harness(),props=vue.reactive({visible:true,planId,studentId:student}),state=h.component('VocabPlanDetailModal',props);await settle();const basic=h.basic();let writes=0
 h.setHandler((url,init)=>init.method==='PUT'||url.endsWith('/end')?(writes++,new Response(JSON.stringify({success:false,errorCode:'VOCAB_PLAN_VERSION_CONFLICT'}),{status:409})):basic(url,init))
 await state[operation]();assert.equal(state.plan.value.status,'Active');assert.equal(state.saving.value,false);assert.equal(state.actionBusy.value,false);await state[operation]();assert.equal(writes,2);h.dispose()
})
test('successful end reload also releases action busy',async()=>{const h=harness(),props=vue.reactive({visible:true,planId,studentId:student}),state=h.component('VocabPlanDetailModal',props);await settle();const basic=h.basic();h.setHandler((url,init)=>url.endsWith('/end')?response(null):url.endsWith('/batch-get')?response({plans:[{...plan(),status:'Ended'}]}):basic(url,init));await state.executeEnd();assert.equal(state.plan.value.status,'Ended');assert.equal(state.actionBusy.value,false);h.dispose()})
for(const operation of ['saveEdit','executeEnd'])test(`old ${operation} finally cannot unlock a new student's operation`,async()=>{
 const h=harness(),props=vue.reactive({visible:true,planId,studentId:student}),state=h.component('VocabPlanDetailModal',props);await settle();const basic=h.basic(),releases=[]
 h.setHandler((url,init)=>init.method==='PUT'||url.endsWith('/end')?new Promise(resolve=>releases.push(()=>resolve(response(null,503)))):basic(url,init))
 const old=state[operation]();await settle();props.studentId=other;h.auth.selectedStudent.value={id:other};await settle();const next=state[operation]();await settle();assert.equal(releases.length,2);releases[0]();await old;assert.equal(operation==='saveEdit'?state.saving.value:state.actionBusy.value,true);assert.equal(state.plan.value.studentId,other);releases[1]();await next;assert.equal(state.saving.value,false);assert.equal(state.actionBusy.value,false);h.dispose()
})
for(const operation of ['saveEdit','executeEnd'])test(`old ${operation} result cannot overwrite a newer plan reload`,async()=>{
 const h=harness(),props=vue.reactive({visible:true,planId,studentId:student}),state=h.component('VocabPlanDetailModal',props);await settle();const basic=h.basic();let release
 h.setHandler((url,init)=>init.method==='PUT'||url.endsWith('/end')?new Promise(resolve=>release=()=>resolve(response({...plan(),version:1}))):url.endsWith('/batch-get')?response({plans:[{...plan(),version:5}]}):basic(url,init))
 const pending=state[operation]();await settle();await state.loadPlan();release();await pending;assert.equal(state.plan.value.version,5);assert.equal(state.saving.value,false);assert.equal(state.actionBusy.value,false);h.dispose()
})
for(const category of ['pending','mistake'])test(`cold login directly into ${category} loads actual authorized enum filters`,async()=>{
 const h=harness({realEnums:true});h.auth.logout();const state=h.component('RecordList');state.activeCategory.value=category;const basic=h.basic()
 h.setHandler((url,init)=>url.includes('enum-options')?new Response(JSON.stringify({subjects:[{value:3,name:'English',displayName:'英语'},{value:1,name:'Chinese',displayName:'语文'}],grades:[],uploadStatuses:[],reviewStatuses:[]})):basic(url,init))
 assert.equal(h.requests.length,0);h.storage.setItem('teacherAuthToken','e30.'+Buffer.from(JSON.stringify({exp:4102444800})).toString('base64')+'.fixture');h.auth.teacherSubjects.value=[3,1];h.auth.selectedStudent.value={id:student};h.auth.isLoggedIn.value=true;await settle();assert.equal(h.requests.filter(r=>r.url.includes('enum-options')).length,1);assert.deepEqual(Array.from(state.filteredSubjectOptions.value,x=>x.displayName),['英语','语文']);const before=h.requests.length;h.auth.logout();await settle();assert.equal(h.requests.length,before);h.dispose()
})

for(const operation of ['saveEdit','executeEnd'])test(`old ${operation} conflict refresh cannot change the replacement detail`,async()=>{
 const h=harness(),props=vue.reactive({visible:true,planId,studentId:student}),state=h.component('VocabPlanDetailModal',props);await settle();const basic=h.basic();let release,delayed=false
 h.setHandler((url,init)=>init.method==='PUT'||url.endsWith('/end')?(delayed=true,new Response(JSON.stringify({success:false,errorCode:'VOCAB_PLAN_VERSION_CONFLICT'}),{status:409})):delayed&&url.endsWith('/batch-get')?new Promise(resolve=>release=()=>resolve(response({plans:[plan()]}))):basic(url,init))
 const old=state[operation]();await settle();assert.equal(typeof release,'function');h.setHandler(basic);props.studentId=other;h.auth.selectedStudent.value={id:other};await settle();state.editing.value=true;release();await old;assert.equal(state.plan.value.studentId,other);assert.equal(state.editing.value,true);assert.equal(state.saving.value,false);assert.equal(state.actionBusy.value,false);h.dispose()
})

for(const category of ['pending','mistake'])test(`real cold ${category} login initializes token before authenticated loading`,async()=>{
 const h=harness({realEnums:true,realLogin:true});h.auth.logout();const state=h.component('RecordList');state.activeCategory.value=category;const basic=h.basic(),errors=[],listener=error=>errors.push(error);process.on('unhandledRejection',listener)
 h.setHandler((url,init)=>url.includes('password-login')?new Response(JSON.stringify({success:true,accessToken:'e30.'+Buffer.from(JSON.stringify({exp:4102444800})).toString('base64')+'.fixture',isTeacher:true,userInfo:{userId:'fixture-teacher',subjects:[3,1]},students:[{id:student,name:'Alice',isDefault:true}],hasStudent:true})):url.includes('enum-options')?new Response(JSON.stringify({subjects:[{value:3,displayName:'英语'},{value:1,displayName:'语文'}],grades:[],uploadStatuses:[],reviewStatuses:[]})):basic(url,init))
 try{await h.auth.login({method:'password',username:'fixture',password:'fixture'});await settle();assert.equal(h.auth.isLoggedIn.value,true);assert.equal(h.requests.filter(r=>r.url.includes('enum-options')).length,1);assert.equal(state.filteredSubjectOptions.value.length,2);assert.ok(h.requests.some(r=>r.url.includes(category==='pending'?'pending-items':'mistake/list')));assert.deepEqual(errors,[]);const before=h.requests.length;h.auth.logout();await settle();assert.equal(h.requests.length,before)}finally{process.off('unhandledRejection',listener);h.dispose()}
})
