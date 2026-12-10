const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const {createRequire}=require('node:module'),root=path.resolve(__dirname,'../..'),portal=createRequire(path.join(root,'src/user_portal/frontend/package.json'))
const ts=portal('typescript'),vue=portal('vue'),compiler=portal('@vue/compiler-sfc'),{renderToString}=portal('@vue/server-renderer')
const flush=async()=>{for(let i=0;i<12;i++){await new Promise(r=>setImmediate(r));await vue.nextTick()}}
const reply=data=>new Response(JSON.stringify({success:true,data}),{status:200})
const failure=(status,message)=>new Response(JSON.stringify({success:false,errorCode:'X',message}),{status})
const item=(id,extra={})=>({id,wordKey:'apple',meaningKey:'苹果',word:'apple',partOfSpeech:'n.',meaning:'苹果',status:'ready',addedBy:'student',addedAt:'2026-11-01T00:00:00Z',learned:false,...extra})
const match=(id,word,meaning)=>({wordId:'w-'+word,word,wordKey:word,phoneticUk:null,phoneticUs:'ˈæpl',bookId:'b',bookName:'七年级上册',meaningId:id,partOfSpeech:'n.',meaning,meaningKey:meaning})
// ADR-0027 shared notebook panel: the same SFC serves the student page and the teacher's student view.
function page(teacher,handler,{ photoStatus, component, extraProps } = {}){
 const calls=[],lifecycle=[],props=vue.reactive({studentId:'student-a',teacher,...extraProps,fetcher:async(url,options={})=>{calls.push({url,method:options.method||'GET',body:options.body instanceof FormData?options.body:options.body?JSON.parse(options.body):null});if (!options.method && /\/photo(?:\?|$)/.test(url)) return photoStatus ? photoStatus(url,options) : reply(null);return handler(url,options)}})
 const filename=path.join(root,component || 'src/ruoyu.common/frontend/shared/components/data/VocabularyNotebook.vue'),{descriptor}=compiler.parse(fs.readFileSync(filename,'utf8'))
 const script=compiler.compileScript(descriptor,{id:'vocabulary-notebook'}),template=compiler.compileTemplate({source:descriptor.template.content,filename,id:'vocabulary-notebook',compilerOptions:{bindingMetadata:script.bindings}})
 assert.deepEqual(template.errors,[])
 const context=vm.createContext({exports:{},URLSearchParams,AbortController,crypto,Date,FormData,File,setTimeout,clearTimeout})
 function resolve(name) {
   const shared = path.join(root, 'src/ruoyu.common/frontend/shared/components/data')
   if (name === './NotebookPartOfSpeech.vue' || name === '../common/CloseButton.vue') {
     const child = compiler.parse(fs.readFileSync(path.join(shared, name), 'utf8')).descriptor
     return evaluate(compiler.compileScript(child, { id: path.basename(name), inlineTemplate: true }).content)
   }
   if (name === './vocabularyPartsOfSpeech') return evaluate(fs.readFileSync(path.join(shared, name + '.ts'), 'utf8'))
   // A page-level component under test renders its child panels as empty stubs.
   if (component && name.endsWith('.vue')) return { __esModule: true, default: { name, render: () => null } }
   return {...vue,onMounted:fn=>queueMicrotask(fn),onUnmounted:fn=>lifecycle.push(fn)}
 }
 function evaluate(source){const result={};vm.runInContext(`(function(require,exports){${ts.transpileModule(source,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText}\n})`,context)(resolve,result);return result}
 const scope=vue.effectScope(),ui=scope.run(()=>evaluate(script.content).default.setup(props,{expose(){},emit(){}})),render=evaluate(template.code).render
 return{props,ui,calls,html:()=>renderToString(vue.createSSRApp({props:['studentId','fetcher','teacher'],setup:()=>ui,render},props)),dispose(){lifecycle.forEach(fn=>fn());scope.stop()}}
}

test('part-of-speech choices use exact-word catalog labels and retain a rejected item’s original label', async () => {
  const rejected = item('r1', { status: 'rejected', partOfSpeech: '旧标注' })
  const p = page(false, url => reply({ items: url.includes('/search') ? [
    { ...match('m1', 'run', '跑'), partOfSpeech: 'vi.' },
    { ...match('m2', 'run', '经营'), partOfSpeech: 'verb' },
    { ...match('m3', 'runner', '跑步者'), partOfSpeech: '仅前缀匹配' },
    { ...match('m4', 'run', '管理'), partOfSpeech: 'x'.repeat(33) },
  ] : [rejected] }))
  try {
    await flush()
    p.ui.keyword.value = 'Run'
    await p.ui.search()
    p.ui.openSubmit()
    let html = await p.html()
    assert.match(html, />不指定词性<\/option>/)
    assert.match(html, /<option value="vi\.">vi\./)
    assert.match(html, /<option value="verb">动词（v\.）/)
    assert.doesNotMatch(html, /<option value="仅前缀匹配"/)
    assert.doesNotMatch(html, /<option value="x{33}"/)
    p.ui.openResubmit(rejected)
    html = await p.html()
    assert.match(html, /<option value="旧标注">旧标注/)
  } finally { p.dispose() }
})

for(const teacher of [false,true])test(`${teacher?'teacher':'student'} routes cover list, search, add and remove`,async()=>{
 let items=[item('i1',{addedBy:'teacher',status:'pending',learned:true})]
 const p=page(teacher,(url,options)=>{
  if(url.includes('/search'))return Promise.resolve(reply({items:[match('m1','apple','苹果'),match('m2','apple','苹果树')]}))
  if(options.method==='POST'&&url.includes('/remove')){items=[];return Promise.resolve(reply(null))}
  if(options.method==='POST'){items=[...items,item('i2',{meaning:'苹果树',meaningKey:'苹果树'})];return Promise.resolve(reply(items[1]))}
  return Promise.resolve(reply({items}))
 })
 await flush()
 const base=teacher?'api/admin/vocabulary/students/student-a/notebook':'/api/vocabulary/notebook'
 assert.ok(p.calls[0].url.startsWith(base))
 let html=await p.html()
 assert.match(html,/待审核/);assert.match(html,/审核通过后开始学/);assert.match(html,/已学/);assert.match(html,/老师加入/)
 assert.equal(/移除 apple/.test(html),teacher,'only a teacher can remove a teacher-added word')
 p.ui.keyword.value='Apple';await p.ui.search();await flush()
 assert.ok(p.calls.at(-1).url.includes(teacher?'api/admin/vocabulary/notebook/search?keyword=Apple':'/api/vocabulary/notebook/search?studentId=student-a&keyword=Apple'))
 html=await p.html();assert.match(html,/已在生词本/);assert.match(html,/七年级上册/)
 // The word itself is in the catalog: the form stays closed behind a visible button.
 assert.equal(p.ui.showSubmit.value,false);assert.match(html,/没有我要的释义，自己填写/);assert.doesNotMatch(html,/词库里没有/)
 await p.ui.addExisting(p.ui.groups.value[0].meanings[1]);await flush()
 const add=p.calls.find(call=>call.method==='POST')
 assert.ok(add.url.startsWith(teacher?base+'/items':'/api/vocabulary/notebook/items?studentId=student-a'))
 assert.deepEqual(add.body,{word:'apple',meaningId:'m2'})
 assert.equal(p.ui.items.value.length,2)
 if(teacher){await p.ui.remove(p.ui.items.value[0]);await flush();assert.ok(p.calls.some(call=>call.url===base+'/items/i1/remove'))}
 p.dispose()
})

for(const teacher of [false,true])test(`${teacher?'teacher':'student'} view keeps rejected words with the reason and lets the catalog meaning replace them`,async()=>{
 let items=[item('r1',{status:'rejected',reviewComment:'不是常用释义'}),item('r2',{word:'qwzx',wordKey:'qwzx',meaning:'乱码',meaningKey:'乱码',status:'rejected',reviewComment:null,addedBy:'teacher'})]
 const p=page(teacher,(url,options)=>{
  if(url.includes('/search'))return Promise.resolve(reply({items:[match('m1','apple','苹果')]}))
  if(options.method==='POST'){items=[item('r1'),items[1]];return Promise.resolve(reply(items[0]))}
  return Promise.resolve(reply({items}))
 })
 await flush()
 let html=await p.html()
 assert.equal((html.match(/未通过<\/span>/g)||[]).length,2)
 assert.match(html,/未通过原因：不是常用释义/);assert.match(html,/审核未通过，未说明原因/);assert.doesNotMatch(html,/待审核/)
 assert.equal(/移除 qwzx/.test(html),teacher,'the removal rule is unchanged for rejected words')
 assert.match(html,/移除 apple/)
 // A rejected item does not mark the catalog meaning as already in the notebook.
 p.ui.keyword.value='apple';await p.ui.search();await flush()
 html=await p.html();assert.doesNotMatch(html,/已在生词本/)
 await p.ui.addExisting(p.ui.groups.value[0].meanings[0]);await flush()
 assert.deepEqual(p.calls.find(call=>call.method==='POST').body,{word:'apple',meaningId:'m1'})
 html=await p.html();assert.match(html,/已在生词本/);assert.doesNotMatch(html,/不是常用释义/)
 p.dispose()
})

for(const teacher of [false,true])test(`${teacher?'teacher':'student'} view edits and resubmits a rejected word`,async()=>{
 let items=[item('r1',{word:'gonna',wordKey:'gonna',partOfSpeech:'v.',meaning:'将要',meaningKey:'将要',status:'rejected',reviewComment:'口语缩写'}),item('r2',{word:'qwzx',wordKey:'qwzx',partOfSpeech:null,meaning:'乱码',meaningKey:'乱码',status:'rejected',reviewComment:null,addedBy:'teacher'}),item('i1')]
 let answer=null
 const p=page(teacher,(url,options)=>{
  if(options.method==='POST'&&url.includes('/resubmit')){
   if(answer)return Promise.resolve(answer)
   const body=JSON.parse(options.body);items=[item('r1',{word:body.word,wordKey:body.word,partOfSpeech:body.partOfSpeech??null,meaning:body.meaning,meaningKey:body.meaning,status:'pending'}),...items.slice(1)]
   return Promise.resolve(reply(items[0]))
  }
  return Promise.resolve(reply({items}))
 })
 await flush()
 let html=await p.html()
 // Both rejected words offer the edit, including the teacher-added one in the student view; a ready word does not.
 assert.match(html,/修改并重新提交 gonna/);assert.match(html,/修改并重新提交 qwzx/);assert.doesNotMatch(html,/修改并重新提交 apple/)
 p.ui.openResubmit(p.ui.items.value[0])
 assert.deepEqual({...p.ui.edit},{word:'gonna',partOfSpeech:'v.',meaning:'将要'})
 p.ui.openResubmit(p.ui.items.value[1])
 assert.deepEqual({...p.ui.edit},{word:'qwzx',partOfSpeech:'',meaning:'乱码'})
 html=await p.html()
 assert.match(html,/aria-label="修改 qwzx"/);assert.match(html,/value="qwzx"/);assert.match(html,/修改后重新提交给管理员审核/);assert.doesNotMatch(html,/修改并重新提交 qwzx/)
 assert.equal((html.match(/<form[^>]*aria-label="修改 /g)||[]).length,1,'only one edit form is open')
 // A failure keeps the form open with the server message and does not reload.
 answer=failure(409,'这个词已不需要重新提交，请刷新')
 const before=p.calls.length
 p.ui.edit.meaning=' 胡乱写的 ';await p.ui.resubmit(p.ui.items.value[1]);await flush()
 assert.equal(p.ui.editing.value,'r2');assert.equal(p.ui.editError.value,'这个词已不需要重新提交，请刷新')
 assert.match(await p.html(),/role="alert">这个词已不需要重新提交，请刷新/)
 assert.equal(p.calls.length,before+1)
 const failed=p.calls.at(-1)
 assert.equal(failed.url,teacher?'api/admin/vocabulary/students/student-a/notebook/items/r2/resubmit':'/api/vocabulary/notebook/items/r2/resubmit?studentId=student-a')
 assert.deepEqual(failed.body,{word:'qwzx',meaning:'胡乱写的'})
 // Success closes the form, shows a notice and reloads the list.
 answer=null
 p.ui.openResubmit(p.ui.items.value[0]);p.ui.edit.word=' going to ';p.ui.edit.partOfSpeech='';p.ui.edit.meaning='将要'
 await p.ui.resubmit(p.ui.items.value[0]);await flush()
 const sent=p.calls.filter(call=>call.method==='POST').at(-1)
 assert.equal(sent.url,teacher?'api/admin/vocabulary/students/student-a/notebook/items/r1/resubmit':'/api/vocabulary/notebook/items/r1/resubmit?studentId=student-a')
 assert.deepEqual(sent.body,{word:'going to',meaning:'将要'})
 assert.equal(p.calls.at(-1).method,'GET','the list is reloaded after a resubmission')
 assert.equal(p.ui.editing.value,'');assert.match(p.ui.notice.value,/已重新提交「going to」，审核通过后开始学/)
 html=await p.html();assert.match(html,/going to/);assert.doesNotMatch(html,/口语缩写/);assert.match(html,/待审核/)
 p.dispose()
})

for(const teacher of [false,true])test(`${teacher?'teacher':'student'} view marks words revised during review with the entered text and the note`,async()=>{
 const items=[
  item('v1',{word:'zeal',wordKey:'zeal',meaning:'热情',meaningKey:'热情',reviewComment:'<b>改为常用释义</b>',original:{word:'zeal',partOfSpeech:'n.',meaning:'热情心'},addedBy:'teacher'}),
  item('v2',{word:'calm',wordKey:'calm',partOfSpeech:'adj.',meaning:'平静的',meaningKey:'平静的',reviewComment:null,original:{word:'calm',partOfSpeech:null,meaning:'平静的'},learned:true}),
  item('i1',{original:null}),item('p1',{word:'serendipity',wordKey:'serendipity',meaning:'意外发现',meaningKey:'意外发现',status:'pending'})]
 const p=page(teacher,()=>Promise.resolve(reply({items})))
 await flush()
 const html=await p.html()
 assert.equal((html.match(/审核时已修改<\/span>/g)||[]).length,2,'only the two revised words carry the badge')
 assert.match(html,/原来填写：zeal n\. 热情心/);assert.match(html,/原来填写：calm 平静的/)
 // The note is plain text; without one a generic line is shown.
 assert.match(html,/&lt;b&gt;改为常用释义&lt;\/b&gt;/);assert.doesNotMatch(html,/<b>改为常用释义/)
 assert.match(html,/审核时修正了内容/)
 assert.equal((html.match(/原来填写：/g)||[]).length,2)
 assert.doesNotMatch(html,/未通过/);assert.doesNotMatch(html,/修改并重新提交/)
 // A revised word stays an ordinary ready word: removal follows the existing rule.
 assert.equal(/移除 zeal/.test(html),teacher);assert.match(html,/移除 calm/)
 p.dispose()
})

test('an unknown word opens the submission form and posts the definition for review',async()=>{
 let status='pending'
 const p=page(false,(url,options)=>Promise.resolve(url.includes('/search')?reply({items:[]}):options.method==='POST'?reply(item('i3',{status})):reply({items:[]})))
 await flush();p.ui.keyword.value=' serendipity ';await p.ui.search();await flush()
 assert.equal(p.ui.showSubmit.value,true);assert.equal(p.ui.draft.word,'serendipity')
 const form=await p.html()
 assert.match(form,/经管理员审核，审核通过后才开始学/);assert.doesNotMatch(form,/审核前就可以先学/);assert.match(form,/没通过的词会留在生词本里并显示原因，不再安排学习，可以修改后重新提交/);assert.doesNotMatch(form,/从生词本移除/)
 p.ui.draft.meaning=' 意外发现 ';p.ui.draft.partOfSpeech='n.';await p.ui.submit();await flush()
 assert.deepEqual(p.calls.find(call=>call.method==='POST').body,{word:'serendipity',meaning:'意外发现',partOfSpeech:'n.'})
 assert.equal(p.ui.showSubmit.value,false);assert.match(p.ui.notice.value,/已提交「serendipity」，审核通过后开始学/)
 // Lexarbor may approve an equivalent definition at once: the word is ready to learn.
 status='ready';p.ui.openSubmit();p.ui.draft.word='serendipity';p.ui.draft.meaning='意外发现';await p.ui.submit();await flush()
 assert.match(p.ui.notice.value,/已提交「serendipity」，已通过审核，可以开始学/)
 p.dispose()
})

test('a keyword only matching longer words counts as unknown and opens the form',async()=>{
 const p=page(false,(url,options)=>Promise.resolve(url.includes('/search')?reply({items:[match('m1','running','跑步')]}):reply({items:[]})))
 await flush()
 assert.match(await p.html(), /查看生词本/)
 assert.doesNotMatch(await p.html(), /最近加入/)
 p.ui.keyword.value='RUN ';await p.ui.search();await flush()
 const html=await p.html()
 assert.equal(p.ui.showSubmit.value,true);assert.equal(p.ui.draft.word,'RUN')
 assert.match(html,/词库里没有「RUN」，下面是拼写相近的词/);assert.match(html,/running/)
 p.ui.showSubmit.value=false;assert.match(await p.html(),/自己填写「RUN」的释义/)
 p.dispose()
})

test('server messages are shown and a failed add keeps the form open',async()=>{
 const p=page(false,(url,options)=>Promise.resolve(url.includes('/search')?reply({items:[]}):options.method==='POST'?failure(503,'词库暂时不可用，请重试'):reply({items:[]})))
 await flush();p.ui.keyword.value='zeal';await p.ui.search();await flush();p.ui.draft.meaning='热情';await p.ui.submit();await flush()
 assert.equal(p.ui.error.value,'词库暂时不可用，请重试');assert.equal(p.ui.showSubmit.value,true)
 p.dispose()
})

test('switching students discards a late list and clears the search',async()=>{
 let resolve;const pending=new Promise(r=>resolve=r)
 const p=page(false,url=>url.includes('student-a')&&!url.includes('search')?pending:Promise.resolve(reply({items:[item('b1')]})))
 p.ui.keyword.value='apple';p.props.studentId='student-b';await flush();resolve(reply({items:[item('a1'),item('a2')]}));await flush()
 assert.deepEqual(p.ui.items.value.map(entry=>entry.id),['b1']);assert.equal(p.ui.keyword.value,'')
 p.dispose()
})

// ADR-0027 photo import: a preview from one photo, Lexarbor's meanings first, nothing added before confirmation.
const meaning=(id,word,text,pos='n.')=>({meaningId:id,word,wordKey:word,partOfSpeech:pos,meaning:text,meaningKey:text,bookName:'七年级上册'})
const photo=(type='image/jpeg')=>new File([new Uint8Array([0xff,0xd8,0xff,0xe0])],'list.jpg',{type})
const preview={candidates:[
 {word:'apple',recognized:null,partOfSpeech:'n.',meaning:'苹果',state:'matched',meaningId:'m-apple',meanings:[meaning('m-apple','apple','苹果；苹果树')]},
 {word:'bank',recognized:null,partOfSpeech:'n.',meaning:'河岸',state:'choose',meaningId:null,meanings:[meaning('m-bank','bank','银行')]},
 {word:'receive',recognized:'recieve',partOfSpeech:'v.',meaning:'收到',state:'new',meaningId:null,meanings:[]},
 {word:'pear',recognized:null,partOfSpeech:'n.',meaning:'梨',state:'matched',meaningId:'m-pear',meanings:[meaning('m-pear','pear','梨')]}]}

function photoBackend(candidates = preview.candidates) {
 let status = null
 let next = 0
 let pending
 const selections = []
 const backend = {
  selections,
  get status() { return status },
  recognize() {
   status = { ...status, state: 'ready', candidates: candidates.map((row, key) => ({ key, ...row })) }
  },
  finish(failWord) {
   assert.equal(status.state, 'adding')
   const byKey = new Map(pending.map(row => [row.key, row]))
   const addedWords = [...(status.addedWords ?? [])]
   const remaining = status.candidates.flatMap(row => {
    const selection = byKey.get(row.key)
    if (!selection) return [row]
    if (selection.word === failWord) return [{ ...row, selection, error: '词库暂时不可用，请重试' }]
    const meaning = selection.meaning ?? row.meanings.find(option => option.meaningId === selection.meaningId).meaning
    addedWords.push({ key: row.key, word: selection.word, meaning })
    return []
   })
   const added = addedWords.length - (status.addedWords?.length ?? 0)
   status = { ...status, state: 'ready', candidates: remaining, addedWords, added, addedTotal: addedWords.length, failed: pending.length - added }
  },
  handler(url, options) {
   if (!url.includes('/photo')) return reply({ items: [item('existing', { word: 'pear', wordKey: 'pear', meaning: '梨', meaningKey: '梨' })] })
   if (url.includes('student-b')) return reply(null)
   if (options.method === 'PUT') {
    status = { id: 'job-' + ++next, state: 'recognizing', version: 0, added: 0, failed: 0 }
   } else if (options.method === 'POST') {
    const { version, rows } = JSON.parse(options.body)
    assert.equal(status.version, version)
    assert.equal(status.state, 'ready')
    pending = rows
    selections.push(rows)
    status = { ...status, version: version + 1, state: 'adding', added: 0, failed: 0 }
   } else if (options.method === 'DELETE') {
    status = null
   }
   return reply(status)
  },
 }
 return backend
}

for (const teacher of [false, true]) test(`${teacher ? 'teacher' : 'student'} photo confirmation skips existing meanings after the selection changes`, async () => {
 const pear = meaning('pear-fruit', 'pear', '梨')
 const tree = meaning('pear-tree', 'pear', '梨树')
 const backend = photoBackend([{ word: 'pear', state: 'matched', meaningId: tree.meaningId, meanings: [pear, tree] }])
 const p = page(teacher, backend.handler, { photoStatus: backend.handler })
 try {
  await flush()
  await p.ui.importPhoto(photo())
  backend.recognize()
  await p.ui.refreshPhoto()
  const row = p.ui.candidates.value[0]
  assert.equal(row.checked, true)
  row.choice = pear.meaningId
  assert.doesNotMatch(await p.html(), /aria-label="选择 pear"/)
  assert.equal(p.ui.checkedCount.value, 0)
  assert.equal(p.ui.incompleteCount.value, 0)
  const savedHtml = await p.html()
  assert.doesNotMatch(savedHtml, /aria-label="加入 pear"/)
  assert.match(savedHtml, /<summary[^>]*>[\s\S]*?已在生词本[\s\S]*?<\/summary>/)
  await p.ui.addCandidates(row)
  await p.ui.addCandidates()
  assert.equal(backend.selections.length, 0)
  row.choice = tree.meaningId
  assert.match(await p.html(), /aria-label="选择 pear"/)
  await p.ui.addCandidates()
  assert.deepEqual(backend.selections, [[{ key: 0, word: 'pear', meaningId: 'pear-tree' }]])
 } finally { p.dispose() }
})

for (const teacher of [false, true]) test(`${teacher ? 'teacher' : 'student'} can retry one edited candidate independently of batch selection`, async () => {
 const backend = photoBackend()
 const p = page(teacher, backend.handler, { photoStatus: backend.handler })
 try {
  await flush()
  await p.ui.importPhoto(photo())
  backend.recognize()
  await p.ui.refreshPhoto()
  const [apple, bank, receive] = p.ui.candidates.value
  await p.ui.addCandidates(bank)
  assert.equal(backend.selections.length, 0, 'an unresolved catalog choice cannot be added')
  receive.checked = false
  receive.word = ' receive '
  receive.meaning = ' 收到来信 '
  bank.choice = 'm-bank'
  await Promise.all([p.ui.addCandidates(receive), p.ui.addCandidates(apple)])
  const one = [{ key: receive.key, word: 'receive', meaning: '收到来信', partOfSpeech: 'v.' }]
  assert.deepEqual(backend.selections, [one])
  assert.equal(p.ui.showCandidates.value, true)
  backend.finish('receive')
  await p.ui.refreshPhoto()
  assert.equal(receive.checked, false)
  assert.match(receive.error, /重试/)
  await p.ui.addCandidates(receive)
  assert.deepEqual(backend.selections, [one, one])
  backend.finish()
  await p.ui.refreshPhoto()
  assert(!p.ui.candidates.value.includes(receive))
  assert(apple.checked)
  assert.equal(bank.choice, 'm-bank')
  await p.ui.addCandidates(receive)
  assert.equal(backend.selections.length, 2, 'a removed candidate cannot be sent again')
 } finally { p.dispose() }
})

for (const teacher of [false, true]) test(`${teacher ? 'teacher' : 'student'} can return while recognition is running and later recover the preview`, async () => {
 const backend = photoBackend()
 const first = page(teacher, backend.handler, { photoStatus: backend.handler })
 await flush()
 await first.ui.importPhoto(photo())
 const upload = first.calls.find(call => call.method === 'PUT')
 const acceptedUrl = new URL(upload.url, 'https://test/')
 assert.equal(acceptedUrl.pathname, teacher ? '/api/admin/vocabulary/students/student-a/notebook/photo' : '/api/vocabulary/notebook/photo')
 assert.match(acceptedUrl.searchParams.get('importId'), /^[a-f0-9]{32}$/)
 assert.ok(upload.body instanceof FormData)
 assert.equal(upload.body.get('file').name, 'list.jpg')
 assert.match(await first.html(), /可以离开此页，回来后查看识别结果/)
 first.dispose()
 assert.equal(backend.status.state, 'recognizing')
 assert.equal(first.calls.some(call => call.method === 'DELETE'), false)

 const reopened = page(teacher, backend.handler, { photoStatus: backend.handler })
 reopened.ui.selectPhoto(backend.status.id)
 await flush()
 assert.match(await reopened.html(), /正在识别照片并核对词库/)
 backend.recognize()
 await reopened.ui.refreshPhoto()
 const html = await reopened.html()
 assert.match(html, /选择释义/)
 assert.match(html, /照片上是「recieve」，已按拼写改正/)
 assert.match(html, /已在生词本/)
 assert.equal(reopened.ui.incompleteCount.value, 1)
 assert.deepEqual(reopened.ui.candidates.value.map(row => [row.word, row.checked]), [
  ['apple', true], ['bank', true], ['receive', true], ['pear', false],
 ])
 assert.equal(reopened.calls.some(call => call.method === 'PUT' || call.method === 'POST'), false)
 reopened.dispose()
})

for (const teacher of [false, true]) test(`${teacher ? 'teacher' : 'student'} recovers results for a confirmed batch and can retry one failed word`, async () => {
 const backend = photoBackend()
 const first = page(teacher, backend.handler, { photoStatus: backend.handler })
 await flush()
 await first.ui.importPhoto(photo())
 backend.recognize()
 await first.ui.refreshPhoto()
 first.ui.candidates.value[2].word = 'recover '
 await first.ui.addCandidates()
 assert.match(await first.html(), /可以离开此页，回来后查看加入结果/)
 assert.deepEqual(backend.selections, [[
  { key: 0, word: 'apple', meaningId: 'm-apple' },
  { key: 2, word: 'recover', meaning: '收到', partOfSpeech: 'v.' },
 ]])
 first.dispose()
 backend.finish('recover')
 const reopened = page(teacher, backend.handler, { photoStatus: backend.handler })
 reopened.ui.selectPhoto(backend.status.id)
 await flush()
 assert.match(await reopened.html(), /已加入 1 个，1 个未确认加入/)
 assert.match(await reopened.html(), /class="saved-definition"[^>]*>苹果；苹果树</)
 assert.deepEqual(reopened.ui.candidates.value.map(row => [row.word, row.error]), [
  ['bank', ''], ['recover', '词库暂时不可用，请重试'], ['pear', ''],
 ])
 reopened.ui.candidates.value[0].choice = 'm-bank'
 await reopened.ui.addCandidates()
 backend.finish()
 await reopened.ui.refreshPhoto()
 assert.deepEqual(backend.selections[1].map(row => row.key), [1, 2])
 assert.match(await reopened.html(), /已加入 3 个/)
 assert.deepEqual(reopened.ui.candidates.value.map(row => row.word), ['pear'])
 reopened.dispose()
})

test('photo import refuses invalid files and retries a failed upload with the same file', async () => {
 let uploads = 0
 const backend = photoBackend()
 const p = page(false, (url, options) => {
  if (options.method === 'PUT' && ++uploads === 1) return failure(503, '拍照导入暂时不可用')
  return backend.handler(url, options)
 }, { photoStatus: backend.handler })
 await flush()
 await p.ui.importPhoto(photo('image/gif'))
 assert.equal(p.ui.photoError.value, '请上传一张 20 MB 以内的 JPG 或 PNG 图片')
 assert.equal(uploads, 0)
 const file = photo()
 await p.ui.importPhoto(file)
 assert.match(await p.html(), /重试识别/)
 assert.equal(p.ui.retryPhoto.value, file)
 await p.ui.importPhoto(p.ui.retryPhoto.value)
 backend.recognize()
 await p.ui.refreshPhoto()
 assert.equal(uploads, 2)
 assert.equal(p.ui.retryPhoto.value, null)
 assert.equal(p.ui.photoError.value, '')
 p.dispose()
})

test('empty previews can be dismissed and only explicit cancellation clears accepted recognition', async () => {
 const backend = photoBackend([])
 const p = page(false, backend.handler, { photoStatus: backend.handler })
 await flush()
 await p.ui.importPhoto(photo())
 assert.match(await p.html(), /取消识别/)
 p.ui.photoDialog.value = { open: true }
 const cancellation = p.ui.closePhoto()
 p.ui.photoDialog.value.open = false
 await cancellation
 assert.equal(p.ui.listOpen.value, false)
 assert.equal(backend.status, null)
 assert.equal(p.ui.photoError.value, '')
 await p.ui.importPhoto(photo())
 backend.recognize()
 await p.ui.refreshPhoto()
 assert.match(await p.html(), /没有从照片里识别出单词/)
 p.ui.photoDialog.value.open = true
 await p.ui.closePhoto()
 assert.equal(p.ui.listOpen.value, true)
 assert.equal(p.ui.photoDone.value, false)
 p.dispose()
})

test('a failed status read offers a retry that restores the upload control', async () => {
 const backend = photoBackend()
 let reads = 0
 const p = page(false, backend.handler, { photoStatus: (url, options) =>
  ++reads === 1 ? failure(503, '词汇服务暂时不可用') : backend.handler(url, options),
 })
 p.ui.selectPhoto('test-id')
 await flush()
 const html = await p.html()
 assert.match(html, /重查进度/)
 assert.doesNotMatch(html, />关闭<\/button>/)
 assert.equal(p.ui.photoLocked.value, true)
 await p.ui.refreshPhoto()
 assert.equal(p.ui.photoLocked.value, false)
 await p.ui.importPhoto(photo())
 assert.equal(backend.status.state, 'recognizing')
 p.dispose()
})

test('spelling-only words awaiting a definition remain in the preview after confirmation', async () => {
 const backend = photoBackend([
  { ...preview.candidates[0], partOfSpeech: null, meaning: '' },
  { ...preview.candidates[1], partOfSpeech: null, meaning: '', meanings: [meaning('m-bank','bank','银行'), meaning('m-riverbank','bank','河岸')] },
  { ...preview.candidates[2], partOfSpeech: null, meaning: null },
 ])
 const p = page(false, backend.handler, { photoStatus: backend.handler })
 await flush()
 await p.ui.importPhoto(photo())
 backend.recognize()
 await p.ui.refreshPhoto()
 const html = await p.html()
 assert.match(html, /待补释义/)
 assert.match(html, /没有合适的释义，自己填写/)
 assert.match(html, /2 个已选词还需选择释义或补全内容/)
 await p.ui.addCandidates()
 assert.deepEqual(backend.selections[0], [{ key: 0, word: 'apple', meaningId: 'm-apple' }])
 backend.finish()
 await p.ui.refreshPhoto()
 assert.deepEqual(p.ui.candidates.value.map(row => row.word), ['bank', 'receive'])
 p.dispose()
})

test('changing students aborts the old status read and only shows the new student’s import', async () => {
 const backend = photoBackend()
 let resolveStatus, signal
 const p = page(false, backend.handler, { photoStatus: (url, options) => {
  if (url.includes('student-a') && url.includes('/photo') && !options.method) {
   signal = options.signal
   return new Promise(resolve => { resolveStatus = resolve })
  }
  return backend.handler(url, options)
 } })
 p.ui.selectPhoto('test-id')
 await flush()
 p.props.studentId = 'student-b'
 await flush()
 assert.equal(signal.aborted, true)
 resolveStatus(reply({ id: 'old', state: 'ready', version: 0, candidates: preview.candidates }))
 await flush()
 assert.equal(p.ui.photo.value, null)
 assert.equal(p.ui.candidates.value.length, 0)
 p.dispose()
})

test('student settings requests summary only and drops pages superseded by combined filters or clear', async () => {
  let finishFirst
  const first = new Promise(resolve => { finishFirst = resolve })
  const p = page(false, url => {
    const request = new URL(url, 'http://localhost')
    if (request.pathname.endsWith('/summary')) return Promise.resolve(reply({ words: 1000, meanings: 1048, teacher: 182, recent: 24, rejected: 3 }))
    assert.equal(request.pathname, '/api/vocabulary/notebook/query')
    assert.equal(request.searchParams.get('studentId'), 'student-a')
    if (!request.searchParams.has('recent')) return first
    assert.equal(request.searchParams.get('teacher'), 'true')
    return Promise.resolve(reply({ total: 3, page: 1, pageSize: 20, items: [item('intersection')] }))
  }, { component: 'src/user_portal/frontend/src/components/StudentNotebook.vue' })
  try {
    await flush()
    assert.deepEqual(p.calls.map(call => call.url), ['/api/vocabulary/notebook/summary?studentId=student-a'])
    assert.equal(p.ui.result.value, null)
    p.ui.toggle('teacher')
    await vue.nextTick()
    const stale = p.ui.readPage(2)
    p.ui.toggle('recent')
    await vue.nextTick()
    await p.ui.readPage(1)
    finishFirst(reply({ total: 182, page: 2, pageSize: 20, items: [item('stale')] }))
    await stale
    assert.equal(p.ui.result.value.items[0].id, 'intersection')
    assert.equal(p.ui.page.value, 1)
    // Matches sit below both tool columns, not inside the lookup column.
    const html = await p.html()
    const tools = html.indexOf('class="notebook-tools"'), results = html.indexOf('class="notebook-results"')
    assert.ok(tools >= 0 && results > tools, 'the results section follows the tool columns')
    const toolsHtml = html.slice(html.lastIndexOf('<div', tools), results)
    assert.equal((toolsHtml.match(/<div/g) || []).length, (toolsHtml.match(/<\/div>/g) || []).length, 'the tool columns close before the results start')
    assert.match(html, /找到 <strong>3<\/strong> 条释义/)
    const count = p.calls.length
    p.ui.clear()
    await vue.nextTick()
    await p.ui.readPage(1)
    assert.equal(p.ui.result.value, null)
    assert.equal(p.calls.length, count)
  } finally {
    p.dispose()
  }
})

test('catalog membership batches exact candidate pairs and disables writes after lookup failure', async () => {
  const candidates = Array.from({ length: 101 }, (_, i) => match(String(i), 'apple', 'meaning ' + i))
  let failing = false
  const p = page(false, (url, options) => {
    if (url.includes('/search?')) return reply({ items: candidates })
    assert.match(url, /\/membership\?studentId=student-a$/)
    const keys = JSON.parse(options.body).keys
    assert(keys.length <= 100)
    if (failing) return failure(503, '稍后重试')
    return reply({ included: keys.filter(pair => pair.meaningKey === 'meaning 100') })
  }, { extraProps: { mode: 'catalog' } })
  try {
    await flush()
    await p.ui.searchFor('apple')
    if (!p.ui.ready.value) await p.ui.readMembership()
    assert.equal(p.ui.inNotebook('apple', 'meaning 100'), true)
    assert.equal(p.ui.inNotebook('apple', 'meaning 0'), false)
    assert.deepEqual(p.calls.filter(call => call.url.includes('/membership')).map(call => call.body.keys.length), [100, 1])
    failing = true
    await p.ui.readMembership()
    assert.equal(p.ui.ready.value, false)
    assert.equal(p.ui.error.value, '稍后重试')
    const count = p.calls.length
    await p.ui.addExisting(candidates[0])
    assert.equal(p.calls.length, count)
  } finally { p.dispose() }
})
