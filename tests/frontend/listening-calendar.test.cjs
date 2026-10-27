const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const {createRequire}=require('node:module'),root=path.resolve(__dirname,'../..'),portal=createRequire(path.join(root,'src/user_portal/frontend/package.json'))
const ts=portal('typescript'),vue=portal('vue'),compiler=portal('@vue/compiler-sfc'),{renderToString}=portal('@vue/server-renderer')
const flush=async()=>{for(let i=0;i<12;i++){await new Promise(r=>setImmediate(r));await vue.nextTick()}}
const reply=data=>new Response(JSON.stringify({success:true,data}),{status:200})
const calendar=id=>({studentId:id,today:'2026-10-27',trackingFrom:'2026-10-27',month:'2026-10',days:[{date:'2026-10-26',listenedMs:null,completed:false,state:'noData'},{date:'2026-10-27',listenedMs:600001,completed:true,state:'checkedIn'},{date:'2026-10-28',listenedMs:null,completed:false,state:'future'}]})
const detail=(id,date)=>({studentId:id,today:'2026-10-27',trackingFrom:'2026-10-27',date,listenedMs:date.endsWith('26')?null:600001,completed:date.endsWith('27'),page:1,pageSize:50,totalCount:2,items:date.endsWith('26')?[]:[1,2].map(n=>({id:String(n),startedAt:`2026-10-27T0${n}:00:00Z`,documentTitle:'教材',scopePath:'Unit 1',nodePath:'Unit 1 > Section A',fileName:'lesson.mp3',listenedMs:n===1?300001:300000}))})
function page(teacher=false,fetcher){
 const calls=[],lifecycle=[],props=vue.reactive({studentId:'student-a',teacher,fetcher:async(url,options)=>{calls.push({url,options});return fetcher?fetcher(url,options,props.studentId):reply(url.includes('/days/')||url.includes('/listening-days/')?detail(props.studentId,url.match(/\d{4}-\d{2}-\d{2}/)[0]):calendar(props.studentId))}})
 const filename=path.join(root,'src/ruoyu.common/frontend/shared/components/data/ListeningCalendar.vue'),{descriptor}=compiler.parse(fs.readFileSync(filename,'utf8'))
 const script=compiler.compileScript(descriptor,{id:'listening-calendar'}),template=compiler.compileTemplate({source:descriptor.template.content,filename,id:'listening-calendar',compilerOptions:{bindingMetadata:script.bindings}})
 assert.deepEqual(template.errors,[])
 const context=vm.createContext({exports:{},AbortController,Date,Intl,setInterval:()=>1,clearInterval:()=>{},setTimeout:()=>2,clearTimeout:()=>{}})
 function evaluate(source){const result={};vm.runInContext(`(function(require,exports){${ts.transpileModule(source,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText}\n})`,context)(()=>({...vue,onUnmounted:fn=>lifecycle.push(fn)}),result);return result}
 const scope=vue.effectScope(),ui=scope.run(()=>evaluate(script.content).default.setup(props,{expose(){},emit(){}})),render=evaluate(template.code).render
 return{props,ui,calls,html:()=>renderToString(vue.createSSRApp({props:['studentId','fetcher','teacher'],setup:()=>ui,render},props)),dispose(){lifecycle.forEach(fn=>fn());scope.stop()}}
}
for(const teacher of [false,true])test(`${teacher?'teacher':'student'} calendar uses server dates, exposes each valid pass separately, and preserves no-data history`,async()=>{
 const p=page(teacher);await flush();assert.equal(p.ui.calendar.value.today,'2026-10-27')
 assert.ok(p.calls[0].url.includes(teacher?'api/admin/textbook-audio/students/student-a/calendar':'/api/textbook-audio/listening-calendar?studentId=student-a'))
 let html=await p.html();assert.match(html,/已打卡/);assert.match(html,/09:00:00/);assert.match(html,/10:00:00/)
 assert.equal((html.match(/<li>/g)||[]).length,2,'repeated recordings stay separate')
 await p.ui.select('2026-10-26');html=await p.html();assert.match(html,/暂无统计数据/)
 p.dispose()
})
test('switching students discards a late calendar response and clears old details',async()=>{
 let resolve;const pending=new Promise(r=>resolve=r)
 const p=page(false,(url,options,id)=>id==='student-a'?pending:Promise.resolve(reply(url.includes('listening-days')?detail(id,'2026-10-27'):calendar(id))))
 p.props.studentId='student-b';await flush();resolve(reply(calendar('student-a')));await flush()
 assert.equal(p.ui.calendar.value.studentId,'student-b');assert.equal(p.ui.details.value.studentId,'student-b');p.dispose()
})
test('calendar failures are retryable and never turn into zero listening',async()=>{
 let fail=true;const p=page(false,(url,options,id)=>fail?Promise.reject(new Error('offline')):Promise.resolve(reply(url.includes('listening-days')?detail(id,'2026-10-27'):calendar(id))))
 await flush();assert.ok(p.ui.error.value);assert.equal(p.ui.calendar.value,null);fail=false;await p.ui.load();await flush();assert.equal(p.ui.calendar.value.days[1].listenedMs,600001);p.dispose()
})

test('background calendar refresh preserves the selected daily detail page', async () => {
  const p=page(false,(url,options,id)=>{
    if(!url.includes('listening-days'))return Promise.resolve(reply(calendar(id)))
    const data=detail(id,'2026-10-27');data.page=Number(new URL(url,'http://fixture').searchParams.get('page'));data.totalCount=100
    return Promise.resolve(reply(data))
  })
  await flush();await p.ui.select('2026-10-27',2);assert.equal(p.ui.page.value,2)
  await p.ui.load('2026-10');await flush()
  assert.equal(p.ui.page.value,2);assert.equal(p.ui.details.value.page,2);p.dispose()
})
