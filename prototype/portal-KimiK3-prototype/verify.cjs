/* Run with an existing Playwright installation; no service or credentials required. */
const assert = require('node:assert/strict');
const fs = require('node:fs');
const http = require('node:http');
const path = require('node:path');
const vm = require('node:vm');
const { pathToFileURL } = require('node:url');
const { chromium } = require('playwright');
const root = __dirname;
const errors = [];
let checks = 0;
function check(value, message) { assert.ok(value, message); checks++; }
const server = http.createServer((request, response) => {
  const file = path.resolve(root, '.' + decodeURIComponent(new URL(request.url, 'http://localhost').pathname));
  if (!file.startsWith(root + path.sep)) { response.writeHead(403).end(); return; }
  fs.readFile(file, (error, data) => {
    if (error) { response.writeHead(404).end(); return; }
    response.setHeader('Content-Type', ({'.js':'text/javascript','.css':'text/css','.html':'text/html'})[path.extname(file)] || 'text/plain');
    response.end(data);
  });
});
let browser, base;
async function pageFor(role, pc, route) {
  const page = await browser.newPage({viewport:pc ? {width:1440,height:1000} : {width:390,height:844}});
  page.on('pageerror', error => errors.push(`${role}${pc}: ${error.message}`));
  await page.goto(`${base}/${role}-portal${pc}-redesign.html#/${route}`);
  return page;
}
async function openRecord(page, id) { await page.locator(`[data-rec="${id}"] [data-act="record"]`).click(); }
async function family(pc) {
  let page = await pageFor('user', pc, 'home');
  check(await page.evaluate(() => state.tab==='mistake' && !K3_TABS.some(t => ['home','upload'].includes(t[0]))), 'old student record links open 错题 without a record tab');
  check(await page.evaluate(() => { const v=document.querySelector('#view'), cam=v.querySelector('#camBig'), proc=v.querySelector('#processingSection'), mk=v.querySelector('.mk-list'); return cam && proc && mk && (cam.compareDocumentPosition(proc) & 4) && (proc.compareDocumentPosition(mk) & 4); }), '错题 shows upload, then 处理中, then confirmed mistakes');
  await openRecord(page, 'p4');
  await page.locator('#rdApp').click(); await page.locator('#apAdd').click(); await page.locator('#apOk').click();
  check(await page.evaluate(() => DB.processing.find(p => p.id==='p4').imgs===3), 'returned append keeps the record');
  await page.locator('#rdRe').click();
  check(await page.evaluate(() => DB.processing.find(p => p.id==='p4').state==='run'), 'returned record resubmits');
  await openRecord(page, 'p4'); check(await page.locator('#rdApp').count()===0, 'processing record is locked');
  await page.locator('#sheetX').click();
  const failed = await page.evaluate(() => DB.processing.find(p => p.state==='err').id);
  await openRecord(page, failed); check(await page.locator('#rdDel').count()===0, 'failure has no returned-only deletion');
  await page.locator('#rdRetry').click(); await page.waitForFunction(() => document.activeElement?.id==='camBig');
  check(await page.evaluate(() => state.tab==='mistake'), 'reupload brings the 错题 camera into focus');
  check(await page.evaluate(id => DB.processing.some(p => p.id===id),failed), 'reupload retains failed record');
  const before = await page.evaluate(() => REC.list().length);
  await page.locator('#camBig').click(); await page.locator('#camBig').click(); await page.locator('#startUp').click();
  await page.waitForFunction(() => !upRunning);
  check(await page.evaluate(() => REC.list().length)===before+1,'upload creates a processing row');
  await page.locator('#camBig').click(); await page.locator('#whoBtn').click(); await page.locator('[data-kid="c2"]').click();
  check(await page.evaluate(() => upTiles.length===0&&DB.children[0].isDefault), 'student switch clears draft without changing default');
  await page.locator('#whoBtn').click(); await page.locator('[data-default="c2"]').click();
  check(await page.evaluate(() => DB.children[1].isDefault), 'explicit default selection');
  await page.close();

  page=await pageFor('user',pc,'mistake?open=record');
  await page.evaluate(()=>{DB.processing.find(p=>p.id==='p4').imgs=1;openRecord('p4');});
  await page.locator('#rdDelImg').click(); await page.locator('#cfOk').click();
  check(await page.evaluate(()=>!DB.processing.some(p=>p.id==='p4')),'deleting last returned image removes record');
  await page.close();

  page=await pageFor('user',pc,'homework');
  await page.locator('[data-act="submit"][data-id="h1"]').click();
  for(let i=0;i<9;i++)await page.locator('#sbAdd').click();
  check(await page.locator('#sbAdd').isDisabled(),'nine-image batch limit');
  await page.locator('#sbOk').click();
  check(await page.evaluate(()=>DB.homework.c1.submitted.find(h=>h.id==='h1').imgs===9),'first submission carries image count');
  await page.locator('[data-seg="done"]').click(); await page.locator('[data-hwd="h3"]').click(); await page.locator('#hdAct').click();
  await page.locator('#sbAdd').click(); await page.locator('#sbOk').click();
  check(await page.evaluate(()=>{const h=DB.homework.c1.reviewed.find(h=>h.id==='h3');return h.imgs===3&&h.score===92;}),'append after review preserves grade');
  await page.evaluate(()=>{DB.homework.c1.reviewed[0].imgs=29;openSubmit('h3');});
  await page.locator('#sbAdd').click();check(await page.locator('#sbAdd').isDisabled(),'30-image cumulative limit');await page.locator('#sbOk').click();
  const done=await page.evaluate(()=>DB.homework.c1.checkin.done);
  for(let i=0;i<2;i++){
    await page.evaluate(()=>openCheckin());await page.locator('#ckAdd').click();await page.locator('#ckOk').click();
  }
  check(await page.evaluate(()=>DB.homework.c1.checkin.done)===done+1,'same-day replacement does not add a day');
  await page.close();

  page=await pageFor('user',pc,'vocab');
  await page.locator('[data-vmode="new"]').click();
  check(await page.locator('#vSession').count()===1,'study opens the full-screen focus layer');
  for(let i=0;i<3;i++){
    check(await page.evaluate(()=>VQ.q.direction==='EnglishToChinese'),'new-word direction');
    await page.locator('#qUnknown').click();
    check(await page.locator('#vSession .q-fb').count()===0,'option marks replace the result banner');
    check(await page.evaluate(()=>{const f=document.querySelector('#qNext').getBoundingClientRect();return f.bottom<=innerHeight;}),'next action is visible without scrolling');
    await page.locator('#qNext').click();
  }
  await page.locator('#vsExit').click();
  check(await page.locator('#vSession').count()===0,'exit closes the focus layer');
  await page.locator('#vSeg [data-v="plans"]').click();
  check(await page.locator('#pfEnd').count()===0,'student cannot end teacher-controlled plan');
  await page.close();
}
async function staff(role,pc) {
  let page=await pageFor(role,pc,'review');
  check(await page.locator('[data-rstu],#batchToggle').count()===0,'queue has no student filter or batch action');
  await page.locator('[data-act="rdetail"][data-id="q1"]').click();await page.locator('#rdCause').fill('Reviewed root cause');
  await page.locator('#rdOk').click();await page.waitForFunction(()=>!DB.queue.some(q=>q.id==='q1'));
  check(await page.evaluate(()=>DB.mistakes.some(m=>m.id==='confirmed-q1'&&m.cause==='Reviewed root cause')),'confirmation persists edited cause');
  await page.waitForFunction(()=>!document.querySelector('#sheet').classList.contains('show'));
  await page.waitForFunction(()=>!document.querySelector('[data-rv="q1"]'));
  await page.locator('[data-act="return"][data-id="q2"]').click();check(await page.locator('#rjGo').isDisabled(),'return requires reason');
  check(await page.locator('#rjReason').getAttribute('maxlength')==='500','return reason length limit');
  await page.locator('#rjReason').fill('Please retake the complete question.');await page.locator('#rjGo').click();
  await page.waitForFunction(()=>!DB.queue.some(q=>q.id==='q2'));await page.close();

  if(role==='assistant'){
    page=await pageFor(role,pc,'upload');await page.locator('#camBig').click();await page.locator('[data-current-student="赵子轩"]').click();
    check(await page.evaluate(()=>upTiles.length===0&&REC.list().every(r=>r.stu==='赵子轩')),'assistant draft and records follow student');
    await page.locator('[data-act="record"][data-id="u4"]').click();await page.locator('#rdRe').click();
    check(await page.evaluate(()=>DB.records.find(r=>r.id==='u4').state==='run'),'assistant returned upload recovery');
    await page.close();return;
  }
  page=await pageFor(role,pc,'work');
  check(await page.evaluate(()=>DB.asgDoing.filter(a=>a.type==='normal').every(a=>a.subs.length===1)),'normal tasks have one student per row');
  await page.locator('[data-task="a1"]').click();await page.locator('#taskEdit').click();await page.locator('#taskTitle').fill('Updated assignment');await page.locator('#taskReq').fill('Show every step.');await page.locator('#editSave').click();
  await page.locator('#taskHistory').click();check((await page.locator('#sheetBody').innerText()).includes('修改作业'),'task edit records process event');await page.locator('#historyBack').click();
  await page.locator('#taskReview').click();await page.locator('[data-i="1"]').click();await page.locator('#hrOpen').click();
  check(await page.locator('[data-index]').innerText()==='2 / 3','annotation opens selected image');
  await page.locator('[data-tool="check"]').click();await page.locator('.editor-paper canvas').click({position:{x:100,y:160}});await page.locator('[data-save]').click();
  check(await page.evaluate(()=>DB.asgDoing.find(a=>a.id==='a1').subs[0].anno[1].length===1),'annotation saves current image');
  check(await page.evaluate(()=>!DB.asgDoing.find(a=>a.id==='a1').subs[0].anno[0]),'saving image 2 does not save image 1');
  await page.locator('.editor-paper canvas').click({position:{x:140,y:200}});await page.locator('[data-next]').click();
  check(await page.locator('.k3-confirm').count()===1,'unsaved image switch requires discard decision');
  await page.locator('.k3-confirm [data-cancel]').click();await page.locator('[data-save]').click();await page.locator('[data-next]').click();await page.locator('[data-exit]').click();
  check((await page.locator('#sheetBody').innerText()).includes('第 3/3 张'),'closing annotation preserves current image');
  await page.locator('#hrVal').fill('95.5');await page.locator('#hrOk').click();
  check(await page.evaluate(()=>DB.asgDoing.find(a=>a.id==='a1').subs[0].score===95.5),'grading is independent of annotation saving');
  await page.locator('#taskDelete').click();await page.locator('#cfOk').click();
  check(await page.evaluate(()=>!DB.asgDoing.some(a=>a.id==='a1')&&DB.asgDoing.some(a=>a.id==='a1-1')),'delete only selected student task');
  await page.locator('#fabAssign').click();await page.locator('[data-s="陈若愚"]').click();await page.locator('#caTitle').fill('New task');await page.locator('#asOk').click();await page.locator('#resOk').click();
  check(await page.evaluate(()=>DB.asgDoing.some(a=>a.title==='New task'&&a.stuName==='陈若愚'&&a.subs.length===1)),'new task appears in current student list');
  await page.close();
}
(async()=>{
  for(const file of fs.readdirSync(root).filter(f=>f.endsWith('.html'))){let i=0;for(const block of fs.readFileSync(path.join(root,file),'utf8').matchAll(/<script>([\s\S]*?)<\/script>/g))new vm.Script(block[1],{filename:file+':'+i++});}
  for(const file of fs.readdirSync(path.join(root,'assets')).filter(f=>f.endsWith('.js')))new vm.Script(fs.readFileSync(path.join(root,'assets',file),'utf8'),{filename:file});
  await new Promise(resolve=>server.listen(0,'127.0.0.1',resolve));base=`http://127.0.0.1:${server.address().port}`;
  browser=await chromium.launch({headless:true});let routes=0;
  for(const pc of ['','-pc'])for(const role of ['user','teacher','assistant']){
    const page=await pageFor(role,pc,'me');
    const tabs=role==='user'?['mistake','homework','vocab','plans','stats','tutor','me']:role==='teacher'?['review','mistake','work','vocab','me']:['upload','home','review','mistake','me'];
    for(const width of pc?[1024,1440]:[360,390])for(const tab of tabs){
      await page.setViewportSize({width,height:pc?1000:844});await page.goto(`${base}/${role}-portal${pc}-redesign.html#/${tab}`);
      check((await page.locator('#view').innerText()).length>20,`${role}${pc}/${tab} renders`);
      check(await page.evaluate(()=>{const v=document.querySelector('#view');return v.scrollWidth<=v.clientWidth+1&&document.documentElement.scrollWidth<=innerWidth+1;}),`${role}${pc}/${tab} has no overflow`);
      check(!/置信度|批量处理|今日已审|绑定另一个孩子|学情周报|加入复习计划|消息通知/.test(await page.locator('body').innerText()),'unsupported controls absent');routes++;
    }
    await page.goto(pathToFileURL(path.join(root,`${role}-portal${pc}-redesign.html`)).href+'#/me');
    check((await page.locator('#view').innerText()).length>20,'direct-file loading');await page.close();
  }
  for(const pc of ['','-pc']){await family(pc);await staff('teacher',pc);await staff('assistant',pc);}
  check(errors.length===0,errors.join('\n'));
  console.log(`K3 verified: ${routes} route/viewport cases, ${checks} assertions, no browser errors.`);
})().catch(error=>{console.error(error);process.exitCode=1;}).finally(async()=>{if(browser)await browser.close();server.close();});
