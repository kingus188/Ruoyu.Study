/* ==========================================================================
   若愚智库 · 助教端 / ASSISTANT PORTAL
   Grounded in assistant_portal: on-behalf uploads, upload records, review,
   mistake library, account. No homework tab (it is a backend-less placeholder
   in the product) and no admin UI.
   ========================================================================== */
(function () {
  'use strict';

  var $ = RY.$, $$ = RY.$$, esc = RY.esc, icon = RY.icon, avatar = RY.avatar;
  var TODAY = RY.DEMO_TODAY;
  var SUBJ = RY.SUBJECTS;

  var ACCOUNT = {
    username: '137****5520', phone: '137****5520', authMethod: 'Password',
    subjects: [2, 4], subjectsName: '数学 / 物理'
  };
  var STUDENTS = [
    { id: 'stu-cy', name: '陈若愚', grade: '初二', gradeFull: '初中二年级', isDefault: true },
    { id: 'stu-zh', name: '张昊然', grade: '初二', gradeFull: '初中二年级', isDefault: false },
    { id: 'stu-lm', name: '刘梦琪', grade: '初二', gradeFull: '初中二年级', isDefault: false },
    { id: 'stu-zz', name: '赵子轩', grade: '初二', gradeFull: '初中二年级', isDefault: false }
  ];

  function img(subject, seed, kind) { return { subject: subject, seed: seed, kind: kind || 'paper' }; }
  function photoUrl(im) {
    if (!im) return '';
    if (im.url) return im.url;
    return ART.paper({ subject: im.subject == null ? 0 : im.subject, seed: im.seed, kind: im.kind || 'paper' });
  }
  function photoList(images) { return (images || []).map(photoUrl); }
  function stuName(id) { var s = STUDENTS.find(function (x) { return x.id === id; }); return s ? s.name : '未知学生'; }
  function subjectName(id) { return (SUBJ[id] || {}).name || ''; }
  function dtLabel(iso) {
    if (!iso) return '';
    var date = iso.slice(0, 10), time = iso.slice(11, 16);
    return RY.dateLabel(date) + (time ? ' ' + time : '');
  }
  function statusLabel(status) { return (RY.UPLOAD_STATUS[status] || {}).label || status; }
  function statusHint(status) { return (RY.UPLOAD_STATUS[status] || {}).hint || ''; }

  var A_DATA = {
    'stu-cy': {
      records: [
        { id: 'ar-2417', status: 'processing', createdAt: '2026-10-17T10:24:00', images: [img(0, 11), img(0, 12), img(0, 13)] },
        { id: 'ar-2416', status: 'under_review', createdAt: '2026-10-17T09:50:00', images: [img(0, 21), img(0, 22)] },
        { id: 'ar-2414', status: 'returned', createdAt: '2026-10-16T16:40:00', images: [img(0, 31), img(0, 32)], returnReason: '第 2 张图片题干缺失，请补拍完整题目后再次提交。' },
        { id: 'ar-2412', status: 'failed', createdAt: '2026-10-16T08:12:00', images: [img(0, 41)] }
      ],
      mistakes: [
        { id: 'am-101', subject: 2, grade: '初二', createdAt: '2026-10-17T09:24:00', rootCause: '配方时漏掉一次项系数一半的平方，导致顶点坐标计算错误。', images: [img(2, 2, 'mistake'), img(2, 5, 'mistake')] },
        { id: 'am-102', subject: 2, grade: '初二', createdAt: '2026-10-15T17:02:00', rootCause: '用「边边角」判定三角形全等；SSA 不能作为三角形全等的条件。', images: [img(2, 8, 'mistake')] },
        { id: 'am-105', subject: 4, grade: '初二', createdAt: '2026-10-13T20:04:00', rootCause: '漂浮时误判浮力大于重力，忽略二力平衡：F浮 = G。', images: [img(4, 3, 'mistake')] },
        { id: 'am-106', subject: 4, grade: '初二', createdAt: '2026-10-10T19:20:00', rootCause: '滑动变阻器阻值变化方向判断反了，导致电流变化趋势判断相反。', images: [img(4, 6, 'mistake')] }
      ]
    },
    'stu-zh': {
      records: [
        { id: 'ar-2409', status: 'processing', createdAt: '2026-10-17T08:40:00', images: [img(0, 51), img(0, 52)] }
      ],
      mistakes: [
        { id: 'am-201', subject: 2, grade: '初二', createdAt: '2026-10-16T17:42:00', rootCause: '误用「边边角」判定三角形全等，SSA 不能作为全等条件。', images: [img(2, 31, 'mistake')] },
        { id: 'am-202', subject: 4, grade: '初二', createdAt: '2026-10-15T16:05:00', rootCause: '漂浮状态下错误认为浮力大于重力，未识别二力平衡条件。', images: [img(4, 32, 'mistake')] }
      ]
    },
    'stu-lm': {
      records: [
        { id: 'ar-2402', status: 'returned', createdAt: '2026-10-16T14:30:00', images: [img(0, 61)], returnReason: '图片中只有答案，没有题干；请补拍完整题目。' }
      ],
      mistakes: [
        { id: 'am-301', subject: 2, grade: '初二', createdAt: '2026-10-14T14:30:00', rootCause: '不放回抽样按放回计算，条件概率分母错误。', images: [img(2, 51, 'mistake')] }
      ]
    },
    'stu-zz': {
      records: [],
      mistakes: [
        { id: 'am-401', subject: 4, grade: '初二', createdAt: '2026-10-13T14:30:00', rootCause: '滑动变阻器阻值变化方向判断反了，电流变化趋势跟着相反。', images: [img(4, 61, 'mistake')] }
      ]
    }
  };

  var QUEUE = [
    { id: 'aq1', studentId: 'stu-cy', subject: 2, grade: '初二', rootCause: '配方时漏掉一次项系数一半的平方，导致顶点坐标计算错误。', images: [img(2, 2, 'mistake'), img(2, 5, 'mistake')], createdAt: '2026-10-17T09:24:00', bbox: { left: '21%', top: '28%', width: '44%', height: '31%' } },
    { id: 'aq2', studentId: 'stu-zh', subject: 2, grade: '初二', rootCause: '用「边边角」判定三角形全等；SSA 不能作为三角形全等的条件。', images: [img(2, 8, 'mistake')], createdAt: '2026-10-17T08:40:00', bbox: { left: '26%', top: '34%', width: '39%', height: '30%' } },
    { id: 'aq3', studentId: 'stu-zh', subject: 4, grade: '初二', rootCause: '漂浮时误判浮力大于重力，忽略二力平衡：F浮 = G。', images: [img(4, 3, 'mistake')], createdAt: '2026-10-17T08:12:00', bbox: { left: '30%', top: '24%', width: '45%', height: '34%' } },
    { id: 'aq4', studentId: 'stu-lm', subject: 2, grade: '初二', rootCause: '不放回抽样按放回计算，条件概率分母错误。', images: [img(2, 12, 'mistake'), img(2, 13, 'mistake')], createdAt: '2026-10-16T21:10:00', bbox: { left: '20%', top: '30%', width: '48%', height: '36%' } },
    { id: 'aq5', studentId: 'stu-zz', subject: 4, grade: '初二', rootCause: '滑动变阻器阻值变化方向判断反了，电流变化趋势跟着相反。', images: [img(4, 6, 'mistake')], createdAt: '2026-10-16T19:44:00', bbox: { left: '24%', top: '27%', width: '41%', height: '29%' } },
    { id: 'aq6', studentId: 'stu-cy', subject: 4, grade: '初二', rootCause: '压强计算时受力面积单位未换算成平方米。', images: [img(4, 8, 'mistake')], createdAt: '2026-10-16T18:20:00', bbox: { left: '19%', top: '25%', width: '54%', height: '31%' } }
  ];

  var A = {
    tab: 'upload', studentId: (STUDENTS.find(function (s) { return s.isDefault; }) || STUDENTS[0]).id,
    reviewSubj: 0, mistakeSubj: 2, recordFilter: 'all', uploadDraft: [], scrolledQuiz: false
  };

  function currentStudent() { return STUDENTS.find(function (s) { return s.id === A.studentId; }) || STUDENTS[0]; }
  function currentData() { return A_DATA[A.studentId] || { records: [], mistakes: [] }; }
  function pageHead(overline, title, sub, side) {
    return '<header class="page-head"><div class="page-head-main"><div class="eyebrow"><span class="cn">' + overline.cn + '</span><span>' + overline.en + '</span></div>' +
      '<h1 class="page-title">' + title + '</h1>' + (sub ? '<p class="page-sub">' + sub + '</p>' : '') + '</div>' +
      (side ? '<div class="page-side">' + side + '</div>' : '') + '</header>';
  }
  function emptyBox(kind, title, desc, action) {
    return '<div class="empty">' + ART.empty(kind) + '<h3>' + esc(title) + '</h3>' + (desc ? '<p>' + esc(desc) + '</p>' : '') + (action || '') + '</div>';
  }

  /* ----------------------------------------------------------------------
     Upload
     ---------------------------------------------------------------------- */
  function recordActionsCount() {
    return currentData().records.filter(function (r) { return r.status === 'failed' || r.status === 'returned'; }).length;
  }
  function renderUpload() {
    var d = currentData();
    var recent = d.records.slice(0, 3);
    var chips = STUDENTS.map(function (s) {
      return '<button type="button" class="chip ' + (s.id === A.studentId ? 'on' : '') + '" data-act="assistant-student" data-id="' + s.id + '">' + esc(s.name) + '</button>';
    }).join('');
    return '<div class="page page--wide">' +
      pageHead({ cn: '代传错题', en: 'UPLOAD' }, '代传',
        '先选学生，再拍照上传。记录会计入该学生的错题流水线，不会混到其他学生。',
        '<span class="page-head-note">' + icon('users', 13) + '已关联 ' + STUDENTS.length + ' 名学生</span>') +
      '<section class="section" style="margin-top:0"><div class="section-head"><h2 class="section-title">代谁上传</h2><span class="section-count">当前 · ' + esc(currentStudent().name) + '</span></div>' +
        '<div class="chip-scroll"><div class="chips chips--nowrap">' + chips + '</div></div></section>' +
      '<section class="section" style="margin-top:16px"><div class="hero"><div class="hero-copy"><div class="hero-eyebrow">代学生上传 · ON BEHALF</div>' +
        '<h2>替学生，收好<br>每一道错题。</h2><p>拍照上传，自动去重与识别，确认后归入错题本。</p></div>' +
        '<span class="hero-seal">代</span>' +
        '<div class="hero-actions"><button type="button" class="btn btn--paper" data-act="assistant-upload">' + icon('camera', 16) + '为 ' + esc(currentStudent().name) + ' 上传</button>' +
          '<button type="button" class="btn btn--secondary btn--hero-ghost" data-act="go-records">' + icon('records', 16) + '查看记录</button></div>' +
        '<div class="hero-steps"><span class="hero-step"><b>1</b>选择学生</span><span class="hero-step-sep"></span><span class="hero-step"><b>2</b>指纹去重</span><span class="hero-step-sep"></span><span class="hero-step"><b>3</b>AI 识别</span><span class="hero-step-sep"></span><span class="hero-step"><b>4</b>老师审核</span></div>' +
        '<div class="hero-art">' + ART.paperStack(2) + '</div></div></section>' +
      '<section class="section"><div class="section-head"><h2 class="section-title">最近上传</h2><span class="section-count">' + d.records.length + ' 条</span><button type="button" class="section-link" data-act="go-records">全部记录 ' + icon('arrowRight', 13) + '</button></div>' +
        (recent.length ? '<div class="record-grid">' + recent.map(recordCard).join('') + '</div>' : emptyBox('paper', '还没有上传记录', '为当前学生拍下第一张错题，记录会显示在这里。', '')) +
      '</section>' +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>上传记录不带学科、年级或分类，这些信息由 AI 识别、老师在审核时确认。切换学生时会清空未提交的图片。</span></div></section>' +
    '</div>';
  }
  function recordCard(record) {
    var n = record.images.length;
    var actionable = record.status === 'failed' || record.status === 'returned';
    var action = record.status === 'returned' ? '<button type="button" class="btn btn--primary btn--sm" data-act="open-record" data-id="' + record.id + '">处理</button>' :
      record.status === 'failed' ? '<button type="button" class="btn btn--secondary btn--sm" data-act="assistant-retake" data-id="' + record.id + '">重新拍摄</button>' :
      record.status === 'processing' ? '<span class="record-activity"><span class="spinner"></span>识别中</span>' :
      '<span class="record-activity" style="color:var(--warn)">' + icon('clock', 12) + '待老师确认</span>';
    return '<div class="record-card record-card--' + record.status + '" role="button" tabindex="0" data-act="open-record" data-id="' + record.id + '">' +
      '<span class="thumb thumb--96"><img src="' + photoUrl(record.images[0]) + '" alt="" loading="lazy">' + (n > 1 ? '<span class="thumb-badge">' + n + ' 图</span>' : '') + '</span>' +
      '<span class="record-main"><span class="record-top">' + RY.statusTag(record.status, statusLabel(record.status)) + '<span class="record-time">' + esc(dtLabel(record.createdAt)) + '</span></span>' +
        '<span class="record-title">' + n + ' 张图片 <span class="mono" style="color:var(--ink-4);font-weight:400">' + esc(record.id.replace('ar-', '#')) + '</span></span>' +
        '<span class="record-desc">' + esc(record.status === 'returned' ? (record.returnReason || '老师已退回，请补拍') : statusHint(record.status)) + '</span>' +
        '<span class="record-foot"><span class="hint">' + esc(stuName(A.studentId)) + (actionable ? ' · 需要处理' : ' · 学科由 AI 识别') + '</span><span class="spacer"></span>' + action + '</span>' +
      '</span>' +
    '</div>';
  }
  function openAssistantUpload() {
    var studentId = A.studentId;
    var draft = A.uploadDraft.slice();
    var running = false;
    var success = false;
    var dialog = RY.openDialog({
      title: '代传错题',
      subtitle: '为 ' + stuName(studentId) + ' 上传。最多 9 张，同一张照片只需上传一次。',
      tall: false, body: '', footer: '',
      onClose: function () { if (!success) A.uploadDraft = draft.slice(); }
    });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    var seeds = [11, 12, 13];
    function draw() {
      if (running) {
        if (footEl) footEl.innerHTML = '';
        bodyEl.innerHTML = '<div class="upload-running"><div class="upload-running-head">' + icon('cloud', 22) + '<div><b>正在为 ' + esc(stuName(studentId)) + ' 上传 ' + draft.length + ' 张</b><p>先做指纹去重，再分片上传。</p></div></div>' +
          '<div class="upload-preview">' + draft.map(function (im, i) { return '<div class="up-tile"><img src="' + photoUrl(im) + '" alt=""><span class="up-progress"><i data-up-progress="' + i + '"></i></span><span class="up-check" data-up-check="' + i + '">' + icon('check', 18) + '</span></div>'; }).join('') + '</div>' +
          '<div class="upload-stages"><div class="up-stage" data-stage="0"><span>1</span><div><b>指纹校验</b><small>比对历史图片，避免重复上传</small></div></div><div class="up-stage" data-stage="1"><span>2</span><div><b>分片上传</b><small>弱网下也能稳定完成</small></div></div><div class="up-stage" data-stage="2"><span>3</span><div><b>建立记录</b><small>提交后进入 AI 识别队列</small></div></div></div>' +
          '<p class="hint" style="text-align:center;margin-top:14px">AI 识别的状态会在记录中更新。</p></div>';
        return;
      }
      if (success) {
        bodyEl.innerHTML = '<div class="upload-success"><div class="success-seal">' + icon('check', 26) + '</div><h3>已加入处理队列</h3><p>记录已归属 ' + esc(stuName(studentId)) + '。AI 会识别题目、学科与错因，老师确认后进入错题本。</p>' +
          '<div class="pipeline" style="margin-top:18px"><div class="pipe-step done"><span class="pipe-dot">✓</span><span class="pipe-label">已上传</span></div><div class="pipe-step current"><span class="pipe-dot">·</span><span class="pipe-label">AI 识别</span></div><div class="pipe-step"><span class="pipe-dot">3</span><span class="pipe-label">老师确认</span></div><div class="pipe-step"><span class="pipe-dot">4</span><span class="pipe-label">进入错题本</span></div></div>' +
          '<div class="note note--accent" style="margin-top:16px;text-align:left">' + icon('info', 14) + '<span>可以在「记录」里跟踪状态。被退回时原因会附在记录上。</span></div></div>';
        return;
      }
      var dupCount = draft.filter(function (x) { return x.dup; }).length;
      var chips = STUDENTS.map(function (s) {
        return '<button type="button" class="chip ' + (s.id === studentId ? 'on' : '') + '" data-up-student="' + s.id + '">' + esc(s.name) + '</button>';
      }).join('');
      bodyEl.innerHTML = '<div class="section" style="margin:0 0 12px"><div class="field-label" style="margin-bottom:7px">代谁上传</div><div class="chip-scroll"><div class="chips chips--nowrap">' + chips + '</div></div></div>' +
        '<div class="upload-zone"><div class="upload-zone-icon">' + icon('camera', 26) + '</div><b>拍下错题，或从相册选择</b><p>支持 JPG / PNG，单张不超过 15 MB；最多 9 张。</p>' +
        '<div class="btn-row" style="justify-content:center;margin-top:14px"><button type="button" class="btn btn--primary btn--sm" data-up-camera>' + icon('camera', 14) + '模拟拍照</button><button type="button" class="btn btn--secondary btn--sm" data-up-file>' + icon('image', 14) + '从相册选择</button></div>' +
        '<input type="file" accept="image/*" multiple hidden data-up-input></div>' +
        (draft.length ? '<div class="upload-preview">' + draft.map(function (im, i) { return '<div class="up-tile ' + (im.dup ? 'dup' : '') + '"><img src="' + photoUrl(im) + '" alt="">' + (im.dup ? '<span class="up-dup">' + icon('alert', 12) + '已存在</span>' : '') + '<button type="button" class="up-remove" data-up-remove="' + i + '">' + icon('close', 12) + '</button><span class="up-index">' + (i + 1) + '</span></div>'; }).join('') + '</div>' : '') +
        (dupCount ? '<div class="note note--warn" style="margin-top:10px">' + icon('alert', 14) + '<span>检测到 ' + dupCount + ' 张重复图片，请移除后再上传。</span></div>' : '') +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>切换学生后，当前未提交的图片会被清空，避免把 A 的图片传给 B。</span></div>';
      if (footEl) {
        footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-up-cancel>取消</button><button type="button" class="btn btn--primary" data-up-go ' + (!draft.length || dupCount ? 'disabled' : '') + '>' + icon('upload', 14) + '上传' + (draft.length ? '（' + draft.length + '）' : '') + '</button>';
        footEl.querySelector('[data-up-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        footEl.querySelector('[data-up-go]').addEventListener('click', upload);
      }
      bodyEl.querySelectorAll('[data-up-student]').forEach(function (b) {
        b.addEventListener('click', function () {
          if (b.dataset.upStudent === studentId) return;
          studentId = b.dataset.upStudent;
          A.studentId = studentId;
          draft = []; A.uploadDraft = [];
          var subtitle = dialog.querySelector('.dialog-head p');
          if (subtitle) subtitle.textContent = '为 ' + stuName(studentId) + ' 上传。最多 9 张，同一张照片只需上传一次。';
          RY.refreshChrome(); RY.refresh();
          toastInDialog('已切换到 ' + stuName(studentId) + '，未提交图片已清空');
          draw();
        });
      });
      var cam = bodyEl.querySelector('[data-up-camera]');
      if (cam) cam.addEventListener('click', addDemo);
      var fileBtn = bodyEl.querySelector('[data-up-file]');
      var input = bodyEl.querySelector('[data-up-input]');
      if (fileBtn && input) {
        fileBtn.addEventListener('click', function () { input.click(); });
        input.addEventListener('change', function () {
          var files = Array.prototype.slice.call(input.files || []).slice(0, 9 - draft.length);
          files.forEach(function (f) { draft.push({ url: URL.createObjectURL(f), subject: 0, kind: 'paper', dup: false }); });
          A.uploadDraft = draft.slice(); draw();
          if (files.length) toastInDialog('已添加 ' + files.length + ' 张照片');
        });
      }
      bodyEl.querySelectorAll('[data-up-remove]').forEach(function (b) {
        b.addEventListener('click', function () { draft.splice(+b.dataset.upRemove, 1); A.uploadDraft = draft.slice(); draw(); });
      });
    }
    function addDemo() {
      if (draft.length >= 9) { toastInDialog('单次最多上传 9 张图片'); return; }
      var idx = draft.length;
      var seed = idx >= 3 ? seeds[0] : seeds[idx];
      var dup = draft.some(function (x) { return x.seed === seed && x.subject === 0; });
      draft.push({ subject: 0, seed: seed, kind: 'paper', dup: dup });
      if (dup) toastInDialog('这张照片已经添加过了');
      A.uploadDraft = draft.slice(); draw();
    }
    function toastInDialog(msg) { RY.toast(msg, 'info'); }
    function upload() {
      if (running) return;
      if (!draft.length || draft.some(function (x) { return x.dup; })) return;
      running = true; A.uploadDraft = draft.slice(); draw();
      var bars = $$('[data-up-progress]', bodyEl);
      var checks = $$('[data-up-check]', bodyEl);
      var stages = $$('.up-stage', bodyEl);
      var start = Date.now();
      if (stages[0]) stages[0].classList.add('run');
      var timer = setInterval(function () {
        if (!bodyEl.isConnected) { clearInterval(timer); return; }
        var t = Math.min(1, (Date.now() - start) / 2100);
        bars.forEach(function (bar, i) {
          var local = Math.min(1, Math.max(0, (t - i * 0.12) / 0.55));
          bar.style.width = Math.round(local * 100) + '%';
          if (local >= 1 && checks[i]) checks[i].classList.add('on');
        });
        if (t > 0.3 && stages[0]) { stages[0].classList.remove('run'); stages[0].classList.add('done'); stages[1].classList.add('run'); }
        if (t > 0.72 && stages[1]) { stages[1].classList.remove('run'); stages[1].classList.add('done'); stages[2].classList.add('run'); }
        if (t >= 1) {
          clearInterval(timer);
          if (stages[2]) { stages[2].classList.remove('run'); stages[2].classList.add('done'); }
          running = false; success = true;
          var record = { id: 'ar-' + (2418 + Math.floor(Math.random() * 50)), status: 'processing', createdAt: '2026-10-17T20:02:00', images: draft.map(function (x) { return x.url ? { url: x.url, subject: 0, kind: 'paper' } : { subject: 0, seed: x.seed, kind: 'paper' }; }) };
          A_DATA[studentId].records.unshift(record);
          A.uploadDraft = [];
          if (footEl) {
            footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-up-more>继续上传</button><button type="button" class="btn btn--primary" data-up-done>查看记录</button>';
            footEl.querySelector('[data-up-done]').addEventListener('click', function () { RY.closeDialog(); RY.go('records'); });
            footEl.querySelector('[data-up-more]').addEventListener('click', function () { success = false; draft = []; draw(); });
          }
          draw(); RY.refreshChrome(); RY.toast('已为 ' + stuName(studentId) + ' 上传，AI 识别已排队', 'ok');
        }
      }, 120);
    }
    draw();
  }

  /* ----------------------------------------------------------------------
     Records
     ---------------------------------------------------------------------- */
  function renderRecords() {
    var d = currentData();
    var actionCount = recordActionsCount();
    var filter = A.recordFilter;
    var shown = d.records.filter(function (r) {
      if (filter === 'active') return r.status === 'processing' || r.status === 'under_review';
      if (filter === 'attention') return r.status === 'failed' || r.status === 'returned';
      return true;
    });
    var filters = [
      { key: 'all', label: '全部', count: d.records.length },
      { key: 'active', label: '进行中', count: d.records.filter(function (r) { return r.status === 'processing' || r.status === 'under_review'; }).length },
      { key: 'attention', label: '需要处理', count: actionCount }
    ];
    return '<div class="page page--wide">' +
      pageHead({ cn: '上传记录', en: 'RECORDS' }, '记录',
        '当前学生的上传记录。退回可以补拍或再次提交；处理中的记录只需等待。',
        '<span class="page-head-note">' + icon('users', 13) + esc(currentStudent().name) + '</span>') +
      '<div class="attention" style="' + (actionCount ? '' : 'display:none') + '"><span class="attention-icon">' + icon('flag', 15) + '</span><div><b>' + actionCount + ' 条记录需要处理</b><p>退回的补拍后可再次提交；识别失败的可以删除后重新拍摄。</p></div><button type="button" class="btn btn--secondary btn--sm" data-act="record-filter" data-filter="attention">查看</button></div>' +
      '<div class="filter-bar" style="margin-top:14px"><div class="chips">' + filters.map(function (f) {
        return '<button type="button" class="chip ' + (filter === f.key ? 'on' : '') + '" data-act="record-filter" data-filter="' + f.key + '">' + f.label + ' <span class="n">' + f.count + '</span></button>';
      }).join('') + '</div></div>' +
      (shown.length ? '<div class="record-grid">' + shown.map(recordCard).join('') + '</div>' : emptyBox('ok', filter === 'attention' ? '没有需要处理的记录' : '还没有上传记录', '代学生拍下第一张错题，记录会出现在这里。', '<button type="button" class="btn btn--primary btn--sm" data-act="assistant-upload">' + icon('camera', 14) + '开始代传</button>')) +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>记录只是图片容器；学科、年级与错因由 AI 识别，老师在审核时确认。确认后会从记录中消失并进入学生错题本。</span></div></section>' +
    '</div>';
  }
  function openRecord(id) {
    var record = currentData().records.find(function (r) { return r.id === id; });
    if (!record) return;
    var urls = photoList(record.images);
    var index = 0;
    function bodyHTML() {
      return '<div class="detail-figure"><img id="aRecordImage" src="' + urls[0] + '" alt="上传记录图片"><button type="button" class="detail-zoom" data-rec-zoom>' + icon('zoomIn', 15) + '查看原图</button>' +
          (urls.length > 1 ? '<div class="detail-figure-nav"><button type="button" data-rec-prev>' + icon('chevronLeft', 16) + '</button><span>' + (index + 1) + ' / ' + urls.length + '</span><button type="button" data-rec-next>' + icon('chevronRight', 16) + '</button></div>' : '') + '</div>' +
        (urls.length > 1 ? '<div class="thumbs detail-thumbs">' + urls.map(function (u, i) { return '<button type="button" class="thumb-mini ' + (i === 0 ? 'on' : '') + '" data-rec-thumb="' + i + '"><img src="' + u + '" alt="第 ' + (i + 1) + ' 张"></button>'; }).join('') + '</div>' : '') +
        (record.status === 'returned' ? '<div class="detail-image-actions"><button type="button" class="text-link" data-rec-add>' + icon('plus', 13) + '追加图片</button><button type="button" class="text-link" style="color:var(--bad)" data-rec-del-img>删除当前图片</button><span class="hint">累计最多 9 张</span></div>' : '') +
        '<div class="detail-status-card"><div class="row row--between"><div>' + RY.statusTag(record.status, statusLabel(record.status)) + '<div class="card-sub" style="margin-top:6px">' + esc(statusHint(record.status)) + '</div>' + (record.status === 'processing' ? '<button type="button" class="text-link" style="margin-top:6px;padding-left:0" data-rec-refresh>' + icon('refresh', 12) + '刷新状态</button>' : '') + '</div><span class="mono small" style="color:var(--ink-4);text-align:right">' + esc(record.id.replace('ar-', '#')) + '<br>' + esc(dtLabel(record.createdAt)) + '</span></div></div>' +
        (record.status === 'returned' ? '<div class="note note--warn" style="margin-top:12px">' + icon('alert', 14) + '<span><b>退回原因：</b>' + esc(record.returnReason || '老师已退回，请重新上传。') + '</span></div>' : '') +
        '<div class="section" style="margin-top:18px"><div class="section-head"><h3 class="section-title">处理进度</h3></div><div class="pipeline">' + pipeline(record.status) + '</div>' +
          '<div class="timeline" style="margin-top:18px">' + timeline(record) + '</div></div>' +
        '<div class="section"><div class="section-head"><h3 class="section-title">记录信息</h3></div><dl class="plan-facts" style="grid-template-columns:repeat(2,minmax(0,1fr));margin-top:0"><div class="fact"><dt>学生</dt><dd>' + esc(stuName(A.studentId)) + '</dd></div><div class="fact"><dt>图片</dt><dd class="mono">' + record.images.length + ' 张</dd></div><div class="fact"><dt>上传时间</dt><dd class="mono">' + esc(dtLabel(record.createdAt)) + '</dd></div><div class="fact"><dt>学科 / 年级</dt><dd>由 AI 识别，老师确认</dd></div></dl></div>' +
        '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>助教只能维护图片与记录状态，不能直接确认错题。审核请到「审核」。</span></div>';
    }
    function pipeline(status) {
      var order = { processing: 1, under_review: 2, returned: 2, failed: 1 }[status];
      return ['已上传', 'AI 识别', '老师确认', '进入错题本'].map(function (label, i) {
        return '<div class="pipe-step ' + (i < order ? 'done ' : i === order ? 'current ' : '') + '"><span class="pipe-dot">' + (i < order ? '✓' : i + 1) + '</span><span class="pipe-label">' + label + '</span></div>';
      }).join('');
    }
    function timeline(rec) {
      var items = [{ t: '上传完成', time: dtLabel(rec.createdAt), done: true }];
      if (rec.status === 'failed') items.push({ t: '识别失败', time: '图片质量或服务异常', bad: true, d: '可删除记录后重新拍摄。' });
      else if (rec.status === 'returned') { items.push({ t: 'AI 识别完成', time: '已完成识别' }); items.push({ t: '老师退回', time: '等待补拍', bad: true, d: rec.returnReason }); }
      else if (rec.status === 'processing') items.push({ t: 'AI 识别中', time: '正在识别学科与错因' });
      else if (rec.status === 'under_review') { items.push({ t: 'AI 识别完成', time: '等待老师确认' }); items.push({ t: '老师审核中', time: '确认后进入错题本' }); }
      return items.map(function (x) {
        return '<div class="tl-item ' + (x.done ? 'done ' : '') + (x.bad ? 'bad ' : '') + '"><span class="tl-dot"></span><div class="tl-body"><div class="tl-title">' + esc(x.t) + '</div><div class="tl-time">' + esc(x.time || '') + '</div>' + (x.d ? '<div class="tl-desc">' + esc(x.d) + '</div>' : '') + '</div></div>';
      }).join('');
    }
    function footerHTML() {
      if (record.status === 'returned') return '<button type="button" class="btn btn--danger btn--fix" data-rec-delete>删除</button><button type="button" class="btn btn--secondary" data-rec-append>追加图片</button><button type="button" class="btn btn--primary" data-rec-resubmit>再次提交</button>';
      if (record.status === 'failed') return '<button type="button" class="btn btn--danger btn--fix" data-rec-delete>删除记录</button><button type="button" class="btn btn--primary" data-rec-retake>重新拍摄</button>';
      return '';
    }
    var drawer = RY.openDrawer({
      title: '上传记录', overline: 'RECORD ' + record.id.replace('ar-', '#'),
      body: bodyHTML(), footer: footerHTML(),
      onMount: function (bodyEl) {
        var main = bodyEl.querySelector('#aRecordImage');
        function setIndex(i) {
          index = (i + urls.length) % urls.length;
          main.src = urls[index];
          bodyEl.querySelectorAll('[data-rec-thumb]').forEach(function (b, k) { b.classList.toggle('on', k === index); });
          var counter = bodyEl.querySelector('.detail-figure-nav span'); if (counter) counter.textContent = (index + 1) + ' / ' + urls.length;
        }
        bodyEl.querySelectorAll('[data-rec-thumb]').forEach(function (b) { b.addEventListener('click', function () { setIndex(+b.dataset.recThumb); }); });
        var prev = bodyEl.querySelector('[data-rec-prev]'); var next = bodyEl.querySelector('[data-rec-next]');
        if (prev) prev.addEventListener('click', function () { setIndex(index - 1); });
        if (next) next.addEventListener('click', function () { setIndex(index + 1); });
        main.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '上传记录原图' }); });
        var zoom = bodyEl.querySelector('[data-rec-zoom]'); if (zoom) zoom.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '上传记录原图' }); });
        var add = bodyEl.querySelector('[data-rec-add]'); if (add) add.addEventListener('click', appendImage);
        var delImg = bodyEl.querySelector('[data-rec-del-img]');
        if (delImg) delImg.addEventListener('click', function () {
          var last = record.images.length === 1;
          RY.confirmDialog({ title: last ? '删除最后一张图片' : '删除当前图片', message: last ? '这是最后一张图片，删除后记录会被移除。' : '删除后还可以继续追加图片；确认删除当前选中的图片吗？', confirmText: '确认删除', danger: true,
            onConfirm: function () {
              record.images.splice(index, 1);
              if (!record.images.length) {
                var arr = A_DATA[A.studentId].records;
                var idx = arr.findIndex(function (r) { return r.id === record.id; });
                if (idx >= 0) arr.splice(idx, 1);
                RY.closeDrawer(); RY.refresh(); RY.refreshChrome(); RY.toast('图片已删除，记录已移除', 'ok');
                return;
              }
              RY.closeDrawer(); RY.refresh(); RY.toast('已删除 1 张图片', 'ok');
              setTimeout(function () { openRecord(record.id); }, 300);
            } });
        });
        var refresh = bodyEl.querySelector('[data-rec-refresh]');
        if (refresh) refresh.addEventListener('click', function () {
          if (record.status === 'processing') { record.status = 'under_review'; RY.closeDrawer(); RY.refresh(); RY.refreshChrome(); RY.toast('AI 识别完成，等待老师确认', 'info'); }
          else RY.toast('状态已是最新', 'info');
        });
        var del = drawer.querySelector('.drawer-foot [data-rec-delete]');
        if (del) del.addEventListener('click', deleteRecord);
        var resubmit = drawer.querySelector('.drawer-foot [data-rec-resubmit]');
        if (resubmit) resubmit.addEventListener('click', function () {
          record.status = 'processing'; record.createdAt = '2026-10-17T20:05:00'; delete record.returnReason;
          RY.closeDrawer(); RY.refresh(); RY.refreshChrome(); RY.toast('已再次提交，等待 AI 识别', 'ok');
        });
        var append = drawer.querySelector('.drawer-foot [data-rec-append]');
        if (append) append.addEventListener('click', appendImage);
        var retake = drawer.querySelector('.drawer-foot [data-rec-retake]');
        if (retake) retake.addEventListener('click', function () {
          RY.confirmDialog({ title: '重新拍摄', message: '原失败记录会被删除，然后打开代传上传。', confirmText: '删除并重拍', danger: true,
            onConfirm: function () {
              var arr = A_DATA[A.studentId].records;
              var idx = arr.findIndex(function (r) { return r.id === record.id; });
              if (idx >= 0) arr.splice(idx, 1);
              RY.closeDrawer(); RY.refresh(); RY.refreshChrome(); A.uploadDraft = [];
              setTimeout(openAssistantUpload, 250);
            } });
        });
      }
    });
    function appendImage() {
      if (record.images.length >= 9) { RY.toast('该记录累计最多 9 张图片', 'bad'); return; }
      record.images.push({ subject: 0, seed: 70 + record.images.length, kind: 'paper' });
      RY.closeDrawer(); RY.refresh(); RY.toast('已追加 1 张图片', 'ok');
      setTimeout(function () { openRecord(record.id); }, 300);
    }
    function deleteRecord() {
      RY.confirmDialog({ title: '删除上传记录', message: '删除后不可恢复，图片会一并移除。', confirmText: '确认删除', danger: true,
        onConfirm: function () {
          var arr = A_DATA[A.studentId].records;
          var idx = arr.findIndex(function (r) { return r.id === record.id; });
          if (idx >= 0) arr.splice(idx, 1);
          RY.closeDrawer(); RY.refresh(); RY.refreshChrome(); RY.toast('上传记录已删除', 'ok');
        } });
    }
  }

  /* ----------------------------------------------------------------------
     Review
     ---------------------------------------------------------------------- */
  function queueVisible() { return QUEUE.filter(function (q) { return A.reviewSubj === 0 || q.subject === A.reviewSubj; }); }
  function reviewCount() { return QUEUE.length; }
  function renderReview() {
    var visible = queueVisible();
    var counts = function (id) { return QUEUE.filter(function (q) { return q.subject === id; }).length; };
    var chips = '<button type="button" class="chip ' + (A.reviewSubj === 0 ? 'on' : '') + '" data-act="assistant-review-subject" data-subject="0">全部 <span class="n">' + QUEUE.length + '</span></button>' +
      ACCOUNT.subjects.map(function (id) { return '<button type="button" class="chip ' + (A.reviewSubj === id ? 'on' : '') + '" data-act="assistant-review-subject" data-subject="' + id + '">' + subjectName(id) + ' <span class="n">' + counts(id) + '</span></button>'; }).join('');
    return '<div class="page">' +
      pageHead({ cn: '错题审核', en: 'REVIEW' }, '待审核',
        '逐条核对 AI 的学科、年级与错因。确认后进入学生错题本，退回会通知学生补拍。',
        '<span class="page-head-note">' + icon('users', 13) + '队列包含全部学生' + '</span>') +
      '<div class="queue-summary"><div style="flex:none"><div class="big display-num">' + QUEUE.length + '</div><div class="queue-label" style="font-size:10.5px;color:rgba(243,239,230,.5);white-space:nowrap">道待审核</div></div><div class="queue-text"><b>助教初审，逐条确认</b><p>核对科目、年级与错因后入库；退回会通知学生补拍。</p></div></div>' +
      '<div class="filter-bar"><div class="chips">' + chips + '</div></div>' +
      (visible.length ? '<div class="assistant-review-grid">' + visible.map(reviewCard).join('') + '</div>' : emptyBox('ok', '队列已清空', '全部待审核错题都处理完了。', '')) +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>待审核队列按助教授权科目筛选，覆盖全部关联学生，不受顶栏当前学生影响。</span></div></section>' +
    '</div>';
  }
  function reviewCard(q) {
    return '<button type="button" class="queue-card" data-act="open-assistant-review" data-id="' + q.id + '"><span class="queue-row">' +
      '<span class="queue-thumb"><img src="' + photoUrl(q.images[0]) + '" alt="待审核原图"><span class="queue-imgcount">' + q.images.length + '</span></span>' +
      '<span class="queue-content"><span class="queue-card-top"><span class="queue-student">' + avatar(stuName(q.studentId), { className: 'avatar--sm' }) + esc(stuName(q.studentId)) + '</span>' + RY.subjectTag(q.subject) + '<span class="pill pill--quiet">' + esc(q.grade) + '</span><span class="time">' + esc(dtLabel(q.createdAt)) + '</span></span>' +
        '<span class="queue-cause"><span class="ai">AI</span>' + esc(q.rootCause) + '</span><span class="queue-foot"><span>逐条审核</span><span class="spacer"></span><span class="open">审核 ' + icon('chevronRight', 12) + '</span></span></span></span></button>';
  }
  function reviewForm(q, index) {
    var im = q.images[index] || q.images[0];
    return '<div class="review-image"><img src="' + photoUrl(im) + '" alt="待审核原图">' + (q.bbox ? '<div class="bbox" style="left:' + q.bbox.left + ';top:' + q.bbox.top + ';width:' + q.bbox.width + ';height:' + q.bbox.height + '"><span>AI 框选</span></div>' : '') + '<button type="button" class="detail-zoom" data-review-zoom>' + icon('zoomIn', 15) + '查看原图</button></div>' +
      (q.images.length > 1 ? '<div class="thumbs">' + q.images.map(function (im2, i) { return '<button type="button" class="thumb-mini ' + (i === index ? 'on' : '') + '" data-review-thumb="' + i + '"><img src="' + photoUrl(im2) + '" alt="第 ' + (i + 1) + ' 张"></button>'; }).join('') + '</div>' : '') +
      '<div class="review-form"><div class="review-form-head"><span class="who">' + avatar(stuName(q.studentId), { className: 'avatar--sm' }) + esc(stuName(q.studentId)) + '</span>' + RY.subjectTag(q.subject) + '<span class="pill pill--quiet">' + esc(q.grade) + '</span><span class="time">' + esc(dtLabel(q.createdAt)) + '</span></div>' +
        '<div class="field-grid"><label class="field"><span class="field-label">科目</span><select class="select" data-rs-subject>' + ACCOUNT.subjects.map(function (id) { return '<option value="' + id + '" ' + (id === q.subject ? 'selected' : '') + '>' + subjectName(id) + '</option>'; }).join('') + '</select></label>' +
        '<label class="field"><span class="field-label">年级</span><select class="select" data-rs-grade>' + RY.GRADES.map(function (g) { return '<option ' + (g === q.grade ? 'selected' : '') + '>' + g + '</option>'; }).join('') + '</select></label></div>' +
        '<div class="root-cause"><div class="field-label" style="margin-bottom:6px">错误根因（AI 分析，可编辑）</div><textarea class="textarea" data-rs-cause rows="4">' + esc(q.rootCause) + '</textarea>' +
        '<div class="root-cause-actions"><button type="button" class="btn btn--secondary btn--sm" data-act="assistant-review-reanalyze" data-id="' + q.id + '">' + icon('scan', 13) + 'AI 重新分析</button><span class="hint">只更新根因，不改变审核状态</span></div></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>确认前请核对科目、年级与根因。退回需要填写原因。</span></div></div>';
  }
  function openReview(qid) {
    var q = QUEUE.find(function (x) { return x.id === qid; });
    if (!q) return;
    var index = 0;
    var drawer = RY.openDrawer({
      title: '审核详情', overline: stuName(q.studentId) + ' · ' + subjectName(q.subject),
      body: '<div id="aReviewBody">' + reviewForm(q, 0) + '</div>',
      footer: '<button type="button" class="btn btn--secondary" data-close>关闭</button><button type="button" class="btn btn--danger" data-act="assistant-review-return" data-id="' + q.id + '">退回</button><button type="button" class="btn btn--primary" data-act="assistant-review-confirm" data-id="' + q.id + '">确认入库</button>',
      onMount: function (bodyEl) {
        var img = bodyEl.querySelector('.review-image img');
        var urls = photoList(q.images);
        bodyEl.querySelectorAll('[data-review-thumb]').forEach(function (b) {
          b.addEventListener('click', function () {
            index = +b.dataset.reviewThumb; img.src = urls[index];
            bodyEl.querySelectorAll('[data-review-thumb]').forEach(function (x, i) { x.classList.toggle('on', i === index); });
            var bbox = bodyEl.querySelector('.bbox'); if (bbox) bbox.style.display = index === 0 ? '' : 'none';
          });
        });
        img.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '错题原图' }); });
        var zoom = bodyEl.querySelector('[data-review-zoom]'); if (zoom) zoom.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '错题原图' }); });
      }
    });
  }
  function activeReviewForm() { return document.querySelector('.drawer .review-form'); }
  function confirmReview(qid) {
    var q = QUEUE.find(function (x) { return x.id === qid; });
    if (!q) return;
    var form = activeReviewForm();
    var subject = form ? +$('[data-rs-subject]', form).value : q.subject;
    var grade = form ? $('[data-rs-grade]', form).value : q.grade;
    var cause = form ? $('[data-rs-cause]', form).value.trim() : q.rootCause;
    var d = A_DATA[q.studentId];
    if (d) d.mistakes.unshift({ id: 'am-' + q.id, subject: subject, grade: grade, createdAt: '2026-10-17T20:10:00', rootCause: cause || q.rootCause, images: q.images.slice() });
    QUEUE.splice(QUEUE.indexOf(q), 1);
    RY.closeDrawer(); RY.refresh(); RY.refreshChrome();
    RY.toast('已确认入库 · ' + stuName(q.studentId), 'ok');
  }
  function returnReview(qid) {
    var q = QUEUE.find(function (x) { return x.id === qid; });
    if (!q) return;
    var hints = ['图片模糊，无法识别', '拍摄内容不是错题', '题干不完整，请补拍', '学科或年级识别错误'];
    RY.openDialog({
      title: '退回错题', subtitle: '填写退回原因。学生会在对应记录中看到这句话（必填）。',
      body: '<div class="field"><div class="field-label">退回原因<span class="required">*</span></div><textarea class="textarea" data-rj-reason rows="3" maxlength="500" placeholder="请输入退回原因"></textarea></div><div class="chips" style="margin-top:9px">' + hints.map(function (h) { return '<button type="button" class="chip" data-rj-hint="' + esc(h) + '">' + esc(h) + '</button>'; }).join('') + '</div>',
      footer: '<button type="button" class="btn btn--secondary" data-rj-cancel>取消</button><button type="button" class="btn btn--danger" data-rj-go disabled>确认退回</button>',
      onMount: function (bodyEl, layer) {
        var ta = bodyEl.querySelector('[data-rj-reason]'); var go = layer.querySelector('[data-rj-go]');
        function sync() { go.disabled = !ta.value.trim(); }
        ta.addEventListener('input', sync);
        bodyEl.querySelectorAll('[data-rj-hint]').forEach(function (b) { b.addEventListener('click', function () { ta.value = b.dataset.rjHint; sync(); }); });
        layer.querySelector('[data-rj-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        go.addEventListener('click', function () {
          var reason = ta.value.trim();
          var idx = QUEUE.indexOf(q); if (idx >= 0) QUEUE.splice(idx, 1);
          var target = A_DATA[q.studentId];
          if (target) {
            target.records.unshift({ id: 'ar-ret-' + Math.floor(Math.random() * 900 + 100), status: 'returned', createdAt: '2026-10-17T20:12:00', images: q.images.slice(), returnReason: reason });
          }
          RY.closeDialog(); RY.closeDrawer(); RY.refresh(); RY.refreshChrome();
          RY.toast('已退回 ' + stuName(q.studentId) + '：' + reason.slice(0, 16), 'ok');
        });
      }
    });
  }
  function reanalyzeReview(qid) {
    var q = QUEUE.find(function (x) { return x.id === qid; });
    if (!q) return;
    RY.openDialog({
      title: 'AI 重新分析根因', subtitle: '可补充描述，帮助 AI 更准确地分析。只更新根因，不改变审核状态。',
      body: '<div class="field"><div class="field-label">补充描述<span class="opt">（可选）</span></div><textarea class="textarea" data-ar-note rows="4" maxlength="500" placeholder="例如：学生看错了单位，或没有读完整题干。"></textarea></div>',
      footer: '<button type="button" class="btn btn--secondary" data-ar-cancel>取消</button><button type="button" class="btn btn--primary" data-ar-go>开始分析</button>',
      onMount: function (bodyEl, layer) {
        layer.querySelector('[data-ar-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        layer.querySelector('[data-ar-go]').addEventListener('click', function () {
          var note = bodyEl.querySelector('[data-ar-note]').value.trim();
          var go = layer.querySelector('[data-ar-go]'); go.disabled = true; go.innerHTML = '<span class="spinner spinner--light"></span> 分析中…';
          setTimeout(function () {
            q.rootCause = q.rootCause.replace(/。$/, '') + (note ? '；补充：' + note : '；建议回到对应例题重新梳理。');
            RY.closeDialog(); RY.closeDrawer(); RY.refresh();
            RY.toast('AI 重新分析完成', 'ok');
          }, 1200);
        });
      }
    });
  }

  /* ----------------------------------------------------------------------
     Mistake library
     ---------------------------------------------------------------------- */
  function renderMistakes() {
    var subs = ACCOUNT.subjects;
    if (subs.indexOf(A.mistakeSubj) < 0) A.mistakeSubj = subs[0];
    var list = currentData().mistakes.filter(function (m) { return m.subject === A.mistakeSubj; });
    return '<div class="page page--wide">' + pageHead({ cn: '错题归档', en: 'MISTAKES' }, '错题',
        '当前学生已确认的错题。助教可查看原图与重新分析根因，不直接编辑或删除错题。',
        '<span class="page-head-note">' + icon('users', 13) + esc(currentStudent().name) + ' · ' + esc(currentStudent().grade) + '</span>') +
      '<div class="filter-bar"><div class="chips">' + subs.map(function (id) {
        return '<button type="button" class="chip ' + (A.mistakeSubj === id ? 'on' : '') + '" data-act="assistant-mistake-subject" data-subject="' + id + '">' + subjectName(id) + ' <span class="n">' + currentData().mistakes.filter(function (m) { return m.subject === id; }).length + '</span></button>';
      }).join('') + '</div></div>' +
      '<div class="section-head" style="margin-top:2px"><h2 class="section-title">' + subjectName(A.mistakeSubj) + '</h2><span class="section-count">共 ' + list.length + ' 道 · ' + esc(currentStudent().name) + '</span></div>' +
      (list.length ? '<div class="mistake-list">' + list.map(mistakeCard).join('') + '</div>' : emptyBox('search', '这个学科还没有已确认错题', '待审核队列中的错题确认后会出现在这里。', '')) +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>错题本只读；助教可在详情中使用「AI 重新分析」更新根因，不会改变错题状态。</span></div></section></div>';
  }
  function mistakeCard(m) {
    return '<button type="button" class="mistake-card" data-act="open-assistant-mistake" data-id="' + m.id + '"><span class="mistake-cover"><img src="' + photoUrl(m.images[0]) + '" alt=""><span class="cover-tags">' + RY.subjectTag(m.subject) + '<span class="grade-tag">' + esc(m.grade) + '</span></span><span class="cover-meta"><span class="stamp-note">' + icon('checkCircle', 12) + '已确认</span><span class="date">' + esc(RY.dateLabel(m.createdAt.slice(0, 10))) + '</span></span></span>' +
      '<span class="mistake-body"><span class="mistake-cause">' + esc(m.rootCause) + '</span><span class="mistake-foot"><span class="ai-chip">' + icon('scan', 12) + 'AI 错因分析</span><span class="images">' + icon('image', 11) + m.images.length + '</span></span></span></button>';
  }
  function openMistake(id) {
    var m = currentData().mistakes.find(function (x) { return x.id === id; });
    if (!m) return;
    var urls = photoList(m.images); var index = 0;
    var drawer = RY.openDrawer({
      title: '错题详情', overline: currentStudent().name + ' · ' + subjectName(m.subject),
      body: '<div class="detail-figure"><img id="aMkImg" src="' + urls[0] + '" alt="错题原图"><button type="button" class="detail-zoom" data-am-zoom>' + icon('zoomIn', 15) + '查看原图</button></div>' +
        (urls.length > 1 ? '<div class="thumbs detail-thumbs">' + urls.map(function (u, i) { return '<button type="button" class="thumb-mini ' + (i === 0 ? 'on' : '') + '" data-am-thumb="' + i + '"><img src="' + u + '" alt="第 ' + (i + 1) + ' 张"></button>'; }).join('') + '</div>' : '') +
        '<div class="row" style="flex-wrap:wrap;margin-top:14px">' + RY.statusTag('completed', '已确认') + RY.subjectTag(m.subject) + '<span class="pill">' + esc(m.grade) + '</span><span class="mono small" style="margin-left:auto;color:var(--ink-4)">' + esc(RY.dateLabel(m.createdAt.slice(0, 10))) + '</span></div>' +
        '<div class="card card--quiet" style="margin-top:12px"><div class="field-label">错因分析 · AI 生成</div><p class="mistake-cause" style="margin-top:7px;font-size:14px;line-height:1.8;-webkit-line-clamp:unset">' + esc(m.rootCause) + '</p></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>错题已由老师确认。助教可以重新分析根因，但不能删除或改变错题状态。</span></div>',
      footer: '<button type="button" class="btn btn--secondary" data-close>关闭</button><button type="button" class="btn btn--primary" data-am-re>' + icon('scan', 14) + 'AI 重新分析</button>',
      onMount: function (bodyEl) {
        var main = bodyEl.querySelector('#aMkImg');
        bodyEl.querySelectorAll('[data-am-thumb]').forEach(function (b) { b.addEventListener('click', function () { index = +b.dataset.amThumb; main.src = urls[index]; bodyEl.querySelectorAll('[data-am-thumb]').forEach(function (x, i) { x.classList.toggle('on', i === index); }); }); });
        main.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '错题原图' }); });
        var z = bodyEl.querySelector('[data-am-zoom]'); if (z) z.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '错题原图' }); });
        var re = drawer.querySelector('.drawer-foot [data-am-re]');
        if (re) re.addEventListener('click', function () {
          RY.openDialog({ title: 'AI 重新分析根因', subtitle: '只更新根因，不改变错题状态。',
            body: '<div class="field"><div class="field-label">补充描述<span class="opt">（可选）</span></div><textarea class="textarea" data-amr-note rows="3" maxlength="500" placeholder="例如：学生把单位看错了。"></textarea></div>',
            footer: '<button type="button" class="btn btn--secondary" data-amr-cancel>取消</button><button type="button" class="btn btn--primary" data-amr-go>开始分析</button>',
            onMount: function (b, layer) {
              layer.querySelector('[data-amr-cancel]').addEventListener('click', function () { RY.closeDialog(); });
              layer.querySelector('[data-amr-go]').addEventListener('click', function () {
                var note = b.querySelector('[data-amr-note]').value.trim(); var go = layer.querySelector('[data-amr-go]'); go.disabled = true; go.innerHTML = '<span class="spinner spinner--light"></span> 分析中…';
                setTimeout(function () { m.rootCause = m.rootCause.replace(/。$/, '') + (note ? '；补充：' + note : '；建议回到例题梳理。'); RY.closeDialog(); RY.closeDrawer(); RY.refresh(); RY.toast('AI 重新分析完成', 'ok'); }, 1200);
              });
            } });
        });
      }
    });
  }

  /* ----------------------------------------------------------------------
     Profile
     ---------------------------------------------------------------------- */
  function changePasswordDialog() {
    RY.openDialog({ title: '修改密码', subtitle: '仅账号密码登录的账号可自助修改。',
      body: '<div class="field"><div class="field-label">当前密码</div><input class="input" type="password" data-pw-old></div><div class="field" style="margin-top:12px"><div class="field-label">新密码</div><input class="input" type="password" data-pw-new></div><div class="field" style="margin-top:12px"><div class="field-label">确认新密码</div><input class="input" type="password" data-pw-confirm></div><div class="field-help field-help--bad" data-pw-error style="display:none;margin-top:8px"></div>',
      footer: '<button type="button" class="btn btn--secondary" data-pw-cancel>取消</button><button type="button" class="btn btn--primary" data-pw-submit>修改密码</button>',
      onMount: function (bodyEl, layer) {
        layer.querySelector('[data-pw-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        layer.querySelector('[data-pw-submit]').addEventListener('click', function () {
          var old = bodyEl.querySelector('[data-pw-old]').value, nw = bodyEl.querySelector('[data-pw-new]').value, cf = bodyEl.querySelector('[data-pw-confirm]').value;
          var err = bodyEl.querySelector('[data-pw-error]');
          if (!old) { err.style.display = 'block'; err.textContent = '请输入当前密码'; return; }
          if (nw.length < 8) { err.style.display = 'block'; err.textContent = '新密码至少 8 位'; return; }
          if (nw !== cf) { err.style.display = 'block'; err.textContent = '两次输入的新密码不一致'; return; }
          var btn = layer.querySelector('[data-pw-submit]'); btn.disabled = true; btn.innerHTML = '<span class="spinner spinner--light"></span> 修改中…';
          setTimeout(function () { RY.closeDialog(); RY.toast('密码已修改（演示）', 'ok'); }, 600);
        });
      } });
  }
  function renderMe() {
    return '<div class="page">' + pageHead({ cn: '助教账号', en: 'ACCOUNT' }, '我的',
        '账号、授权科目与学生名单。切换学生会同步更新上传记录与错题数据。',
        '<span class="page-head-note">' + icon('lock', 13) + '账号由管理员维护</span>') +
      '<div class="profile-hero"><div class="profile-identity">' + avatar('助教', { className: 'avatar--xl avatar--seal', bg: '#896531', fg: '#fbf8f0' }) +
        '<div class="who"><div class="name">助教账号</div><div class="sub mono">' + esc(ACCOUNT.username) + ' · ' + (ACCOUNT.authMethod === 'Password' ? '账号密码登录' : '手机验证码登录') + '</div><div class="role-tag"><span class="pill pill--accent">助教</span>' + ACCOUNT.subjects.map(function (id) { return RY.subjectTag(id); }).join('') + '</div></div></div></div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">关联学生</h2><span class="section-count">' + STUDENTS.length + ' 名</span></div><div class="profile-rows">' + STUDENTS.map(function (s) {
        return '<div class="kid-row">' + avatar(s.name, { className: 'avatar--sm' }) + '<div class="who"><b>' + esc(s.name) + (s.isDefault ? '<span class="badge">默认</span>' : '') + (s.id === A.studentId ? '<span class="badge" style="background:var(--surface-3);color:var(--ink-3)">当前</span>' : '') + '</b><small>' + esc(s.gradeFull || s.grade) + ' · 错题 ' + (A_DATA[s.id] ? A_DATA[s.id].mistakes.length : 0) + ' 道 · 记录 ' + (A_DATA[s.id] ? A_DATA[s.id].records.length : 0) + ' 条</small></div>' + (s.id === A.studentId ? '<span style="color:var(--accent)">' + icon('check', 16) + '</span>' : '<button type="button" class="text-link" data-act="switch-to-assistant-student" data-id="' + s.id + '">切换</button>') + '</div>';
      }).join('') + '</div><p class="hint" style="margin-top:8px">学生名单由管理员维护；助教的授权科目决定了可审核与可查看的学科。</p></div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">账号设置</h2></div><div class="profile-rows">' +
        (ACCOUNT.authMethod === 'Password' ? '<button type="button" class="profile-row" data-act="change-password"><span class="ic">' + icon('lock', 15) + '</span><span class="label">修改密码<small>账号密码登录方式</small></span>' + icon('chevronRight', 14, 'chev') + '</button>' : '') +
        '<button type="button" class="profile-row profile-row--danger" data-act="logout"><span class="ic">' + icon('logout', 15) + '</span><span class="label">退出登录</span>' + icon('chevronRight', 14, 'chev') + '</button>' +
      '</div></div>' +
      '<div class="section"><div class="proto-card"><div class="proto-label">Prototype only · 演示入口</div><div class="proto-links"><a class="proto-link" href="index.html">设计说明</a><button type="button" class="proto-link" data-act="demo-login">登录页</button><a class="proto-link" href="parent.html">家长端</a><a class="proto-link" href="teacher.html">教师端</a></div><p class="hint" style="margin-top:9px">这些入口只用于走查原型，不属于助教端产品功能。</p></div></div>' +
    '</div>';
  }

  /* ----------------------------------------------------------------------
     Actions & boot
     ---------------------------------------------------------------------- */
  var actions = {
    'assistant-upload': function () { openAssistantUpload(); },
    'go-records': function () { RY.go('records'); },
    'assistant-student': function (el) {
      A.studentId = el.dataset.id; A.uploadDraft = []; A.recordFilter = 'all';
      RY.refreshChrome(); RY.refresh(); RY.toast('已切换到 ' + stuName(A.studentId), 'info');
    },
    'record-filter': function (el) { A.recordFilter = el.dataset.filter || 'all'; RY.refresh(); },
    'open-record': function (el) { openRecord(el.dataset.id); },
    'assistant-retake': function (el) {
      var id = el.dataset.id;
      RY.confirmDialog({ title: '重新拍摄', message: '原失败记录会被删除，然后打开代传上传。', confirmText: '删除并重拍', danger: true,
        onConfirm: function () {
          var arr = A_DATA[A.studentId].records;
          var idx = arr.findIndex(function (r) { return r.id === id; });
          if (idx >= 0) arr.splice(idx, 1);
          RY.refresh(); RY.refreshChrome(); A.uploadDraft = []; setTimeout(openAssistantUpload, 250);
        } });
    },
    'assistant-review-subject': function (el) { A.reviewSubj = +el.dataset.subject; RY.refresh(); },
    'open-assistant-review': function (el) { openReview(el.dataset.id); },
    'assistant-review-confirm': function (el) { confirmReview(el.dataset.id); },
    'assistant-review-return': function (el) { returnReview(el.dataset.id); },
    'assistant-review-reanalyze': function (el) { reanalyzeReview(el.dataset.id); },
    'assistant-mistake-subject': function (el) { A.mistakeSubj = +el.dataset.subject; RY.refresh(); },
    'open-assistant-mistake': function (el) { openMistake(el.dataset.id); },
    'switch-to-assistant-student': function (el) {
      A.studentId = el.dataset.id; A.uploadDraft = []; A.recordFilter = 'all'; A.mistakeSubj = ACCOUNT.subjects[0];
      RY.refreshChrome(); RY.refresh(); RY.toast('已切换到 ' + stuName(A.studentId), 'info');
    },
    'change-password': function () { changePasswordDialog(); },
    'logout': function () { RY.showAuth(); },
    'demo-login': function () { RY.showAuth(); }
  };
  function afterRender(view) {
    view.querySelectorAll('[data-meter]').forEach(function (el) { var target = el.dataset.meter + '%'; el.style.width = '0%'; requestAnimationFrame(function () { el.style.width = target; }); });
  }
  function renderTab(tab) {
    if (tab === 'upload') return renderUpload();
    if (tab === 'records') return renderRecords();
    if (tab === 'review') return renderReview();
    if (tab === 'mistakes') return renderMistakes();
    if (tab === 'me') return renderMe();
    return renderUpload();
  }
  function onDemo(key) {
    if (key === 'login') { RY.showAuth(); return; }
    if (key === 'upload') { RY.go('upload'); setTimeout(openAssistantUpload, 250); return; }
    if (key === 'records') { RY.go('records'); return; }
    if (key === 'record') { RY.go('records'); setTimeout(function () { var r = currentData().records.find(function (x) { return x.status === 'returned'; }); if (r) openRecord(r.id); }, 250); return; }
    if (key === 'review') { RY.go('review'); setTimeout(function () { var q = QUEUE[0]; if (q) openReview(q.id); }, 250); return; }
    if (key === 'mistakes') { RY.go('mistakes'); return; }
  }

  RY.init({
    role: 'assistant', roleName: '助教端', roleEn: 'ASSISTANT',
    userName: '助教', userSubtitle: '数学 / 物理', accountColor: '#896531',
    students: STUDENTS, currentStudent: currentStudent,
    setStudent: function (s) { A.studentId = s.id; A.uploadDraft = []; A.recordFilter = 'all'; A.mistakeSubj = ACCOUNT.subjects[0]; },
    canSetDefault: true, defaultHint: '设为默认后，下次登录会优先选中这名学生。',
    defaultTab: 'upload',
    tabs: [
      { id: 'upload', label: '上传', icon: 'upload' },
      { id: 'records', label: '记录', icon: 'records' },
      { id: 'review', label: '审核', icon: 'review' },
      { id: 'mistakes', label: '错题', icon: 'mistake' },
      { id: 'me', label: '我的', icon: 'me' }
    ],
    badge: function (tab) {
      if (tab === 'records') return recordActionsCount() || null;
      if (tab === 'review') return reviewCount() || null;
      return null;
    },
    primaryAction: { act: 'assistant-upload', icon: 'camera', label: '代传错题' },
    login: {
      title: '助教工作台',
      subtitle: '仅限已授权助教账号。登录后可代学生上传错题、审核与查看错题。',
      helper: '使用管理员分配的助教账号登录。',
      smsHelper: '仅限已加入助教名单的手机号。<br>登录即表示同意《用户协议》和《隐私政策》。',
      quote: '把每一份代传，\n都变成学生的一次订正。',
      quoteSub: '若愚智库 · 助教端',
      overline: '助教端 · ASSISTANT'
    },
    demoLinks: [
      { key: 'upload', label: '代传上传', icon: 'camera', tag: 'UPLOAD' },
      { key: 'record', label: '退回记录详情', icon: 'records', tag: 'DETAIL' },
      { key: 'review', label: '审核详情', icon: 'review', tag: 'REVIEW' },
      { key: 'mistakes', label: '错题本', icon: 'mistake', tag: 'MISTAKES' },
      { key: 'login', label: '登录页', icon: 'lock', tag: 'AUTH' }
    ],
    actions: actions, onDemo: onDemo, renderTab: renderTab, afterRender: afterRender
  });
})();
