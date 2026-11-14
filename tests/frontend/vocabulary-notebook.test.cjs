const {test}=require('node:test'),assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm')
const {createRequire}=require('node:module'),root=path.resolve(__dirname,'../..'),portal=createRequire(path.join(root,'src/user_portal/frontend/package.json'))
const ts=portal('typescript'),vue=portal('vue'),compiler=portal('@vue/compiler-sfc'),{renderToString}=portal('@vue/server-renderer')
const flush=async()=>{for(let i=0;i<12;i++){await new Promise(r=>setImmediate(r));await vue.nextTick()}}
const reply=data=>new Response(JSON.stringify({success:true,data}),{status:200})
const failure=(status,message)=>new Response(JSON.stringify({success:false,errorCode:'X',message}),{status})
const item=(id,extra={})=>({id,wordKey:'apple',meaningKey:'苹果',word:'apple',partOfSpeech:'n.',meaning:'苹果',status:'ready',addedBy:'student',addedAt:'2026-11-01T00:00:00Z',learned:false,...extra})
const match=(id,word,meaning)=>({wordId:'w-'+word,word,wordKey:word,phoneticUk:null,phoneticUs:'ˈæpl',bookId:'b',bookName:'七年级上册',meaningId:id,partOfSpeech:'n.',meaning,meaningKey:meaning})
// ADR-0027 shared notebook panel: the same SFC serves the student page and the teacher's student view.
function page(teacher,handler){
 const calls=[],lifecycle=[],props=vue.reactive({studentId:'student-a',teacher,fetcher:async(url,options={})=>{calls.push({url,method:options.method||'GET',body:options.body instanceof FormData?options.body:options.body?JSON.parse(options.body):null});return handler(url,options)}})
 const filename=path.join(root,'src/ruoyu.common/frontend/shared/components/data/VocabularyNotebook.vue'),{descriptor}=compiler.parse(fs.readFileSync(filename,'utf8'))
 const script=compiler.compileScript(descriptor,{id:'vocabulary-notebook'}),template=compiler.compileTemplate({source:descriptor.template.content,filename,id:'vocabulary-notebook',compilerOptions:{bindingMetadata:script.bindings}})
 assert.deepEqual(template.errors,[])
 const context=vm.createContext({exports:{},AbortController,Date,FormData,File})
 function evaluate(source){const result={};vm.runInContext(`(function(require,exports){${ts.transpileModule(source,{compilerOptions:{module:ts.ModuleKind.CommonJS,target:ts.ScriptTarget.ES2022}}).outputText}\n})`,context)(()=>({...vue,onUnmounted:fn=>lifecycle.push(fn)}),result);return result}
 const scope=vue.effectScope(),ui=scope.run(()=>evaluate(script.content).default.setup(props,{expose(){},emit(){}})),render=evaluate(template.code).render
 return{props,ui,calls,html:()=>renderToString(vue.createSSRApp({props:['studentId','fetcher','teacher'],setup:()=>ui,render},props)),dispose(){lifecycle.forEach(fn=>fn());scope.stop()}}
}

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
 assert.match(await p.html(),/词库里没有的词，可以自己填写释义/)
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

for(const teacher of [false,true])test(`${teacher?'teacher':'student'} photo import previews, then adds the ticked candidates one by one`,async()=>{
 let items=[item('i0',{word:'pear',wordKey:'pear',meaning:'梨',meaningKey:'梨'})],fail=''
 const p=page(teacher,(url,options)=>{
  if(url.includes('/photo'))return Promise.resolve(reply(preview))
  if(options.method==='POST'){const body=JSON.parse(options.body);if(body.word===fail)return Promise.resolve(failure(503,'词库暂时不可用，请重试'));items=[...items,item('i'+items.length,{word:body.word})];return Promise.resolve(reply(items.at(-1)))}
  return Promise.resolve(reply({items}))
 })
 await flush()
 await p.ui.importPhoto(photo());await flush()
 const upload=p.calls.find(call=>call.url.includes('/photo'))
 assert.equal(upload.url,teacher?'api/admin/vocabulary/students/student-a/notebook/photo':'/api/vocabulary/notebook/photo?studentId=student-a')
 assert.equal(upload.method,'POST');assert.ok(upload.body instanceof FormData);assert.equal(upload.body.get('file').name,'list.jpg')
 assert.equal(p.calls.filter(call=>call.method==='POST').length,1,'nothing is added before confirmation')
 let html=await p.html()
 assert.match(html,/照片里的单词/);assert.match(html,/词库已有/);assert.match(html,/请选择释义/);assert.match(html,/新词/)
 assert.match(html,/照片上是「recieve」，已按拼写改正/);assert.match(html,/已在生词本/)
 const rows=p.ui.candidates.value
 assert.deepEqual(rows.map(row=>[row.word,row.checked,row.choice]),[['apple',true,'m-apple'],['bank',true,''],['receive',true,'__submit__'],['pear',false,'m-pear']])
 assert.equal(p.ui.incompleteCount.value,1);assert.match(html,/1 个已选词还需选择释义/)
 // The choice for bank is to submit the printed definition; receive's spelling is corrected by hand too.
 rows[1].choice='__submit__';rows[2].word='receive ';fail='receive'
 await p.ui.addCandidates();await flush()
 const adds=p.calls.filter(call=>call.method==='POST'&&call.url.includes('items')).map(call=>call.body)
 assert.deepEqual(adds,[{word:'apple',meaningId:'m-apple'},{word:'bank',meaning:'河岸',partOfSpeech:'n.'},{word:'receive',meaning:'收到',partOfSpeech:'v.'}])
 assert.match(p.ui.notice.value,/已加入 2 个，1 个没有加入/)
 assert.deepEqual(p.ui.candidates.value.map(row=>[row.word,row.error]),[['receive ','词库暂时不可用，请重试'],['pear','']])
 fail='';p.ui.candidates.value[1].checked=false
 await p.ui.addCandidates();await flush()
 assert.match(p.ui.notice.value,/已加入 1 个；新词审核通过后开始学/)
 assert.deepEqual(p.ui.candidates.value.map(row=>row.word),['pear'])
 p.dispose()
})

test('photo import refuses other files locally and shows unavailable recognition',async()=>{
 const p=page(false,(url)=>Promise.resolve(url.includes('/photo')?failure(503,'拍照导入暂时不可用，请稍后再试，或搜索单词加入'):reply({items:[]})))
 await flush()
 await p.ui.importPhoto(photo('image/gif'));await flush()
 assert.equal(p.ui.photoError.value,'请上传一张 20 MB 以内的 JPG 或 PNG 图片')
 assert.ok(!p.calls.some(call=>call.url.includes('/photo')))
 await p.ui.importPhoto(photo());await flush()
 assert.equal(p.ui.photoError.value,'拍照导入暂时不可用，请稍后再试，或搜索单词加入');assert.equal(p.ui.photoDone.value,false)
 assert.match(await p.html(),/拍照导入暂时不可用/)
 p.dispose()
})

test('a photo without words gives an empty preview',async()=>{
 const p=page(false,(url)=>Promise.resolve(reply(url.includes('/photo')?{candidates:[]}:{items:[]})))
 await flush()
 await p.ui.importPhoto(photo());await flush()
 assert.match(await p.html(),/没有从照片里识别出单词/)
 p.ui.closePhoto();assert.equal(p.ui.photoDone.value,false)
 p.dispose()
})

for (const teacher of [false, true]) test(`${teacher ? 'teacher' : 'student'} can add complete words and finish the other meanings later`, async () => {
 const candidates = [
  { ...preview.candidates[0], partOfSpeech: null, meaning: '' },
  { ...preview.candidates[1], partOfSpeech: null, meaning: '', meanings: [meaning('m-bank','bank','银行'), meaning('m-riverbank','bank','河岸')] },
  { ...preview.candidates[2], partOfSpeech: null, meaning: null },
 ]
 const p = page(teacher, (url, options) => {
  if (url.includes('/photo')) return reply({ candidates })
  if (options.method === 'POST') return reply(item('new'))
  return reply({ items: [] })
 })
 const added = () => p.calls.filter(call => call.method === 'POST' && call.url.includes('/items')).map(call => call.body)
 await p.ui.importPhoto(photo())
 let html = await p.html()
 assert.match(html, /苹果；苹果树/)
 assert.match(html, /待补释义/)
 assert.match(html, /没有合适的释义，自己填写/)
 assert.match(html, /2 个已选词还需选择释义或补全内容/)
 assert.deepEqual(added(), [])

 await p.ui.addCandidates()
 assert.deepEqual(added(), [{ word: 'apple', meaningId: 'm-apple' }])
 const [bank, receive] = p.ui.candidates.value
 assert.equal(bank.choice, '')
 assert.equal(receive.meaning, '')
 await p.ui.addCandidates()
 assert.equal(added().length, 1)

 bank.choice = 'm-riverbank'
 receive.meaning = ' 收到 '
 await p.ui.addCandidates()
 assert.deepEqual(added().slice(1), [{ word: 'bank', meaningId: 'm-riverbank' }, { word: 'receive', meaning: '收到' }])
 assert.equal(p.ui.photoDone.value, false)
 p.dispose()
})

test('photo import immediately shows progress and discards a canceled preview', async () => {
 let resolvePreview, signal
 const p = page(false, (url, options) => {
  if (!url.includes('/photo')) return reply({ items: [] })
  signal = options.signal
  return new Promise(resolve => { resolvePreview = resolve })
 })
 const pending = p.ui.importPhoto(photo())
 const html = await p.html()
 assert.match(html, /识别中/)
 assert.match(html, /role="status"><strong>正在识别照片并核对词库/)
 assert.match(html, /取消识别/)
 assert.match(html, /type="file"[^>]*disabled/)
 await p.ui.importPhoto(photo())
 assert.equal(p.calls.filter(call => call.url.includes('/photo')).length, 1)

 p.ui.closePhoto()
 assert.equal(signal.aborted, true)
 resolvePreview(reply(preview))
 await pending
 assert.equal(p.ui.photoBusy.value, false)
 assert.equal(p.ui.photoDone.value, false)
 assert.equal(p.ui.candidates.value.length, 0)
 p.dispose()
})

test('a failed recognition retries the same file and clears it after success', async () => {
 let uploads = 0
 const p = page(false, url => {
  if (!url.includes('/photo')) return reply({ items: [] })
  return ++uploads === 1 ? failure(503, '识别服务暂时不可用') : reply(preview)
 })
 const file = photo()
 await p.ui.importPhoto(file)
 assert.match(await p.html(), /重试识别/)
 assert.equal(p.ui.retryPhoto.value, file)
 await p.ui.importPhoto(p.ui.retryPhoto.value)
 assert.equal(uploads, 2)
 assert.equal(p.ui.retryPhoto.value, null)
 assert.equal(p.ui.photoDone.value, true)
 assert.equal(p.ui.photoError.value, '')
 p.dispose()
})

test('switching students stops an in-flight add batch and ignores its late response', async () => {
 let resolveAdd, signal
 const p = page(false, (url, options) => {
  if (url.includes('/photo')) return reply(preview)
  if (options.method !== 'POST') return reply({ items: [] })
  signal = options.signal
  return new Promise(resolve => { resolveAdd = resolve })
 })
 await p.ui.importPhoto(photo())
 const pending = p.ui.addCandidates()
 p.props.studentId = 'student-b'
 await flush()
 assert.equal(signal.aborted, true)
 resolveAdd(reply(item('old-student')))
 await pending
 assert.deepEqual(p.calls.filter(call => call.method === 'POST' && call.url.includes('/items')).map(call => call.url), [
  '/api/vocabulary/notebook/items?studentId=student-a',
 ])
 assert.equal(p.ui.adding.value, false)
 assert.equal(p.ui.photoDone.value, false)
 assert.equal(p.ui.notice.value, '')
 p.dispose()
})
