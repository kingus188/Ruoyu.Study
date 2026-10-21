/* Shared, implementation-backed K3 interactions. All mutations are local fixtures. */
Object.assign(IC, {
  sun:    '<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2M12 19.5v2M2.5 12h2M19.5 12h2M5.3 5.3l1.4 1.4M17.3 17.3l1.4 1.4M5.3 18.7l1.4-1.4M17.3 6.7l1.4-1.4"/>',
  bulb:   '<path d="M9 18h6M10 21h4"/><path d="M12 3a6 6 0 0 0-3.6 10.8c.7.6 1.1 1.4 1.1 2.2h5c0-.8.4-1.6 1.1-2.2A6 6 0 0 0 12 3z"/>',
  listen: '<path d="M4 14v-2a8 8 0 0 1 16 0v2"/><rect x="3" y="14" width="4.5" height="6.5" rx="1.6"/><rect x="16.5" y="14" width="4.5" height="6.5" rx="1.6"/>'
});
const K3_TABS = PORTAL.key === 'parent'
  ? [['tutor','答疑','spark'],['mistake','错题','book'],['homework','作业','pen'],['daily','日常','sun'],['me','我的','user']]
  : PORTAL.key === 'teacher'
    ? [['review','待审核','okC'],['mistake','错题本','book'],['work','作业','pen'],['vocab','单词','abc'],['me','我的','user']]
    : [['upload','代传','camera'],['home','记录','home'],['review','审核','okC'],['mistake','错题本','book'],['me','我的','user']];

function parseHash(){
  const route = (location.hash.match(/^#\/([a-z]+)/) || [])[1];
  // The student site has no separate record or upload destination; old links open 错题.
  // 背单词 now lives inside 日常, so old vocabulary links open 日常.
  const aliases = PORTAL.key === 'parent'
    ? { records:'mistake', home:'mistake', upload:'mistake', mistakes:'mistake', vocab:'daily', plans:'daily', stats:'daily' }
    : { records:'home', mistakes:'mistake', plans:'vocab', stats:'vocab' };
  const tab = aliases[route] || route;
  state.tab = K3_TABS.some(t => t[0] === tab) ? tab : PORTAL.key === 'teacher' ? 'review' : PORTAL.key === 'assistant' ? 'upload' : 'mistake';
  if (PORTAL.key === 'parent' && ['plans','stats'].includes(route)) state.vSec = route;
}

function k3Chrome(){
  const family = PORTAL.key === 'parent';
  const person = family ? DB.children.find(k => k.id === state.child) : PORTAL.key === 'teacher' ? DB.t : DB.a;
  const name = person.name, subtitle = family ? `${person.grade} · ${person.school}` : PORTAL.key === 'teacher' ? person.title : person.subjects.map(s => SUBJ[s].n).join(' / ');
  const tab = K3_TABS.find(t => t[0] === state.tab);
  const who = `<span class="avatar" style="background:var(--brand)">${esc(name[0])}</span><span class="who-meta"><span class="who-name">${esc(name)}${ic('chevD',12)}</span><span class="who-sub">${esc(subtitle)}</span></span>`;
  if (IS_PC){
    $('#brandSub').textContent = `${PORTAL.name} · K3 演示`;
    $('#snav').innerHTML = K3_TABS.map(t => `<button class="snav-btn ${state.tab===t[0]?'on':''}" data-tab="${t[0]}">${ic(t[2],18)}<span class="lbl">${t[1]}</span></button>`).join('');
    $('#sideFoot').innerHTML = `<button class="sf-user" id="whoBtn">${who}</button>`;
    $('#tbTitle').textContent = tab[1];
    $('#tbSub').textContent = state.tab === 'review' ? '全部学生的审核队列 · 按授权学科逐条审核' : subtitle;
    $('#pageActions').innerHTML = '';
    $('#portalTag').innerHTML = `${PORTAL.name}${ic('chevD',11)}`;
    $('#portalTag').onclick = openPortalSheet;
  } else {
    $('#appbar').innerHTML = `<button class="who" id="whoBtn">${who}</button><div class="appbar-right"><button class="icon-btn" id="meBtn" aria-label="我的">${ic('user',17)}</button><button class="portal-tag" id="portalTag">${PORTAL.name}${ic('chevD',11)}</button></div>`;
    $('#meBtn').onclick = () => go('me');
    $('#portalTag').onclick = openPortalSheet;
    const tabs = family ? K3_TABS.filter(t => t[0] !== 'me') : K3_TABS;
    $('#tabbar').innerHTML = tabs.map(t => `<button class="tab-btn ${state.tab===t[0]?'on':''}" data-tab="${t[0]}">${ic(t[2],21)}<span>${t[1]}</span></button>`).join('');
  }
  $('#whoBtn').onclick = openWhoSheet;
  document.querySelectorAll('[data-tab]').forEach(b => b.onclick = () => go(b.dataset.tab));
}

function openWhoSheet(){
  if (PORTAL.key === 'parent'){
    openSheet({title:'关联学生', body:`<div class="card me-list">${DB.children.map(k => `<div class="kid-card"><button class="btn btn-ghost" data-kid="${k.id}">${esc(k.name)} · ${k.grade}${k.id===state.child?' · 当前':''}</button><button class="btn btn-ghost btn-sm" data-default="${k.id}" ${k.isDefault?'disabled':''}>${k.isDefault?'默认学生':'设为默认'}</button></div>`).join('')}</div>`});
    $$('#sheetBody [data-kid]').forEach(b => b.onclick = () => {
      if (upRunning) return toast('请等待上传完成','err');
      k3Tutor.reset();
      state.child = b.dataset.kid; upTiles = []; VQ.q = null; VQ.result = null; VQ.mode = null; state.mkSubj = 0;
      closeSheet(); render(true);
    });
    $$('#sheetBody [data-default]').forEach(b => b.onclick = () => { DB.children.forEach(k => k.isDefault = k.id===b.dataset.default); openWhoSheet(); });
    return;
  }
  openSheet({title:'关联学生', body:`<div class="card me-list">${DB.students.map(n => `<button class="me-item" data-student="${esc(n)}"><span class="mi-t">${esc(n)}</span>${n===k3Student()?'当前':ic('right',14)}</button>`).join('')}</div>`});
  $$('#sheetBody [data-student]').forEach(b => b.onclick = () => { if (k3SelectStudent(b.dataset.student)){ closeSheet(); render(true); } });
}

function k3Student(){ return PORTAL.key === 'teacher' ? state.workStu : state.upStu; }
function k3SelectStudent(name){
  if (PORTAL.key === 'assistant' && upRunning){ toast('请等待上传完成','err'); return false; }
  if (PORTAL.key === 'assistant'){ state.upStu = name; upTiles = []; }
  else { state.workStu = name; state.vStu = name; }
  state.mkPage = 1;
  return true;
}
function k3StudentChips(){
  return `<div class="chips" aria-label="当前学生">${DB.students.map(n => `<button class="chip ${n===k3Student()?'on':''}" data-current-student="${esc(n)}">${esc(n)}</button>`).join('')}</div>`;
}

function rMe(){
  const family = PORTAL.key === 'parent', person = family ? DB.user : PORTAL.key === 'teacher' ? DB.t : DB.a;
  const names = family ? DB.children.map(k => k.name) : DB.students;
  return `<section class="sec"><div class="card me-hero"><span class="avatar" style="background:var(--brand)">${ic('user',24)}</span><div><div class="me-name">${family?'学生账号':esc(person.name)}</div><div class="me-sub">${esc(person.phone)}</div></div></div></section>
    <section class="sec"><div class="sec-head"><span class="sec-title">关联学生</span></div><div class="card me-list">${names.map(n => `<div class="me-item"><span class="mi-t">${esc(n)}</span></div>`).join('')}<button class="me-item" id="meSwitch"><span class="mi-t">切换学生${family?' / 设置默认学生':''}</span>${ic('right',14)}</button></div></section>
    ${family?'':`<section class="sec"><div class="card me-list"><div class="me-item"><span class="mi-t">授权科目</span><span class="mi-v">${PORTAL.key==='teacher'?DB.t.title:DB.a.subjects.map(s=>SUBJ[s].n).join(' / ')}</span></div></div></section>`}
    <section class="sec"><div class="card me-list">${family&&DB.user.isTeacher?'<button class="me-item" id="teacherSso"><span class="mi-t">进入教师端</span></button>':''}${pwdItem()}<button class="me-item" id="demoLogin"><span class="mi-t">演示登录方式</span>${ic('right',14)}</button><button class="me-item" id="logout"><span class="mi-t" style="color:var(--bad)">退出登录</span></button></div></section>`;
}

function rReview(){
  const subjects = PORTAL.key === 'teacher' ? T_SUBJECTS : DB.a.subjects;
  const queue = DB.queue.filter(i => subjects.includes(i.subj));
  const shown = queue.filter(i => !state.rvSubj || i.subj===state.rvSubj);
  return `<section class="sec"><div class="queue-head"><div><div class="qh-num num">${queue.length}</div><div class="qh-label">条错题待审核</div></div><div class="qh-side">全部学生的审核队列<br>逐条核对原图与 AI 错因</div></div><div class="chips"><button class="chip ${!state.rvSubj?'on':''}" data-rsubj="0">全部学科</button>${subjects.map(s=>`<button class="chip ${state.rvSubj===s?'on':''}" data-rsubj="${s}">${SUBJ[s].n}</button>`).join('')}</div><div id="rvList">${shown.length?shown.map(rvCard).join(''):emptyCard('okC','暂无待审核错题')}</div></section>`;
}
function rvCard(i){
  return `<div class="card rv hoverable" data-rv="${i.id}"><div class="rv-top"><span class="rv-stu"><span class="mini-av" style="background:var(--brand)">${esc(i.stu[0])}</span>${esc(i.stu)}</span>${subjPill(i.subj)}<span class="know-tag">${esc(i.grade)}</span><span class="rv-time">${i.time}</span></div><div class="rv-cause"><span class="ai-tag">${ic('spark',11)} AI 初判</span>${esc(i.ai)}</div><div class="rv-acts"><span class="conf">${i.imgs} 张原图</span><span class="spacer"></span><button class="btn btn-ghost btn-sm" data-act="rdetail" data-id="${i.id}">详情</button><button class="btn btn-danger-soft btn-sm" data-act="return" data-id="${i.id}">退回</button><button class="btn btn-primary btn-sm" data-act="confirm" data-id="${i.id}">确认</button></div></div>`;
}
function bindReview(root){ root.querySelectorAll('[data-rsubj]').forEach(b => b.onclick = () => { state.rvSubj = +b.dataset.rsubj; render(true); }); }
function removeQueueItems(ids){ DB.queue = DB.queue.filter(i => !ids.includes(i.id)); }
function confirmOne(id){ openReviewDetail(id); }

function rMistake(){
  const family = PORTAL.key === 'parent';
  const all = family ? DB.mistakes[state.child] : DB.mistakes.filter(m => m.stu===k3Student());
  const subjects = family ? [...new Set(all.map(m=>m.subj))] : PORTAL.key==='teacher'?T_SUBJECTS:DB.a.subjects;
  const shown = all.filter(m => (!state.mkSubj || m.subj===state.mkSubj) && (!state.mkGrade || m.grade===state.mkGrade));
  const page = Math.min(state.mkPage||1, Math.max(1,Math.ceil(shown.length/4))); state.mkPage = page;
  return `<section class="sec">${family?`<div class="sec-head"><span class="sec-title">已确认错题</span><span class="sec-sub">${shown.length} 道</span></div>`:k3StudentChips()}<div class="chips"><button class="chip ${!state.mkSubj?'on':''}" data-subj="0">全部学科</button>${subjects.map(s=>`<button class="chip ${state.mkSubj===s?'on':''}" data-subj="${s}">${SUBJ[s].n}</button>`).join('')}<select class="f-select k3-grade" id="mkGrade" aria-label="年级筛选"><option value="">全部年级</option>${['五年级','初二','初三'].map(g=>`<option ${state.mkGrade===g?'selected':''}>${g}</option>`).join('')}</select></div><div class="mk-list">${shown.length?shown.slice((page-1)*4,page*4).map((m,i)=>`<div class="card mk hoverable pressable" data-mk="${m.id}"><div class="mk-thumb" style="${thumbStyle(m.subj,i)}">${ic('image',24)}</div><div class="mk-main"><div class="mk-tags">${subjPill(m.subj)}<span class="know-tag">${esc(m.grade)}</span></div><div class="mk-cause">${esc(m.cause)}</div><div class="mk-foot">${m.time} · ${m.imgs} 张原图</div></div></div>`).join(''):emptyCard('book','暂无符合条件的已确认错题')}</div>${shown.length>4?`<div class="chips k3-pagination"><button class="btn btn-ghost btn-sm" data-page="${page-1}" ${page===1?'disabled':''}>上一页</button><span>${page} / ${Math.ceil(shown.length/4)}</span><button class="btn btn-ghost btn-sm" data-page="${page+1}" ${page*4>=shown.length?'disabled':''}>下一页</button></div>`:''}</section>`;
}
function bindMistake(root){
  root.querySelectorAll('[data-subj]').forEach(b=>b.onclick=()=>{state.mkSubj=+b.dataset.subj;state.mkPage=1;render(true);});
  $('#mkGrade').onchange=e=>{state.mkGrade=e.target.value;state.mkPage=1;render(true);};
  root.querySelectorAll('[data-page]').forEach(b=>b.onclick=()=>{state.mkPage=+b.dataset.page;render(true);});
}
function openMistake(id){
  const list = PORTAL.key==='parent'?DB.mistakes[state.child]:DB.mistakes;
  const m = list.find(x=>x.id===id); if (!m) return;
  openSheet({title:'错题详情',body:`<div class="d-fig" id="mkFig" style="${thumbStyle(m.subj,0)}">${ic('image',40)}</div><div class="d-thumbs">${Array.from({length:m.imgs},(_,i)=>`<button class="d-thumb ${i?'':'on'}" data-image="${i}" style="${thumbStyle(m.subj,i)}" aria-label="第 ${i+1} 张原图"></button>`).join('')}</div><div class="d-row">${subjPill(m.subj)} <span class="know-tag">${esc(m.grade)}</span></div><div class="d-row"><div class="d-label">错误根因</div><div class="d-cause" id="mkCause">${esc(m.cause)}</div></div><p class="f-hint">${m.time} · 已人工审核确认</p>`,foot:PORTAL.key==='parent'?'':`<button class="btn btn-ghost btn-block" id="mkReanalyze">${ic('spark',14)} AI 重新分析</button>`});
  $$('#sheetBody [data-image]').forEach(b=>b.onclick=()=>{$('#mkFig').setAttribute('style',thumbStyle(m.subj,+b.dataset.image));$$('#sheetBody [data-image]').forEach(x=>x.classList.toggle('on',x===b));});
  const re=$('#mkReanalyze'); if(re) re.onclick=()=>{
    $('#sheetBody').insertAdjacentHTML('beforeend','<div class="inline-panel"><label class="f-label" for="mkHint">补充描述（可选）</label><textarea class="f-textarea" id="mkHint" maxlength="1000"></textarea><button class="btn btn-primary btn-sm" id="mkRun">开始分析</button></div>'); re.disabled=true;
    $('#mkRun').onclick=()=>{const hint=$('#mkHint').value.trim();$('#mkRun').disabled=true;$('#mkRun').textContent='AI 分析中…';setTimeout(()=>{m.cause=m.cause.replace(/。$/,'')+'；'+(hint?'结合补充描述，':'')+'建议先圈出关键条件，再核对计算步骤。';openMistake(id);render(true);toast('根因已更新，审核状态保持已确认');},600);};
  };
}

function render(){
  if (PORTAL.key === 'parent' && state.tab !== 'tutor') k3Tutor.leave();
  k3Chrome();
  const view=$('#view'), ext=EXT_VIEWS[state.tab];
  view.innerHTML=ext?ext.r():state.tab==='home'?rHome():state.tab==='review'?rReview():state.tab==='mistake'?(PORTAL.key==='parent'?rCapture()+rProcessing()+rMistake():rMistake()):state.tab==='work'?rWork():state.tab==='homework'?rHomework():state.tab==='upload'?rUpload():rMe();
  $('#floatZone').innerHTML='';
  if(state.tab==='review')bindReview(view);
  if(state.tab==='mistake')bindMistake(view);
  if(state.tab==='work')bindWork(view);
  if(state.tab==='homework')bindHomework(view);
  if(state.tab==='upload'||(state.tab==='mistake'&&PORTAL.key==='parent'))bindUpload(view);
  view.querySelectorAll('[data-mk]').forEach(b=>b.onclick=()=>openMistake(b.dataset.mk));
  view.querySelectorAll('[data-current-student]').forEach(b=>b.onclick=()=>{if(k3SelectStudent(b.dataset.currentStudent))render(true);});
  view.querySelectorAll('[data-goto]').forEach(b=>b.onclick=()=>go(b.dataset.goto));
  view.querySelectorAll('[data-act]').forEach(b=>b.onclick=e=>{
    e.stopPropagation();const id=b.dataset.id, a=b.dataset.act;
    if(a==='rdetail'||a==='confirm')openReviewDetail(id);
    if(a==='return')openReturn(id);
    if(a==='record')openRecord(id);
    if(a==='resubmit')k3Resubmit(id);
    if(a==='retry')k3Reupload();
    if(a==='submit')openSubmit(id);
    if(a==='checkin')openCheckin();
  });
  const sw=$('#meSwitch');if(sw)sw.onclick=openWhoSheet;
  const login=$('#demoLogin');if(login)login.onclick=openLogin;
  const logout=$('#logout');if(logout)logout.onclick=openLogin;
  const sso=$('#teacherSso');if(sso)sso.onclick=()=>{location.href=`teacher-portal${IS_PC?'-pc':''}-redesign.html#/review?from=sso`;};
  if(ext&&ext.bind)ext.bind(view);
  EXT_AFTER(view);animateNumbers(view);animateBars(view);
  const request=location.hash.match(/[?&]open=([a-z]+)/);
  if(request&&request[1]!==state.lastOpen){
    state.lastOpen=request[1];const key=request[1];
    if(EXT_OPEN[key])EXT_OPEN[key]();
    else if(['rdetail','return'].includes(key)&&DB.queue?.length)openReviewDetail(DB.queue[0].id,key==='return'?'reject':undefined);
    else if(key==='assign')openAssign();
    else if(key==='login')openLogin();
    else if(key==='who')openWhoSheet();
    else if(key==='mistake'){const list=PORTAL.key==='parent'?DB.mistakes[state.child]:DB.mistakes;if(list.length)openMistake(list[0].id);}
    else if(key==='submit')openSubmit(DB.homework[state.child].todo.find(h=>h.type!=='vocab')?.id);
    else if(key==='checkin')openCheckin();
  } else if(!request)state.lastOpen=null;
}

function k3Init(){
  state.mkPage=1;state.mkGrade='';state.rvSubj=0;state.workStu=DB.students?.[0];
  const lists=PORTAL.key==='parent'?Object.values(DB.mistakes):[DB.mistakes,DB.queue];
  lists.forEach(list=>list?.forEach((m,i)=>{m.grade=m.grade||(i%3===2?'初三':'初二');}));
  if(PORTAL.key==='parent'){
    DB.mistakes.c2.forEach(m=>{m.grade='五年级';});
    DB.user.isTeacher=true;
    DB.processing.forEach(p=>{p.child='c1';});
    DB.processing.push({id:'p5',child:'c1',title:'待审核的上传 · 1 张',imgs:1,state:'review',text:'等待老师确认',time:'今天 09:10'});
  } else if(PORTAL.key==='assistant'){
    DB.records.push({id:'u5',title:'上传图片 · 1 张',imgs:1,stu:DB.students[0],state:'review',text:'等待老师确认',time:'今天 09:10'});
  }
  if(PORTAL.key!=='teacher'){
    REC.list=()=>PORTAL.key==='parent'?DB.processing.filter(p=>p.child===state.child):DB.records.filter(p=>p.stu===state.upStu);
    REC.resubmit=k3Resubmit;
    EXT_OPEN.record=()=>{const r=REC.list().find(p=>p.state==='ret')||REC.list()[0];if(r)openRecord(r.id);};
    EXT_OPEN.append=()=>{const r=REC.list().find(p=>p.state==='ret');if(r)openRecord(r.id);};
  }
}
