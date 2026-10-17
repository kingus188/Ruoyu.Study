/* Per-student task rows, management and independent per-image annotation documents. */
function k3TeacherInit(){
  const flatten=rows=>rows.flatMap(a=>{
    if(a.type==='vocab')return [a];
    const students=a.type==='checkin'?a.stu:(a.subs||DB.students.map(n=>({n,state:'done',imgs:1,score:86,comment:'步骤清晰。',anno:{}})));
    return students.map((s,i)=>({...a,id:i?`${a.id}-${i}`:a.id,stuName:s.n,subs:a.type==='normal'?[s]:undefined,stu:a.type==='checkin'?[s]:undefined,history:['创建作业']}));
  });
  DB.asgDoing=flatten(DB.asgDoing);DB.asgDone=flatten(DB.asgDone);
}
function rWork(){
  const rows=(state.tAsgSeg==='done'?DB.asgDone:DB.asgDoing).filter(a=>a.stuName===state.workStu);
  return `<section class="sec">${k3StudentChips()}${segHtml('asgSeg',[['doing','进行中'],['done','已结束']],state.tAsgSeg)}${rows.length?rows.map(a=>a.type==='vocab'?vocabAsgCard(a):`<div class="card asg hoverable pressable" data-task="${a.id}"><div class="hw-top">${subjPill(a.subj)}<span class="hw-title">${esc(a.title)}</span></div><div class="hw-meta">${a.type==='checkin'?`打卡任务 · ${a.stu[0].actual}/${a.total} 天`:`${a.subs[0].state==='none'?'待提交':a.subs[0].state==='done'?'已批阅':'待批阅'} · ${gradingLabel(a)}`}</div><p class="f-hint">${esc(a.stuName)}${a.ddl?` · 截止 ${esc(a.ddl)}`:''}</p></div>`).join(''):emptyCard('pen','当前学生暂无此类任务')}</section>`;
}
function bindWork(root){
  bindSeg($('#asgSeg'),v=>{state.tAsgSeg=v;render(true);});
  root.querySelectorAll('[data-task]').forEach(b=>b.onclick=()=>{const a=[...DB.asgDoing,...DB.asgDone].find(x=>x.id===b.dataset.task);if(a.type==='checkin')openCkProgress(a);else openAsgDetail(a);});
  $('#floatZone').innerHTML='<button class="fab" id="fabAssign">'+ic('plus',17)+' 布置任务</button>';
  $('#fabAssign').onclick=()=>openAssign();
}
function showAssignResult(m){
  const results=[...m.stu].map(n=>({n,ok:m.type!=='vocab'||!vt(n).plan}));
  results.filter(r=>r.ok).forEach(r=>{
    const a={id:'a'+Date.now()+r.n,type:m.type,subj:m.type==='vocab'?3:m.subj,title:m.title,stuName:r.n,requirements:m.req,history:['创建作业']};
    if(m.type==='vocab'){
      const book=bookById(m.bookId);
      VT[r.n]={...vt(r.n),plan:{bookId:m.bookId,unitIds:[...m.unitIds],dailyNewWords:m.daily,controller:'Teacher',status:'Active',startDate:ymd(today0()),totalWords:scopeWords(m.bookId,m.unitIds)},stats:{learnedWords:0,learningProgress:0,checkInDays:0,elapsedDays:1,checkInRate:0,previouslyLearnedWords:0}};
      a.title=`背单词 · ${book.bookName}`;
    }else if(m.type==='normal')Object.assign(a,{ddl:m.ddl||'不限',gradingType:m.grading,maxScore:m.max,subs:[{n:r.n,state:'none',imgs:0,note:'',score:null,comment:'',anno:{}}]});
    else Object.assign(a,{day:1,total:m.days,start:m.start,stu:[{n:r.n,p:0,actual:0}]});
    DB.asgDoing.unshift(a);
  });
  openSheet({title:'创建结果',body:`<div class="res-list">${results.map(r=>`<div class="res ${r.ok?'ok':'bad'}">${esc(r.n)}<span class="r-m">${r.ok?'创建成功':'已有计划，未指派；请在单词概览调整'}</span></div>`).join('')}</div>`,foot:'<button class="btn btn-primary btn-block" id="resOk">完成</button>'});
  $('#resOk').onclick=()=>{closeSheet();state.tAsgSeg='doing';render(true);};
}
function openAsgDetail(a){
  const s=a.subs[0];
  openSheet({title:'作业详情',body:`<h3>${esc(a.title)}</h3><p class="f-hint">${esc(a.stuName)} · 截止 ${esc(a.ddl||'不限')}</p><div class="d-row"><div class="d-label">作业要求</div><p>${esc(a.requirements||'无补充要求')}</p></div><div class="d-row"><div class="d-label">批阅方式</div><p>${gradingLabel(a)}</p></div><div class="note-box">${s.state==='none'?'学生尚未提交':s.state==='done'?`已批阅 · ${scoreText(a,s)}`:`待批阅 · ${s.imgs} 张照片`}</div><div class="k3-manage"><button class="btn btn-ghost btn-sm" id="taskEdit">编辑作业</button><button class="btn btn-ghost btn-sm" id="taskHistory">流程记录</button><button class="btn btn-danger-soft btn-sm" id="taskDelete">删除作业</button></div>`,foot:s.state==='none'?'':'<button class="btn btn-primary btn-block" id="taskReview">查看 / 批阅提交</button>'});
  const review=$('#taskReview');if(review)review.onclick=()=>openHwReview(a,s);
  $('#taskEdit').onclick=()=>k3EditTask(a);
  $('#taskHistory').onclick=()=>k3TaskHistory(a);
  $('#taskDelete').onclick=()=>openConfirm({title:'删除作业',desc:`确认删除 ${a.stuName} 的这条作业？`,danger:true,okText:'删除',onCancel:()=>openAsgDetail(a),onOk:()=>{DB.asgDoing=DB.asgDoing.filter(x=>x.id!==a.id);DB.asgDone=DB.asgDone.filter(x=>x.id!==a.id);closeSheet();render(true);toast('作业已删除');}});
}
function k3EditTask(a){
  openSheet({title:'编辑作业',body:`<label class="f-label" for="taskTitle">作业标题</label><input class="f-input" id="taskTitle" value="${esc(a.title)}"><label class="f-label" for="taskReq">详情及要求</label><textarea class="f-textarea" id="taskReq">${esc(a.requirements||'')}</textarea><label class="f-label" for="taskDeadline">截止日期（留空表示不限）</label><input class="f-input" type="date" id="taskDeadline" value="${a.dueDate||''}">`,foot:'<button class="btn btn-ghost" id="editCancel">取消</button><button class="btn btn-primary" id="editSave">保存修改</button>'});
  $('#editCancel').onclick=()=>openAsgDetail(a);
  $('#editSave').onclick=()=>{const title=$('#taskTitle').value.trim();if(!title)return toast('请输入作业标题','err');a.title=title;a.requirements=$('#taskReq').value.trim();a.dueDate=$('#taskDeadline').value;a.ddl=a.dueDate||'不限';a.history.push('修改作业标题、要求与截止日期');render(true);openAsgDetail(a);};
}
function k3TaskHistory(a){
  openSheet({title:'流程记录',body:`<p class="f-hint">${esc(a.stuName)} · ${esc(a.title)}</p><div class="card me-list">${a.history.map((h,i)=>`<div class="me-item"><span class="mi-t">${i+1}. ${esc(h)}</span></div>`).join('')}</div>`,foot:'<button class="btn btn-ghost btn-block" id="historyBack">返回作业</button>'});$('#historyBack').onclick=()=>openAsgDetail(a);
}
function openHwReview(a,s,imgIdx=0){
  s.anno=s.anno||{};const n=s.imgs||1;imgIdx=Math.min(n-1,imgIdx);
  const images=Array.from({length:n},(_,i)=>k3Worksheet(a.title,s.n,i));
  openSheet({title:'批阅作业',body:`<button class="back-link" data-back>${ic('right',12)} 返回作业详情</button><p class="f-hint">${esc(s.n)} · ${esc(a.title)}</p><button class="k3-homework-image" id="hrOpen" aria-label="打开当前图片批改"><img src="${images[imgIdx]}" alt="作业第 ${imgIdx+1} 张原图"><canvas id="hrCanvas"></canvas></button><div class="d-thumbs">${Array.from({length:n},(_,i)=>`<button class="d-thumb ${i===imgIdx?'on':''}" data-i="${i}" aria-label="查看第 ${i+1} 张图片" style="${thumbStyle(a.subj,i)}"></button>`).join('')}</div><p class="f-hint">第 ${imgIdx+1}/${n} 张 · 点击当前图片进入原图批阅</p><div class="d-row">${gradingLabel(a)}</div>${s.note?`<p>学生备注：${esc(s.note)}</p>`:''}${a.gradingType==='CommentOnly'?'':`<label class="f-label" for="hrVal">${a.gradingType==='Percentage'?'正确率':'得分'}</label><input class="f-input" id="hrVal" type="number" min="0" max="${a.gradingType==='Percentage'?100:a.maxScore}" step="0.01" value="${s.score??''}">`}<label class="f-label" for="hrCmt">评语</label><textarea class="f-textarea" id="hrCmt" maxlength="1000">${esc(s.comment||'')}</textarea>`,foot:`<button class="btn btn-primary btn-block" id="hrOk">${s.state==='done'?'更新批阅':'完成批阅'}</button>`});
  bindBack(()=>openAsgDetail(a));
  const image=$('#hrOpen img'),canvas=$('#hrCanvas');
  image.onload=()=>{canvas.width=image.naturalWidth;canvas.height=image.naturalHeight;K3Annotation.draw(canvas,s.anno[imgIdx]||[]);};
  if(image.complete)image.onload();
  $$('#sheetBody [data-i]').forEach(b=>b.onclick=()=>openHwReview(a,s,+b.dataset.i));
  $('#hrOpen').onclick=()=>{closeSheet();K3Annotation.open({images,index:imgIdx,marksByImage:s.anno,onSave:()=>a.history.push('保存当前图片批注'),onClose:index=>openHwReview(a,s,index)});};
  const value=$('#hrVal'),save=$('#hrOk');
  const valid=()=>!value||(value.value!==''&&Number.isFinite(+value.value)&&+value.value>=0&&+value.value<=(a.gradingType==='Percentage'?100:a.maxScore)&&/^\d+(\.\d{1,2})?$/.test(value.value));
  const sync=()=>{save.disabled=!valid();};if(value)value.oninput=sync;sync();
  save.onclick=()=>{if(!valid())return;s.score=value?+value.value:null;s.comment=$('#hrCmt').value.trim();s.state='done';a.history.push('保存批阅结果'+(s.score===null?'':`：${s.score}`));openAsgDetail(a);};
}
function k3Worksheet(title,who,index){
  const svg=`<svg xmlns="http://www.w3.org/2000/svg" width="1000" height="1300" viewBox="0 0 1000 1300"><rect width="1000" height="1300" fill="#fffefa"/><g font-family="sans-serif"><text x="65" y="90" font-size="30" fill="#303449">${esc(title)}</text><text x="65" y="145" font-size="22" fill="#73798d">${esc(who)} · 第 ${index+1} 页</text>${Array.from({length:6},(_,i)=>`<path d="M60 ${260+i*160}H940" stroke="#dce2ef"/><text x="75" y="${220+i*160}" font-size="25" fill="#303449">${i+1}. x² − ${i+2}x + ${i+1} = 0</text><text x="100" y="${275+i*160}" font-size="24" fill="#4f46a5">x = 1 或 x = ${i+1}</text>`).join('')}</g></svg>`;
  return 'data:image/svg+xml;charset=utf-8,'+encodeURIComponent(svg);
}
function openAnno({title,who,count,start=0,store,onClose}){
  closeSheet();K3Annotation.open({images:Array.from({length:count},(_,i)=>k3Worksheet(title,who,i)),index:start,marksByImage:store,onClose});
}
