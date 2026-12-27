const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const {createRequire}=require('node:module'),root=path.resolve(__dirname,'../..'),portal=createRequire(path.join(root,'src/user_portal/frontend/package.json'))
const ts=portal('typescript'),vue=portal('vue'),compiler=portal('@vue/compiler-sfc'),{renderToString}=portal('@vue/server-renderer')
const flush=async()=>{for(let i=0;i<12;i++){await new Promise(r=>setImmediate(r));await vue.nextTick()}}
const reply=data=>new Response(JSON.stringify({success:true,data}),{status:200})
const calendar=id=>({studentId:id,today:'2026-10-27',trackingFrom:'2026-10-27',month:'2026-10',days:[{date:'2026-10-26',listenedMs:null,completed:false,state:'noData'},{date:'2026-10-27',listenedMs:600001,completed:true,state:'checkedIn'},{date:'2026-10-28',listenedMs:null,completed:false,state:'future'}]})
const detail=(id,date)=>({studentId:id,today:'2026-10-27',trackingFrom:'2026-10-27',date,listenedMs:date.endsWith('26')?null:600001,completed:date.endsWith('27'),page:1,pageSize:50,totalCount:2,items:date.endsWith('26')?[]:[1,2].map(n=>({id:String(n),startedAt:`2026-10-27T0${n}:00:00Z`,documentTitle:'教材',scopePath:'Unit 1',nodePath:'Unit 1 > Section A',fileName:'lesson.mp3',listenedMs:n===1?300001:300000}))})
function page(teacher=false,fetcher,initialDate){
 const calls=[],lifecycle=[],timers=[],props=vue.reactive({studentId:'student-a',teacher,initialDate,fetcher:async(url,options)=>{calls.push({url,options});return fetcher?fetcher(url,options,props.studentId):reply(url.includes('/days/')||url.includes('/listening-days/')?detail(props.studentId,url.match(/\d{4}-\d{2}-\d{2}/)[0]):calendar(props.studentId))}})
 const filename=path.join(root,'src/ruoyu.common/frontend/shared/components/data/ListeningCalendar.vue'),{descriptor}=compiler.parse(fs.readFileSync(filename,'utf8'))
 const script=compiler.compileScript(descriptor,{id:'listening-calendar'}),template=compiler.compileTemplate({source:descriptor.template.content,filename,id:'listening-calendar',compilerOptions:{bindingMetadata:script.bindings}})
 assert.deepEqual(template.errors,[])
 const context=vm.createContext({exports:{},AbortController,Date,Intl,setInterval:fn=>{timers.push(fn);return 1},clearInterval:()=>{},setTimeout:()=>2,clearTimeout:()=>{}})
 function evaluate(source){const result={};vm.runInContext(`(function(require,exports){${ts.transpileModule(source,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText}\n})`,context)(()=>({...vue,onUnmounted:fn=>lifecycle.push(fn)}),result);return result}
 const scope=vue.effectScope(),ui=scope.run(()=>evaluate(script.content).default.setup(props,{expose(){},emit(){}})),render=evaluate(template.code).render
 return{props,ui,calls,refreshClock:()=>timers[0](),html:()=>renderToString(vue.createSSRApp({props:['studentId','fetcher','teacher'],setup:()=>ui,render},props)),dispose(){lifecycle.forEach(fn=>fn());scope.stop()}}
}
for(const teacher of [false,true])test(`${teacher?'teacher':'student'} calendar uses server dates, exposes each valid pass separately, and preserves no-data history`,async()=>{
 const p=page(teacher);await flush();assert.equal(p.ui.calendar.value.today,'2026-10-27')
 assert.ok(p.calls[0].url.includes(teacher?'api/admin/textbook-audio/students/student-a/calendar':'/api/textbook-audio/listening-calendar?studentId=student-a'))
 let html=await p.html();assert.match(html,/已打卡/)
 if(!teacher){assert.equal(p.calls.length,1,'collapsed summary reads no daily details');assert.doesNotMatch(html,/class="days"/);p.ui.toggle();await flush()}
 html=await p.html();assert.match(html,/09:00:00/);assert.match(html,/10:00:00/)
 assert.equal((html.match(/<li>/g)||[]).length,2,'repeated recordings stay separate')
 await p.ui.select('2026-10-26');html=await p.html();assert.match(html,/暂无统计数据/)
 p.dispose()
})
test('switching students discards a late calendar response and clears old details',async()=>{
 let resolve;const pending=new Promise(r=>resolve=r)
 const p=page(false,(url,options,id)=>id==='student-a'?pending:Promise.resolve(reply(url.includes('listening-days')?detail(id,'2026-10-27'):calendar(id))))
 p.props.studentId='student-b';await flush();resolve(reply(calendar('student-a')));await flush()
 assert.equal(p.ui.calendar.value.studentId,'student-b');assert.equal(p.ui.details.value,null);assert.equal(p.ui.open.value,false);p.ui.toggle();await flush();assert.equal(p.ui.details.value.studentId,'student-b');p.dispose()
})
test('calendar failures are retryable and never turn into zero listening',async()=>{
 let fail=true;const p=page(false,(url,options,id)=>fail?Promise.reject(new Error('offline')):Promise.resolve(reply(url.includes('listening-days')?detail(id,'2026-10-27'):calendar(id))))
 await flush();assert.ok(p.ui.error.value);assert.equal(p.ui.calendar.value,null);fail=false;await p.ui.load();await flush();assert.equal(p.ui.calendar.value.days[1].listenedMs,600001);p.dispose()
})

test('the yesterday filter opens the last day of the previous month for each student on the first', async () => {
  const date = '2026-09-30'
  const p = page(true, (url, options, id) => {
    const data = { studentId: id, today: '2026-10-01', trackingFrom: '2026-09-01' }
    const day = { date, listenedMs: 0, completed: false, state: 'missed' }
    if (url.includes('/days/')) return reply({ ...data, ...day, page: 1, pageSize: 50, totalCount: 0, items: [] })
    return reply({ ...data, month: '2026-09', days: [day] })
  }, date)
  for (const student of ['student-a', 'student-b']) {
    p.props.studentId = student
    await flush()
    assert.match(p.calls.at(-2).url, /calendar\?month=2026-09$/)
    assert.equal(p.ui.details.value.studentId, student)
    assert.equal(p.ui.details.value.date, date)
    assert.match(await p.html(), /9月30日 周三 · 昨天/)
  }
  p.dispose()
})

test('opening the yesterday filter after midnight uses the latest service date even across months', async () => {
  for (const hint of ['2026-10-15', '2026-09-30']) {
    const today = hint === '2026-09-30' ? '2026-10-02' : '2026-10-17'
    const yesterday = hint === '2026-09-30' ? '2026-10-01' : '2026-10-16'
    const p = page(true, (url, options, id) => {
      if (url.includes('/days/')) return reply({ ...detail(id, yesterday), today })
      const month = new URL(url, 'http://fixture').searchParams.get('month')
      return reply({ ...calendar(id), today, month, days: [{ date: yesterday, state: 'missed', listenedMs: 0, completed: false }] })
    }, hint)
    await flush()
    assert.equal(p.ui.details.value.date, yesterday)
    assert.equal(p.ui.calendar.value.month, '2026-10')
    assert.equal(p.calls.filter(call => call.url.includes('/days/')).length, 1)
    assert.ok(p.calls.at(-1).url.includes('/days/' + yesterday))
    p.dispose()
  }
})

test('yesterday follows midnight between the first month and day reads, including a month change', async () => {
  for (const [before, after, hint] of [
    ['2026-10-17', '2026-10-18', '2026-10-16'],
    ['2026-11-01', '2026-11-02', '2026-10-31'],
  ]) {
    let months = 0
    const p = page(true, (url, options, id) => {
      if (url.includes('/days/')) {
        const date = url.match(/\d{4}-\d{2}-\d{2}/)[0]
        return reply({ ...detail(id, date), today: after, listenedMs: 0, completed: false, totalCount: 0, items: [] })
      }
      const month = new URL(url, 'http://fixture').searchParams.get('month')
      const days = [hint, before].filter(date => date.startsWith(month))
        .map(date => ({ date, state: 'missed', listenedMs: 0, completed: false }))
      return reply({ ...calendar(id), today: ++months === 1 ? before : after, month, days })
    }, hint)
    await flush()
    assert.equal(months, 2)
    assert.equal(p.ui.calendar.value.month, before.slice(0, 7))
    assert.equal(p.ui.details.value.date, before)
    assert.match(await p.html(), /· 昨天/)
    p.dispose()
  }
})

test('a teacher selection takes priority over a slow automatic refresh', async () => {
  const pending = Promise.withResolvers()
  let months = 0
  const p = page(true, (url, options, id) => {
    if (url.includes('/days/')) return reply(detail(id, url.match(/\d{4}-\d{2}-\d{2}/)[0]))
    return ++months === 1 ? reply(calendar(id)) : pending.promise
  })
  await flush()
  p.refreshClock()
  await flush()
  const request = p.calls.at(-1)
  await p.ui.chooseDay('2026-10-26')
  assert.ok(request.options.signal.aborted)
  pending.resolve(reply(calendar('student-a')))
  await flush()
  assert.equal(p.ui.details.value.date, '2026-10-26')
  assert.equal(p.ui.loading.value, false)
  p.dispose()
})

test('teacher rechecks the month across Beijing midnight and stops if the server dates still disagree', async () => {
  for (const stale of [false, true]) {
    let months = 0
    const p = page(true, (url, options, id) => {
      if (url.includes('/days/')) return reply({ ...detail(id, '2026-10-27'), today: '2026-10-28' })
      const data = calendar(id)
      if (++months === 2 && !stale) {
        data.today = '2026-10-28'
        Object.assign(data.days[2], { state: 'pending', listenedMs: 0 })
      }
      return reply(data)
    })
    await flush()
    assert.equal(months, 2)
    if (stale) {
      assert.ok(p.ui.error.value)
      assert.equal(p.ui.details.value, null)
    } else {
      assert.equal(p.ui.details.value.today, p.ui.calendar.value.today)
      assert.match(await p.html(), /10月27日 周二 · 昨天/)
    }
    p.dispose()
  }
})

test('teacher can distinguish exactly ten minutes from a check-in just over the goal', async () => {
  const p = page(true)
  await flush()
  assert.match(await p.html(), /10分0\.001秒/)
  assert.match(await p.html(), /已达标/)
  assert.equal(p.ui.goalLabel(600001), '10 分 0.001 秒')
  Object.assign(p.ui.details.value, { listenedMs: 600000, completed: false })
  assert.match(await p.html(), /10分0秒/)
  assert.match(await p.html(), /未达标/)
  p.dispose()
})

test('teacher retries the requested historical month and ignores repeated navigation while loading', async () => {
  const pending = Promise.withResolvers()
  let attempts = 0
  const p = page(true, (url, options, id) => {
    if (url.includes('/days/')) return reply(detail(id, url.split('/days/')[1].split('?')[0]))
    const data = { ...calendar(id), trackingFrom: '2026-09-01' }
    if (!url.includes('month=2026-09')) return reply(data)
    if (++attempts === 1) return pending.promise
    return reply({ ...data, month: '2026-09', days: [{ date: '2026-09-01', state: 'missed', listenedMs: 0, completed: false }] })
  })
  await flush()
  p.ui.move(-1)
  p.ui.move(-1)
  assert.equal(attempts, 1)
  pending.resolve(new Response(null, { status: 503 }))
  await flush()
  assert.ok(p.ui.error.value)
  await p.ui.retryMonth()
  await flush()
  assert.equal(attempts, 2)
  assert.equal(p.ui.details.value.date, '2026-09-01')
  p.dispose()
})

test('teacher rejects a mismatched page, retries the same page and discards late details after changing students', async () => {
  const pending = Promise.withResolvers()
  let retries = 0
  const p = page(true, (url, options, id) => {
    if (!url.includes('/days/')) return reply(calendar(id))
    if (url.includes('page=2') && ++retries > 1) return pending.promise
    return reply({ ...detail(id, '2026-10-27'), totalCount: 52 })
  })
  await flush()
  await p.ui.changePage(2)
  await flush()
  assert.ok(p.ui.detailError.value)
  assert.equal(p.ui.details.value, null)
  p.ui.changePage(p.ui.page.value)
  p.ui.changePage(2)
  assert.equal(retries, 2)
  const request = p.calls.at(-1)
  p.props.studentId = 'student-b'
  await flush()
  assert.ok(request.options.signal.aborted)
  pending.resolve(reply({ ...detail('student-a', '2026-10-27'), page: 2 }))
  await flush()
  assert.equal(p.ui.details.value.studentId, 'student-b')
  assert.equal(p.ui.page.value, 1)
  p.dispose()
})

test('a new check-in replaces stale status while the background detail refresh is pending or failed', async () => {
  let refreshed = false
  const pending = Promise.withResolvers()
  const p = page(true, (url, options, id) => {
    if (url.includes('/days/')) return refreshed ? pending.promise
      : reply({ ...detail(id, '2026-10-27'), listenedMs: 0, completed: false, totalCount: 0, items: [] })
    const data = calendar(id)
    if (!refreshed) Object.assign(data.days[1], { listenedMs: 0, completed: false, state: 'pending' })
    return reply(data)
  })
  await flush()
  assert.equal(p.ui.selectedStatus.value.text, '未达标')
  refreshed = true
  p.refreshClock()
  await flush()
  assert.equal(p.ui.detailLoading.value, true)
  assert.equal(p.ui.details.value, null)
  assert.equal(p.ui.selectedStatus.value.text, '已达标')
  pending.resolve(new Response(null, { status: 503 }))
  await flush()
  assert.ok(p.ui.detailError.value)
  assert.equal(p.ui.selectedStatus.value.text, '已达标')
  p.dispose()
})

test('background calendar refresh preserves the selected daily detail page', async () => {
  const p=page(false,(url,options,id)=>{
    if(!url.includes('listening-days'))return Promise.resolve(reply(calendar(id)))
    const data=detail(id,'2026-10-27');data.page=Number(new URL(url,'http://fixture').searchParams.get('page'));data.totalCount=100
    return Promise.resolve(reply(data))
  })
  await flush();p.ui.toggle();await flush();await p.ui.select('2026-10-27',2);assert.equal(p.ui.page.value,2)
  await p.ui.load('2026-10');await flush()
  assert.equal(p.ui.page.value,2);assert.equal(p.ui.details.value.page,2);p.dispose()
})

test('collapsed listening summary counts server check-in days and labels the month without inferring a streak',async()=>{
 const p=page();await flush();const html=await p.html()
 assert.match(html,/本月已打卡 <b>1<\/b> 天/);assert.match(html,/今日已打卡 · 有效收听 10分0秒/)
 assert.match(html,/aria-expanded="false"/);assert.match(html,/查看日历/);assert.doesNotMatch(html,/连续|class="days"|每日听课文明细/)
 // The toggle words sit in their own span: phones keep only the chevron pill, like the 背单词 strip, but the words
 // stay in the button's accessible name instead of being removed.
 assert.match(html,/<span class="calendar-action"><span class="action-label">查看日历<\/span><svg/)
 const source=fs.readFileSync(path.join(root,'src/ruoyu.common/frontend/shared/components/data/ListeningCalendar.vue'),'utf8')
 assert.match(source,/\.action-label \{ position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset\(50%\)/)
 assert.doesNotMatch(source,/\.action-label \{[^}]*display: none/)
 p.dispose()
})

test('folded minute refresh follows the server into a new month without loading details',async()=>{
 let newMonth=false
 const p=page(false,(url,options,id)=>{const data=calendar(id);if(newMonth)Object.assign(data,{today:'2026-11-01',month:'2026-11',days:[{date:'2026-11-01',listenedMs:0,completed:false,state:'pending'}]});return Promise.resolve(reply(data))})
 await flush();assert.equal(p.ui.checkedInDays.value,1);newMonth=true;p.refreshClock();await flush()
 assert.equal(p.ui.calendar.value.month,'2026-11');assert.equal(p.ui.checkedInDays.value,0)
 assert.equal(p.calls.length,2);assert.ok(p.calls.every(call=>!call.url.includes('month=')&&!call.url.includes('listening-days')))
 assert.match(await p.html(),/从今天开始积累/);p.dispose()
})

for(const [ms,completed,message] of [[0,false,'从今天开始积累'],[600000,false,'今日有效收听 10分0秒 · 继续加油'],[600001,true,'今日已打卡']])test(`listening summary respects the server result at ${ms}ms`,async()=>{
 const p=page(false,(url,options,id)=>{const data=calendar(id);Object.assign(data.days[1],{listenedMs:ms,completed,state:completed?'checkedIn':'pending'});return Promise.resolve(reply(data))})
 await flush();const html=await p.html();assert.match(html,new RegExp(`本月已打卡 <b>${completed?1:0}<\\/b> 天`));assert.ok(html.includes(message));p.dispose()
})

test('folding a historical month restores the current summary and avoids further detail requests',async()=>{
 const p=page(false,(url,options,id)=>{
  if(url.includes('listening-days'))return Promise.resolve(reply(detail(id,url.match(/\d{4}-\d{2}-\d{2}/)[0])))
  const data=calendar(id)
  if(url.includes('month=2026-09')){data.month='2026-09';data.trackingFrom='2026-09-01';data.days=[{date:'2026-09-30',listenedMs:650000,completed:true,state:'checkedIn'}]}
  return Promise.resolve(reply(data))
 })
 await flush();p.ui.toggle();await flush();await p.ui.load('2026-09');await flush()
 assert.match(await p.html(),/2026年9月已打卡/)
 const before=p.calls.filter(call=>call.url.includes('listening-days')).length
 p.ui.toggle();await flush();assert.equal(p.ui.open.value,false);assert.equal(p.ui.calendar.value.month,'2026-10')
 assert.equal(p.calls.filter(call=>call.url.includes('listening-days')).length,before)
 assert.match(await p.html(),/本月已打卡/);assert.doesNotMatch(await p.html(),/class="days"/)
 p.ui.toggle();await flush();assert.equal(p.ui.selectedDate.value,'2026-10-27');assert.equal(p.ui.details.value.date,'2026-10-27');p.dispose()
})

test('closing cancels pending detail and a student switch folds and clears previous records',async()=>{
 let resolve;const pending=new Promise(done=>resolve=done)
 const p=page(false,(url,options,id)=>url.includes('listening-days')&&id==='student-a'?pending:Promise.resolve(reply(calendar(id))))
 await flush();p.ui.toggle();await flush();const request=p.calls.find(call=>call.url.includes('listening-days'))
 p.ui.toggle();assert.equal(request.options.signal.aborted,true);resolve(reply(detail('student-a','2026-10-27')));await flush()
 assert.equal(p.ui.details.value,null);assert.doesNotMatch(await p.html(),/<li>/)
 p.ui.toggle();p.props.studentId='student-b';await flush();assert.equal(p.ui.open.value,false);assert.equal(p.ui.details.value,null);assert.equal(p.ui.calendar.value.studentId,'student-b');p.dispose()
})

test('open month marks today, meters unfinished days, explains the goal per day and dedupes repeated paths',async()=>{
 const days=[['2026-10-25',null,false,'noData'],['2026-10-26',240000,false,'missed'],['2026-10-27',270000,false,'pending'],['2026-10-28',null,false,'future']]
 const month=id=>({...calendar(id),days:days.map(([date,listenedMs,completed,state])=>({date,listenedMs,completed,state}))})
 const day=(id,date)=>{const row=days.find(d=>d[0]===date);return{...detail(id,date),listenedMs:row[1],completed:row[2],totalCount:row[1]?2:0,items:row[1]?detail(id,'2026-10-27').items:[]}}
 const p=page(false,(url,options,id)=>Promise.resolve(reply(url.includes('listening-days')?day(id,url.match(/\d{4}-\d{2}-\d{2}/)[0]):month(id))))
 await flush();p.ui.toggle();await flush();let html=await p.html()
 assert.match(html,/class="day pending selected today"[^>]*aria-pressed="true" aria-current="date"/)
 assert.equal((html.match(/class="day-meter"/g)||[]).length,2,'only missed and pending days show the ten-minute meter')
 assert.match(html,/10月27日 周二 · 今天/);assert.match(html,/今日未完成/);assert.match(html,/再听超过 5分30秒 即可打卡/)
 assert.match(html,/教材 · Unit 1 &gt; Section A/);assert.doesNotMatch(html,/Unit 1 · Unit 1/)
 await p.ui.select('2026-10-26');html=await p.html();assert.match(html,/未打卡/);assert.match(html,/当天未超过 10 分钟/)
 await p.ui.select('2026-10-25');html=await p.html();assert.match(html,/暂无统计数据/);assert.doesNotMatch(html,/ip-tag/)
 days[2][1]=600000;await p.ui.select('2026-10-27');assert.match(await p.html(),/再多听一会儿即可打卡/)
 p.dispose()
})

test('progress, legend and goal notes follow the goalMs that Studia returns',async()=>{
 const days=[['2026-10-26',700000,false,'missed'],['2026-10-27',450000,false,'pending']]
 const month=id=>({...calendar(id),goalMs:900000,days:days.map(([date,listenedMs,completed,state])=>({date,listenedMs,completed,state}))})
 const day=(id,date)=>{const row=days.find(d=>d[0]===date);return{...detail(id,date),goalMs:900000,listenedMs:row[1],completed:row[2]}}
 const p=page(false,(url,options,id)=>Promise.resolve(reply(url.includes('listening-days')?day(id,url.match(/\d{4}-\d{2}-\d{2}/)[0]):month(id))))
 await flush();assert.equal(p.ui.todayProgress.value,0.5,'the folded ring measures today against the server goal')
 p.ui.toggle();await flush();let html=await p.html()
 assert.match(html,/每日有效收听超过 15 分钟即打卡/);assert.match(html,/未满 15 分钟/);assert.doesNotMatch(html,/10 分钟/)
 assert.match(html,/再听超过 7分30秒 即可打卡/);assert.match(html,/style="width:50%;?"/)
 await p.ui.select('2026-10-26');html=await p.html();assert.match(html,/当天未超过 15 分钟/)
 p.dispose()
})

test('a past month offers a way back to this month and arrow keys skip future days',async()=>{
 const p=page(false,(url,options,id)=>{
  if(url.includes('listening-days'))return Promise.resolve(reply(detail(id,url.match(/\d{4}-\d{2}-\d{2}/)[0])))
  const data=calendar(id);if(url.includes('month=2026-09'))Object.assign(data,{month:'2026-09',trackingFrom:'2026-09-01',days:[{date:'2026-09-30',listenedMs:650000,completed:true,state:'checkedIn'}]})
  return Promise.resolve(reply(data))
 })
 await flush();p.ui.toggle();await flush()
 await p.ui.load('2026-09');await flush();let html=await p.html()
 assert.match(html,/2026年9月<\/strong>/);assert.match(html,/回到本月/)
 p.ui.goToCurrent();await flush();html=await p.html()
 assert.equal(p.ui.calendar.value.month,'2026-10');assert.doesNotMatch(html,/回到本月/);assert.equal(p.ui.details.value.date,'2026-10-27')
 const focused=[],button=date=>({dataset:{date},focus:()=>focused.push(date)})
 const key=(key,date)=>{let prevented=false;const from={...button(date),closest:()=>from,parentElement:{querySelector:selector=>button(selector.match(/\d{4}-\d{2}-\d{2}/)[0])}};p.ui.moveFocus({key,target:from,preventDefault:()=>prevented=true});return prevented}
 assert.equal(key('ArrowLeft','2026-10-27'),true);assert.deepEqual(focused,['2026-10-26'])
 key('ArrowRight','2026-10-27');assert.deepEqual(focused,['2026-10-26'],'future days are not focus targets')
 assert.equal(key('Enter','2026-10-27'),false,'other keys keep their default behavior')
 p.dispose()
})
