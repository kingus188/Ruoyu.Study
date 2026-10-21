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
    openSheet({title:'背单词作业',body:`<h3>${esc(h.title)}</h3><div class="note-box">${h.stats.learnedWords}/${h.stats.totalWords} 词 · 打卡 ${h.stats.checkInDays}/${h.stats.elapsedDays} 天</div><p class="f-hint">完成每日新词与范围内复习即自动打卡。</p>`,foot:'<button class="btn btn-primary btn-block" id="hdGo">进入每日学习</button>'});$('#hdGo').onclick=()=>{closeSheet();go('daily');};return;
  }
  const checkin=kind==='checkin';
  const result=h.gradingType==='CommentOnly'?'已批阅（仅评语）':h.gradingType==='Percentage'?`${h.score}%`:`${h.score}/${h.maxScore} 分`;
  openSheet({title:'作业详情',body:`<h3>${esc(h.title)}</h3><div class="d-row">${subjPill(h.subj)} ${h.deadline?`截止 ${esc(h.deadline)}`:''}</div><div class="d-row"><div class="d-label">详情及要求</div><p>${esc(h.requirements||'无补充要求')}</p></div>${checkin?'<div id="hdCal"></div>':`<div class="d-row"><div class="d-label">批阅方式</div><p>${gradingDesc(h)}</p></div><div class="d-row"><div class="d-label">已提交 ${h.imgs||0}/30 张</div><div class="photo-grid">${Array.from({length:h.imgs||0},(_,i)=>`<div class="ph" style="${thumbStyle(h.subj,i)}">${ic('image',24)}</div>`).join('')}</div><p>${esc(h.note||'')}</p></div>${kind==='reviewed'?`<div class="d-row"><div class="d-label">教师批阅</div><div class="d-cause">${result}<p>${esc(h.comment||'无评语')}</p></div></div>`:''}`}`,foot:checkin?`<button class="btn btn-primary btn-block" id="hdAct">${h.todaySubmitted?'更新今日照片':'今日打卡'}</button>`:(h.imgs||0)<30?'<button class="btn btn-primary btn-block" id="hdAct">上传作业图片</button>':'<p class="f-hint">已达到 30 张图片上限</p>'});
  if(checkin){const model=calendarFromWeek(h);model.onDay=(date,i)=>openDayPhotos('打卡照片',date,i===h.todayIndex?h.todayImages||1:1,h.subj,()=>openHwDetail(id));mountCalendar($('#hdCal'),model);}
  const act=$('#hdAct');if(act)act.onclick=()=>checkin?openCheckin():openSubmit(id);
}

/* 日常 hosts daily study modules; 背单词 is live, the others are announced but not yet available. */
const DAILY_MODULES = [
  { key:'vocab', name:'背单词', icon:'abc' },
  { key:'knowledge', name:'每日知识点', icon:'bulb', soon:true },
  { key:'listen', name:'听课文', icon:'listen', soon:true }
];
function dailyVocabStatus(){
  const v = vocOf(), t = v.today;
  if (!v.plans.active || !t) return v.freeDue ? `${v.freeDue} 个到期复习` : '暂无计划';
  return t.dayCompleted ? '今天已打卡' : `新词 ${t.newWords.learned}/${t.newWords.target}`;
}
function rDailyModules(){
  return `<div class="daily-mods${IS_PC?' pc':''}" aria-label="日常学习内容">${DAILY_MODULES.map(m => m.soon
    ? `<div class="daily-mod soon" aria-disabled="true"><span class="dm-ic">${ic(m.icon,20)}</span><span class="dm-name">${m.name}</span><span class="dm-sub">即将上线</span></div>`
    : `<button class="daily-mod on" aria-current="true"><span class="dm-ic">${ic(m.icon,20)}</span><span class="dm-name">${m.name}</span><span class="dm-sub">${esc(dailyVocabStatus())}</span></button>`).join('')}</div>`;
}

function k3FamilyInit(){
  QPOOL.review.push(...PrototypePhrase.examples);
  EXT_VIEWS.daily = { r: () => `<section class="sec">${rDailyModules()}</section>${EXT_VIEWS.vocab.r()}`, bind: view => EXT_VIEWS.vocab.bind(view) };
  EXT_OPEN.phrase = () => { VQ.q = null; VQ.run = null; VQ.i.review = QPOOL.review.findIndex(q => q.phraseDemo); vNext('review'); };
  Object.values(DB.homework).forEach(hw=>{if(hw.checkin){const c=hw.checkin;c.todayIndex=Math.max(0,c.week.indexOf('today'));c.week=c.week.map(s=>s==='late'?'ok':s);c.done=c.week.filter(s=>s==='ok').length;c.todaySubmitted=false;}});
}

/* Local tutoring scenario, shared in behavior across the three existing prototypes. */
function createTutorDemo(options) {
  'use strict';
  var esc = options.escape, icon = options.icon, root = null, owner = options.studentKey();
  var timer = null, generation = 0, model;
  var problem = '一个长方形的周长是 34 cm，长比宽多 5 cm。求这个长方形的长和宽。';
  var opening = '我们先不急着算答案。已知周长 34 cm，长比宽多 5 cm。设宽为 x cm，你能用 x 表示长吗？';
  var solution = '① 设未知数：设宽为 x cm，则长为 (x + 5) cm。\n② 列方程：2(x + x + 5) = 34。\n③ 解方程：2x + 5 = 17，2x = 12，x = 6。\n④ 求长并验算：长为 6 + 5 = 11 cm；2 × (11 + 6) = 34，11 − 6 = 5，两个条件都满足。\n答：长 11 cm，宽 6 cm。记住：先设未知数，再用等量关系列方程。';
  var suggestions = ['长是 x + 5', '2(x + x + 5) = 34', '宽是 6 cm，长是 11 cm', '为什么周长要除以 2？'];

  function reset() {
    generation++;
    clearTimeout(timer);
    if (model && model.image && model.image.local) URL.revokeObjectURL(model.image.url);
    model = { phase: 0, question: false, step: 0, hints: 0, busy: false, draft: '', image: null, messages: [], error: '' };
  }
  reset();
  function later(fn, delay) {
    var ticket = generation;
    timer = setTimeout(function () { if (ticket === generation) fn(); }, delay);
  }
  function find(selector) { return root && root.querySelector(selector); }
  function scrollToElement(element, center) {
    var view = root.closest('#view');
    if (!view || !element) return;
    var top = element.getBoundingClientRect().top - view.getBoundingClientRect().top + view.scrollTop;
    if (center) top -= Math.max(0, (view.clientHeight - element.clientHeight) / 2);
    view.scrollTo({ top: Math.max(0, top - 12), behavior: 'smooth' });
  }
  function button(action, text, primary) {
    return '<button type="button" class="tutor-button' + (primary ? ' tutor-button--primary' : '') + '" data-tutor-action="' + action + '">' + text + '</button>';
  }
  function diagram() {
    return '<svg class="tutor-diagram" viewBox="0 0 280 128" role="img" aria-label="长方形示意图，长为 x 加 5，宽为 x"><rect x="49" y="34" width="170" height="72" rx="2" fill="none" stroke="currentColor" stroke-width="2"/><path d="M49 95h11v11" fill="none" stroke="currentColor"/><text x="134" y="23" text-anchor="middle" fill="currentColor" font-size="15">(x + 5) cm</text><text x="233" y="76" fill="currentColor" font-size="14">x cm</text><text x="134" y="77" text-anchor="middle" fill="currentColor" font-size="12">周长 34 cm</text></svg>';
  }
  function content() {
    var subtitles = { paper: '把一道难题，慢慢讲明白。', rizhi: '每一个「为什么」，都值得一起想明白。', k3: '带着问题来，带着思路走。' };
    return '<header class="tutor-heading"><div><span class="tutor-eyebrow">LEARN TO THINK · 一题一解</span><h1>答疑</h1><p>' + subtitles[options.skin] + '</p></div>' + button('new', icon('plus', 16) + ' 开始新题') + '</header>' +
      '<div class="tutor-layout"><aside class="tutor-material"><section class="tutor-card tutor-capture"><div class="tutor-card-heading"><h2>带来一道题</h2><span class="tutor-badge">演示模式</span></div>' +
      '<div class="tutor-drop" data-tutor-drop><span class="tutor-capture-icon">' + icon('camera', 28) + '</span><strong>拍下题目，一起拆解</strong><p>拍清题干与条件，也可以拖入图片</p>' + button('photo', '拍照演示', true) +
      '<div class="tutor-file-actions">' + button('album', icon('image', 15) + ' 上传图片') + button('camera', icon('camera', 15) + ' 使用相机') + button('write', '文字提问') + '</div></div>' +
      '<input type="file" accept="image/*" data-tutor-file="album" hidden><input type="file" accept="image/*" capture="environment" data-tutor-file="camera" hidden>' +
      '<div data-tutor-preview class="tutor-preview"></div><p class="tutor-note">图片仅在本地预览（最多 15 MB）；识别固定使用下方示例题。</p><p class="tutor-error" data-tutor-error role="alert"></p></section>' +
      '<button type="button" class="tutor-example" data-tutor-action="example"><span class="tutor-eyebrow">试一道示例题 · 七年级数学</span><strong>长方形的长和宽 ' + icon('arrowRight', 16) + '</strong><span>' + problem + '</span><span class="tutor-example-foot">一元一次方程 · 点击开始辅导</span></button>' +
      '<section class="tutor-card tutor-question" aria-label="题目卡片"><div class="tutor-card-heading"><h2>题目卡片</h2><span class="tutor-badge" data-tutor-question-status>等待提问</span></div><div data-tutor-question></div></section></aside>' +
      '<section class="tutor-card tutor-classroom" aria-label="答疑对话"><div class="tutor-classroom-heading"><span class="tutor-teacher-icon">' + icon('sparkles', 21) + '</span><div><h2>若愚老师</h2><p>先给思路，再一起解题</p></div><span class="tutor-badge">数学辅导</span></div>' +
      '<ol class="tutor-process" aria-label="辅导进度">' + ['识别题目', '思考解题', '逐步辅导'].map(function (label, i) { return '<li data-tutor-phase="' + (i + 1) + '"><b>' + (i + 1) + '</b><span>' + label + '</span></li>'; }).join('') + '</ol>' +
      '<p class="tutor-status" data-tutor-status role="status"></p><div class="tutor-thread" data-tutor-thread role="log" aria-label="师生对话" aria-live="off" tabindex="0"></div>' +
      '<div class="tutor-tools">' + button('hint', icon('sparkles', 15) + ' 给我提示') + button('solution', icon('bookOpen', 15) + ' 查看完整解答') + '</div><div class="tutor-suggestions" data-tutor-suggestions></div>' +
      '<form class="tutor-composer"><label for="tutorInput">写下题目，或说说你卡在哪一步</label><textarea id="tutorInput" rows="2" maxlength="1000" placeholder="试试：为什么周长要先除以 2？">' + esc(model.draft) + '</textarea><div class="tutor-composer-foot"><span>Enter 发送 · Shift + Enter 换行</span><button type="submit" class="tutor-button tutor-button--primary" data-tutor-send>发送 ' + icon('arrowRight', 15) + '</button></div><p class="tutor-note">本页固定讲解示例题，输入作为本题提问；回复为本地逐字模拟。</p></form><p class="tutor-sr" data-tutor-announce aria-live="polite"></p></section></div>';
  }
  function render() {
    if (owner !== options.studentKey()) { owner = options.studentKey(); reset(); }
    return '<section class="page tutor-page tutor--' + options.skin + '" data-tutor>' + content() + '</section>';
  }
  function controls() {
    if (!root || !root.isConnected) return;
    root.querySelectorAll('[data-tutor-action]').forEach(function (el) {
      var action = el.dataset.tutorAction;
      el.disabled = action !== 'new' && (model.busy || (['hint', 'solution', 'reply'].indexOf(action) >= 0 && !model.question));
    });
    find('[data-tutor-send]').disabled = model.busy || !model.draft.trim();
    find('[data-tutor-send]').textContent = model.busy ? '回复中…' : '发送 →';
  }
  function draw() {
    if (!root || !root.isConnected) return;
    root.dataset.phase = model.phase;
    root.dataset.busy = String(model.busy);
    root.querySelectorAll('[data-tutor-phase]').forEach(function (el) {
      var phase = +el.dataset.tutorPhase;
      el.classList.toggle('is-current', phase === model.phase);
      el.classList.toggle('is-done', phase < model.phase || (model.step === 3 && phase === 3));
      if (phase === model.phase) el.setAttribute('aria-current', 'step'); else el.removeAttribute('aria-current');
    });
    var status = model.phase === 1 ? '正在识别题目，提取已知条件…' : model.phase === 2 ? '题目已识别，正在整理等量关系…' : model.busy ? '若愚老师正在逐字回复…' : model.step === 3 ? '本题已完成 · 还可以继续追问' : model.question ? '轮到你想一想 · 可以回答，也可以要一个提示' : '准备好了 · 从示例题、图片或文字开始';
    find('[data-tutor-status]').textContent = status;
    find('[data-tutor-error]').textContent = model.error;
    find('[data-tutor-question-status]').textContent = model.question ? '已识别 · 数学' : '等待提问';
    find('[data-tutor-question]').innerHTML = model.question ? '<p>' + problem + '</p>' + diagram() + '<div class="tutor-facts"><span>周长 = 34 cm</span><span>长 − 宽 = 5 cm</span></div><p class="tutor-note">示意图不按比例绘制</p>' : '<p class="tutor-question-empty">识别后，题干与关键条件会出现在这里。</p>';
    var preview = find('[data-tutor-preview]');
    if (model.image && !preview.firstChild) preview.innerHTML = '<img src="' + esc(model.image.url) + '" alt="本次提问的本地图片预览"><span>' + esc(model.image.name) + '</span>';
    if (!model.image) preview.innerHTML = '';
    var thread = find('[data-tutor-thread]'), atBottom = thread.scrollHeight - thread.scrollTop - thread.clientHeight < 70;
    thread.innerHTML = model.messages.length ? model.messages.map(function (message, index) {
      return '<article class="tutor-message tutor-message--' + message.role + '"><span class="tutor-message-avatar" aria-hidden="true">' + (message.role === 'teacher' ? '若' : '我') + '</span><div><b>' + (message.role === 'teacher' ? '若愚老师' : '学生 · ' + esc(options.studentName())) + '</b><p data-tutor-message="' + index + '">' + esc(message.text) + '</p></div></article>';
    }).join('') : '<div class="tutor-welcome"><span>' + icon('sparkles', 34) + '</span><h3>你好，我们一起想一想。</h3><p>不会做也没关系。发来题目，<br>我会陪你从第一个条件开始。</p><div>读懂题意 <i>→</i> 找等量关系 <i>→</i> 自己解出来</div></div>';
    if (atBottom) thread.scrollTop = thread.scrollHeight;
    var suggestion = model.question && !model.busy ? suggestions[Math.min(model.step, 3)] : '';
    find('[data-tutor-suggestions]').innerHTML = suggestion ? '<span>试着回答</span><button type="button" data-tutor-action="reply">' + esc(suggestion) + '</button>' : '';
    controls();
  }
  function teacher(text) {
    model.busy = true;
    var message = { role: 'teacher', text: '' }, chars = Array.from(text), index = 0;
    model.messages.push(message);
    draw();
    function type() {
      message.text += chars[index++];
      var el = find('[data-tutor-message="' + (model.messages.length - 1) + '"]');
      if (el && root.isConnected) {
        var thread = find('[data-tutor-thread]'), follow = thread.scrollHeight - thread.scrollTop - thread.clientHeight < 70;
        el.textContent = message.text;
        if (follow) thread.scrollTop = thread.scrollHeight;
      }
      if (index < chars.length) later(type, 24);
      else { model.busy = false; draw(); if (find('[data-tutor-announce]')) find('[data-tutor-announce]').textContent = '若愚老师：' + text; }
    }
    later(type, 24);
  }
  function begin(text) {
    model.error = '';
    model.messages.push({ role: 'student', text: text });
    model.busy = true; model.phase = 1;
    draw();
    if (window.innerWidth < 1100 || root.closest('.device')) scrollToElement(find('.tutor-classroom'));
    later(function () {
      model.question = true; model.phase = 2; draw();
      later(function () { model.phase = 3; teacher(opening); }, 1000);
    }, 1000);
  }
  function send(text) {
    if (model.busy || !text.trim()) return;
    text = text.trim().slice(0, 1000);
    model.draft = ''; find('#tutorInput').value = '';
    if (!model.question) { begin(text); return; }
    model.messages.push({ role: 'student', text: text });
    var normalized = text.replace(/\s/g, '').replace(/＋/g, '+').replace(/（/g, '(').replace(/）/g, ')').replace(/[×*]/g, '');
    if (/完整|解答|答案/.test(text)) { model.step = 3; teacher(solution); return; }
    if (/提示|不会|不懂/.test(text)) { hint(false); return; }
    if (/为什么|为何|除以|÷/.test(text)) { teacher('周长把两条长和两条宽都加了一遍，所以 34 ÷ 2 = 17 表示一条长加一条宽。再把长写成 x + 5，就得到 x + (x + 5) = 17。试着用这个等量关系列方程吧。'); return; }
    if (model.step === 0) {
      if (/x\+5|x加5|宽\+5|宽加5/.test(normalized)) { model.step = 1; model.hints = 0; teacher('对，长是 (x + 5) cm。接下来用周长公式：周长 = 2 × (长 + 宽)。把已知的 34、宽 x 和长 x + 5 代进去，你会列出什么方程？'); }
      else teacher('再看“长比宽多 5 cm”：宽设为 x，长就要在 x 的基础上加 5。可以试着回答“长是 x + 5”，再继续列方程。');
    } else if (model.step === 1) {
      if (/2\(x\+x\+5\)=34|2\(x\+\(x\+5\)\)=34|x\+\(?x\+5\)?=17|2x\+5=17|4x\+10=34/.test(normalized)) { model.step = 2; model.hints = 0; teacher('方程列对了！2(x + x + 5) = 34。两边同时除以 2，得 2x + 5 = 17；再两边减 5，得 2x = 12。最后 x 等于多少？长又是多少？'); }
      else teacher('周长有两条长、两条宽，别漏掉外面的 2。把条件代入：2(x + x + 5) = 34；也可以先取周长的一半，写成 2x + 5 = 17。试着写出其中一个方程。');
    } else if (model.step === 2) {
      if (/(^|[^\d])6([^\d]|$)/.test(normalized)) { model.step = 3; teacher('算对了，x = 6，所以宽是 6 cm，长是 11 cm。一起验算：2 × (11 + 6) = 34，11 − 6 = 5。两个条件都满足！这一题的关键是把文字条件转成等量关系。'); }
      else teacher('先从 2x = 12 出发，两边同时除以 2。注意 x 表示宽，长还要再加 5。你可以先算出宽，再回到题目检查两个条件。');
    } else teacher('本题长 11 cm、宽 6 cm。你可以用“周长的一半为 17，长比宽多 5”再次验算。想重走步骤就点“开始新题”，也可以继续问为什么要这样列方程。');
  }
  function hint(addMessage) {
    if (model.busy || !model.question) return;
    if (addMessage) model.messages.push({ role: 'student', text: '给我提示' });
    var hints = ['先设宽为 x cm。“长比宽多 5 cm”，意味着长 = 宽 + 5，所以长可以写成 x + 5。试着把这个关系写出来。', '周长是两条长加两条宽。先取一半：长 + 宽 = 34 ÷ 2 = 17。再把长换成 x + 5，你能列出方程吗？', '把方程整理为 2x + 5 = 17。两边先减 5，再除以 2。算出的 x 是宽，长需要在宽的基础上再加 5。'];
    var index = Math.min(model.step + model.hints, 2); model.hints++;
    teacher(hints[index]);
  }
  function photo() {
    var svg = '<svg xmlns="http://www.w3.org/2000/svg" width="580" height="320" viewBox="0 0 580 320"><rect width="580" height="320" fill="#fffdf8"/><g fill="#263a2e" font-family="sans-serif" font-size="20"><text x="30" y="45">数学 · 一元一次方程</text><text x="30" y="88">长方形周长为 34 cm，长比宽多 5 cm。</text><text x="30" y="122">求长方形的长和宽。</text><text x="260" y="172">长 = x + 5</text><text x="432" y="232">宽 = x</text></g><rect x="150" y="190" width="260" height="95" fill="none" stroke="#37634f" stroke-width="2"/></svg>';
    if (model.image && model.image.local) URL.revokeObjectURL(model.image.url);
    model.image = { url: 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg), name: '示例题 · 拍照演示' };
    find('[data-tutor-preview]').innerHTML = '';
    begin('请帮我看看照片里这道长方形题，先给我一点思路。');
  }
  function upload(file) {
    if (model.busy || !file) return;
    if (!/^image\//.test(file.type) || file.size > 15 * 1024 * 1024) {
      model.error = '请选择 15 MB 以内的图片文件。'; draw(); return;
    }
    if (model.question) { reset(); root.innerHTML = content(); mount(root.parentElement); }
    if (model.image && model.image.local) URL.revokeObjectURL(model.image.url);
    model.image = { url: URL.createObjectURL(file), name: file.name, local: true };
    find('[data-tutor-preview]').innerHTML = '';
    begin('已选择图片：' + file.name + '。请用固定示例题演示识别与辅导。');
  }
  function mount(view) {
    root = view.querySelector('[data-tutor]');
    if (!root) return;
    root.onclick = function (event) {
      var target = event.target.closest('[data-tutor-action]');
      if (!target || target.disabled) return;
      var action = target.dataset.tutorAction;
      if (action === 'new') { reset(); root.innerHTML = content(); mount(root.parentElement); find('#tutorInput').focus({ preventScroll: true }); }
      else if (action === 'example') { if (model.question) { reset(); root.innerHTML = content(); mount(root.parentElement); } begin(problem); }
      else if (action === 'photo') { if (model.question) { reset(); root.innerHTML = content(); mount(root.parentElement); } photo(); }
      else if (action === 'album' || action === 'camera') find('[data-tutor-file="' + action + '"]').click();
      else if (action === 'write') { find('#tutorInput').focus({ preventScroll: true }); scrollToElement(find('#tutorInput'), true); }
      else if (action === 'hint') hint(true);
      else if (action === 'solution') { model.messages.push({ role: 'student', text: '查看完整解答' }); model.step = 3; teacher(solution); }
      else if (action === 'reply') send(suggestions[Math.min(model.step, 3)]);
    };
    var input = find('#tutorInput');
    input.oninput = function () { model.draft = input.value; controls(); };
    input.onkeydown = function (event) { if (event.key === 'Enter' && !event.shiftKey && !event.isComposing && event.keyCode !== 229) { event.preventDefault(); send(input.value); } };
    find('form').onsubmit = function (event) { event.preventDefault(); send(input.value); };
    root.querySelectorAll('[data-tutor-file]').forEach(function (el) { el.onchange = function () { var file = el.files[0]; el.value = ''; upload(file); }; });
    var drop = find('[data-tutor-drop]');
    drop.ondragover = function (event) { event.preventDefault(); drop.classList.add('is-over'); };
    drop.ondragleave = function () { drop.classList.remove('is-over'); };
    drop.ondrop = function (event) { event.preventDefault(); drop.classList.remove('is-over'); upload(event.dataTransfer.files[0]); };
    draw();
  }
  function leave() { if (model.busy) reset(); root = null; }
  window.addEventListener('pagehide', reset);
  return { render: render, mount: mount, reset: reset, leave: leave };
}

const k3Tutor = createTutorDemo({ escape: esc, icon: function (name, size) { return ic(({ sparkles: 'spark', arrowRight: 'right', bookOpen: 'book' })[name] || name, size); }, skin: 'k3', studentKey: function () { return state.child; }, studentName: function () { return DB.children.find(k => k.id === state.child).name; } });
EXT_VIEWS.tutor = { r: function () { return k3Tutor.render(); }, bind: function (view) { k3Tutor.mount(view); } };
