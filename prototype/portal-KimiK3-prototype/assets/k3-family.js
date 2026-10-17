/* Homework submission follows the existing student BFF, including post-review append. */
function checkinCard(c){
  return `<div class="card checkin pressable" data-hwd="${c.id}"><div class="ci-head"><span class="ci-flame">${ic('flame',18)}</span><div><div class="ci-name">${esc(c.title)}</div><div class="ci-sub">已提交 ${c.done} / ${c.total} 天</div></div></div><div class="ci-foot"><button class="btn btn-primary btn-sm" data-act="checkin">${c.todaySubmitted?'更新今日照片':'今日打卡'}</button><span class="f-hint">仅可提交当天照片</span></div></div>`;
}
function openSubmit(id){
  const found=findHw(id);if(!found||found.h.type==='vocab'||found.kind==='checkin')return;
  const h=found.h,room=Math.min(9,30-(h.imgs||0));let count=0;
  if(room<=0){toast('该作业已达到 30 张图片上限','err');return;}
  openSheet({title:h.imgs?'继续上传作业':'提交作业',body:`<h3>${esc(h.title)}</h3><p class="f-hint">${gradingDesc(h)} · 已提交 ${h.imgs||0}/30 张，本次最多 ${room} 张</p><div class="up-grid" id="subGrid"></div><button class="btn btn-ghost btn-block" id="sbAdd">${ic('camera',18)} 模拟拍照</button><label class="f-label" for="sbNote">给老师的留言（可选，最多 500 字）</label><textarea class="f-textarea" id="sbNote" maxlength="500">${esc(h.note||'')}</textarea>`,foot:'<button class="btn btn-ghost" id="sbCancel">取消</button><button class="btn btn-primary" id="sbOk" disabled>提交</button>'});
  $('#sbAdd').onclick=()=>{if(count>=room)return;count++;$('#subGrid').insertAdjacentHTML('beforeend',`<div class="up-tile" style="${thumbStyle(h.subj,count)}">${ic('image',22)}</div>`);$('#sbAdd').disabled=count>=room;$('#sbOk').disabled=false;$('#sbOk').textContent=`提交 ${count} 张`;};
  $('#sbCancel').onclick=closeSheet;
  $('#sbOk').onclick=()=>{
    if(!count)return;const note=$('#sbNote').value.trim();if(note.length>500)return;
    h.imgs=(h.imgs||0)+count;if(note)h.note=note;
    if(found.kind==='todo'){const hw=DB.homework[state.child];hw.todo=hw.todo.filter(x=>x.id!==id);h.state='待批阅';h.time='刚刚';hw.submitted.unshift(h);state.hwSeg='sub';}
    closeSheet();render(true);toast('图片已提交');
  };
}
function openCheckin(){
  const c=DB.homework[state.child].checkin;if(!c)return;let count=0;
  openSheet({title:c.todaySubmitted?'更新今日打卡照片':'今日打卡',body:`<h3>${esc(c.title)}</h3><p class="f-hint">${ymd(today0())} · 1–9 张照片${c.todaySubmitted?' · 本次提交会替换今天的照片':''}</p><div class="up-grid" id="ckGrid"></div><button class="btn btn-ghost btn-block" id="ckAdd">${ic('camera',18)} 模拟拍照</button>`,foot:'<button class="btn btn-primary btn-block" id="ckOk" disabled>提交今日照片</button>'});
  $('#ckAdd').onclick=()=>{if(count>=9)return;count++;$('#ckGrid').insertAdjacentHTML('beforeend',`<div class="up-tile" style="${thumbStyle(c.subj,count)}">${ic('image',22)}</div>`);$('#ckAdd').disabled=count===9;$('#ckOk').disabled=false;};
  $('#ckOk').onclick=()=>{if(!count)return;if(!c.todaySubmitted)c.done++;c.todaySubmitted=true;c.todayImages=count;c.week[c.todayIndex]='ok';closeSheet();render(true);toast('今日照片已提交');};
}
function calendarFromWeek(c){
  return {start:addDays(today0(),-c.todayIndex),total:c.total,status:i=>i===c.todayIndex?(c.todaySubmitted?'ok':'today'):c.week[i]||'future'};
}
function openHwDetail(id){
  const f=findHw(id);if(!f)return;const {h,kind}=f;
  if(h.type==='vocab'){
    openSheet({title:'背单词作业',body:`<h3>${esc(h.title)}</h3><div class="note-box">${h.stats.learnedWords}/${h.stats.totalWords} 词 · 打卡 ${h.stats.checkInDays}/${h.stats.elapsedDays} 天</div><p class="f-hint">完成每日新词与范围内复习即自动打卡。</p>`,foot:'<button class="btn btn-primary btn-block" id="hdGo">进入每日学习</button>'});$('#hdGo').onclick=()=>{closeSheet();go('vocab');};return;
  }
  const checkin=kind==='checkin';
  const result=h.gradingType==='CommentOnly'?'已批阅（仅评语）':h.gradingType==='Percentage'?`${h.score}%`:`${h.score}/${h.maxScore} 分`;
  openSheet({title:'作业详情',body:`<h3>${esc(h.title)}</h3><div class="d-row">${subjPill(h.subj)} ${h.deadline?`截止 ${esc(h.deadline)}`:''}</div><div class="d-row"><div class="d-label">详情及要求</div><p>${esc(h.requirements||'无补充要求')}</p></div>${checkin?'<div id="hdCal"></div>':`<div class="d-row"><div class="d-label">批阅方式</div><p>${gradingDesc(h)}</p></div><div class="d-row"><div class="d-label">已提交 ${h.imgs||0}/30 张</div><div class="photo-grid">${Array.from({length:h.imgs||0},(_,i)=>`<div class="ph" style="${thumbStyle(h.subj,i)}">${ic('image',24)}</div>`).join('')}</div><p>${esc(h.note||'')}</p></div>${kind==='reviewed'?`<div class="d-row"><div class="d-label">教师批阅</div><div class="d-cause">${result}<p>${esc(h.comment||'无评语')}</p></div></div>`:''}`}`,foot:checkin?`<button class="btn btn-primary btn-block" id="hdAct">${h.todaySubmitted?'更新今日照片':'今日打卡'}</button>`:(h.imgs||0)<30?'<button class="btn btn-primary btn-block" id="hdAct">上传作业图片</button>':'<p class="f-hint">已达到 30 张图片上限</p>'});
  if(checkin){const model=calendarFromWeek(h);model.onDay=(date,i)=>openDayPhotos('打卡照片',date,i===h.todayIndex?h.todayImages||1:1,h.subj,()=>openHwDetail(id));mountCalendar($('#hdCal'),model);}
  const act=$('#hdAct');if(act)act.onclick=()=>checkin?openCheckin():openSubmit(id);
}

function k3FamilyInit(){
  Object.values(DB.homework).forEach(hw=>{if(hw.checkin){const c=hw.checkin;c.todayIndex=Math.max(0,c.week.indexOf('today'));c.week=c.week.map(s=>s==='late'?'ok':s);c.done=c.week.filter(s=>s==='ok').length;c.todaySubmitted=false;}});
}
