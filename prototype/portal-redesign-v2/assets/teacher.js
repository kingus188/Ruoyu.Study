/* ==========================================================================
   若愚智库 · 教师端 / TEACHER PORTAL
   Grounded in teacher_portal: review queue, mistakes, homework, vocabulary,
   account. All views are prototype-only and use in-memory data.
   ========================================================================== */
(function () {
  'use strict';

  var $ = RY.$, $$ = RY.$$, esc = RY.esc, icon = RY.icon, avatar = RY.avatar;
  var TODAY = RY.DEMO_TODAY;
  var GRADES = RY.GRADES;
  var SUBJ = RY.SUBJECTS;

  /* ----------------------------------------------------------------------
     Demo data
     ---------------------------------------------------------------------- */
  var ACCOUNT = {
    username: '139****8210', phone: '139****8210', authMethod: 'Password',
    subjects: [2, 3], subjectsName: '数学 / 英语'
  };

  var STUDENTS = [
    { id: 'stu-cy', name: '陈若愚', grade: '初二', gradeFull: '初中二年级', isDefault: true },
    { id: 'stu-ly', name: '李雨桐', grade: '初二', gradeFull: '初中二年级', isDefault: false },
    { id: 'stu-zh', name: '张昊然', grade: '初二', gradeFull: '初中二年级', isDefault: false },
    { id: 'stu-ws', name: '王思远', grade: '初二', gradeFull: '初中二年级', isDefault: false },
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
  function stuGrade(id) { var s = STUDENTS.find(function (x) { return x.id === id; }); return s ? s.grade : ''; }

  var BOOKS = [
    { id: 'b1', title: '人教版八年级上册', category: '初中', level: '初中', grade: '八年级', publisher: '人民教育出版社', units: [
      { id: 'b1u1', title: 'Unit 1 Where did you go on vacation?', wordCount: 52 },
      { id: 'b1u2', title: 'Unit 2 How often do you exercise?', wordCount: 48 },
      { id: 'b1u3', title: 'Unit 3 I\'m more outgoing than my sister.', wordCount: 56 },
      { id: 'b1u4', title: 'Unit 4 What\'s the best movie theater?', wordCount: 50 },
      { id: 'b1u5', title: 'Unit 5 Do you want to watch a game show?', wordCount: 54 },
      { id: 'b1u6', title: 'Unit 6 I\'m going to study computer science.', wordCount: 47 }
    ] },
    { id: 'b2', title: '中考英语核心词汇', category: '初中', level: '初中', grade: '九年级', publisher: '若愚教研', units: [
      { id: 'b2u1', title: '高频动词与搭配', wordCount: 120 },
      { id: 'b2u2', title: '高频名词与话题', wordCount: 110 },
      { id: 'b2u3', title: '形容词与副词', wordCount: 96 }
    ] },
    { id: 'b3', title: '新概念英语 第二册', category: '拓展', level: '初中', grade: '八年级', publisher: '外语教学与研究出版社', units: [
      { id: 'b3u1', title: 'Lesson 1–16', wordCount: 180 },
      { id: 'b3u2', title: 'Lesson 17–32', wordCount: 175 },
      { id: 'b3u3', title: 'Lesson 33–48', wordCount: 190 }
    ] }
  ];
  function bookById(id) { return BOOKS.find(function (b) { return b.id === id; }); }

  var EP_ITEMS = [
    { wordKey: 'accomplish', meaningKey: 'v. 完成；实现', word: 'accomplish', meaning: 'v. 完成；实现', attemptCount: 9, errorCount: 6, errorRate: 0.667, lastAnsweredAt: '2026-10-16T20:10:00', englishToChinese: { attempts: 4, errors: 2, correctRate: 0.5 }, chineseToEnglish: { attempts: 3, errors: 2, correctRate: 0.333 }, fillLetters: { attempts: 2, errors: 2, correctRate: 0 }, recordedForgetCount: 2, forgetCount: 3, reasons: ['high-error-rate', 'recorded-forgetting'], historyInsufficient: false, stateCoverageStart: '2026-07-20', answerCoverageStart: '2026-07-20' },
    { wordKey: 'maintain', meaningKey: 'v. 保持；维护', word: 'maintain', meaning: 'v. 保持；维护', attemptCount: 6, errorCount: 4, errorRate: 0.667, lastAnsweredAt: '2026-10-15T19:22:00', englishToChinese: { attempts: 2, errors: 1, correctRate: 0.5 }, chineseToEnglish: { attempts: 2, errors: 2, correctRate: 0 }, fillLetters: { attempts: 2, errors: 1, correctRate: 0.5 }, recordedForgetCount: 1, forgetCount: null, reasons: ['high-error-rate'], historyInsufficient: true, stateCoverageStart: '2026-09-01', answerCoverageStart: '2026-09-15' },
    { wordKey: 'library', meaningKey: 'n. 图书馆；藏书', word: 'library', meaning: 'n. 图书馆；藏书', attemptCount: 5, errorCount: 3, errorRate: 0.6, lastAnsweredAt: '2026-10-14T18:40:00', englishToChinese: { attempts: 3, errors: 1, correctRate: 0.667 }, chineseToEnglish: { attempts: 1, errors: 1, correctRate: 0 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, recordedForgetCount: 1, forgetCount: 2, reasons: ['high-error-rate', 'recorded-forgetting'], historyInsufficient: false, stateCoverageStart: '2026-07-20', answerCoverageStart: '2026-07-20' },
    { wordKey: 'participate', meaningKey: 'v. 参加；参与', word: 'participate', meaning: 'v. 参加；参与', attemptCount: 4, errorCount: 2, errorRate: 0.5, lastAnsweredAt: '2026-10-12T20:02:00', englishToChinese: { attempts: 1, errors: 0, correctRate: 1 }, chineseToEnglish: { attempts: 2, errors: 1, correctRate: 0.5 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, recordedForgetCount: 0, forgetCount: 0, reasons: ['high-error-rate'], historyInsufficient: false, stateCoverageStart: '2026-07-20', answerCoverageStart: '2026-07-20' }
  ];

  var VOCAB_CACHE = {};
  function vocabFor(studentId) {
    if (VOCAB_CACHE[studentId]) return VOCAB_CACHE[studentId];
    if (studentId === 'stu-cy') {
      VOCAB_CACHE[studentId] = {
        plan: { id: 'plan-77', bookId: 'b1', bookTitle: '人教版八年级上册', unitIds: ['b1u1', 'b1u2', 'b1u3'], unitNames: ['Unit 1', 'Unit 2', 'Unit 3'], dailyNewWords: 20, controller: 'Teacher', status: 'Active', startDate: '2026-09-28', totalWords: 156, version: 4 },
        stats: { learnedWords: 66, totalWords: 156, learningProgress: 0.423, checkInDays: 15, elapsedDays: 19, checkInRate: 0.789, previouslyLearnedWords: 12 },
        overview: { vocabularySize: 486, dueReviews: 31, stages: { new: 90, learning: 58, familiar: 132, mastered: 486 } },
        latestFinished: { id: 'plan-70', bookId: 'b2', bookTitle: '中考英语核心词汇', unitIds: [], unitNames: ['整本书'], dailyNewWords: 15, controller: 'Student', status: 'Completed', startDate: '2026-06-01', totalWords: 326, version: 3 },
        ep: EP_ITEMS, epTotal: 4
      };
      return VOCAB_CACHE[studentId];
    }
    if (studentId === 'stu-ly') {
      VOCAB_CACHE[studentId] = {
        plan: { id: 'plan-81', bookId: 'b3', bookTitle: '新概念英语 第二册', unitIds: [], unitNames: ['整本书'], dailyNewWords: 30, controller: 'Student', status: 'Active', startDate: '2026-09-15', totalWords: 545, version: 1 },
        stats: { learnedWords: 338, totalWords: 545, learningProgress: 0.62, checkInDays: 29, elapsedDays: 32, checkInRate: 0.906, previouslyLearnedWords: 204 },
        overview: { vocabularySize: 1320, dueReviews: 58, stages: { new: 988, learning: 96, familiar: 210, mastered: 1320 } },
        latestFinished: null,
        ep: [EP_ITEMS[0], { wordKey: 'accompany', meaningKey: 'v. 陪伴；伴随', word: 'accompany', meaning: 'v. 陪伴；伴随', attemptCount: 5, errorCount: 3, errorRate: 0.6, lastAnsweredAt: '2026-10-14T14:00:00', englishToChinese: { attempts: 2, errors: 1, correctRate: 0.5 }, chineseToEnglish: { attempts: 2, errors: 1, correctRate: 0.5 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, recordedForgetCount: 1, forgetCount: 1, reasons: ['high-error-rate'], historyInsufficient: false, stateCoverageStart: '2026-08-01', answerCoverageStart: '2026-08-01' }],
        epTotal: 2
      };
      return VOCAB_CACHE[studentId];
    }
    VOCAB_CACHE[studentId] = {
      plan: null,
      stats: null,
      overview: { vocabularySize: 0, dueReviews: 0, stages: { new: 0, learning: 0, familiar: 0, mastered: 0 } },
      latestFinished: null, ep: [], epTotal: 0
    };
    return VOCAB_CACHE[studentId];
  }

  var T_DATA = {
    'stu-cy': {
      mistakes: [
        { id: 'm-101', subject: 2, grade: '初二', createdAt: '2026-10-17T09:24:00', rootCause: '配方时漏掉一次项系数一半的平方，导致顶点坐标计算错误。', images: [img(2, 2, 'mistake'), img(2, 5, 'mistake')] },
        { id: 'm-103', subject: 3, grade: '初二', createdAt: '2026-10-16T20:10:00', rootCause: 'since 引导时间状语，主句误用一般过去时，应使用现在完成时。', images: [img(3, 4, 'mistake')] },
        { id: 'm-102', subject: 2, grade: '初二', createdAt: '2026-10-15T17:02:00', rootCause: '用「边边角」判定三角形全等；SSA 不能作为三角形全等的条件。', images: [img(2, 8, 'mistake')] },
        { id: 'm-104', subject: 3, grade: '初二', createdAt: '2026-10-14T18:32:00', rootCause: '推断题过度引申，原文只支持较弱的结论，不能选绝对化选项。', images: [img(3, 9, 'mistake'), img(3, 10, 'mistake')] }
      ],
      homework: [
        { id: 'hw-t1', type: 'Normal', subject: 2, status: 2, title: '一元二次方程 · 周测订正', createdAt: '2026-10-14T19:00:00', deadline: '2026-10-17', gradingType: 'Percentage', instructions: '订正周测第 6、9、12 题，写清错因和完整过程。', submittedAt: '2026-10-16T20:14:00', images: [img(2, 12, 'paper'), img(2, 13, 'paper'), img(2, 14, 'paper')], studentNote: '第 6 题步骤不太确定，麻烦老师重点看一下。', review: null },
        { id: 'hw-t2', type: 'Normal', subject: 3, status: 3, title: 'Unit 3 单元测', createdAt: '2026-10-10T10:00:00', deadline: '2026-10-13', gradingType: 'Percentage', instructions: '完成 Unit 3 单元测，阅读部分限时 25 分钟。', submittedAt: '2026-10-12T19:42:00', images: [img(3, 15, 'paper'), img(3, 16, 'paper'), img(3, 17, 'paper'), img(3, 18, 'paper')], studentNote: '', review: { gradeValue: 0.86, reviewComments: '基础题很稳，阅读第 3 篇注意先定位再推断。', reviewedAt: '2026-10-14T09:12:00' } },
        { id: 'hw-t3', type: 'Normal', subject: 2, status: 1, title: '《二次函数》练习册 P45–47', createdAt: '2026-10-16T16:00:00', deadline: '2026-10-18', gradingType: 'Points', maxScore: 100, instructions: '完成 P45–47 全部习题，书写过程清晰；最后一题请写出配方步骤。', submittedAt: null, images: [], studentNote: '', review: null },
        { id: 'hw-t4', type: 'PeriodicCheckIn', subject: 3, status: 2, title: '英语晨读 · 21 天打卡', createdAt: '2026-09-30T10:00:00', startDate: '2026-10-01', periodDays: 21, instructions: '每天朗读 15 分钟，并拍摄当天朗读记录。', progress: [
          { studentId: 'stu-cy', actualDays: 13, requiredDays: 21 },
          { studentId: 'stu-ly', actualDays: 15, requiredDays: 21 },
          { studentId: 'stu-zh', actualDays: 16, requiredDays: 21 },
          { studentId: 'stu-ws', actualDays: 9, requiredDays: 21 }
        ] },
        { id: 'hw-t5', type: 'VocabularyPlan', subject: 3, status: 1, title: '背单词 · 人教版八年级上册 U1–U3', createdAt: '2026-09-28T08:00:00', planId: 'plan-77', instructions: '每天完成当日新词与范围内复习。' }
      ]
    },
    'stu-ly': {
      mistakes: [
        { id: 'm-201', subject: 3, grade: '初二', createdAt: '2026-10-17T08:40:00', rootCause: 'since 引导时间状语，主句误用一般过去时，应使用现在完成时。', images: [img(3, 21, 'mistake')] }
      ],
      homework: [
        { id: 'hw-l1', type: 'Normal', subject: 3, status: 2, title: 'Unit 2 语法练习', createdAt: '2026-10-15T10:00:00', deadline: '2026-10-18', gradingType: 'Percentage', instructions: '完成语法练习第 1–8 题。', submittedAt: '2026-10-16T18:30:00', images: [img(3, 22, 'paper'), img(3, 23, 'paper')], studentNote: '', review: null }
      ]
    },
    'stu-zh': {
      mistakes: [{ id: 'm-301', subject: 2, grade: '初二', createdAt: '2026-10-16T17:42:00', rootCause: '误用「边边角」判定三角形全等，SSA 不能作为全等条件。', images: [img(2, 31, 'mistake')] }],
      homework: [{ id: 'hw-z1', type: 'Normal', subject: 2, status: 1, title: '几何证明 · 每日一题', createdAt: '2026-10-16T16:00:00', deadline: '2026-10-19', gradingType: 'Points', maxScore: 10, instructions: '完成全等三角形证明题，写出依据。', submittedAt: null, images: [], studentNote: '', review: null }]
    },
    'stu-ws': {
      mistakes: [{ id: 'm-401', subject: 3, grade: '初二', createdAt: '2026-10-15T16:05:00', rootCause: 'however 转折逻辑未被识别，错选递进连词 moreover。', images: [img(3, 41, 'mistake')] }],
      homework: []
    },
    'stu-lm': {
      mistakes: [{ id: 'm-501', subject: 2, grade: '初二', createdAt: '2026-10-14T14:30:00', rootCause: '不放回抽样按放回计算，条件概率分母错误。', images: [img(2, 51, 'mistake')] }],
      homework: []
    },
    'stu-zz': {
      mistakes: [{ id: 'm-601', subject: 2, grade: '初二', createdAt: '2026-10-13T14:30:00', rootCause: '十字相乘常数项符号处理错误，拆项后未回代检验。', images: [img(2, 61, 'mistake')] }],
      homework: []
    }
  };
  STUDENTS.forEach(function (s) { if (!T_DATA[s.id]) T_DATA[s.id] = { mistakes: [], homework: [] }; });

  var QUEUE = [
    { id: 'q1', studentId: 'stu-cy', subject: 2, grade: '初二', rootCause: '配方时漏掉一次项系数一半的平方，导致顶点坐标计算错误。', images: [img(2, 2, 'mistake'), img(2, 5, 'mistake')], createdAt: '2026-10-17T09:24:00', bbox: { left: '21%', top: '28%', width: '44%', height: '31%' } },
    { id: 'q2', studentId: 'stu-ly', subject: 3, grade: '初二', rootCause: 'since 引导时间状语，主句误用一般过去时，应使用现在完成时。', images: [img(3, 4, 'mistake')], createdAt: '2026-10-17T09:12:00', bbox: { left: '18%', top: '22%', width: '52%', height: '26%' } },
    { id: 'q3', studentId: 'stu-zh', subject: 2, grade: '初二', rootCause: '用「边边角」判定三角形全等；SSA 不能作为三角形全等的条件。', images: [img(2, 8, 'mistake')], createdAt: '2026-10-17T08:40:00', bbox: { left: '26%', top: '34%', width: '39%', height: '30%' } },
    { id: 'q4', studentId: 'stu-ws', subject: 3, grade: '初二', rootCause: 'however 转折逻辑未被识别，错选递进连词 moreover。', images: [img(3, 9, 'mistake')], createdAt: '2026-10-17T08:02:00', bbox: { left: '30%', top: '24%', width: '45%', height: '34%' } },
    { id: 'q5', studentId: 'stu-lm', subject: 2, grade: '初二', rootCause: '不放回抽样按放回计算，条件概率分母错误。', images: [img(2, 12, 'mistake'), img(2, 13, 'mistake'), img(2, 14, 'mistake')], createdAt: '2026-10-16T21:10:00', bbox: { left: '20%', top: '30%', width: '48%', height: '36%' } },
    { id: 'q6', studentId: 'stu-zz', subject: 2, grade: '初二', rootCause: '十字相乘常数项符号处理错误，拆项后未回代检验。', images: [img(2, 21, 'mistake')], createdAt: '2026-10-16T19:44:00', bbox: { left: '24%', top: '27%', width: '41%', height: '29%' } },
    { id: 'q7', studentId: 'stu-ly', subject: 3, grade: '初二', rootCause: '推断题过度引申，原文只支持较弱的结论，不能选绝对化选项。', images: [img(3, 22, 'mistake'), img(3, 23, 'mistake')], createdAt: '2026-10-16T18:20:00', bbox: { left: '19%', top: '25%', width: '54%', height: '31%' } }
  ];

  var T = {
    tab: 'review',
    studentId: (STUDENTS.find(function (s) { return s.isDefault; }) || STUDENTS[0]).id,
    reviewSubj: 0,
    selectedReviewId: 'q1',
    mistakeSubj: 2,
    hwFilter: 'all',
    epPage: 0,
    reviewImageIndex: 0
  };

  function currentStudent() { return STUDENTS.find(function (s) { return s.id === T.studentId; }) || STUDENTS[0]; }
  function currentData() { return T_DATA[T.studentId] || { mistakes: [], homework: [] }; }
  function currentVocab() { return vocabFor(T.studentId); }
  function queueForSubject() {
    return QUEUE.filter(function (q) { return T.reviewSubj === 0 || q.subject === T.reviewSubj; });
  }
  function subjectName(id) { return (SUBJ[id] || {}).name || ''; }
  function bookTitle(plan) {
    if (!plan) return '';
    return plan.bookTitle || (bookById(plan.bookId) || {}).title || '词书';
  }
  function planScope(plan) {
    if (!plan) return '';
    if (!plan.unitIds || plan.unitIds.length === 0) return '整本书';
    return plan.unitNames && plan.unitNames.length ? plan.unitNames.join(' · ') : plan.unitIds.length + ' 个单元';
  }
  function dtLabel(iso) {
    if (!iso) return '';
    var date = iso.slice(0, 10), time = iso.slice(11, 16);
    return RY.dateLabel(date) + (time ? ' ' + time : '');
  }
  function pageHead(overline, title, sub, side) {
    return '<header class="page-head"><div class="page-head-main"><div class="eyebrow"><span class="cn">' + overline.cn + '</span><span>' + overline.en + '</span></div>' +
      '<h1 class="page-title">' + title + '</h1>' + (sub ? '<p class="page-sub">' + sub + '</p>' : '') + '</div>' +
      (side ? '<div class="page-side">' + side + '</div>' : '') + '</header>';
  }
  function emptyBox(kind, title, desc, action) {
    return '<div class="empty">' + ART.empty(kind) + '<h3>' + esc(title) + '</h3>' + (desc ? '<p>' + esc(desc) + '</p>' : '') + (action || '') + '</div>';
  }
  function statusOf(h) {
    if (h.type === 'PeriodicCheckIn') return { label: '打卡中', cls: 'submitted' };
    if (h.type === 'VocabularyPlan') return { label: '背单词', cls: 'pending-review' };
    return RY.HOMEWORK_STATUS[h.status] || { label: '', cls: 'plain' };
  }
  function bookCover(title, idx) {
    var n = (idx || 0) % 4;
    var t = String(title || '词书').replace(/^人教版/, '').replace(/[（(].*?[)）]/g, '').replace(/\s/g, '');
    if (/核心/.test(t)) t = '核心词汇'; else if (/新概念/.test(t)) t = '新概念'; else if (/高频/.test(t)) t = '高频词'; else t = t.slice(0, 6);
    var label = t.length <= 3 ? esc(t) : esc(t.slice(0, t.length === 4 ? 2 : 3)) + '<br>' + esc(t.slice(t.length === 4 ? 2 : 3));
    return '<span class="book-cover book-cover--' + (n + 1) + '"><small>RUOYU · VOCAB</small><span>' + label + '</span></span>';
  }

  /* ----------------------------------------------------------------------
     Review queue
     ---------------------------------------------------------------------- */
  function reviewCount() { return QUEUE.length; }
  function selectedReviewItem() {
    var visible = queueForSubject();
    var item = visible.find(function (q) { return q.id === T.selectedReviewId; });
    if (!item) item = visible[0];
    return item || null;
  }
  function reviewCard(item) {
    return '<button type="button" class="queue-card ' + (item.id === (selectedReviewItem() || {}).id ? 'active' : '') + '" data-act="open-review" data-id="' + item.id + '">' +
      '<span class="queue-row">' +
        '<span class="queue-thumb"><img src="' + photoUrl(item.images[0]) + '" alt="待审核原图"><span class="queue-imgcount">' + item.images.length + '</span></span>' +
        '<span class="queue-content">' +
          '<span class="queue-card-top"><span class="queue-student">' + avatar(stuName(item.studentId), { className: 'avatar--sm' }) + esc(stuName(item.studentId)) + '</span>' + RY.subjectTag(item.subject) + '<span class="pill pill--quiet">' + esc(item.grade) + '</span><span class="time">' + esc(dtLabel(item.createdAt)) + '</span></span>' +
          '<span class="queue-cause"><span class="ai">AI</span>' + esc(item.rootCause) + '</span>' +
          '<span class="queue-foot"><span>逐条审核</span><span class="spacer"></span><span class="open">审核 ' + icon('chevronRight', 12) + '</span></span>' +
        '</span>' +
      '</span>' +
    '</button>';
  }
  function reviewImageHTML(item, imageIndex) {
    var im = item.images[imageIndex] || item.images[0];
    return '<div class="review-image">' +
      '<img src="' + photoUrl(im) + '" alt="错题原图">' +
      (item.bbox ? '<div class="bbox" style="left:' + item.bbox.left + ';top:' + item.bbox.top + ';width:' + item.bbox.width + ';height:' + item.bbox.height + '"><span>AI 框选</span></div>' : '') +
      '<button type="button" class="detail-zoom" data-review-zoom style="bottom:8px;right:8px">' + icon('zoomIn', 15) + '查看原图</button>' +
    '</div>';
  }
  function reviewThumbs(item, index) {
    if (item.images.length < 2) return '';
    return '<div class="thumbs">' + item.images.map(function (im, i) {
      return '<button type="button" class="thumb-mini ' + (i === index ? 'on' : '') + '" data-review-thumb="' + i + '"><img src="' + photoUrl(im) + '" alt="第 ' + (i + 1) + ' 张"></button>';
    }).join('') + '</div>';
  }
  function reviewForm(item, index) {
    return reviewImageHTML(item, index) + reviewThumbs(item, index) +
      '<div class="review-form"><div class="review-form-head">' +
        '<span class="who">' + avatar(stuName(item.studentId), { className: 'avatar--sm' }) + esc(stuName(item.studentId)) + '</span>' + RY.subjectTag(item.subject) + '<span class="pill pill--quiet">' + esc(item.grade) + '</span>' +
        '<span class="time">' + esc(dtLabel(item.createdAt)) + '</span>' +
      '</div>' +
      '<div class="field-grid">' +
        '<label class="field"><span class="field-label">科目</span><select class="select" data-review-subject>' +
          ACCOUNT.subjects.map(function (id) { return '<option value="' + id + '" ' + (id === item.subject ? 'selected' : '') + '>' + subjectName(id) + '</option>'; }).join('') +
        '</select></label>' +
        '<label class="field"><span class="field-label">年级</span><select class="select" data-review-grade>' +
          GRADES.map(function (g) { return '<option ' + (g === item.grade ? 'selected' : '') + '>' + g + '</option>'; }).join('') +
        '</select></label>' +
      '</div>' +
      '<div class="root-cause"><div class="field-label" style="margin-bottom:6px">错误根因（AI 分析，可编辑）</div>' +
        '<textarea class="textarea" data-review-cause rows="4">' + esc(item.rootCause) + '</textarea>' +
        '<div class="root-cause-actions"><button type="button" class="btn btn--secondary btn--sm" data-act="review-reanalyze" data-id="' + item.id + '">' + icon('scan', 13) + 'AI 重新分析</button><span class="hint">重新分析只更新根因，不改变审核状态。</span></div>' +
      '</div>' +
      '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>确认前请核对科目、年级与根因。确认后错题进入学生错题本，退回时学生会在记录中看到原因。</span></div>' +
    '</div>';
  }
  function reviewActions(item) {
    return '<div class="review-actions"><button type="button" class="btn btn--danger btn--sm" data-act="review-return" data-id="' + item.id + '">' + icon('back', 13) + '退回</button>' +
      '<span class="spacer"></span><button type="button" class="btn btn--primary btn--sm" data-act="review-confirm" data-id="' + item.id + '">' + icon('check', 13) + '确认入库</button></div>';
  }
  function renderReview() {
    var visible = queueForSubject();
    var selected = selectedReviewItem();
    var subjects = ACCOUNT.subjects;
    var chips = '<button type="button" class="chip ' + (T.reviewSubj === 0 ? 'on' : '') + '" data-act="review-subject" data-subject="0">全部 <span class="n">' + QUEUE.length + '</span></button>' +
      subjects.map(function (id) {
        return '<button type="button" class="chip ' + (T.reviewSubj === id ? 'on' : '') + '" data-act="review-subject" data-subject="' + id + '">' + subjectName(id) + ' <span class="n">' + QUEUE.filter(function (q) { return q.subject === id; }).length + '</span></button>';
      }).join('');
    var list = visible.length ? '<div class="list-stack">' + visible.map(reviewCard).join('') + '</div>' : emptyBox('ok', '队列已清空', '所有待审核错题都处理完了。新的上传会继续出现在这里。', '');
    var stage = selected ? '<div class="review-stage"><div class="review-pane"><div class="review-pane-head"><span class="title">审核详情</span><span class="meta">' + esc(stuName(selected.studentId)) + ' · 待确认</span></div><div id="reviewStageBody">' + reviewForm(selected, T.reviewImageIndex) + reviewActions(selected) + '</div></div></div>' :
      '<div class="review-stage"><div class="review-pane"><div class="review-empty">' + icon('okC', 34) + '<b>选择一条待审核错题</b><p>审核完成后队列会自动更新。</p></div></div></div>';
    return '<div class="page page--wide">' +
      pageHead({ cn: '错题审核', en: 'REVIEW' }, '待审核',
        '逐条核对 AI 的学科、年级与错因。确认即入库，退回会通知学生补拍。',
        '<span class="page-head-note">' + icon('users', 13) + '队列包含全部学生' + '</span>') +
      '<div class="review-layout"><div class="review-queue">' +
        '<div class="queue-summary"><div style="flex:none"><div class="big display-num">' + QUEUE.length + '</div><div class="queue-label" style="font-size:10.5px;color:rgba(243,239,230,.5);letter-spacing:.04em;white-space:nowrap">道待审核</div></div>' +
          '<div class="queue-text"><b>逐条确认，不批量处理</b><p>核对科目、年级与错因后入库；退回会通知学生补拍。</p></div>' +
        '</div>' +
        '<div class="filter-bar"><div class="chips">' + chips + '</div></div>' +
        list +
      '</div>' + stage + '</div>' +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>待审核队列覆盖全部学生，不受顶栏当前学生影响。切到「错题本」或「作业」时，数据会跟随当前学生。</span></div></section>' +
    '</div>';
  }
  function openReviewDrawer(id) {
    var item = QUEUE.find(function (q) { return q.id === id; });
    if (!item) return;
    var index = 0;
    var urls = photoList(item.images);
    var drawer = RY.openDrawer({
      title: '审核详情', overline: stuName(item.studentId) + ' · ' + subjectName(item.subject),
      body: '<div id="reviewDrawerBody">' + reviewForm(item, 0) + '</div>',
      footer: '<button type="button" class="btn btn--secondary" data-close>关闭</button><button type="button" class="btn btn--danger" data-act="review-return" data-id="' + item.id + '">退回</button><button type="button" class="btn btn--primary" data-act="review-confirm" data-id="' + item.id + '">确认入库</button>',
      onMount: function (bodyEl) {
        bindReviewMedia(bodyEl, item, urls);
      }
    });
  }
  function bindReviewMedia(root, item, urls) {
    var img = root.querySelector('.review-image img');
    var bbox = root.querySelector('.review-image .bbox');
    function setIndex(i) {
      T.reviewImageIndex = i;
      if (img) img.src = urls[i];
      root.querySelectorAll('[data-review-thumb]').forEach(function (b, idx) { b.classList.toggle('on', idx === i); });
      if (bbox) bbox.style.display = i === 0 ? '' : 'none';
    }
    root.querySelectorAll('[data-review-thumb]').forEach(function (b) {
      b.addEventListener('click', function () { setIndex(+b.dataset.reviewThumb); });
    });
    if (img) img.addEventListener('click', function () { RY.openLightbox(urls, T.reviewImageIndex, { title: '错题原图' }); });
    var zoom = root.querySelector('[data-review-zoom]');
    if (zoom) zoom.addEventListener('click', function () { RY.openLightbox(urls, T.reviewImageIndex, { title: '错题原图' }); });
  }
  function activeReviewForm() {
    var form = document.querySelector('.drawer .review-form') || document.querySelector('.review-stage .review-form');
    return form || null;
  }
  function confirmReview(id) {
    var item = QUEUE.find(function (q) { return q.id === id; });
    if (!item) return;
    var form = activeReviewForm();
    var subject = form ? +$('[data-review-subject]', form).value : item.subject;
    var grade = form ? $('[data-review-grade]', form).value : item.grade;
    var rootCause = form ? $('[data-review-cause]', form).value.trim() : item.rootCause;
    var d = T_DATA[item.studentId];
    if (d) {
      d.mistakes.unshift({ id: 'm-' + item.id, subject: subject, grade: grade, createdAt: '2026-10-17T11:20:00', rootCause: rootCause || item.rootCause, images: item.images.slice() });
    }
    QUEUE.splice(QUEUE.indexOf(item), 1);
    RY.closeDrawer();
    T.selectedReviewId = null;
    RY.refresh();
    RY.refreshChrome();
    RY.toast('已确认入库 · ' + stuName(item.studentId), 'ok');
  }
  function openReviewReanalyze(id) {
    var item = QUEUE.find(function (q) { return q.id === id; });
    if (!item) return;
    var note = '';
    RY.openDialog({
      title: 'AI 重新分析根因',
      subtitle: 'AI 会结合图片、当前根因和你补充的描述重新分析。重新分析不会改变审核状态。',
      body: '<div class="field"><div class="field-label">补充描述<span class="opt">（可选）</span></div><textarea class="textarea" data-ra-note rows="4" maxlength="500" placeholder="例如：学生明显没读懂题意，或计算过程没错但单位漏了。"></textarea></div>' +
        '<div class="chips" style="margin-top:10px"><button type="button" class="chip" data-ra-hint="学生明显没读懂题意">没读懂题意</button><button type="button" class="chip" data-ra-hint="公式或概念记错了">公式记错</button><button type="button" class="chip" data-ra-hint="计算过程正确，但单位或符号漏了">单位/符号</button></div>' +
        '<div class="ai-status ai-status--run" data-ra-status style="display:none;margin-top:12px"><span class="spinner"></span>AI 分析中…</div>',
      footer: '<button type="button" class="btn btn--secondary" data-ra-cancel>取消</button><button type="button" class="btn btn--primary" data-ra-go>开始分析</button>',
      onMount: function (bodyEl, layer) {
        bodyEl.querySelectorAll('[data-ra-hint]').forEach(function (b) {
          b.addEventListener('click', function () { note = b.dataset.raHint; bodyEl.querySelector('[data-ra-note]').value = note; });
        });
        layer.querySelector('[data-ra-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        var go = layer.querySelector('[data-ra-go]');
        go.addEventListener('click', function () {
          note = bodyEl.querySelector('[data-ra-note]').value.trim();
          bodyEl.querySelector('[data-ra-status]').style.display = 'flex';
          go.disabled = true;
          go.innerHTML = '<span class="spinner spinner--light"></span> 分析中…';
          setTimeout(function () {
            item.rootCause = item.rootCause.replace(/。$/, '') + (note ? '；结合补充「' + note + '」，建议回到对应例题重新梳理条件。' : '；建议回到对应例题重新梳理条件。');
            RY.closeDialog();
            RY.refresh();
            RY.closeDrawer();
            RY.toast('AI 重新分析完成，根因已更新', 'ok');
          }, 1400);
        });
      }
    });
  }
  function returnReview(id) {
    var item = QUEUE.find(function (q) { return q.id === id; });
    if (!item) return;
    var reason = '';
    var hints = ['图片模糊，无法识别', '拍摄内容不是错题', '题干不完整，请补拍', '学科或年级识别错误'];
    RY.openDialog({
      title: '退回错题',
      subtitle: '填写退回原因。学生会在对应上传记录中看到这句话（必填）。',
      body: '<div class="field"><div class="field-label">退回原因<span class="required">*</span></div><textarea class="textarea" data-rj-reason rows="3" maxlength="500" placeholder="请输入退回原因"></textarea></div>' +
        '<div class="chips" style="margin-top:9px">' + hints.map(function (h) { return '<button type="button" class="chip" data-rj-hint="' + esc(h) + '">' + esc(h) + '</button>'; }).join('') + '</div>',
      footer: '<button type="button" class="btn btn--secondary" data-rj-cancel>取消</button><button type="button" class="btn btn--danger" data-rj-go disabled>确认退回</button>',
      onMount: function (bodyEl, layer) {
        var ta = bodyEl.querySelector('[data-rj-reason]');
        var go = layer.querySelector('[data-rj-go]');
        function sync() { go.disabled = !ta.value.trim(); }
        ta.addEventListener('input', sync);
        bodyEl.querySelectorAll('[data-rj-hint]').forEach(function (b) {
          b.addEventListener('click', function () { ta.value = b.dataset.rjHint; sync(); ta.focus(); });
        });
        layer.querySelector('[data-rj-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        go.addEventListener('click', function () {
          reason = ta.value.trim();
          if (!reason) return;
          go.disabled = true;
          var idx = QUEUE.indexOf(item);
          if (idx >= 0) QUEUE.splice(idx, 1);
          RY.closeDialog();
          RY.closeDrawer();
          T.selectedReviewId = null;
          RY.refresh();
          RY.refreshChrome();
          RY.toast('已退回 ' + stuName(item.studentId) + '：' + reason.slice(0, 16), 'ok');
        });
      }
    });
  }

  /* ----------------------------------------------------------------------
     Mistake library
     ---------------------------------------------------------------------- */
  function mistakesForSubject() {
    return currentData().mistakes.filter(function (m) { return m.subject === T.mistakeSubj; });
  }
  function mistakeCard(m) {
    return '<button type="button" class="mistake-card" data-act="open-teacher-mistake" data-id="' + m.id + '">' +
      '<span class="mistake-cover"><img src="' + photoUrl(m.images[0]) + '" alt="">' +
        '<span class="cover-tags">' + RY.subjectTag(m.subject) + '<span class="grade-tag">' + esc(m.grade) + '</span></span>' +
        '<span class="cover-meta"><span class="stamp-note">' + icon('checkCircle', 12) + '已确认</span><span class="date">' + esc(RY.dateLabel(m.createdAt.slice(0, 10))) + '</span></span>' +
      '</span>' +
      '<span class="mistake-body"><span class="mistake-cause">' + esc(m.rootCause) + '</span>' +
        '<span class="mistake-foot"><span class="ai-chip">' + icon('scan', 12) + 'AI 错因分析</span><span class="images">' + icon('image', 11) + m.images.length + '</span></span>' +
      '</span>' +
    '</button>';
  }
  function renderMistakes() {
    var subs = ACCOUNT.subjects;
    if (subs.indexOf(T.mistakeSubj) < 0) T.mistakeSubj = subs[0];
    var list = mistakesForSubject();
    var counts = function (id) { return currentData().mistakes.filter(function (m) { return m.subject === id; }).length; };
    return '<div class="page page--wide">' +
      pageHead({ cn: '错题归档', en: 'MISTAKES' }, '错题本',
        '当前学生已确认的错题。按学科归档，支持查看原图与重新分析根因。',
        '<span class="page-head-note">' + icon('users', 13) + esc(currentStudent().name) + (currentStudent().grade ? ' · ' + esc(currentStudent().grade) : '') + '</span>') +
      '<div class="filter-bar"><div class="chip-scroll"><div class="chips chips--nowrap">' + subs.map(function (id) {
        return '<button type="button" class="chip ' + (T.mistakeSubj === id ? 'on' : '') + '" data-act="teacher-mistake-subject" data-subject="' + id + '">' + subjectName(id) + ' <span class="n">' + counts(id) + '</span></button>';
      }).join('') + '</div></div></div>' +
      '<div class="section-head" style="margin-top:2px"><h2 class="section-title">' + subjectName(T.mistakeSubj) + '</h2><span class="section-count">共 ' + list.length + ' 道 · ' + esc(currentStudent().name) + '</span></div>' +
      (list.length ? '<div class="mistake-list">' + list.map(mistakeCard).join('') + '</div>' : emptyBox('search', '这个学科还没有已确认错题', '待审核队列里的错题确认后会出现在这里。', '')) +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>错题本为已确认错题，教师不能在这里删除。若 AI 根因需要调整，可在详情中使用「AI 重新分析」，不会改变审核状态。</span></div></section>' +
    '</div>';
  }
  function openTeacherMistake(id) {
    var m = currentData().mistakes.find(function (x) { return x.id === id; });
    if (!m) return;
    var urls = photoList(m.images);
    var index = 0;
    var drawer = RY.openDrawer({
      title: '错题详情', overline: currentStudent().name + ' · ' + subjectName(m.subject),
      body: '<div id="tmBody">' +
        '<div class="detail-figure"><img id="tmImage" src="' + urls[0] + '" alt="错题原图"><button type="button" class="detail-zoom" data-tm-zoom>' + icon('zoomIn', 15) + '查看原图</button></div>' +
        (urls.length > 1 ? '<div class="thumbs detail-thumbs">' + urls.map(function (u, i) { return '<button type="button" class="thumb-mini ' + (i === 0 ? 'on' : '') + '" data-tm-thumb="' + i + '"><img src="' + u + '" alt="第 ' + (i + 1) + ' 张"></button>'; }).join('') + '</div>' : '') +
        '<div class="row" style="flex-wrap:wrap;margin-top:14px">' + RY.statusTag('completed', '已确认') + RY.subjectTag(m.subject) + '<span class="pill">' + esc(m.grade) + '</span><span class="mono small" style="margin-left:auto;color:var(--ink-4)">' + esc(RY.dateLabel(m.createdAt.slice(0, 10))) + '</span></div>' +
        '<div class="card card--quiet" style="margin-top:12px"><div class="field-label">错因分析 · AI 生成</div><p class="mistake-cause" style="margin-top:7px;-webkit-line-clamp:unset;font-size:14px;line-height:1.8">' + esc(m.rootCause) + '</p></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>教师可重新分析根因；错题本内容为只读，学科与年级在审核阶段确认。</span></div>' +
      '</div>',
      footer: '<button type="button" class="btn btn--secondary" data-close>关闭</button><button type="button" class="btn btn--primary" data-act="teacher-mistake-reanalyze" data-id="' + m.id + '">' + icon('scan', 14) + 'AI 重新分析</button>',
      onMount: function (bodyEl) {
        var main = bodyEl.querySelector('#tmImage');
        bodyEl.querySelectorAll('[data-tm-thumb]').forEach(function (b) {
          b.addEventListener('click', function () {
            index = +b.dataset.tmThumb;
            main.src = urls[index];
            bodyEl.querySelectorAll('[data-tm-thumb]').forEach(function (x, i) { x.classList.toggle('on', i === index); });
          });
        });
        main.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '错题原图' }); });
        var z = bodyEl.querySelector('[data-tm-zoom]');
        if (z) z.addEventListener('click', function () { RY.openLightbox(urls, index, { title: '错题原图' }); });
      }
    });
  }
  function reanalyzeMistake(id) {
    var m = currentData().mistakes.find(function (x) { return x.id === id; });
    if (!m) return;
    RY.openDialog({
      title: 'AI 重新分析根因',
      subtitle: '结合图片和当前根因重新分析，只更新根因，不影响错题状态。',
      body: '<div class="field"><div class="field-label">补充描述<span class="opt">（可选）</span></div><textarea class="textarea" data-mr-note rows="3" maxlength="500" placeholder="例如：学生把面积单位换算错了。"></textarea></div>',
      footer: '<button type="button" class="btn btn--secondary" data-mr-cancel>取消</button><button type="button" class="btn btn--primary" data-mr-go>开始分析</button>',
      onMount: function (bodyEl, layer) {
        layer.querySelector('[data-mr-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        layer.querySelector('[data-mr-go]').addEventListener('click', function () {
          var note = bodyEl.querySelector('[data-mr-note]').value.trim();
          var go = layer.querySelector('[data-mr-go]');
          go.disabled = true;
          go.innerHTML = '<span class="spinner spinner--light"></span> 分析中…';
          setTimeout(function () {
            m.rootCause = m.rootCause.replace(/。$/, '') + (note ? '；补充：' + note : '；建议回到例题梳理关键条件。');
            RY.closeDialog();
            RY.closeDrawer();
            RY.refresh();
            RY.toast('AI 重新分析完成', 'ok');
          }, 1200);
        });
      }
    });
  }


  /* ----------------------------------------------------------------------
     Homework
     ---------------------------------------------------------------------- */
  function gradingLabel(h) {
    if (h.gradingType === 'Percentage') return '正确率（0–100%）';
    if (h.gradingType === 'CommentOnly') return '仅评语，不打分';
    return '分数制 · 满分 ' + (h.maxScore || 100) + ' 分';
  }
  function deadlineText(h) {
    if (!h.deadline) return '不限截止';
    return '截止 ' + RY.dateLabel(h.deadline) + ' 24:00';
  }
  function hwGroup(h) {
    if (h.type === 'PeriodicCheckIn') return 'ongoing';
    if (h.type === 'VocabularyPlan') {
      var p = currentVocab().plan;
      return p && p.status === 'Active' ? 'ongoing' : 'reviewed';
    }
    return h.status === 2 ? 'submitted' : h.status === 3 ? 'reviewed' : 'ongoing';
  }
  function hwGroupLabel(g) { return g === 'submitted' ? '待批阅' : g === 'ongoing' ? '进行中' : '已批阅'; }
  function hwCounts() {
    var groups = { all: 0, submitted: 0, ongoing: 0, reviewed: 0 };
    currentData().homework.forEach(function (h) { groups.all++; groups[hwGroup(h)]++; });
    return groups;
  }
  function hwCard(h) {
    var group = hwGroup(h);
    var cls = h.type === 'PeriodicCheckIn' ? 'hw-card--checkin' : h.type === 'VocabularyPlan' ? 'hw-card--vocab' : 'hw-card--' + (group === 'submitted' ? 'submitted' : group === 'reviewed' ? 'reviewed' : 'pending');
    var typePill = h.type === 'PeriodicCheckIn' ? '<span class="pill">打卡任务</span>' : h.type === 'VocabularyPlan' ? '<span class="pill pill--accent">背单词</span>' : '';
    if (h.type === 'PeriodicCheckIn') {
      var prog = h.progress.find(function (p) { return p.studentId === T.studentId; });
      var done = prog ? prog.actualDays : 0;
      var total = h.periodDays || (prog && prog.requiredDays) || 21;
      return '<button type="button" class="hw-card ' + cls + '" data-act="open-progress" data-id="' + h.id + '">' +
        '<span class="hw-head">' + RY.subjectTag(h.subject) + typePill + '<span class="time">' + esc(RY.dateLabel(h.startDate)) + ' 起</span></span>' +
        '<span class="hw-title">' + esc(h.title) + '</span>' +
        '<span class="hw-sub"><span>' + (h.progress.length) + ' 名学生 · 每人每天一次</span><span class="spacer"></span><span>' + esc(currentStudent().name) + ' ' + done + ' / ' + total + ' 天</span></span>' +
        '<div class="hw-progress">' + '<div class="meter-track"><i style="width:' + Math.min(100, Math.round(done / total * 100)) + '%"></i></div><b>' + Math.round(done / total * 100) + '%</b></div>' +
        '<span class="hw-foot"><span class="meta">连续 ' + total + ' 天 · 查看逐人日历</span><span class="stamp-note">查看进度 ' + icon('chevronRight', 13) + '</span></span>' +
      '</button>';
    }
    if (h.type === 'VocabularyPlan') {
      var v = currentVocab();
      var plan = v.plan;
      var stats = v.stats;
      return '<button type="button" class="hw-card ' + cls + '" data-act="open-hw-vocab" data-id="' + h.id + '">' +
        '<span class="hw-head">' + RY.subjectTag(h.subject) + typePill + '<span class="time">' + esc(RY.dateLabel(h.createdAt.slice(0, 10))) + '</span></span>' +
        '<span class="hw-title">' + esc(h.title) + '</span>' +
        '<span class="hw-sub"><span>' + (plan ? esc(planScope(plan)) + ' · 每日 ' + plan.dailyNewWords + ' 词' : '计划信息不可用') + '</span>' + (plan ? '<span class="pill">' + (plan.controller === 'Teacher' ? '教师控制' : '学生自控') + '</span>' : '') + '</span>' +
        (stats ? '<div class="hw-progress"><div class="meter-track"><i style="width:' + Math.min(100, Math.round(stats.learningProgress * 100)) + '%"></i></div><b>' + stats.learnedWords + ' / ' + (plan ? plan.totalWords : stats.totalWords) + ' 词</b></div>' +
          '<span class="hw-foot"><span class="meta">打卡 ' + stats.checkInDays + ' / ' + stats.elapsedDays + ' 天</span><span class="stamp-note">查看计划 ' + icon('chevronRight', 13) + '</span></span>' : '<span class="hw-foot"><span class="meta">计划不可用</span></span>') +
      '</button>';
    }
    var review = h.review;
    var actionText = h.status === 2 ? '去批阅' : h.status === 3 ? '查看批阅' : '查看详情';
    return '<button type="button" class="hw-card ' + cls + '" data-act="open-hw" data-id="' + h.id + '">' +
      '<span class="hw-head">' + RY.subjectTag(h.subject) + RY.statusTag(h.status, h.status === 1 ? '待学生提交' : RY.HOMEWORK_STATUS[h.status].label) + '<span class="time">' + esc(RY.dateLabel(h.createdAt.slice(0, 10))) + '</span></span>' +
      '<span class="hw-title">' + esc(h.title) + '</span>' +
      '<span class="hw-sub"><span>' + esc(deadlineText(h)) + '</span><span>·</span><span>' + esc(gradingLabel(h)) + '</span></span>' +
      (review ? '<span class="hw-score"><b>' + (h.gradingType === 'Percentage' ? Math.round((review.gradeValue || 0) * 100) + '%' : h.gradingType === 'CommentOnly' ? '仅评语' : String(review.gradeValue == null ? '—' : review.gradeValue)) + '</b><small>' + (h.gradingType === 'Percentage' ? '正确率' : h.gradingType === 'CommentOnly' ? '已批阅' : '/ ' + (h.maxScore || 100) + ' 分') + '</small><span class="hw-score-note">' + (h.images.length ? h.images.length + ' 张提交' : '') + '</span></span>' : '') +
      '<span class="hw-foot"><span class="meta">' + (h.images.length ? '已提交 ' + h.images.length + ' 张' : '尚未提交') + (h.studentNote ? ' · 有学生备注' : '') + '</span><span class="stamp-note">' + actionText + ' ' + icon('chevronRight', 13) + '</span></span>' +
    '</button>';
  }
  function renderHomework() {
    var hws = currentData().homework;
    var counts = hwCounts();
    var groups = { submitted: [], ongoing: [], reviewed: [] };
    hws.forEach(function (h) { groups[hwGroup(h)].push(h); });
    var filter = T.hwFilter;
    var filters = [
      { key: 'all', label: '全部' }, { key: 'submitted', label: '待批阅' }, { key: 'ongoing', label: '进行中' }, { key: 'reviewed', label: '已批阅' }
    ];
    var content = '';
    ['submitted', 'ongoing', 'reviewed'].forEach(function (g) {
      if (filter !== 'all' && filter !== g) return;
      var items = groups[g];
      if (!items.length) return;
      content += '<div class="hw-group"><div class="hw-group-title">' + hwGroupLabel(g) + '<span class="count">' + items.length + '</span></div><div class="hw-grid">' + items.map(hwCard).join('') + '</div></div>';
    });
    if (!content) content = '<div class="empty">' + ART.empty('ok') + '<h3>当前学生暂无作业</h3><p>可以新建通用作业、打卡任务或背单词计划。</p></div>';
    return '<div class="page page--wide">' +
      pageHead({ cn: '作业与批阅', en: 'HOMEWORK' }, '作业',
        '当前学生的作业与打卡进度。共同管辖学生的教师都能看到并批阅同一份作业。',
        '<span class="page-head-note">' + icon('users', 13) + esc(currentStudent().name) + ' · ' + esc(currentStudent().grade) + '</span>' +
        '<button type="button" class="btn btn--primary btn--sm" data-act="new-task">' + icon('plus', 14) + '新建任务</button>') +
      '<div class="filter-bar"><div class="chip-scroll"><div class="chips chips--nowrap">' + filters.map(function (f) {
        return '<button type="button" class="chip ' + (filter === f.key ? 'on' : '') + '" data-act="hw-filter" data-filter="' + f.key + '">' + f.label + ' <span class="n">' + counts[f.key] + '</span></button>';
      }).join('') + '</div></div></div>' +
      content +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>普通作业可直接批阅并在线批注；打卡任务查看逐人日历与照片；背单词作业查看计划、调整参数或结束指派。</span></div></section>' +
    '</div>';
  }

  function openHomeworkDetail(hwId) {
    var h = currentData().homework.find(function (x) { return x.id === hwId; });
    if (!h) return;
    var urls = photoList(h.images);
    var canReview = h.status === 2 || h.status === 3;
    function bodyHTML() {
      return '<div class="row" style="flex-wrap:wrap;gap:6px">' + RY.subjectTag(h.subject) + RY.statusTag(h.status, RY.HOMEWORK_STATUS[h.status].label) + (h.review ? '<span class="pill pill--ok">已批阅</span>' : '') + '</div>' +
        '<h2 class="card-title" style="font-size:21px;margin-top:10px">' + esc(h.title) + '</h2>' +
        '<p class="card-sub" style="margin-top:5px">' + esc(deadlineText(h)) + ' · ' + esc(gradingLabel(h)) + '</p>' +
        '<dl class="plan-facts" style="margin-top:14px"><div class="fact"><dt>学生</dt><dd>' + esc(currentStudent().name) + '</dd></div><div class="fact"><dt>提交时间</dt><dd class="mono">' + (h.submittedAt ? esc(dtLabel(h.submittedAt)) : '—') + '</dd></div><div class="fact"><dt>批阅方式</dt><dd>' + esc(gradingLabel(h)) + '</dd></div><div class="fact"><dt>图片</dt><dd class="mono">' + h.images.length + ' 张</dd></div></dl>' +
        (h.instructions ? '<div class="card card--quiet" style="margin-top:14px"><div class="field-label">作业要求</div><p style="margin-top:6px;font-size:12.5px;line-height:1.7">' + esc(h.instructions) + '</p></div>' : '') +
        (h.studentNote ? '<div class="note note--accent" style="margin-top:10px">' + icon('info', 14) + '<span><b>学生备注：</b>' + esc(h.studentNote) + '</span></div>' : '') +
        '<div class="section" style="margin-top:18px"><div class="section-head"><h3 class="section-title">学生提交</h3><span class="section-count">' + h.images.length + ' 张</span></div>' +
          (urls.length ? '<div class="submit-images">' + urls.map(function (u, i) {
            var mark = h.marksByImage && h.marksByImage[i];
            return '<button type="button" class="submit-image" data-hw-image="' + i + '"><img src="' + u + '" alt="第 ' + (i + 1) + ' 张"><span class="n">' + (i + 1) + '</span>' + (mark ? '<span style="position:absolute;right:5px;top:5px;background:var(--seal);color:#fff;border-radius:3px;font-size:8px;padding:1px 4px">' + mark + ' 批注</span>' : '') + '</button>';
          }).join('') + '</div>' : '<div class="empty" style="padding:22px">' + ART.empty('paper') + '<h3>学生还没有提交</h3><p>提交后即可在这里批阅。</p></div>') +
        '</div>' +
        (canReview ? '<div class="section" style="margin-top:18px"><div class="section-head"><h3 class="section-title">批阅</h3><span class="section-count">修改后覆盖当前结果</span></div>' +
          (h.gradingType !== 'CommentOnly' ? '<div class="grade-hero"><div><div class="field-label">' + (h.gradingType === 'Percentage' ? '正确率' : '得分') + '</div><div class="hint" style="margin-top:4px">' + (h.gradingType === 'Percentage' ? '0–100%，最多两位小数' : '满分 ' + (h.maxScore || 100) + ' 分') + '</div></div>' +
            '<div class="score-edit"><div class="score-input-wrap"><input class="input num" type="number" data-score-input min="0" max="' + (h.gradingType === 'Percentage' ? 100 : (h.maxScore || 100)) + '" step="0.01" value="' + (h.review ? (h.gradingType === 'Percentage' ? Math.round((h.review.gradeValue || 0) * 100) : h.review.gradeValue) : '') + '" placeholder="—"><span class="score-suffix">' + (h.gradingType === 'Percentage' ? '%' : '/ ' + (h.maxScore || 100)) + '</span></div></div></div>' : '') +
          '<div class="field" style="margin-top:12px"><div class="field-label">评语<span class="opt">（可选，最多 1000 字）</span></div><textarea class="textarea" data-comment-input maxlength="1000" rows="3" placeholder="写点鼓励或改进建议。">' + esc(h.review ? h.review.reviewComments : '') + '</textarea></div>' +
          '<div class="note" style="margin-top:10px">' + icon('info', 14) + '<span>批改保存与「完成批阅」是两个独立动作。完成批阅会覆盖当前结果并记录本次批阅教师与时间。</span></div>' +
        '</div>' : '') +
        (h.review ? '<div class="card card--accent" style="margin-top:16px"><div class="field-label">当前批阅结果</div><div class="row" style="align-items:baseline;margin-top:4px;gap:5px"><span class="display-num" style="font-size:34px;color:var(--accent);font-weight:600">' + (h.gradingType === 'Percentage' ? Math.round((h.review.gradeValue || 0) * 100) + '%' : h.gradingType === 'CommentOnly' ? '仅评语' : h.review.gradeValue) + '</span>' + (h.gradingType === 'Points' ? '<span class="hint">/ ' + (h.maxScore || 100) + ' 分</span>' : '') + '</div>' + (h.review.reviewComments ? '<p class="hint" style="margin-top:5px">' + esc(h.review.reviewComments) + '</p>' : '') + '</div>' : '') +
      '</div>';
    }
    var footer = '';
    if (canReview) {
      footer = '<button type="button" class="btn btn--secondary btn--fix" data-hw-anno ' + (h.images.length ? '' : 'disabled') + '>' + icon('brush', 14) + '在线批改</button>' +
        '<button type="button" class="btn btn--primary" data-hw-save>' + (h.review ? '更新批阅' : '完成批阅') + '</button>';
    } else {
      footer = '<button type="button" class="btn btn--secondary btn--block" data-close>关闭</button>';
    }
    var drawer = RY.openDrawer({
      title: h.status >= 2 ? '作业批阅' : '作业详情',
      overline: currentStudent().name + ' · ' + subjectName(h.subject),
      body: bodyHTML(),
      footer: footer,
      onMount: function (bodyEl) {
        bodyEl.querySelectorAll('[data-hw-image]').forEach(function (b) {
          b.addEventListener('click', function () { RY.openLightbox(urls, +b.dataset.hwImage, { title: h.title }); });
        });
      }
    });
    var foot = drawer.querySelector('.drawer-foot');
    var anno = foot && foot.querySelector('[data-hw-anno]');
    if (anno) anno.addEventListener('click', function () { openAnnotationEditor(h); });
    var save = foot && foot.querySelector('[data-hw-save]');
    if (save) save.addEventListener('click', function () {
      var bodyEl = drawer.querySelector('.drawer-body');
      var scoreInput = bodyEl.querySelector('[data-score-input]');
      var comment = bodyEl.querySelector('[data-comment-input]');
      var value = scoreInput ? (scoreInput.value === '' ? null : +scoreInput.value) : null;
      if (scoreInput) {
        if (value == null || !isFinite(value) || value < 0 || value > (h.gradingType === 'Percentage' ? 100 : (h.maxScore || 100))) {
          RY.toast(h.gradingType === 'Percentage' ? '请输入 0–100 的正确率' : '请输入 0–' + (h.maxScore || 100) + ' 的得分', 'bad');
          return;
        }
      }
      if (h.gradingType === 'CommentOnly') {
        if (!comment.value.trim()) { RY.toast('仅评语作业请填写评语', 'bad'); return; }
      }
      h.status = 3;
      h.review = {
        gradeValue: h.gradingType === 'Percentage' ? +(value / 100).toFixed(4) : h.gradingType === 'Points' ? value : null,
        reviewComments: comment ? comment.value.trim() : '',
        reviewedAt: '2026-10-17T19:52:00'
      };
      RY.closeDrawer();
      RY.refresh();
      RY.refreshChrome();
      RY.toast('批阅已完成 · ' + currentStudent().name, 'ok');
    });
  }

  /* ----- annotation studio ----- */
  function openAnnotationEditor(hw) {
    var images = hw.images.slice();
    if (!images.length) { RY.toast('没有可批改的图片', 'bad'); return; }
    RY.closeDrawer();
    var idx = 0;
    var tool = 'pen';
    var color = '#e0523a';
    var width = 4;
    var ops = [];
    var saved = false;
    var layer = document.createElement('div');
    layer.className = 'anno-studio';
    layer.innerHTML =
      '<header class="anno-bar">' +
        '<div class="anno-title"><span class="anno-dot"></span><b>在线批改</b><small>' + esc(hw.title) + '</small></div>' +
        '<div class="anno-sep"></div>' +
        '<div class="anno-tools" role="toolbar" aria-label="批注工具">' +
          '<button type="button" class="anno-tool on" data-anno-tool="pen" title="画笔">' + icon('brush', 15) + '<span>画笔</span></button>' +
          '<button type="button" class="anno-tool" data-anno-tool="check" title="打勾">' + icon('check', 15) + '<span>打勾</span></button>' +
          '<button type="button" class="anno-tool" data-anno-tool="text" title="文字">' + icon('edit', 15) + '<span>文字</span></button>' +
          '<div class="anno-sep"></div>' +
          '<button type="button" class="anno-color on" data-anno-color="#e0523a" style="--c:#e0523a" aria-label="红色"></button>' +
          '<button type="button" class="anno-color" data-anno-color="#2f6350" style="--c:#2f6350" aria-label="绿色"></button>' +
          '<button type="button" class="anno-color" data-anno-color="#335c8a" style="--c:#335c8a" aria-label="蓝色"></button>' +
          '<input type="range" class="anno-range" min="2" max="14" value="4" aria-label="笔触粗细">' +
          '<div class="anno-sep"></div>' +
          '<button type="button" class="anno-tool" data-anno-undo title="撤销">' + icon('undo', 15) + '</button>' +
          '<button type="button" class="anno-tool" data-anno-clear title="清空">' + icon('trash', 15) + '</button>' +
        '</div>' +
        '<button type="button" class="anno-close" data-anno-close aria-label="关闭">' + icon('close', 17) + '</button>' +
        '<button type="button" class="anno-save" data-anno-save>' + icon('check', 14) + '保存批注</button>' +
      '</header>' +
      '<div class="anno-stage"><div class="anno-paper"><img class="anno-img" alt="批改原图"><canvas class="anno-canvas"></canvas></div></div>' +
      '<footer class="anno-foot"><span class="hint">' + (images.length > 1 ? '第 1 / ' + images.length + ' 张 · ' : '') + '画笔直接在原图上批注，保存后返回作业详情</span>' +
        '<div class="anno-nav">' + (images.length > 1 ? '<button type="button" data-anno-prev aria-label="上一张">' + icon('chevronLeft', 15) + '</button><span data-anno-index>1 / ' + images.length + '</span><button type="button" data-anno-next aria-label="下一张">' + icon('chevronRight', 15) + '</button>' : '') + '</div>' +
      '</footer>';
    document.body.appendChild(layer);
    document.documentElement.style.overflow = 'hidden';
    document.body.style.overflow = 'hidden';
    var img = layer.querySelector('.anno-img');
    var canvas = layer.querySelector('.anno-canvas');
    var ctx = canvas.getContext('2d');
    var drawing = null;
    var textInput = null;
    function loadImage() {
      img.src = photoUrl(images[idx]);
      img.onload = function () {
        canvas.width = img.naturalWidth || 960;
        canvas.height = img.naturalHeight || 720;
        ops = [];
        redraw();
      };
    }
    function redraw() {
      if (!ctx) return;
      ctx.clearRect(0, 0, canvas.width, canvas.height);
      ops.forEach(function (op) {
        ctx.strokeStyle = op.color;
        ctx.fillStyle = op.color;
        ctx.lineWidth = op.w;
        ctx.lineCap = 'round';
        ctx.lineJoin = 'round';
        if (op.type === 'pen') {
          ctx.beginPath();
          op.points.forEach(function (p, i) { if (i === 0) ctx.moveTo(p.x, p.y); else ctx.lineTo(p.x, p.y); });
          ctx.stroke();
        } else if (op.type === 'check') {
          var s = 12 + op.w * 3;
          ctx.beginPath(); ctx.moveTo(op.x - s, op.y); ctx.lineTo(op.x - s * 0.35, op.y + s * 0.7); ctx.lineTo(op.x + s, op.y - s * 0.9); ctx.stroke();
        } else if (op.type === 'text') {
          ctx.font = '600 ' + (16 + op.w * 2) + 'px "PingFang SC", sans-serif';
          ctx.fillText(op.text, op.x, op.y);
        }
      });
    }
    function point(e) {
      var r = canvas.getBoundingClientRect();
      return { x: (e.clientX - r.left) * (canvas.width / r.width), y: (e.clientY - r.top) * (canvas.height / r.height) };
    }
    layer.querySelectorAll('[data-anno-tool]').forEach(function (b) {
      b.addEventListener('click', function () {
        tool = b.dataset.annoTool;
        layer.querySelectorAll('[data-anno-tool]').forEach(function (x) { x.classList.toggle('on', x === b); });
      });
    });
    layer.querySelectorAll('[data-anno-color]').forEach(function (b) {
      b.addEventListener('click', function () {
        color = b.dataset.annoColor;
        layer.querySelectorAll('[data-anno-color]').forEach(function (x) { x.classList.toggle('on', x === b); });
      });
    });
    var range = layer.querySelector('.anno-range');
    range.addEventListener('input', function () { width = +range.value; });
    canvas.addEventListener('pointerdown', function (e) {
      if (textInput) return;
      var p = point(e);
      if (tool === 'pen') {
        drawing = { type: 'pen', color: color, w: width, points: [p] };
        ops.push(drawing);
        canvas.setPointerCapture(e.pointerId);
        redraw();
      } else if (tool === 'check') {
        ops.push({ type: 'check', color: color, w: width, x: p.x, y: p.y });
        redraw();
      } else if (tool === 'text') {
        var r = canvas.getBoundingClientRect();
        textInput = document.createElement('input');
        textInput.className = 'anno-text-input';
        textInput.placeholder = '输入批注，回车确认';
        textInput.style.left = (e.clientX - r.left) + 'px';
        textInput.style.top = (e.clientY - r.top - 16) + 'px';
        layer.querySelector('.anno-paper').appendChild(textInput);
        setTimeout(function () { textInput.focus(); }, 10);
        var commit = function () {
          if (!textInput) return;
          var val = textInput.value.trim();
          if (val) { ops.push({ type: 'text', color: color, w: width, x: p.x, y: p.y, text: val }); redraw(); }
          textInput.remove(); textInput = null;
        };
        textInput.addEventListener('keydown', function (ev) {
          ev.stopPropagation();
          if (ev.key === 'Enter') commit();
          if (ev.key === 'Escape') { textInput.remove(); textInput = null; }
        });
        textInput.addEventListener('blur', commit);
      }
    });
    canvas.addEventListener('pointermove', function (e) {
      if (!drawing) return;
      drawing.points.push(point(e));
      redraw();
    });
    canvas.addEventListener('pointerup', function () { drawing = null; });
    canvas.addEventListener('pointercancel', function () { drawing = null; });
    layer.querySelector('[data-anno-undo]').addEventListener('click', function () { ops.pop(); redraw(); });
    layer.querySelector('[data-anno-clear]').addEventListener('click', function () { ops = []; redraw(); });
    var prev = layer.querySelector('[data-anno-prev]');
    var next = layer.querySelector('[data-anno-next]');
    function nav(delta) {
      if (ops.length && !saved) { RY.toast('当前图片有未保存的批注', 'bad'); return; }
      idx = (idx + delta + images.length) % images.length;
      ops = []; saved = false;
      var ix = layer.querySelector('[data-anno-index]');
      if (ix) ix.textContent = (idx + 1) + ' / ' + images.length;
      loadImage();
    }
    if (prev) prev.addEventListener('click', function () { nav(-1); });
    if (next) next.addEventListener('click', function () { nav(1); });
    function onEsc(e) {
      if (e.key === 'Escape' && !textInput) closeStudio(false);
    }
    function closeStudio(force) {
      if (!force && ops.length && !saved) {
        RY.confirmDialog({
          title: '放弃未保存的批注？',
          message: '关闭编辑器会丢弃当前图片上尚未保存的批注。',
          confirmText: '放弃并关闭', danger: true,
          onConfirm: function () { closeStudio(true); }
        });
        return;
      }
      layer.remove();
      document.removeEventListener('keydown', onEsc);
      document.documentElement.style.overflow = '';
      document.body.style.overflow = '';
    }
    layer.querySelector('[data-anno-close]').addEventListener('click', function () { closeStudio(false); });
    layer.querySelector('[data-anno-save]').addEventListener('click', function () {
      saved = true;
      hw.marks = (hw.marks || 0) + ops.length;
      hw.marksByImage = hw.marksByImage || {};
      hw.marksByImage[idx] = (hw.marksByImage[idx] || 0) + ops.length;
      layer.remove();
      document.removeEventListener('keydown', onEsc);
      document.documentElement.style.overflow = '';
      document.body.style.overflow = '';
      RY.refresh();
      RY.toast('批注已保存' + (ops.length ? '（' + ops.length + ' 处）' : ''), 'ok');
      setTimeout(function () { openHomeworkDetail(hw.id); }, 300);
    });
    document.addEventListener('keydown', onEsc);
    loadImage();
  }

  /* ----- periodic progress ----- */
  function progressCalendar(hw, studentId) {
    var prog = hw.progress.find(function (p) { return p.studentId === studentId; }) || hw.progress[0];
    var start = RY.parseDate(hw.startDate);
    var required = hw.periodDays || prog.requiredDays;
    var map = {};
    var imagesByDate = {};
    var need = prog.actualDays;
    var day = 0;
    while (need > 0 && day < required) {
      var d = RY.addDays(start, day);
      var iso = RY.ymd(d);
      if (iso !== TODAY) {
        map[iso] = 'submitted';
        var count = (day % 3 === 0 ? 2 : 1);
        imagesByDate[iso] = [];
        for (var k = 0; k < count; k++) imagesByDate[iso].push(img(3, 200 + day * 3 + k, 'checkin'));
        need--;
      }
      day++;
    }
    for (var i = 0; i < required; i++) {
      var iso2 = RY.ymd(RY.addDays(start, i));
      if (!map[iso2]) map[iso2] = 'absent';
    }
    var windowStart = RY.ymd(start);
    var windowEnd = RY.ymd(RY.addDays(start, required - 1));
    var cal = RY.buildCalendar({ year: start.getFullYear(), month: start.getMonth(), today: TODAY, stateByDate: map, windowStart: windowStart, windowEnd: windowEnd });
    cal.cells.forEach(function (cell) { if (cell && cell.iso > TODAY && cell.state === 'absent') cell.state = 'future'; });
    return { cal: cal, imagesByDate: imagesByDate, windowStart: windowStart, windowEnd: windowEnd, prog: prog };
  }
  function openPeriodicProgress(hwId) {
    var hw = currentData().homework.find(function (x) { return x.id === hwId; });
    if (!hw) return;
    var selected = hw.progress.some(function (p) { return p.studentId === T.studentId; }) ? T.studentId : hw.progress[0].studentId;
    var drawer = RY.openDrawer({ title: '打卡进度', overline: hw.title, body: '', footer: '<button type="button" class="btn btn--secondary btn--block" data-close>关闭</button>' });
    function draw() {
      var data = progressCalendar(hw, selected);
      var rows = hw.progress.map(function (p) {
        var pct = Math.min(100, Math.round(p.actualDays / p.requiredDays * 100));
        return '<button type="button" class="progress-student ' + (p.studentId === selected ? 'active' : '') + '" data-progress-student="' + p.studentId + '" style="width:100%;background:' + (p.studentId === selected ? 'var(--accent-soft)' : 'transparent') + ';border:0;border-radius:8px;text-align:left;padding:9px 8px">' +
          '<span class="name">' + esc(stuName(p.studentId)) + '</span><div class="meter-track"><i style="width:' + pct + '%"></i></div><span class="days">' + p.actualDays + ' / ' + p.requiredDays + ' 天</span><span class="pct">' + pct + '%</span>' +
        '</button>';
      }).join('');
      var calHtml = RY.calendarHTML(data.cal);
      var body = '<div class="row" style="flex-wrap:wrap;gap:6px">' + RY.subjectTag(hw.subject) + '<span class="pill">打卡任务</span><span class="pill pill--quiet">' + esc(RY.dateLabel(data.windowStart)) + ' — ' + esc(RY.dateLabel(data.windowEnd)) + '</span></div>' +
        '<h2 class="card-title" style="font-size:20px;margin-top:9px">' + esc(hw.title) + '</h2>' +
        (hw.instructions ? '<p class="card-sub" style="margin-top:4px">' + esc(hw.instructions) + '</p>' : '') +
        '<div class="section" style="margin-top:16px"><div class="section-head"><h3 class="section-title">学生进度</h3><span class="section-count">' + hw.progress.length + ' 人</span></div><div>' + rows + '</div></div>' +
        '<div class="section" style="margin-top:18px"><div class="section-head"><h3 class="section-title">' + esc(stuName(selected)) + '的打卡日历</h3><span class="section-count">' + data.prog.actualDays + ' / ' + data.prog.requiredDays + ' 天</span></div>' +
          '<div class="calendar"><div class="calendar-head"><span class="calendar-title">' + RY.monthLabel(RY.parseDate(data.windowStart).getFullYear(), RY.parseDate(data.windowStart).getMonth()) + '</span><span class="calendar-range">' + esc(data.windowStart) + ' — ' + esc(data.windowEnd) + '</span></div>' +
            '<div class="calendar-body">' + calHtml + '</div>' +
            '<div class="calendar-legend"><span><i class="legend-dot legend-dot--ok"></i>已打卡，点击看照片</span><span><i class="legend-dot"></i>未打卡</span><span><i class="legend-dot legend-dot--future"></i>未到日期</span><span><i class="legend-dot legend-dot--today"></i>今天</span></div>' +
          '</div>' +
        '</div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>打卡任务只能当天提交，教师在此只读查看日历与当天照片。点击已打卡日期查看原图。</span></div>';
      drawer.querySelector('.drawer-body').innerHTML = body;
      drawer.querySelectorAll('[data-progress-student]').forEach(function (b) {
        b.addEventListener('click', function () { selected = b.dataset.progressStudent; draw(); });
      });
      drawer.querySelectorAll('[data-cal-date]').forEach(function (b) {
        b.addEventListener('click', function () {
          var urls = photoList(data.imagesByDate[b.dataset.calDate] || []);
          if (urls.length) RY.openLightbox(urls, 0, { title: b.dataset.calDate + ' · ' + stuName(selected) });
          else RY.toast('当天没有照片', 'info');
        });
      });
    }
    draw();
  }

  /* ----- new task ----- */
  function openNewTask(initialType) {
    var type = ['normal', 'periodic', 'vocab'].indexOf(initialType) >= 0 ? initialType : 'normal';
    var selected = new Set([T.studentId]);
    var subject = ACCOUNT.subjects[0];
    var title = '', instructions = '', grading = 'Points', maxScore = 100, deadline = '', periodDays = 21, startDate = TODAY;
    var bookId = '', unitIds = [], daily = 20;
    var dialog = RY.openDialog({ title: '新建任务', subtitle: '选择学生与任务类型，逐人返回创建结果。', tall: true, body: '', footer: '' });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    function book() { return bookById(bookId); }
    function studentsWithPlan(id) { return !!(vocabFor(id).plan && vocabFor(id).plan.status === 'Active'); }
    function scopeWords() {
      var b = book();
      if (!b) return 0;
      if (!unitIds.length) return b.units.reduce(function (n, u) { return n + u.wordCount; }, 0);
      return b.units.filter(function (u) { return unitIds.indexOf(u.id) >= 0; }).reduce(function (n, u) { return n + u.wordCount; }, 0);
    }
    function draw() {
      var typeTabs = '<div class="segmented" style="width:100%"><button type="button" class="' + (type === 'normal' ? 'on' : '') + '" data-new-type="normal">通用作业</button><button type="button" class="' + (type === 'periodic' ? 'on' : '') + '" data-new-type="periodic">打卡任务</button><button type="button" class="' + (type === 'vocab' ? 'on' : '') + '" data-new-type="vocab">背单词</button></div>';
      var students = '<div class="student-cards" style="margin-top:8px">' + STUDENTS.map(function (s) {
        var blocked = type === 'vocab' && studentsWithPlan(s.id);
        return '<button type="button" class="student-check ' + (selected.has(s.id) ? 'on' : '') + ' ' + (blocked ? 'disabled' : '') + '" data-new-student="' + s.id + '" ' + (blocked ? 'disabled' : '') + '><span class="cb">' + icon('check', 11) + '</span><span class="nm">' + esc(s.name) + '</span>' + (s.isDefault ? '<span class="pill pill--quiet" style="height:17px;font-size:8px">默认</span>' : '') + (blocked ? '<span class="tag">已有计划</span>' : '') + '</button>';
      }).join('') + '</div>' + (type === 'vocab' && STUDENTS.some(function (s) { return studentsWithPlan(s.id); }) ? '<p class="hint" style="margin-top:6px">已有进行中背单词计划的学生不能重复指派，可在「单词」概览中直接调整。</p>' : '');
      var subjectField = type === 'vocab' ? '<div class="note note--accent" style="margin-top:12px">' + icon('vocab', 14) + '<span>背单词任务使用英语学科权限，不单独选择学科。</span></div>' : '<label class="field" style="margin-top:12px"><span class="field-label">学科 <span class="required">*</span></span><select class="select" data-new-subject>' + ACCOUNT.subjects.map(function (id) { return '<option value="' + id + '" ' + (id === subject ? 'selected' : '') + '>' + subjectName(id) + '</option>'; }).join('') + '</select></label>';
      var typeBody = '';
      if (type === 'normal') {
        typeBody = '<div class="form-section"><div class="form-section-head"><b>批阅方式</b><small>学生提交前可见</small></div><div class="segmented" style="width:100%"><button type="button" class="' + (grading === 'Percentage' ? 'on' : '') + '" data-new-grading="Percentage">正确率</button><button type="button" class="' + (grading === 'Points' ? 'on' : '') + '" data-new-grading="Points">分数制</button><button type="button" class="' + (grading === 'CommentOnly' ? 'on' : '') + '" data-new-grading="CommentOnly">仅评语</button></div>' +
          (grading === 'Points' ? '<div class="row" style="margin-top:10px"><span class="field-label">满分</span><input class="input input--num" style="width:100px" type="number" min="0.01" max="10000" step="0.01" value="' + maxScore + '" data-new-max><span class="hint">分</span></div>' : '') +
          '</div><div class="form-section"><div class="form-section-head"><b>截止日期</b><small>可选，截止至当日 24:00</small></div><input class="input" type="date" value="' + deadline + '" data-new-deadline min="' + TODAY + '"></div>';
      } else if (type === 'periodic') {
        typeBody = '<div class="form-section"><div class="field-grid"><label class="field"><span class="field-label">连续天数 <span class="required">*</span></span><input class="input input--num" type="number" min="1" max="365" value="' + periodDays + '" data-new-days></label><label class="field"><span class="field-label">开始日期 <span class="required">*</span></span><input class="input" type="date" min="' + TODAY + '" value="' + startDate + '" data-new-start></label></div><p class="hint" style="margin-top:7px">学生每天只能打卡一次，教师可查看逐人日历与当天照片。</p></div>';
      } else {
        var b = book();
        typeBody = '<div class="form-section"><div class="form-section-head"><b>选择词书</b><small>词库来自背单词词库</small></div><div class="book-list">' + BOOKS.map(function (bk, i) {
          return '<button type="button" class="book-option ' + (bookId === bk.id ? 'on' : '') + '" data-new-book="' + bk.id + '">' + bookCover(bk.title, i) + '<span class="book-meta"><b>' + esc(bk.title) + '</b><small>' + esc(bk.publisher) + ' · ' + bk.units.reduce(function (n, u) { return n + u.wordCount; }, 0) + ' 词</small></span><span class="check">' + icon('check', 11) + '</span></button>';
        }).join('') + '</div></div>' +
          (b ? '<div class="form-section"><div class="form-section-head"><b>单元范围</b><small>不选即整本书</small></div><div class="unit-list">' + b.units.map(function (u) {
            var order = unitIds.indexOf(u.id);
            return '<button type="button" class="unit-option ' + (order >= 0 ? 'on' : '') + '" data-new-unit="' + u.id + '"><span class="order">' + (order >= 0 ? order + 1 : '') + '</span><span>' + esc(u.title) + '</span><span class="words">' + u.wordCount + ' 词</span></button>';
          }).join('') + '</div></div>' : '') +
          '<div class="form-section"><div class="form-section-head"><b>每日新词</b><small>1–200 个</small></div><div class="row"><button type="button" class="btn btn--secondary btn--sm" data-new-daily="-5">−5</button><input class="input input--num" style="width:80px;text-align:center" type="number" min="1" max="200" value="' + daily + '" data-new-daily-input><button type="button" class="btn btn--secondary btn--sm" data-new-daily="5">+5</button><span class="hint">当前范围约 ' + scopeWords() + ' 词</span></div></div>';
      }
      bodyEl.innerHTML = '<div class="form-section">' + typeTabs + '</div>' +
        '<div class="form-section"><div class="form-section-head"><b>选择学生</b><small>' + selected.size + ' 人已选</small></div>' + students + '</div>' +
        '<div class="form-section">' + subjectField +
          '<label class="field" style="margin-top:12px"><span class="field-label">作业标题 <span class="required">*</span></span><input class="input" data-new-title maxlength="100" placeholder="' + (type === 'vocab' ? '例如：背单词 · 人教版八年级上册 U1–U3' : '例如：《二次函数》练习册 P45–47') + '" value="' + esc(title) + '"></label>' +
          '<label class="field" style="margin-top:12px"><span class="field-label">详情及要求<span class="opt">（可选）</span></span><textarea class="textarea" data-new-instructions maxlength="2000" rows="3" placeholder="例如：完成第 1–5 题，书写过程清晰。">' + esc(instructions) + '</textarea></label>' +
        '</div>' +
        typeBody +
        '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>创建前会逐人校验：已有进行中背单词计划的学生不会被重复指派；结果会逐人显示。</span></div>';
      if (footEl) {
        footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-new-cancel>取消</button><button type="button" class="btn btn--primary" data-new-create>' + icon('send', 14) + '创建任务</button>';
        footEl.querySelector('[data-new-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        footEl.querySelector('[data-new-create]').addEventListener('click', create);
      }
      bodyEl.querySelectorAll('[data-new-type]').forEach(function (b) { b.addEventListener('click', function () { type = b.dataset.newType; selected = new Set(Array.from(selected).filter(function (id) { return !(type === 'vocab' && studentsWithPlan(id)); })); draw(); }); });
      bodyEl.querySelectorAll('[data-new-student]').forEach(function (b) {
        b.addEventListener('click', function () {
          var id = b.dataset.newStudent;
          if (type === 'vocab' && studentsWithPlan(id)) { RY.toast('该学生已有进行中的背单词计划', 'bad'); return; }
          if (selected.has(id)) selected.delete(id); else selected.add(id);
          draw();
        });
      });
      var subj = bodyEl.querySelector('[data-new-subject]'); if (subj) subj.addEventListener('change', function () { subject = +subj.value; });
      var titleEl = bodyEl.querySelector('[data-new-title]'); if (titleEl) titleEl.addEventListener('input', function () { title = titleEl.value; });
      var insEl = bodyEl.querySelector('[data-new-instructions]'); if (insEl) insEl.addEventListener('input', function () { instructions = insEl.value; });
      var maxEl = bodyEl.querySelector('[data-new-max]'); if (maxEl) maxEl.addEventListener('change', function () { maxScore = +maxEl.value || 100; });
      var deadlineEl = bodyEl.querySelector('[data-new-deadline]'); if (deadlineEl) deadlineEl.addEventListener('change', function () { deadline = deadlineEl.value; });
      var daysEl = bodyEl.querySelector('[data-new-days]'); if (daysEl) daysEl.addEventListener('change', function () { periodDays = +daysEl.value || 21; });
      var startEl = bodyEl.querySelector('[data-new-start]'); if (startEl) startEl.addEventListener('change', function () { startDate = startEl.value || TODAY; });
      bodyEl.querySelectorAll('[data-new-grading]').forEach(function (b) { b.addEventListener('click', function () { grading = b.dataset.newGrading; draw(); }); });
      bodyEl.querySelectorAll('[data-new-book]').forEach(function (b) { b.addEventListener('click', function () { if (bookId !== b.dataset.newBook) { bookId = b.dataset.newBook; unitIds = []; } draw(); }); });
      bodyEl.querySelectorAll('[data-new-unit]').forEach(function (b) { b.addEventListener('click', function () { var id = b.dataset.newUnit; var i = unitIds.indexOf(id); if (i >= 0) unitIds.splice(i, 1); else unitIds.push(id); draw(); }); });
      bodyEl.querySelectorAll('[data-new-daily]').forEach(function (b) { b.addEventListener('click', function () { daily = Math.max(1, Math.min(200, daily + +b.dataset.newDaily)); draw(); }); });
      var dailyInput = bodyEl.querySelector('[data-new-daily-input]'); if (dailyInput) dailyInput.addEventListener('change', function () { daily = Math.max(1, Math.min(200, +dailyInput.value || 20)); draw(); });
    }
    function create() {
      if (!selected.size) { RY.toast('请选择学生', 'bad'); return; }
      if (type !== 'vocab' && !title.trim()) { RY.toast('请输入作业标题', 'bad'); return; }
      if (type === 'vocab' && !bookId) { RY.toast('请选择词书', 'bad'); return; }
      var results = [];
      var ids = Array.from(selected);
      ids.forEach(function (id) {
        var hasPlan = !!(vocabFor(id).plan && vocabFor(id).plan.status === 'Active');
        if (type === 'vocab' && hasPlan) {
          results.push({ id: id, status: 'hasActivePlan', msg: '已有进行中的计划，未指派' });
          return;
        }
        var d = T_DATA[id];
        if (!d) { results.push({ id: id, status: 'failed', msg: '学生数据不可用' }); return; }
        if (type === 'normal') {
          var hw = { id: 'hw-new-' + id + '-' + Date.now(), type: 'Normal', subject: subject, status: 1, title: title.trim(), createdAt: '2026-10-17T19:55:00', deadline: deadline || null, gradingType: grading, maxScore: maxScore, instructions: instructions.trim(), submittedAt: null, images: [], studentNote: '', review: null };
          d.homework.unshift(hw);
        } else if (type === 'periodic') {
          var progress = STUDENTS.filter(function (s) { return ids.indexOf(s.id) >= 0; }).map(function (s) { return { studentId: s.id, actualDays: 0, requiredDays: periodDays }; });
          var ph = { id: 'hw-periodic-' + Date.now(), type: 'PeriodicCheckIn', subject: subject, status: 2, title: title.trim(), createdAt: '2026-10-17T19:55:00', startDate: startDate, periodDays: periodDays, instructions: instructions.trim(), progress: progress };
          d.homework.unshift(ph);
        } else {
          var v = vocabFor(id);
          v.plan = { id: 'plan-new-' + id + '-' + Date.now(), bookId: bookId, bookTitle: bookById(bookId).title, unitIds: unitIds.slice(), unitNames: unitIds.length ? unitIds.map(function (u) { var un = bookById(bookId).units.find(function (x) { return x.id === u; }); return un ? un.title : u; }) : ['整本书'], dailyNewWords: daily, controller: 'Teacher', status: 'Active', startDate: TODAY, totalWords: scopeWords(), version: 1 };
          v.stats = { learnedWords: 0, totalWords: v.plan.totalWords, learningProgress: 0, checkInDays: 0, elapsedDays: 0, checkInRate: 0, previouslyLearnedWords: 0 };
          d.homework.unshift({ id: 'hw-vocab-' + id + '-' + Date.now(), type: 'VocabularyPlan', subject: 3, status: 1, title: title.trim() || '背单词 · ' + bookById(bookId).title, createdAt: '2026-10-17T19:55:00', planId: v.plan.id, instructions: instructions.trim() });
        }
        results.push({ id: id, status: 'created', msg: '已创建' });
      });
      var ok = results.filter(function (r) { return r.status === 'created'; }).length;
      bodyEl.innerHTML = '<div class="upload-success"><div class="success-seal">' + icon(ok ? 'check' : 'info', 26) + '</div><h3>' + (ok ? '已创建 ' + ok + ' 个任务' : '没有创建任务') + '</h3><p>逐人结果如下。已有计划的学生保持原计划，不会被覆盖。</p></div>' +
        '<div class="result-list" style="margin-top:16px">' + results.map(function (r) {
          var good = r.status === 'created';
          return '<div class="result-row ' + (good ? 'ok' : 'bad') + '"><span class="ic">' + icon(good ? 'check' : 'alert', 12) + '</span><span>' + esc(stuName(r.id)) + '</span><span class="why">' + (good ? '已新建' : esc(r.msg)) + '</span></div>';
        }).join('') + '</div>';
      if (footEl) {
        footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-result-again>再创建一个</button><button type="button" class="btn btn--primary" data-result-done>完成</button>';
        footEl.querySelector('[data-result-done]').addEventListener('click', function () { RY.closeDialog(); RY.refresh(); RY.refreshChrome(); });
        footEl.querySelector('[data-result-again]').addEventListener('click', function () { RY.closeDialog(); setTimeout(function () { openNewTask(); }, 220); });
      }
      RY.refreshChrome();
    }
    draw();
  }


  /* ----------------------------------------------------------------------
     Vocabulary overview
     ---------------------------------------------------------------------- */
  function stageBlock(ov) {
    var total = ov.stages.new + ov.stages.learning + ov.stages.familiar + ov.stages.mastered;
    function pct(v) { return total ? Math.round(v / total * 100) : 0; }
    return '<div class="stage-block"><div class="stage-bar">' +
        '<i class="st-new" style="flex-grow:' + Math.max(0.01, pct(ov.stages.new)) + '"></i>' +
        '<i class="st-learning" style="flex-grow:' + Math.max(0.01, pct(ov.stages.learning)) + '"></i>' +
        '<i class="st-familiar" style="flex-grow:' + Math.max(0.01, pct(ov.stages.familiar)) + '"></i>' +
        '<i class="st-mastered" style="flex-grow:' + Math.max(0.01, pct(ov.stages.mastered)) + '"></i>' +
      '</div><dl class="stage-legend">' +
        '<div><dt><i style="--c:#d9c9ad"></i>新词</dt><dd>' + ov.stages.new + '</dd></div>' +
        '<div><dt><i style="--c:#b48b57"></i>学习中</dt><dd>' + ov.stages.learning + '</dd></div>' +
        '<div><dt><i style="--c:#6d927e"></i>熟悉</dt><dd>' + ov.stages.familiar + '</dd></div>' +
        '<div><dt><i style="--c:var(--accent)"></i>掌握</dt><dd>' + ov.stages.mastered + '</dd></div>' +
      '</dl></div>';
  }
  function epCard(item) {
    function directionRow(label, d) {
      var rate = d.correctRate;
      return '<div class="ep-direction"><span>' + label + '</span><div class="bar"><i style="width:' + (rate == null ? 0 : Math.round(rate * 100)) + '%"></i></div><b>' + (rate == null ? '暂无作答' : RY.fmtPercent(rate, 0)) + '</b></div>';
    }
    return '<article class="card ep-card"><div class="ep-head"><div class="ep-word"><h4 lang="en">' + esc(item.word) + '</h4><p>' + esc(item.meaning) + '</p></div>' +
      '<div class="ep-rate"><b>错 ' + item.errorCount + ' / ' + item.attemptCount + '</b><small>错误率 ' + RY.fmtPercent(item.errorRate, 0) + '</small></div></div>' +
      '<div class="ep-directions">' + directionRow('英→中', item.englishToChinese) + directionRow('中→英', item.chineseToEnglish) + directionRow('填字母', item.fillLetters) + '</div>' +
      '<div class="ep-tags">' + item.reasons.map(function (r) { return '<span>' + (r === 'high-error-rate' ? '错误率高' : '反复遗忘') + '</span>'; }).join('') + (item.historyInsufficient ? '<span style="color:var(--warn);background:var(--warn-soft)">历史数据不足</span>' : '') + '</div>' +
      '<details class="fold" style="margin-top:10px"><summary>详细记录</summary><div class="fold-body"><p>真实作答 ' + item.attemptCount + ' 次，错误 ' + item.errorCount + ' 次；最近作答：' + (item.lastAnsweredAt ? RY.dateLabel(item.lastAnsweredAt.slice(0, 10)) : '暂无作答') + '。</p><p>真实遗忘 ' + item.recordedForgetCount + ' 次；窗口总次数：' + (item.forgetCount == null ? '未知（历史数据不足）' : item.forgetCount + ' 次') + '。</p><p>状态覆盖起点：' + esc(item.stateCoverageStart || '暂无可验证起点') + ' · 作答覆盖起点：' + esc(item.answerCoverageStart || '暂无可验证起点') + '。</p></div></details></article>';
  }
  function renderVocabulary() {
    var v = currentVocab();
    var ov = v.overview;
    var plan = v.plan;
    var stats = v.stats;
    var ep = v.ep || [];
    var perPage = 3;
    var pages = Math.max(1, Math.ceil(ep.length / perPage));
    if (T.epPage >= pages) T.epPage = 0;
    var items = ep.slice(T.epPage * perPage, T.epPage * perPage + perPage);
    var overviewCard = '<div class="card card--pad-lg"><div class="metrics-row">' +
      '<div class="metric"><div class="metric-label">系统内词汇量 · 已掌握</div><div class="metric-value display-num">' + ov.vocabularySize + '<small>词</small></div></div>' +
      '<div class="metric"><div class="metric-label">全部到期复习</div><div class="metric-value display-num" style="color:var(--accent)">' + ov.dueReviews + '<small>个</small></div></div></div>' +
      stageBlock(ov) +
      '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>新词只统计当前计划范围，其他阶段来自全部学习历史；四阶段相加不代表计划总词数，词汇量不是真实词汇量估算。</span></div>' +
      (plan ? '<p class="hint" style="margin-top:12px">当前计划：' + esc(bookTitle(plan)) + ' · 每日 ' + plan.dailyNewWords + ' 词 · 共 ' + plan.totalWords + ' 词</p>' : '<p class="hint" style="margin-top:12px">当前学生没有进行中的计划，历史统计仍保留。</p>') +
    '</div>';
    var planCard = plan ? '<div class="card plan-card"><div class="plan-book">' + bookCover(bookTitle(plan), 0) +
        '<div style="min-width:0;flex:1"><div class="plan-status">' + '<span class="pill pill--accent">' + (plan.controller === 'Teacher' ? '教师安排' : '学生自控') + '</span><span class="status status--completed status--dotless">' + (plan.status === 'Active' ? '进行中' : plan.status === 'Completed' ? '已完成' : '已结束') + '</span></div>' +
        '<h3 class="card-title" style="margin-top:7px;font-size:17px">' + esc(bookTitle(plan)) + '</h3><p class="card-sub">' + esc(planScope(plan)) + ' · 开始于 ' + esc(RY.dateLabel(plan.startDate)) + '</p></div></div>' +
      (stats ? '<div style="margin-top:14px">' + '<div class="meter"><div class="meter-head"><span>学习进度</span><b>' + stats.learnedWords + ' / ' + (plan.totalWords || stats.totalWords) + ' 词 · ' + RY.fmtPercent(stats.learningProgress, 0) + '</b></div><div class="meter-track"><i data-meter="' + Math.min(100, Math.round(stats.learningProgress * 100)) + '"></i></div></div>' +
        '<div class="meta-row" style="margin-top:10px"><span>打卡 ' + stats.checkInDays + ' / ' + stats.elapsedDays + ' 天</span><span class="sep"></span><span>打卡率 ' + RY.fmtPercent(stats.checkInRate, 0) + '</span>' + (stats.previouslyLearnedWords ? '<span class="sep"></span><span>此前计划已学 ' + stats.previouslyLearnedWords + ' 词</span>' : '') + '</div></div>' : '') +
      '<dl class="plan-facts"><div class="fact"><dt>每日新词</dt><dd>' + plan.dailyNewWords + ' 词</dd></div><div class="fact"><dt>范围</dt><dd>' + (plan.unitIds && plan.unitIds.length ? plan.unitIds.length + ' 个单元' : '整本书') + '</dd></div><div class="fact"><dt>控制方</dt><dd>' + (plan.controller === 'Teacher' ? '教师' : '学生') + '</dd></div><div class="fact"><dt>计划总词数</dt><dd class="mono">' + plan.totalWords + '</dd></div></dl>' +
      '<button type="button" class="btn btn--primary btn--block" style="margin-top:14px" data-act="open-teacher-plan">' + icon('edit', 14) + '查看 / 调整计划</button></div>'
      : '<div class="card card--quiet" style="padding:24px"><div class="empty" style="border:0;padding:18px 10px"><div class="empty-art">' + ART.empty('paper') + '</div><h3>没有进行中的计划</h3><p>在「新建任务 → 背单词」中为学生指派计划，或先在作业本新建。</p><button type="button" class="btn btn--primary btn--sm" data-act="new-vocab-task">' + icon('plus', 14) + '新建背单词任务</button></div></div>';
    var latest = v.latestFinished ? '<div class="card" style="margin-top:12px"><div class="plan-book">' + bookCover(bookTitle(v.latestFinished), 2) +
      '<div><div class="section-count">最近结束 · ' + (v.latestFinished.status === 'Completed' ? '已完成' : '已结束') + '</div><h3 class="card-title" style="font-size:14px;margin-top:2px">' + esc(bookTitle(v.latestFinished)) + '</h3><p class="card-sub">' + esc(planScope(v.latestFinished)) + ' · 每日 ' + v.latestFinished.dailyNewWords + ' 词</p></div></div></div>' : '';
    var epHtml = '<div class="section"><div class="section-head"><h3 class="section-title">易错词义</h3><span class="section-count">近 ' + (ep.length ? 30 : 30) + ' 天 · 共 ' + (v.epTotal || 0) + ' 个</span><button type="button" class="section-link" data-act="refresh-vocab">' + icon('refresh', 12) + '刷新</button></div>' +
      '<details class="fold" style="margin-bottom:10px"><summary>判定依据与数据覆盖</summary><div class="fold-body"><p>作答至少 4 次且错误率 ≥ 50%，或记录到复习→重新学习至少 2 次。覆盖来自完整学习历史，不由当前页重算。</p><p>比例为空表示暂无作答；未知遗忘显示为「未知」，不会被换算成 0。</p></div></details>' +
      (items.length ? '<div class="list-stack">' + items.map(epCard).join('') + '</div>' : '<div class="empty">' + ART.empty('search') + '<h3>暂无可分析的易错词义</h3><p>继续学习并积累作答记录后，这里会自动出现判定结果。</p></div>') +
      (ep.length > perPage ? '<div class="pagination"><span>第 ' + (T.epPage + 1) + ' 页 · 共 ' + pages + ' 页</span><div class="page-ctrl"><button type="button" data-act="ep-page" data-page="' + Math.max(0, T.epPage - 1) + '" ' + (T.epPage === 0 ? 'disabled' : '') + '>上一页</button><button type="button" data-act="ep-page" data-page="' + Math.min(pages - 1, T.epPage + 1) + '" ' + (T.epPage >= pages - 1 ? 'disabled' : '') + '>下一页</button></div></div>' : '') +
    '</div>';
    return '<div class="page page--wide">' +
      pageHead({ cn: '词汇教学', en: 'VOCABULARY' }, '单词',
        '当前学生的词汇概览、背单词计划与易错词义。统计与判定均来自学习历史。',
        '<span class="page-head-note">' + icon('users', 13) + esc(currentStudent().name) + ' · ' + esc(currentStudent().grade) + '</span>') +
      '<div class="two-col"><div>' + overviewCard + planCard + epHtml + '</div><div>' + latest +
        '<div class="card" style="margin-top:12px"><div class="field-label">教学提示</div><p class="hint" style="margin-top:8px;line-height:1.75">教师调整学生自控的计划后，控制方仍为学生；教师安排的计划可以调整、结束与撤销指派。</p></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>词汇量是系统内已掌握的词义数量；到期复习按词义卡计数。统计不写学习记录。</span></div>' +
      '</div></div></div>';
  }

  /* ----- teacher plan detail / editor ----- */
  function openTeacherPlanDetail(studentId) {
    var v = vocabFor(studentId || T.studentId);
    var plan = v.plan;
    if (!plan) { RY.toast('该学生没有进行中的背单词计划', 'info'); return; }
    var stats = v.stats;
    function bodyHTML() {
      return '<div class="plan-book">' + bookCover(bookTitle(plan), 0) + '<div style="min-width:0;flex:1"><div class="plan-status">' +
          '<span class="pill pill--accent">' + (plan.controller === 'Teacher' ? '教师控制' : '学生自控') + '</span><span class="status status--completed status--dotless">' + (plan.status === 'Active' ? '进行中' : plan.status === 'Completed' ? '已完成' : '已结束') + '</span></div>' +
          '<h2 class="card-title" style="font-size:19px;margin-top:6px">' + esc(bookTitle(plan)) + '</h2><p class="card-sub">' + esc(planScope(plan)) + ' · ' + esc(stuName(studentId || T.studentId)) + '</p></div></div>' +
        (stats ? '<div class="meter" style="margin-top:16px"><div class="meter-head"><span>学习进度</span><b>' + stats.learnedWords + ' / ' + (plan.totalWords || stats.totalWords) + ' 词 · ' + RY.fmtPercent(stats.learningProgress, 0) + '</b></div><div class="meter-track"><i data-meter="' + Math.min(100, Math.round(stats.learningProgress * 100)) + '"></i></div>' +
          '<div class="meta-row" style="margin-top:8px"><span>打卡 ' + stats.checkInDays + ' / ' + stats.elapsedDays + ' 天</span><span class="sep"></span><span>打卡率 ' + RY.fmtPercent(stats.checkInRate, 0) + '</span>' + (stats.previouslyLearnedWords ? '<span class="sep"></span><span>此前已学 ' + stats.previouslyLearnedWords + ' 词</span>' : '') + '</div></div>' : '') +
        '<dl class="plan-facts"><div class="fact"><dt>每日新词</dt><dd>' + plan.dailyNewWords + ' 词</dd></div><div class="fact"><dt>计划总词数</dt><dd class="mono">' + plan.totalWords + '</dd></div><div class="fact"><dt>开始日期</dt><dd>' + esc(RY.dateLabel(plan.startDate)) + '</dd></div><div class="fact"><dt>控制方</dt><dd>' + (plan.controller === 'Teacher' ? '教师' : '学生') + '</dd></div></dl>' +
        '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>' + (plan.controller === 'Teacher' ? '这是教师安排的计划。调整参数不会改变控制方；撤销指派会把计划交还学生。' : '这是学生自己创建的计划。教师调整后仍由学生管理，学生也可以再改。') + '</span></div>' +
        (plan.controller === 'Teacher' ? '<div style="margin-top:14px"><button type="button" class="text-link" style="color:var(--bad)" data-plan-revoke>撤销指派</button><span class="hint" style="margin-left:8px">移除作业并将计划控制权归还学生</span></div>' : '');
    }
    var dialog = RY.openDialog({
      title: '背单词计划', subtitle: stuName(studentId || T.studentId) + ' · 计划参数与真实进度', tall: false,
      body: bodyHTML(),
      footer: '<button type="button" class="btn btn--danger" data-plan-end>结束计划</button><button type="button" class="btn btn--primary" data-plan-edit>' + icon('sliders', 14) + '调整计划</button>',
      onMount: function (bodyEl, layer) {
        var revoke = bodyEl.querySelector('[data-plan-revoke]');
        if (revoke) revoke.addEventListener('click', function () {
          RY.confirmDialog({
            title: '撤销指派', message: '撤销后该背单词作业从作业本移除，计划保留并把控制权归还学生。', confirmText: '撤销指派', danger: true,
            onConfirm: function () {
              plan.controller = 'Student';
              var d = T_DATA[studentId || T.studentId];
              if (d) d.homework = d.homework.filter(function (hw) { return hw.type !== 'VocabularyPlan'; });
              RY.closeDialog();
              RY.refresh();
              RY.refreshChrome();
              RY.toast('已撤销指派，控制权已归还学生', 'ok');
            }
          });
        });
        layer.querySelector('[data-plan-edit]').addEventListener('click', function () { openTeacherPlanEditor(studentId || T.studentId); });
        layer.querySelector('[data-plan-end]').addEventListener('click', function () {
          RY.confirmDialog({
            title: '结束计划', message: '结束后不再安排新词，已学单词的复习仍会继续。', confirmText: '结束计划', danger: true,
            onConfirm: function () {
              v.latestFinished = Object.assign({}, plan, { status: 'Ended' });
              v.plan = null; v.stats = null;
              var d = T_DATA[studentId || T.studentId];
              if (d) d.homework = d.homework.filter(function (hw) { return hw.type !== 'VocabularyPlan'; });
              RY.closeDialog(); RY.refresh(); RY.refreshChrome();
              RY.toast('计划已结束', 'ok');
            }
          });
        });
      }
    });
  }
  function openTeacherPlanEditor(studentId) {
    var v = vocabFor(studentId || T.studentId);
    var plan = v.plan;
    if (!plan) return;
    var state = { bookId: plan.bookId, unitIds: (plan.unitIds || []).slice(), daily: plan.dailyNewWords };
    var b = bookById(state.bookId);
    var dialog = RY.openDialog({
      title: '调整计划', subtitle: stuName(studentId || T.studentId) + ' · 调整后不会改变计划控制方', tall: true, body: '', footer: ''
    });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    function draw() {
      b = bookById(state.bookId);
      var options = BOOKS.map(function (bk, i) {
        return '<button type="button" class="book-option ' + (state.bookId === bk.id ? 'on' : '') + '" data-tp-book="' + bk.id + '">' + bookCover(bk.title, i) + '<span class="book-meta"><b>' + esc(bk.title) + '</b><small>' + esc(bk.publisher) + '</small></span><span class="check">' + icon('check', 11) + '</span></button>';
      }).join('');
      var units = b.units.map(function (u) {
        var order = state.unitIds.indexOf(u.id);
        return '<button type="button" class="unit-option ' + (order >= 0 ? 'on' : '') + '" data-tp-unit="' + u.id + '"><span class="order">' + (order >= 0 ? order + 1 : '') + '</span><span>' + esc(u.title) + '</span><span class="words">' + u.wordCount + ' 词</span></button>';
      }).join('');
      var total = state.unitIds.length ? b.units.filter(function (u) { return state.unitIds.indexOf(u.id) >= 0; }).reduce(function (n, u) { return n + u.wordCount; }, 0) : b.units.reduce(function (n, u) { return n + u.wordCount; }, 0);
      bodyEl.innerHTML = '<div class="form-section"><div class="form-section-head"><b>词书</b><small>换书会清空当前单元选择</small></div><div class="book-list">' + options + '</div></div>' +
        '<div class="form-section"><div class="form-section-head"><b>单元范围</b><small>不选即整本书</small></div><div class="unit-list">' + units + '</div><div class="row" style="margin-top:8px"><span class="hint">' + (state.unitIds.length ? '已选 ' + state.unitIds.length + ' 个单元' : '整本书') + '</span><button type="button" class="text-link" style="margin-left:auto" data-tp-clear>清空，学整本书</button></div></div>' +
        '<div class="form-section"><div class="form-section-head"><b>每日新词</b><small>1–200 个</small></div><div class="row"><div class="stepper"><button type="button" data-tp-step="-5">−</button><input type="number" data-tp-daily min="1" max="200" value="' + state.daily + '"><button type="button" data-tp-step="5">+</button></div><div class="presets">' + [10, 20, 30, 50].map(function (n) { return '<button type="button" class="preset ' + (state.daily === n ? 'on' : '') + '" data-tp-preset="' + n + '">' + n + '</button>'; }).join('') + '</div></div><p class="f-hint">当前范围约 ' + total + ' 词。</p></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>调整不会改变控制方，也不会生成新的作业卡片。' + (plan.controller === 'Student' ? '这是学生自建的计划，调整后仍由学生管理。' : '') + '</span></div>';
      footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-tp-cancel>取消</button><button type="button" class="btn btn--primary" data-tp-save>保存调整</button>';
      bodyEl.querySelectorAll('[data-tp-book]').forEach(function (btn) { btn.addEventListener('click', function () { if (state.bookId !== btn.dataset.tpBook) { state.bookId = btn.dataset.tpBook; state.unitIds = []; } draw(); }); });
      bodyEl.querySelectorAll('[data-tp-unit]').forEach(function (btn) { btn.addEventListener('click', function () { var id = btn.dataset.tpUnit; var i = state.unitIds.indexOf(id); if (i >= 0) state.unitIds.splice(i, 1); else state.unitIds.push(id); draw(); }); });
      bodyEl.querySelectorAll('[data-tp-step]').forEach(function (btn) { btn.addEventListener('click', function () { state.daily = Math.max(1, Math.min(200, state.daily + +btn.dataset.tpStep)); draw(); }); });
      bodyEl.querySelectorAll('[data-tp-preset]').forEach(function (btn) { btn.addEventListener('click', function () { state.daily = +btn.dataset.tpPreset; draw(); }); });
      var input = bodyEl.querySelector('[data-tp-daily]'); if (input) input.addEventListener('change', function () { state.daily = Math.max(1, Math.min(200, +input.value || 20)); draw(); });
      var clear = bodyEl.querySelector('[data-tp-clear]'); if (clear) clear.addEventListener('click', function () { state.unitIds = []; draw(); });
      footEl.querySelector('[data-tp-cancel]').addEventListener('click', function () { RY.closeDialog(); });
      footEl.querySelector('[data-tp-save]').addEventListener('click', function () {
        var bnew = bookById(state.bookId);
        plan.bookId = state.bookId; plan.bookTitle = bnew.title; plan.unitIds = state.unitIds.slice(); plan.unitNames = state.unitIds.length ? state.unitIds.map(function (id) { var u = bnew.units.find(function (x) { return x.id === id; }); return u ? u.title : id; }) : ['整本书'];
        plan.totalWords = state.unitIds.length ? bnew.units.filter(function (u) { return state.unitIds.indexOf(u.id) >= 0; }).reduce(function (n, u) { return n + u.wordCount; }, 0) : bnew.units.reduce(function (n, u) { return n + u.wordCount; }, 0);
        plan.dailyNewWords = state.daily; plan.version = (plan.version || 1) + 1;
        var d = T_DATA[studentId || T.studentId];
        if (d) d.homework.forEach(function (hw) { if (hw.type === 'VocabularyPlan') hw.title = '背单词 · ' + bnew.title; });
        RY.closeDialog();
        RY.closeDialog();
        RY.refresh();
        RY.toast('计划参数已保存', 'ok');
      });
    }
    draw();
  }

  /* ----------------------------------------------------------------------
     Profile
     ---------------------------------------------------------------------- */
  function changePasswordDialog() {
    RY.openDialog({
      title: '修改密码', subtitle: '仅账号密码登录的账号可自助修改。修改后请使用新密码重新登录。',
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
      }
    });
  }
  function renderMe() {
    return '<div class="page">' +
      pageHead({ cn: '教师账号', en: 'ACCOUNT' }, '我的',
        '账号、任教科目与学生名单。切换学生会同步更新错题、作业与单词数据。',
        '<span class="page-head-note">' + icon('lock', 13) + '账号由管理员维护</span>') +
      '<div class="profile-hero"><div class="profile-identity">' + avatar('教师', { className: 'avatar--xl avatar--seal', bg: '#3f5b79', fg: '#fbf8f0' }) +
        '<div class="who"><div class="name">教师账号</div><div class="sub mono">' + esc(ACCOUNT.username) + ' · ' + (ACCOUNT.authMethod === 'Password' ? '账号密码登录' : '手机验证码登录') + '</div>' +
          '<div class="role-tag"><span class="pill pill--accent">教师</span>' + ACCOUNT.subjects.map(function (id) { return RY.subjectTag(id); }).join('') + '</div></div></div></div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">任教与学生</h2><span class="section-count">' + STUDENTS.length + ' 名学生</span></div>' +
        '<div class="profile-rows">' + STUDENTS.map(function (s) {
          return '<div class="kid-row">' + avatar(s.name, { className: 'avatar--sm' }) + '<div class="who"><b>' + esc(s.name) + (s.isDefault ? '<span class="badge">默认</span>' : '') + (s.id === T.studentId ? '<span class="badge" style="background:var(--surface-3);color:var(--ink-3)">当前</span>' : '') + '</b><small>' + esc(s.gradeFull || s.grade) + (T_DATA[s.id] ? ' · 错题 ' + T_DATA[s.id].mistakes.length + ' 道' : '') + '</small></div>' + (s.id === T.studentId ? '<span style="color:var(--accent)">' + icon('check', 16) + '</span>' : '<button type="button" class="text-link" data-act="switch-to-teacher-student" data-id="' + s.id + '">切换</button>') + '</div>';
        }).join('') + '</div><p class="hint" style="margin-top:8px">学生名单由管理员维护。切换学生会影响错题本、作业与单词数据；待审核队列始终覆盖全部学生。</p>' +
      '</div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">账号设置</h2></div><div class="profile-rows">' +
        (ACCOUNT.authMethod === 'Password' ? '<button type="button" class="profile-row" data-act="change-password"><span class="ic">' + icon('lock', 15) + '</span><span class="label">修改密码<small>账号密码登录方式</small></span>' + icon('chevronRight', 14, 'chev') + '</button>' : '') +
        '<button type="button" class="profile-row profile-row--danger" data-act="logout"><span class="ic">' + icon('logout', 15) + '</span><span class="label">退出登录</span>' + icon('chevronRight', 14, 'chev') + '</button>' +
      '</div></div>' +
      '<div class="section"><div class="proto-card"><div class="proto-label">Prototype only · 演示入口</div><div class="proto-links">' +
        '<a class="proto-link" href="index.html">设计说明</a>' +
        '<button type="button" class="proto-link" data-act="demo-login">登录页</button>' +
        '<a class="proto-link" href="parent.html">家长端</a>' +
        '<a class="proto-link" href="assistant.html">助教端</a>' +
      '</div><p class="hint" style="margin-top:9px">这些入口只用于走查原型，不属于教师端产品功能。</p></div></div>' +
    '</div>';
  }

  /* ----------------------------------------------------------------------
     Actions & boot
     ---------------------------------------------------------------------- */
  var actions = {
    'review-subject': function (el) { T.reviewSubj = +el.dataset.subject; T.selectedReviewId = null; RY.refresh(); },
    'open-review': function (el) {
      var id = el.dataset.id;
      if (window.matchMedia('(min-width: 1100px)').matches) {
        T.selectedReviewId = id; T.reviewImageIndex = 0; RY.refresh();
      } else {
        T.reviewImageIndex = 0; openReviewDrawer(id);
      }
    },
    'review-confirm': function (el) { confirmReview(el.dataset.id); },
    'review-return': function (el) { returnReview(el.dataset.id); },
    'review-reanalyze': function (el) { openReviewReanalyze(el.dataset.id); },
    'teacher-mistake-subject': function (el) { T.mistakeSubj = +el.dataset.subject; RY.refresh(); },
    'open-teacher-mistake': function (el) { openTeacherMistake(el.dataset.id); },
    'teacher-mistake-reanalyze': function (el) { reanalyzeMistake(el.dataset.id); },
    'hw-filter': function (el) { T.hwFilter = el.dataset.filter || 'all'; RY.refresh(); },
    'new-task': function () { openNewTask(); },
    'new-vocab-task': function () { openNewTask('vocab'); },
    'open-hw': function (el) { openHomeworkDetail(el.dataset.id); },
    'open-progress': function (el) { openPeriodicProgress(el.dataset.id); },
    'open-hw-vocab': function () { openTeacherPlanDetail(T.studentId); },
    'open-teacher-plan': function () { openTeacherPlanDetail(T.studentId); },
    'ep-page': function (el) { T.epPage = +el.dataset.page; RY.refresh(); },
    'refresh-vocab': function () { RY.refresh(); RY.toast('已刷新词汇概览', 'ok'); },
    'switch-to-teacher-student': function (el) {
      var s = STUDENTS.find(function (x) { return x.id === el.dataset.id; });
      if (!s) return;
      T.studentId = s.id;
      T.mistakeSubj = ACCOUNT.subjects[0]; T.hwFilter = 'all'; T.epPage = 0;
      RY.refreshChrome(); RY.refresh();
      RY.toast('已切换到 ' + s.name, 'info');
    },
    'change-password': function () { changePasswordDialog(); },
    'logout': function () { RY.showAuth(); },
    'demo-login': function () { RY.showAuth(); }
  };
  function afterRender(view) {
    view.querySelectorAll('[data-meter]').forEach(function (el) {
      var target = el.dataset.meter + '%';
      el.style.width = '0%';
      requestAnimationFrame(function () { el.style.width = target; });
    });
    if (RY.state.tab === 'review') {
      var stage = view.querySelector('.review-stage');
      var item = QUEUE.find(function (q) { return q.id === T.selectedReviewId; }) || queueForSubject()[0];
      if (stage && item) {
        var root = stage.querySelector('.review-pane');
        if (root) bindReviewMedia(root, item, photoList(item.images));
      }
    }
  }
  function renderTab(tab) {
    if (tab === 'review') return renderReview();
    if (tab === 'mistakes') return renderMistakes();
    if (tab === 'homework') return renderHomework();
    if (tab === 'vocab') return renderVocabulary();
    if (tab === 'me') return renderMe();
    return renderReview();
  }
  function onDemo(key) {
    if (key === 'login') { RY.showAuth(); return; }
    if (key === 'review') {
      RY.go('review');
      setTimeout(function () { var q = queueForSubject()[0]; if (q) { T.reviewImageIndex = 0; openReviewDrawer(q.id); } }, 250);
      return;
    }
    if (key === 'grade') {
      RY.go('homework');
      setTimeout(function () { var h = currentData().homework.find(function (x) { return x.type === 'Normal' && x.status === 2; }); if (h) openHomeworkDetail(h.id); }, 250);
      return;
    }
    if (key === 'new-task') { RY.go('homework'); setTimeout(function () { openNewTask(); }, 250); return; }
    if (key === 'progress') {
      RY.go('homework');
      setTimeout(function () { var h = currentData().homework.find(function (x) { return x.type === 'PeriodicCheckIn'; }); if (h) openPeriodicProgress(h.id); }, 250);
      return;
    }
    if (key === 'annotation') {
      RY.go('homework');
      setTimeout(function () { var h = currentData().homework.find(function (x) { return x.type === 'Normal' && x.images.length; }); if (h) openAnnotationEditor(h); }, 250);
      return;
    }
    if (key === 'plan') { RY.go('vocab'); setTimeout(function () { openTeacherPlanDetail(T.studentId); }, 250); return; }
    if (key === 'mistake') { RY.go('mistakes'); return; }
  }
  function hwSubmittedCount() {
    return currentData().homework.filter(function (h) { return h.type === 'Normal' && h.status === 2; }).length;
  }

  RY.init({
    role: 'teacher', roleName: '教师端', roleEn: 'TEACHER',
    userName: '教师', userSubtitle: '数学 / 英语', accountColor: '#3f5b79',
    students: STUDENTS, currentStudent: currentStudent,
    setStudent: function (s) {
      T.studentId = s.id;
      T.mistakeSubj = ACCOUNT.subjects[0];
      T.hwFilter = 'all'; T.epPage = 0;
    },
    canSetDefault: true, defaultHint: '设为默认后，下次登录会优先选中这名学生。',
    defaultTab: 'review',
    tabs: [
      { id: 'review', label: '审核', icon: 'review' },
      { id: 'mistakes', label: '错题', icon: 'mistake' },
      { id: 'homework', label: '作业', icon: 'homework' },
      { id: 'vocab', label: '单词', icon: 'vocab' },
      { id: 'me', label: '我的', icon: 'me' }
    ],
    badge: function (tab) {
      if (tab === 'review') return QUEUE.length || null;
      if (tab === 'homework') return hwSubmittedCount() || null;
      return null;
    },
    primaryActionFor: function (tab) { return tab === 'homework' ? { act: 'new-task', icon: 'plus', label: '新建任务' } : null; },
    login: {
      title: '教师工作台',
      subtitle: '仅限已授权教师账号。登录后可审核错题、布置与批阅作业。',
      helper: '使用管理员分配的教师账号登录。',
      smsHelper: '仅限已加入教师名单的手机号。<br>登录即表示同意《用户协议》和《隐私政策》。',
      quote: '让每一次批改，\n都成为下一次教学的线索。',
      quoteSub: '若愚智库 · 教师端',
      overline: '教师端 · TEACHER'
    },
    demoLinks: [
      { key: 'review', label: '审核详情', icon: 'review', tag: 'REVIEW' },
      { key: 'grade', label: '普通作业批阅', icon: 'homework', tag: 'GRADE' },
      { key: 'annotation', label: '在线批改', icon: 'brush', tag: 'ANNOTATE' },
      { key: 'progress', label: '打卡任务进度', icon: 'calendarCheck', tag: 'PROGRESS' },
      { key: 'new-task', label: '新建任务', icon: 'plus', tag: 'CREATE' },
      { key: 'plan', label: '背单词计划', icon: 'vocab', tag: 'PLAN' },
      { key: 'mistake', label: '错题本', icon: 'mistake', tag: 'MISTAKES' },
      { key: 'login', label: '登录页', icon: 'lock', tag: 'AUTH' }
    ],
    actions: actions, onDemo: onDemo, renderTab: renderTab, afterRender: afterRender
  });

  if (new URLSearchParams(location.search).get('from') === 'sso') {
    RY.go('review');
    setTimeout(function () { RY.toast('已通过家长端 SSO 进入教师端（演示）', 'ok'); }, 500);
  }
  document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && !document.querySelector('.layer.open') && document.querySelector('.anno-studio')) {
      /* handled by studio */
    }
  });
})();
