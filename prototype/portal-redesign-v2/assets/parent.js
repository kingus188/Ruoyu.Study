/* ==========================================================================
   若愚智库 · 家长端 / FAMILY PORTAL
   Grounded in user_portal: records / mistakes / homework / vocabulary / account.
   Prototype data only. No backend calls.
   ========================================================================== */
(function () {
  'use strict';

  var $ = RY.$, $$ = RY.$$, esc = RY.esc, icon = RY.icon, avatar = RY.avatar;
  var TODAY = RY.DEMO_TODAY;

  /* ----------------------------------------------------------------------
     Demo data
     ---------------------------------------------------------------------- */
  var STUDENTS = [
    { id: 'stu-cy', name: '陈若愚', grade: '初二', gradeFull: '初中二年级', isDefault: true, subjects: [2, 3, 4] },
    { id: 'stu-cx', name: '陈若曦', grade: '五年级', gradeFull: '小学五年级', isDefault: false, subjects: [2, 3] }
  ];

  function img(subject, seed, kind) {
    return { subject: subject, seed: seed, kind: kind || 'paper' };
  }
  function photoUrl(im) {
    if (!im) return '';
    if (im.url) return im.url;
    return ART.paper({ subject: im.subject == null ? 0 : im.subject, seed: im.seed, kind: im.kind || 'paper' });
  }
  function photoList(images) { return (images || []).map(photoUrl); }

  function buildCheckin(start, days, submittedDates) {
    var submissions = [];
    var startDate = RY.parseDate(start);
    for (var i = 0; i < days; i++) {
      var d = RY.addDays(startDate, i);
      var iso = RY.ymd(d);
      var ok = submittedDates.indexOf(iso) >= 0;
      var images = ok ? [img(3, 40 + i * 3, 'checkin'), img(3, 41 + i * 3, 'checkin')].slice(0, i % 3 === 0 ? 2 : 1) : [];
      submissions.push({ date: iso, status: ok ? 'submitted' : 'absent', images: images, imageCount: images.length });
    }
    return { requiredDays: days, windowStart: start, windowEnd: RY.ymd(RY.addDays(startDate, days - 1)), submissions: submissions };
  }

  var DATA = {
    account: { username: '138****6621', authMethod: 'Password', isTeacher: true },
    students: STUDENTS,
    byStudent: {
      'stu-cy': {
        records: [
          { id: 'r-2417', status: 'processing', createdAt: '2026-10-17T10:24:00', images: [img(0, 11), img(0, 12), img(0, 13)] },
          { id: 'r-2416', status: 'under_review', createdAt: '2026-10-17T09:50:00', images: [img(0, 21), img(0, 22)] },
          { id: 'r-2414', status: 'returned', createdAt: '2026-10-16T16:40:00', images: [img(0, 31), img(0, 32)], returnReason: '第 2 张图片题干缺失，请补拍完整题目后再次提交。' },
          { id: 'r-2412', status: 'failed', createdAt: '2026-10-16T08:12:00', images: [img(0, 41)] }
        ],
        mistakes: [
          { id: 'm-101', subject: 2, grade: '初二', createdAt: '2026-10-17T09:24:00', rootCause: '配方时漏掉一次项系数一半的平方，导致顶点坐标计算错误。', images: [img(2, 2, 'mistake'), img(2, 5, 'mistake')] },
          { id: 'm-102', subject: 2, grade: '初二', createdAt: '2026-10-15T17:02:00', rootCause: '用「边边角」判定三角形全等；SSA 不能作为三角形全等的条件。', images: [img(2, 8, 'mistake')] },
          { id: 'm-103', subject: 3, grade: '初二', createdAt: '2026-10-16T20:10:00', rootCause: 'since 引导时间状语，主句误用一般过去时，应使用现在完成时。', images: [img(3, 4, 'mistake')] },
          { id: 'm-104', subject: 3, grade: '初二', createdAt: '2026-10-14T18:32:00', rootCause: '推断题过度引申，原文只支持较弱的结论，不能选绝对化选项。', images: [img(3, 9, 'mistake'), img(3, 10, 'mistake')] },
          { id: 'm-105', subject: 4, grade: '初二', createdAt: '2026-10-13T20:04:00', rootCause: '漂浮时误判浮力大于重力，忽略二力平衡：F浮 = G。', images: [img(4, 3, 'mistake')] },
          { id: 'm-106', subject: 4, grade: '初二', createdAt: '2026-10-10T19:20:00', rootCause: '滑动变阻器阻值变化方向判断反了，导致电流变化趋势判断相反。', images: [img(4, 6, 'mistake')] }
        ],
        homework: [
          {
            id: 'h-201', type: 'Normal', subject: 2, status: 1, title: '《二次函数》练习册 P45–47',
            createdAt: '2026-10-16T16:00:00', deadline: '2026-10-18', gradingType: 'Points', maxScore: 100,
            instructions: '完成 P45–47 全部习题，书写过程清晰；最后一题请写出配方步骤。',
            images: [], comments: '', review: null
          },
          {
            id: 'h-202', type: 'Normal', subject: 2, status: 2, title: '一元二次方程 · 周测订正',
            createdAt: '2026-10-14T19:00:00', deadline: '2026-10-17', gradingType: 'Percentage',
            instructions: '订正周测第 6、9、12 题，写清错因和完整过程。',
            submittedAt: '2026-10-16T20:14:00', images: [img(2, 12, 'paper'), img(2, 13, 'paper'), img(2, 14, 'paper')],
            comments: '第 6 题步骤不太确定，麻烦老师重点看一下。', review: null
          },
          {
            id: 'h-203', type: 'Normal', subject: 3, status: 3, title: 'Unit 3 单元测',
            createdAt: '2026-10-10T10:00:00', deadline: '2026-10-13', gradingType: 'Percentage',
            instructions: '完成 Unit 3 单元测，阅读部分限时 25 分钟。',
            submittedAt: '2026-10-12T19:42:00', images: [img(3, 15, 'paper'), img(3, 16, 'paper'), img(3, 17, 'paper'), img(3, 18, 'paper')],
            comments: '', review: { gradeValue: 0.86, reviewComments: '基础题很稳，阅读第 3 篇注意先定位再推断。', reviewedAt: '2026-10-14T09:12:00', gradingType: 'Percentage' }
          },
          {
            id: 'h-204', type: 'PeriodicCheckIn', subject: 3, status: 2, title: '英语晨读 · 21 天打卡',
            createdAt: '2026-09-30T10:00:00', startDate: '2026-10-01', periodDays: 21,
            instructions: '每天朗读 15 分钟，并拍摄当天朗读记录。',
            calendar: buildCheckin('2026-10-01', 21, ['2026-10-01', '2026-10-02', '2026-10-03', '2026-10-04', '2026-10-05', '2026-10-06', '2026-10-08', '2026-10-09', '2026-10-10', '2026-10-12', '2026-10-13', '2026-10-14', '2026-10-16'])
          },
          {
            id: 'h-205', type: 'VocabularyPlan', subject: 3, status: 1, title: '背单词 · 人教版八年级上册 U1–U3',
            createdAt: '2026-09-28T08:00:00', planId: 'plan-77',
            planStats: { status: 'Active', controller: 'Teacher', learnedWords: 66, totalWords: 156, learningProgress: 0.423, checkInDays: 15, elapsedDays: 19, checkInRate: 0.789, previouslyLearnedWords: 12, dailyNewWords: 20 },
            instructions: '每天完成当日新词与范围内复习。'
          }
        ],
        vocab: {
          catalog: [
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
          ],
          plan: {
            id: 'plan-77', bookId: 'b1', bookTitle: '人教版八年级上册', unitIds: ['b1u1', 'b1u2', 'b1u3'],
            unitNames: ['Unit 1', 'Unit 2', 'Unit 3'], dailyNewWords: 20, controller: 'Teacher', status: 'Active',
            startDate: '2026-09-28', totalWords: 156, version: 4, teacherAdjustedAt: '2026-10-16T09:20:00'
          },
          latestFinished: {
            id: 'plan-70', bookId: 'b2', bookTitle: '中考英语核心词汇', unitIds: [], unitNames: ['整本书'],
            dailyNewWords: 15, controller: 'Student', status: 'Completed', startDate: '2026-06-01', totalWords: 326, version: 3
          },
          today: {
            newWords: { target: 20, learned: 18 },
            review: { inScopeRequired: 12, inScopeCompleted: 11, allDue: 31 },
            dayCompleted: false, canLearnExtra: false, teacherAdjustedAt: '2026-10-16T09:20:00'
          },
          overview: {
            vocabularySize: 486, dueReviews: 31,
            stages: { new: 90, learning: 58, familiar: 132, mastered: 486 }
          },
          errorProne: {
            windowDays: 30, total: 4, page: 1, size: 3, historyInsufficient: false,
            thresholds: { minimumAttempts: 4, errorRateThreshold: 0.5, minimumForgetCount: 2 },
            items: [
              { wordKey: 'accomplish', meaningKey: 'v. 完成；实现', word: 'accomplish', meaning: 'v. 完成；实现', attemptCount: 9, errorCount: 6, errorRate: 0.667, lastAnsweredAt: '2026-10-16T20:10:00', englishToChinese: { attempts: 4, errors: 2, correctRate: 0.5 }, chineseToEnglish: { attempts: 3, errors: 2, correctRate: 0.333 }, fillLetters: { attempts: 2, errors: 2, correctRate: 0 }, recordedForgetCount: 2, forgetCount: 3, reasons: ['high-error-rate', 'recorded-forgetting'], historyInsufficient: false, stateCoverageStart: '2026-07-20', answerCoverageStart: '2026-07-20' },
              { wordKey: 'maintain', meaningKey: 'v. 保持；维护', word: 'maintain', meaning: 'v. 保持；维护', attemptCount: 6, errorCount: 4, errorRate: 0.667, lastAnsweredAt: '2026-10-15T19:22:00', englishToChinese: { attempts: 2, errors: 1, correctRate: 0.5 }, chineseToEnglish: { attempts: 2, errors: 2, correctRate: 0 }, fillLetters: { attempts: 2, errors: 1, correctRate: 0.5 }, recordedForgetCount: 1, forgetCount: null, reasons: ['high-error-rate'], historyInsufficient: true, stateCoverageStart: '2026-09-01', answerCoverageStart: '2026-09-15' },
              { wordKey: 'library', meaningKey: 'n. 图书馆；藏书', word: 'library', meaning: 'n. 图书馆；藏书', attemptCount: 5, errorCount: 3, errorRate: 0.6, lastAnsweredAt: '2026-10-14T18:40:00', englishToChinese: { attempts: 3, errors: 1, correctRate: 0.667 }, chineseToEnglish: { attempts: 1, errors: 1, correctRate: 0 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, recordedForgetCount: 1, forgetCount: 2, reasons: ['high-error-rate', 'recorded-forgetting'], historyInsufficient: false, stateCoverageStart: '2026-07-20', answerCoverageStart: '2026-07-20' },
              { wordKey: 'participate', meaningKey: 'v. 参加；参与', word: 'participate', meaning: 'v. 参加；参与', attemptCount: 4, errorCount: 2, errorRate: 0.5, lastAnsweredAt: '2026-10-12T20:02:00', englishToChinese: { attempts: 1, errors: 0, correctRate: 1 }, chineseToEnglish: { attempts: 2, errors: 1, correctRate: 0.5 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, recordedForgetCount: 0, forgetCount: 0, reasons: ['high-error-rate'], historyInsufficient: false, stateCoverageStart: '2026-07-20', answerCoverageStart: '2026-07-20' }
            ]
          }
        }
      },
      'stu-cx': {
        records: [
          { id: 'r-2321', status: 'processing', createdAt: '2026-10-17T08:30:00', images: [img(0, 51), img(0, 52)] }
        ],
        mistakes: [
          { id: 'm-201', subject: 2, grade: '五年级', createdAt: '2026-10-16T19:10:00', rootCause: '异分母分数相加未通分，直接分子、分母分别相加。', images: [img(2, 21, 'mistake')] },
          { id: 'm-202', subject: 3, grade: '五年级', createdAt: '2026-10-12T17:40:00', rootCause: 'Wednesday 拼写漏掉第一个 d，发音与拼写没有对应起来。', images: [img(3, 22, 'mistake')] }
        ],
        homework: [
          {
            id: 'h-301', type: 'Normal', subject: 2, status: 1, title: '分数加减法 · 每日一练',
            createdAt: '2026-10-16T17:00:00', deadline: '2026-10-18', gradingType: 'Points', maxScore: 100,
            instructions: '完成第 1–10 题，注意异分母分数先通分。', images: [], comments: '', review: null
          },
          {
            id: 'h-302', type: 'PeriodicCheckIn', subject: 3, status: 2, title: '英语朗读 · 14 天打卡',
            createdAt: '2026-10-09T10:00:00', startDate: '2026-10-10', periodDays: 14,
            instructions: '每天朗读课文 10 分钟，上传一张朗读记录。',
            calendar: buildCheckin('2026-10-10', 14, ['2026-10-10', '2026-10-11', '2026-10-12', '2026-10-14', '2026-10-15'])
          }
        ],
        vocab: {
          catalog: [
            { id: 'b4', title: '人教版五年级上册', category: '小学', level: '小学', grade: '五年级', publisher: '人民教育出版社', units: [
              { id: 'b4u1', title: 'Unit 1 What\'s he like?', wordCount: 34 },
              { id: 'b4u2', title: 'Unit 2 My week', wordCount: 31 },
              { id: 'b4u3', title: 'Unit 3 What would you like?', wordCount: 29 },
              { id: 'b4u4', title: 'Unit 4 What can you do?', wordCount: 33 }
            ] },
            { id: 'b5', title: '小学英语高频词', category: '小学', level: '小学', grade: '五年级', publisher: '若愚教研', units: [
              { id: 'b5u1', title: '校园与日常', wordCount: 80 },
              { id: 'b5u2', title: '家庭与朋友', wordCount: 76 }
            ] }
          ],
          plan: null,
          latestFinished: null,
          today: null,
          freeReviewDue: 7,
          overview: { vocabularySize: 98, dueReviews: 7, stages: { new: 0, learning: 8, familiar: 12, mastered: 98 } },
          errorProne: {
            windowDays: 30, total: 2, page: 1, size: 3, historyInsufficient: true,
            thresholds: { minimumAttempts: 4, errorRateThreshold: 0.5, minimumForgetCount: 2 },
            items: [
              { wordKey: 'Wednesday', meaningKey: 'n. 星期三', word: 'Wednesday', meaning: 'n. 星期三', attemptCount: 5, errorCount: 3, errorRate: 0.6, lastAnsweredAt: '2026-10-15T18:20:00', englishToChinese: { attempts: 1, errors: 0, correctRate: 1 }, chineseToEnglish: { attempts: 2, errors: 1, correctRate: 0.5 }, fillLetters: { attempts: 2, errors: 2, correctRate: 0 }, recordedForgetCount: 1, forgetCount: null, reasons: ['high-error-rate'], historyInsufficient: true, stateCoverageStart: '2026-09-01', answerCoverageStart: '2026-09-15' },
              { wordKey: 'fraction', meaningKey: 'n. 分数', word: 'fraction', meaning: 'n. 分数', attemptCount: 4, errorCount: 2, errorRate: 0.5, lastAnsweredAt: '2026-10-13T17:10:00', englishToChinese: { attempts: 2, errors: 1, correctRate: 0.5 }, chineseToEnglish: { attempts: 1, errors: 0, correctRate: 1 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, recordedForgetCount: 0, forgetCount: null, reasons: ['high-error-rate'], historyInsufficient: true }
            ]
          }
        }
      }
    }
  };

  /* question pool used by the daily learning / free review prototype */
  var QUESTION_POOL = [
    { direction: 'EnglishToChinese', kind: 'New', prompt: 'accomplish', word: 'accomplish', meaning: 'v. 完成；实现', options: ['完成；实现', '放弃；取消', '怀疑；猜测', '重复；复制'], correct: 0 },
    { direction: 'ChineseToEnglish', kind: 'Review', prompt: '庆祝；庆贺', word: 'celebrate', meaning: 'v. 庆祝', options: ['celebrate', 'calculate', 'concentrate', 'separate'], correct: 0 },
    { direction: 'FillLetters', kind: 'Extra', prompt: '图书馆；藏书', word: 'library', meaning: 'n. 图书馆；藏书', pattern: [null, 'i', 'b', 'r', null, 'r', 'y'], blanks: [0, 4] },
    { direction: 'EnglishToChinese', kind: 'Review', prompt: 'maintain', word: 'maintain', meaning: 'v. 保持；维护', options: ['保持；维护', '制造；生产', '提到；说起', '减少；降低'], correct: 0 },
    { direction: 'ChineseToEnglish', kind: 'New', prompt: '环境；周边', word: 'environment', meaning: 'n. 环境', options: ['environment', 'equipment', 'experience', 'expression'], correct: 0 },
    { direction: 'FillLetters', kind: 'Review', prompt: '知识；学问', word: 'knowledge', meaning: 'n. 知识；学问', pattern: ['k', 'n', 'o', null, 'l', 'e', 'd', 'g', 'e'], blanks: [3] }
  ];

  /* ----------------------------------------------------------------------
     UI state
     ---------------------------------------------------------------------- */
  var UI = {
    mistakeSubject: 2,
    mistakeGrade: 'all',
    homeworkFilter: 'all',
    recordFilter: 'all',
    quiz: null,
    epPage: 0,
    uploadDraft: []
  };

  function currentStudent() {
    var id = UI.studentId;
    return STUDENTS.find(function (s) { return s.id === id; }) || STUDENTS[0];
  }
  function currentData() { return DATA.byStudent[currentStudent().id]; }
  function openSubjects() { return currentStudent().subjects || []; }
  function ensureSubject() {
    var subs = openSubjects();
    if (subs.indexOf(UI.mistakeSubject) < 0) UI.mistakeSubject = subs[0] || 2;
  }

  /* ----------------------------------------------------------------------
     Small view helpers
     ---------------------------------------------------------------------- */
  function pageHead(overline, title, sub, side) {
    return '<header class="page-head"><div class="page-head-main">' +
      '<div class="eyebrow"><span class="cn">' + overline.cn + '</span><span>' + overline.en + '</span></div>' +
      '<h1 class="page-title">' + title + '</h1>' +
      (sub ? '<p class="page-sub">' + sub + '</p>' : '') +
      '</div>' + (side ? '<div class="page-side">' + side + '</div>' : '') + '</header>';
  }
  function emptyBox(kind, title, desc, action) {
    return '<div class="empty">' + ART.empty(kind) + '<h3>' + esc(title) + '</h3>' +
      (desc ? '<p>' + esc(desc) + '</p>' : '') + (action || '') + '</div>';
  }
  function statusHint(status) {
    return (RY.UPLOAD_STATUS[status] || {}).hint || '';
  }
  function statusLabel(status) {
    return (RY.UPLOAD_STATUS[status] || {}).label || status;
  }
  function dtLabel(iso) {
    if (!iso) return '';
    var date = iso.slice(0, 10);
    var time = iso.slice(11, 16);
    return RY.dateLabel(date) + (time ? ' ' + time : '');
  }
  function dayLabel(iso) {
    var d = RY.parseDate(iso);
    return d.getDate() + ' 日';
  }
  function isTeacherControlled(plan) { return plan && plan.controller === 'Teacher'; }
  function allPhotos(record) { return photoList(record.images); }
  function modeLabel(mode) { return mode === 'new' ? '新词' : mode === 'review' ? '复习' : '加练'; }
  function planScope(plan) {
    if (!plan) return '';
    if (!plan.unitIds || plan.unitIds.length === 0) return '整本书';
    return plan.unitNames && plan.unitNames.length ? plan.unitNames.join(' · ') : (plan.unitIds.length + ' 个单元');
  }
  function bookById(id, catalog) {
    return (catalog || currentData().vocab.catalog).find(function (b) { return b.id === id; });
  }
  function bookTitle(plan) {
    if (!plan) return '';
    return plan.bookTitle || (bookById(plan.bookId) || {}).title || '词书';
  }
  function coverLines(title) {
    var t = String(title || '词书').replace(/^人教版/, '').replace(/[（(].*?[)）]/g, '').replace(/\s/g, '');
    if (/核心/.test(t)) t = '核心词汇';
    else if (/新概念/.test(t)) t = '新概念';
    else if (/高频/.test(t)) t = '高频词';
    else if (/年级/.test(t) && /册$/.test(t)) t = t.replace(/^(.*?年级)(.*)$/, '$1$2');
    else t = t.slice(0, 6);
    if (t.length <= 3) return esc(t);
    var mid = t.length === 4 ? 2 : 3;
    return esc(t.slice(0, mid)) + '<br>' + esc(t.slice(mid));
  }
  function bookCover(title, idx) {
    var n = (idx || 0) % 4;
    return '<span class="book-cover book-cover--' + (n + 1) + '"><small>RUOYU · VOCAB</small><span>' + coverLines(title) + '</span></span>';
  }
  function meter(label, value, total, opts) {
    var o = opts || {};
    var pct = total > 0 ? Math.min(100, Math.round(value / total * 100)) : 100;
    return '<div class="meter"><div class="meter-head"><span>' + esc(label) + '</span><b>' + value + ' / ' + total + (o.suffix || '') + '</b></div>' +
      '<div class="meter-track ' + (o.tone ? 'meter-track--' + o.tone : '') + '"><i data-meter="' + pct + '"></i></div></div>';
  }
  function progressHTML(value, total, tone) {
    var pct = total > 0 ? Math.min(100, Math.round(value / total * 100)) : 0;
    return '<div class="meter-track ' + (tone ? 'meter-track--' + tone : '') + '"><i data-meter="' + pct + '"></i></div>';
  }

  /* ----------------------------------------------------------------------
     Records
     ---------------------------------------------------------------------- */
  function recordActionCount() {
    var d = currentData();
    return d.records.filter(function (r) { return r.status === 'failed' || r.status === 'returned'; }).length;
  }
  function renderHero() {
    return '<section class="hero">' +
      ART.heroContour() +
      '<span class="hero-seal">采</span>' +
      '<div class="hero-copy"><div class="hero-eyebrow">错题采集 · CAPTURE</div>' +
      '<h2>把今天的错题，<br>留在纸上。</h2>' +
      '<p>拍照上传，自动去重与识别，确认后归入错题本。</p></div>' +
      '<div class="hero-actions">' +
        '<button type="button" class="btn btn--paper" data-act="start-upload">' + icon('camera', 16) + '拍摄错题</button>' +
        '<button type="button" class="btn btn--secondary btn--hero-ghost" data-act="start-upload">' + icon('image', 16) + '从相册选择</button>' +
      '</div>' +
      '<div class="hero-steps">' +
        '<span class="hero-step"><b>1</b>指纹去重</span><span class="hero-step-sep"></span>' +
        '<span class="hero-step"><b>2</b>分片上传</span><span class="hero-step-sep"></span>' +
        '<span class="hero-step"><b>3</b>AI 识别</span><span class="hero-step-sep"></span>' +
        '<span class="hero-step"><b>4</b>老师审核</span>' +
      '</div>' +
      '<div class="hero-art">' + ART.paperStack(2) + '</div>' +
    '</section>';
  }
  function recordTitle(record) {
    return record.images.length + ' 张图片';
  }
  function recordDescription(record) {
    if (record.status === 'returned') return record.returnReason || '教师已退回此记录，请重新上传。';
    if (record.status === 'failed') return '图片质量或网络异常，识别未能完成。';
    return statusHint(record.status);
  }
  function recordCard(record) {
    var n = record.images.length;
    var actionable = record.status === 'failed' || record.status === 'returned';
    var action = '';
    if (record.status === 'failed') action = '<button type="button" class="btn btn--secondary btn--sm" data-act="retake-record" data-id="' + record.id + '">' + icon('refresh', 13) + '重新拍摄</button>';
    else if (record.status === 'returned') action = '<button type="button" class="btn btn--primary btn--sm" data-act="open-record" data-id="' + record.id + '">处理</button>';
    else if (record.status === 'processing') action = '<span class="record-activity"><span class="spinner"></span>识别中</span>';
    else action = '<span class="record-activity" style="color:var(--warn)">' + icon('clock', 12) + '待老师确认</span>';
    return '<div class="record-card record-card--' + record.status + '" role="button" tabindex="0" data-act="open-record" data-id="' + record.id + '" aria-label="查看上传记录，' + esc(statusLabel(record.status)) + '">' +
      '<span class="thumb thumb--96">' + '<img src="' + photoUrl(record.images[0]) + '" alt="" loading="lazy">' + (n > 1 ? '<span class="thumb-badge">' + n + ' 图</span>' : '') + '</span>' +
      '<span class="record-main">' +
        '<span class="record-top">' + RY.statusTag(record.status, statusLabel(record.status)) + '<span class="record-time">' + esc(dtLabel(record.createdAt)) + '</span></span>' +
        '<span class="record-title">' + esc(recordTitle(record)) + ' <span class="mono" style="color:var(--ink-4);font-weight:400">' + esc(record.id.replace('r-', '#')) + '</span></span>' +
        '<span class="record-desc">' + esc(recordDescription(record)) + '</span>' +
        '<span class="record-foot"><span class="hint">' + (actionable ? '需要你处理' : '学科由 AI 识别') + '</span><span class="spacer"></span>' + action + '</span>' +
      '</span>' +
    '</div>';
  }
  function renderRecords() {
    var d = currentData();
    var recs = d.records;
    var actionCount = recs.filter(function (r) { return r.status === 'failed' || r.status === 'returned'; }).length;
    var processing = recs.filter(function (r) { return r.status === 'processing'; }).length;
    var underReview = recs.filter(function (r) { return r.status === 'under_review'; }).length;
    var filter = UI.recordFilter;
    var shown = recs.filter(function (r) {
      if (filter === 'attention') return r.status === 'failed' || r.status === 'returned';
      if (filter === 'active') return r.status === 'processing' || r.status === 'under_review';
      return true;
    });
    var filters = [
      { key: 'all', label: '全部', count: recs.length },
      { key: 'active', label: '进行中', count: processing + underReview },
      { key: 'attention', label: '需要处理', count: actionCount }
    ];
    var attention = actionCount ? '<div class="attention">' +
      '<span class="attention-icon">' + icon('flag', 15) + '</span>' +
      '<div style="min-width:0"><b>' + actionCount + ' 条记录需要你处理</b><p>退回的记录补拍后可再次提交；识别失败的记录可以删除后重新拍摄。</p></div>' +
      '<button type="button" class="btn btn--secondary btn--sm" data-act="filter-records" data-filter="attention">查看</button>' +
    '</div>' : '';
    var list = shown.length ? '<div class="record-grid">' + shown.map(recordCard).join('') + '</div>' :
      emptyBox('ok', filter === 'attention' ? '没有需要处理的记录' : '还没有上传记录',
        filter === 'attention' ? '所有记录都在正常流转。' : '拍下第一张错题，AI 会帮你识别学科与错因。',
        '<button type="button" class="btn btn--primary btn--sm" data-act="start-upload">' + icon('camera', 14) + '上传第一张</button>');
    var filterChips = '<div class="chips">' + filters.map(function (f) {
      return '<button type="button" class="chip ' + (filter === f.key ? 'on' : '') + '" data-act="filter-records" data-filter="' + f.key + '">' + f.label + ' <span class="n">' + f.count + '</span></button>';
    }).join('') + '</div>';
    return '<div class="page page--wide">' +
      pageHead({ cn: '家庭学习', en: 'RECORDS' }, '记录',
        '上传、识别、审核，每一步都看得见。',
        '<span class="page-head-note">' + icon('cloud', 13) + '图片仅用于识别与审核</span>') +
      renderHero() +
      '<section class="section">' +
        '<div class="section-head"><h2 class="section-title">上传记录</h2><span class="section-count">' + recs.length + ' 条</span>' +
          '<button type="button" class="section-link" data-act="go-mistakes">去错题本 ' + icon('arrowRight', 13) + '</button></div>' +
        attention +
        '<div style="margin-top:14px">' + filterChips + '</div>' +
        '<div style="margin-top:12px">' + list + '</div>' +
      '</section>' +
      '<section class="section">' +
        '<div class="note">' + icon('info', 14) + '<span>上传记录只是图片容器，不带学科、年级或分类；这些信息由 AI 识别、老师在审核时确认。记录被确认后会从待处理列表消失，并出现在错题本。</span></div>' +
      '</section>' +
    '</div>';
  }

  /* ----- upload dialog (self-contained) ----- */
  var DEMO_SEEDS = [11, 12, 13];
  function openUploadDialog() {
    var draft = UI.uploadDraft.slice();
    var uploadState = { running: false, progress: [], success: false };
    var dialog = RY.openDialog({
      title: '拍摄错题',
      subtitle: '拍照或从相册选择，最多 9 张。同一张照片只需上传一次。',
      tall: false,
      body: '',
      footer: '',
      onClose: function () { if (!uploadState.success) UI.uploadDraft = draft; }
    });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    function currentImages() { return draft; }
    function draw() {
      if (uploadState.running) {
        if (footEl) footEl.innerHTML = '';
        bodyEl.innerHTML =
          '<div class="upload-running">' +
            '<div class="upload-running-head">' + icon('cloud', 22) + '<div><b>正在上传 ' + draft.length + ' 张图片</b><p>先做指纹去重，再分片上传。请保持页面打开。</p></div></div>' +
            '<div class="upload-preview">' + draft.map(function (im, i) {
              return '<div class="up-tile"><img src="' + photoUrl(im) + '" alt=""><span class="up-progress"><i data-up-progress="' + i + '"></i></span><span class="up-check" data-up-check="' + i + '">' + icon('check', 18) + '</span></div>';
            }).join('') + '</div>' +
            '<div class="upload-stages">' +
              '<div class="up-stage" data-stage="0"><span>1</span><div><b>指纹校验</b><small>比对历史图片，避免重复上传</small></div></div>' +
              '<div class="up-stage" data-stage="1"><span>2</span><div><b>分片上传</b><small>弱网下也能稳定完成</small></div></div>' +
              '<div class="up-stage" data-stage="2"><span>3</span><div><b>建立记录</b><small>提交后进入 AI 识别队列</small></div></div>' +
            '</div>' +
            '<p class="hint" style="text-align:center;margin-top:14px">不会显示虚假的处理百分比，AI 识别的状态会在记录中更新。</p>' +
          '</div>';
        return;
      }
      if (uploadState.success) {
        bodyEl.innerHTML =
          '<div class="upload-success">' +
            '<div class="success-seal">' + icon('check', 26) + '</div>' +
            '<h3>已加入处理队列</h3>' +
            '<p>去重已完成。AI 会识别题目、学科与错因，老师确认后进入' + esc(currentStudent().name) + '的错题本。</p>' +
            '<div class="pipeline" style="margin-top:18px">' +
              '<div class="pipe-step done"><span class="pipe-dot">✓</span><span class="pipe-label">已上传</span></div>' +
              '<div class="pipe-step current"><span class="pipe-dot">·</span><span class="pipe-label">AI 识别</span></div>' +
              '<div class="pipe-step"><span class="pipe-dot">3</span><span class="pipe-label">老师确认</span></div>' +
              '<div class="pipe-step"><span class="pipe-dot">4</span><span class="pipe-label">进入错题本</span></div>' +
            '</div>' +
            '<div class="note note--accent" style="margin-top:18px;text-align:left">' + icon('info', 14) + '<span>可以在「记录」里查看处理状态。如果被退回，退回原因会附在记录上。</span></div>' +
          '</div>';
        return;
      }
      var count = draft.length;
      var dupCount = draft.filter(function (x) { return x.dup; }).length;
      bodyEl.innerHTML =
        '<div class="upload-zone" data-drop>' +
          '<div class="upload-zone-icon">' + icon('camera', 26) + '</div>' +
          '<b>拍下错题，或从相册选择</b>' +
          '<p>支持 JPG / PNG，单张不超过 15 MB；最多 9 张。</p>' +
          '<div class="btn-row" style="justify-content:center;margin-top:14px">' +
            '<button type="button" class="btn btn--primary btn--sm" data-up-camera>' + icon('camera', 14) + '模拟拍照</button>' +
            '<button type="button" class="btn btn--secondary btn--sm" data-up-file>' + icon('image', 14) + '从相册选择</button>' +
          '</div>' +
          '<input type="file" accept="image/*" multiple hidden data-up-input>' +
        '</div>' +
        (count ? '<div class="upload-preview">' + draft.map(function (im, i) {
          return '<div class="up-tile ' + (im.dup ? 'dup' : '') + '">' +
            '<img src="' + photoUrl(im) + '" alt="">' +
            (im.dup ? '<span class="up-dup">' + icon('alert', 12) + '已存在</span>' : '') +
            '<button type="button" class="up-remove" data-up-remove="' + i + '" aria-label="移除">' + icon('close', 12) + '</button>' +
            '<span class="up-index">' + (i + 1) + '</span>' +
          '</div>';
        }).join('') + '</div>' : '') +
        (dupCount ? '<div class="note note--warn" style="margin-top:10px">' + icon('alert', 14) + '<span>检测到 ' + dupCount + ' 张重复图片。请先移除标记为「已存在」的图片再上传。</span></div>' : '') +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>不区分学科与年级，AI 会根据图片内容自动识别；老师确认后正式收录。</span></div>';
      if (footEl) {
        footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-up-cancel>取消</button>' +
          '<button type="button" class="btn btn--primary" data-up-go ' + (!count || dupCount ? 'disabled' : '') + '>' + icon('upload', 14) + '上传 ' + (count ? '（' + count + '）' : '') + '</button>';
        var go = footEl.querySelector('[data-up-go]');
        if (go) go.addEventListener('click', startUpload);
        var cancel = footEl.querySelector('[data-up-cancel]');
        if (cancel) cancel.addEventListener('click', function () { RY.closeDialog(); });
      }
      bindUploadEvents();
    }
    function addDemo() {
      if (draft.length >= 9) { RY.toast('单次最多上传 9 张图片', 'bad'); return; }
      var idx = draft.length;
      var baseSeed = idx >= 3 ? DEMO_SEEDS[0] : DEMO_SEEDS[idx];
      var dup = draft.some(function (x) { return x.seed === baseSeed && x.subject === 0; });
      draft.push({ subject: 0, seed: baseSeed, kind: 'paper', dup: dup });
      if (dup) RY.toast('这张照片已经添加过了', 'bad');
      UI.uploadDraft = draft.slice();
      draw();
    }
    function addFiles(files) {
      var list = Array.prototype.slice.call(files || []);
      if (!list.length) return;
      list.slice(0, 9 - draft.length).forEach(function (f) {
        var url = URL.createObjectURL(f);
        draft.push({ url: url, subject: 0, kind: 'paper', name: f.name, dup: false });
      });
      UI.uploadDraft = draft.slice();
      draw();
      RY.toast('已添加 ' + Math.min(list.length, 9) + ' 张照片', 'ok');
    }
    function bindUploadEvents() {
      var cam = bodyEl.querySelector('[data-up-camera]');
      if (cam) cam.addEventListener('click', addDemo);
      var fileBtn = bodyEl.querySelector('[data-up-file]');
      var input = bodyEl.querySelector('[data-up-input]');
      if (fileBtn && input) {
        fileBtn.addEventListener('click', function () { input.click(); });
        input.addEventListener('change', function () { addFiles(input.files); });
      }
      bodyEl.querySelectorAll('[data-up-remove]').forEach(function (b) {
        b.addEventListener('click', function () {
          draft.splice(+b.dataset.upRemove, 1);
          UI.uploadDraft = draft.slice();
          draw();
        });
      });
    }
    function startUpload() {
      if (uploadState.running) return;
      if (!draft.length || draft.some(function (x) { return x.dup; })) return;
      uploadState.running = true;
      UI.uploadDraft = draft.slice();
      draw();
      var bars = $$('[data-up-progress]', bodyEl);
      var checks = $$('[data-up-check]', bodyEl);
      var stages = $$('.up-stage', bodyEl);
      var started = Date.now();
      if (stages[0]) stages[0].classList.add('run');
      var timer = setInterval(function () {
        if (!bodyEl.isConnected || !dialog.isConnected) { clearInterval(timer); return; }
        var t = Math.min(1, (Date.now() - started) / 2100);
        bars.forEach(function (b, i) {
          var local = Math.min(1, Math.max(0, (t - i * 0.12) / 0.55));
          b.style.width = Math.round(local * 100) + '%';
          if (local >= 1 && checks[i]) checks[i].classList.add('on');
        });
        if (t > 0.3 && stages[0]) { stages[0].classList.remove('run'); stages[0].classList.add('done'); stages[1].classList.add('run'); }
        if (t > 0.72 && stages[1]) { stages[1].classList.remove('run'); stages[1].classList.add('done'); stages[2].classList.add('run'); }
        if (t >= 1) {
          clearInterval(timer);
          if (stages[2]) { stages[2].classList.remove('run'); stages[2].classList.add('done'); }
          uploadState.running = false;
          uploadState.success = true;
          var record = {
            id: 'r-' + (2418 + Math.floor(Math.random() * 50)),
            status: 'processing',
            createdAt: '2026-10-17T19:36:00',
            images: draft.map(function (x) { return x.url ? { url: x.url, subject: 0, kind: 'paper' } : { subject: 0, seed: x.seed, kind: 'paper' }; })
          };
          currentData().records.unshift(record);
          UI.uploadDraft = [];
          if (footEl) footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-up-more>继续上传</button><button type="button" class="btn btn--primary" data-up-done>查看记录</button>';
          var done = footEl.querySelector('[data-up-done]');
          if (done) done.addEventListener('click', function () {
            RY.closeDialog();
            UI.recordFilter = 'all';
            RY.refresh();
          });
          var more = footEl.querySelector('[data-up-more]');
          if (more) more.addEventListener('click', function () {
            uploadState.success = false;
            draw();
          });
          draw();
          RY.toast('上传完成，已进入识别队列', 'ok');
          RY.refreshChrome();
        }
      }, 120);
      setTimeout(function () {
        if (dialog.isConnected) {
          // keep the interval responsible for finishing; this is a failsafe
        }
      }, 3000);
    }
    draw();
  }

  /* ----- record detail ----- */
  function openRecord(recordId) {
    var record = currentData().records.find(function (r) { return r.id === recordId; });
    if (!record) return;
    var current = 0;
    var urls = allPhotos(record);
    function bodyHTML() {
      var canEdit = record.status === 'returned';
      var timeline = timelineFor(record);
      return '<div class="detail-figure">' +
          '<img id="recordMainImage" src="' + (urls[current] || '') + '" alt="上传记录图片">' +
          (urls.length > 1 ? '<div class="detail-figure-nav"><button type="button" data-rec-prev aria-label="上一张">' + icon('chevronLeft', 18) + '</button><span>' + (current + 1) + ' / ' + urls.length + '</span><button type="button" data-rec-next aria-label="下一张">' + icon('chevronRight', 18) + '</button></div>' : '') +
          '<button type="button" class="detail-zoom" data-rec-zoom aria-label="查看原图">' + icon('zoomIn', 16) + '查看原图</button>' +
        '</div>' +
        (urls.length ? '<div class="thumbs detail-thumbs">' + urls.map(function (u, i) {
          return '<button type="button" class="thumb-mini ' + (i === current ? 'on' : '') + '" data-rec-thumb="' + i + '"><img src="' + u + '" alt="第 ' + (i + 1) + ' 张"></button>';
        }).join('') + '</div>' : '') +
        (canEdit && record.images.length ? '<div class="detail-image-actions"><button type="button" class="text-link" data-rec-add>' + icon('plus', 13) + '追加图片</button><button type="button" class="text-link" style="color:var(--bad)" data-rec-del-img>删除当前图片</button><span class="hint">累计最多 9 张</span></div>' : '') +
        '<div class="detail-status-card">' +
          '<div class="row row--between"><div>' + RY.statusTag(record.status, statusLabel(record.status)) + '<div class="card-sub" style="margin-top:6px">' + esc(statusHint(record.status)) + '</div>' +
            (record.status === 'processing' ? '<button type="button" class="text-link" style="margin-top:6px;padding-left:0" data-rec-refresh-inline>' + icon('refresh', 12) + '刷新状态</button>' : '') +
          '</div>' +
          '<span class="mono small" style="color:var(--ink-4);text-align:right">' + esc(record.id.replace('r-', '#')) + '<br>' + esc(dtLabel(record.createdAt)) + '</span></div>' +
        '</div>' +
        (record.status === 'returned' ? '<div class="note note--warn" style="margin-top:12px">' + icon('alert', 14) + '<span><b>退回原因：</b>' + esc(record.returnReason || '教师已退回此记录，请重新上传。') + '</span></div>' : '') +
        '<div class="section" style="margin-top:18px"><div class="section-head"><h3 class="section-title">处理进度</h3></div>' +
          '<div class="pipeline">' + pipelineFor(record.status) + '</div>' +
          '<div class="timeline" style="margin-top:18px">' + timeline + '</div>' +
        '</div>' +
        '<div class="section"><div class="section-head"><h3 class="section-title">记录信息</h3></div>' +
          '<dl class="plan-facts" style="grid-template-columns:repeat(2,minmax(0,1fr));margin-top:0">' +
            '<div class="fact"><dt>图片数量</dt><dd class="mono">' + record.images.length + ' 张</dd></div>' +
            '<div class="fact"><dt>上传时间</dt><dd class="mono">' + esc(dtLabel(record.createdAt)) + '</dd></div>' +
            '<div class="fact"><dt>学科 / 年级</dt><dd>由 AI 识别，老师审核时确认</dd></div>' +
            '<div class="fact"><dt>记录编号</dt><dd class="mono">' + esc(record.id.replace('r-', '#')) + '</dd></div>' +
          '</dl>' +
        '</div>' +
        '<div class="note" style="margin-top:16px">' + icon('info', 14) + '<span>上传记录只是图片容器。确认后的错题可在错题本查看，退回原因只在此记录生效。</span></div>';
    }
    function footerHTML() {
      if (record.status === 'returned') {
        return '<button type="button" class="btn btn--danger btn--fix" data-rec-delete>删除</button>' +
          '<button type="button" class="btn btn--secondary" data-rec-append>追加图片</button>' +
          '<button type="button" class="btn btn--primary" data-rec-resubmit>再次提交</button>';
      }
      if (record.status === 'failed') {
        return '<button type="button" class="btn btn--danger btn--fix" data-rec-delete>删除记录</button>' +
          '<button type="button" class="btn btn--primary" data-rec-retake>重新拍摄</button>';
      }
      if (record.status === 'processing' || record.status === 'under_review') return '';
      return '';
    }
    function timelineFor(rec) {
      var items = [{ title: '上传完成', time: dtLabel(rec.createdAt), done: true }];
      if (rec.status === 'failed') {
        items.push({ title: '识别失败', time: '图片质量或服务异常', bad: true, desc: '建议删除记录后重新拍摄，或换一张更清晰的图片。' });
      } else if (rec.status === 'returned') {
        items.push({ title: 'AI 识别完成', time: '已完成题目与错因识别' });
        items.push({ title: '老师退回', time: '等待你补充图片', bad: true, desc: rec.returnReason });
      } else if (rec.status === 'processing') {
        items.push({ title: 'AI 识别中', time: '正在识别学科、题目与错因' });
      } else if (rec.status === 'under_review') {
        items.push({ title: 'AI 识别完成', time: '题目与错因已生成' });
        items.push({ title: '等待老师确认', time: '老师审核后进入错题本' });
      }
      return items.map(function (it, i) {
        return '<div class="tl-item ' + (it.done ? 'done ' : '') + (it.bad ? 'bad ' : '') + '">' +
          '<span class="tl-dot"></span><div class="tl-body"><div class="tl-title">' + esc(it.title) + '</div>' +
          (it.time ? '<div class="tl-time">' + esc(it.time) + '</div>' : '') +
          (it.desc ? '<div class="tl-desc">' + esc(it.desc) + '</div>' : '') + '</div></div>';
      }).join('');
    }
    function pipelineFor(status) {
      var order = { processing: 1, under_review: 2, returned: 2, failed: 1 }[status];
      var labels = ['已上传', 'AI 识别', '老师确认', '进入错题本'];
      return labels.map(function (label, i) {
        var cls = i < order ? 'done' : i === order ? 'current' : '';
        if (status === 'failed' && i === 1) cls = 'current';
        return '<div class="pipe-step ' + cls + '"><span class="pipe-dot">' + (i < order ? '✓' : (i + 1)) + '</span><span class="pipe-label">' + label + '</span></div>';
      }).join('');
    }
    var drawer = RY.openDrawer({
      title: '上传记录',
      overline: 'RECORD ' + record.id.replace('r-', '#'),
      body: bodyHTML(),
      footer: footerHTML(),
      onMount: function (bodyEl, layer) { bind(); },
      onClose: function () { /* nothing */ }
    });
    function bind() {
      var bodyEl = drawer.querySelector('.drawer-body');
      var footEl = drawer.querySelector('.drawer-foot');
      var main = bodyEl.querySelector('#recordMainImage');
      function setIndex(i) {
        current = (i + urls.length) % urls.length;
        if (main) main.src = urls[current];
        bodyEl.querySelectorAll('[data-rec-thumb]').forEach(function (b, idx) { b.classList.toggle('on', idx === current); });
        var counter = bodyEl.querySelector('.detail-figure-nav span');
        if (counter) counter.textContent = (current + 1) + ' / ' + urls.length;
      }
      var prev = bodyEl.querySelector('[data-rec-prev]');
      var next = bodyEl.querySelector('[data-rec-next]');
      if (prev) prev.addEventListener('click', function () { setIndex(current - 1); });
      if (next) next.addEventListener('click', function () { setIndex(current + 1); });
      bodyEl.querySelectorAll('[data-rec-thumb]').forEach(function (b) { b.addEventListener('click', function () { setIndex(+b.dataset.recThumb); }); });
      var mainEl = bodyEl.querySelector('#recordMainImage');
      if (mainEl) mainEl.addEventListener('click', function () { RY.openLightbox(urls, current, { title: '上传记录原图' }); });
      var zoom = bodyEl.querySelector('[data-rec-zoom]');
      if (zoom) zoom.addEventListener('click', function () { RY.openLightbox(urls, current, { title: '上传记录原图' }); });
      var add = bodyEl.querySelector('[data-rec-add]');
      if (add) add.addEventListener('click', openAppendDialog);
      var delImg = bodyEl.querySelector('[data-rec-del-img]');
      if (delImg) delImg.addEventListener('click', function () {
        var last = record.images.length === 1;
        RY.confirmDialog({
          title: last ? '删除最后一张图片' : '删除当前图片',
          message: last ? '这是最后一张图片，删除后记录会被移除。' : '删除后还可以继续追加图片；确认删除当前选中的图片吗？',
          confirmText: '确认删除', danger: true,
          onConfirm: function () {
            record.images.splice(current, 1);
            if (!record.images.length) {
              var arr = currentData().records;
              var idx = arr.findIndex(function (r) { return r.id === record.id; });
              if (idx >= 0) arr.splice(idx, 1);
              RY.closeDrawer(); RY.refresh(); RY.refreshChrome(); RY.toast('图片已删除，记录已移除', 'ok');
              return;
            }
            RY.closeDrawer(); RY.refresh(); RY.toast('已删除 1 张图片', 'ok');
            setTimeout(function () { openRecord(record.id); }, 300);
          }
        });
      });
      var del = bodyEl.querySelector('[data-rec-delete]');
      if (del) del.addEventListener('click', deleteRecordConfirm);
      var resubmit = footEl && footEl.querySelector('[data-rec-resubmit]');
      if (resubmit) resubmit.addEventListener('click', resubmitRecord);
      var append = footEl && footEl.querySelector('[data-rec-append]');
      if (append) append.addEventListener('click', openAppendDialog);
      var retake = footEl && footEl.querySelector('[data-rec-retake]');
      if (retake) retake.addEventListener('click', retakeRecord);
      var refresh = bodyEl.querySelector('[data-rec-refresh-inline]');
      if (refresh) refresh.addEventListener('click', refreshRecordStatus);
    }
    function openAppendDialog() {
      if (record.images.length >= 9) { RY.toast('该记录累计最多 9 张图片', 'bad'); return; }
      RY.confirmDialog({
        title: '追加图片',
        message: '将从相册选择 1 张演示图片追加到这条记录。追加后仍可删除或再次提交。',
        confirmText: '追加一张',
        onConfirm: function () {
          record.images.push({ subject: 0, seed: 70 + record.images.length, kind: 'paper' });
          RY.closeDrawer();
          RY.refresh();
          RY.toast('已追加 1 张图片，共 ' + record.images.length + ' 张', 'ok');
          setTimeout(function () { openRecord(record.id); }, 350);
        }
      });
    }
    function deleteRecordConfirm() {
      RY.confirmDialog({
        title: '删除上传记录',
        message: '删除后不可恢复，记录中的图片也会一并移除。',
        confirmText: '确认删除',
        danger: true,
        onConfirm: function () {
          var arr = currentData().records;
          var idx = arr.findIndex(function (r) { return r.id === record.id; });
          if (idx >= 0) arr.splice(idx, 1);
          RY.closeDrawer();
          RY.refresh();
          RY.refreshChrome();
          RY.toast('上传记录已删除', 'ok');
        }
      });
    }
    function resubmitRecord() {
      record.status = 'processing';
      record.createdAt = '2026-10-17T11:02:00';
      delete record.returnReason;
      RY.closeDrawer();
      RY.refresh();
      RY.refreshChrome();
      RY.toast('已再次提交，等待 AI 识别', 'ok');
    }
    function refreshRecordStatus() {
      if (record.status === 'processing') {
        record.status = 'under_review';
        RY.closeDrawer();
        RY.refresh();
        RY.refreshChrome();
        RY.toast('AI 识别完成，等待老师确认', 'info');
      } else {
        RY.toast('状态已是最新', 'info');
      }
    }
    function retakeRecord() {
      RY.confirmDialog({
        title: '重新拍摄',
        message: '原记录会被删除，然后重新选择图片。这样不会留下重复的失败记录。',
        confirmText: '删除并重拍',
        danger: true,
        onConfirm: function () {
          var arr = currentData().records;
          var idx = arr.findIndex(function (r) { return r.id === record.id; });
          if (idx >= 0) arr.splice(idx, 1);
          RY.closeDrawer();
          RY.refresh();
          RY.refreshChrome();
          UI.uploadDraft = [];
          setTimeout(openUploadDialog, 250);
        }
      });
    }
  }

  /* ----------------------------------------------------------------------
     Mistake library
     ---------------------------------------------------------------------- */
  function subjectCounts(mistakes, subj) {
    return mistakes.filter(function (m) { return m.subject === subj; }).length;
  }
  function filteredMistakes() {
    var d = currentData();
    return d.mistakes.filter(function (m) {
      if (m.subject !== UI.mistakeSubject) return false;
      if (UI.mistakeGrade !== 'all' && m.grade !== UI.mistakeGrade) return false;
      return true;
    });
  }
  function mistakeCard(m) {
    var first = m.images[0];
    return '<button type="button" class="mistake-card" data-act="open-mistake" data-id="' + m.id + '">' +
      '<span class="mistake-cover"><img src="' + photoUrl(first) + '" alt="">' +
        '<span class="cover-tags">' + RY.subjectTag(m.subject) + '<span class="grade-tag">' + esc(m.grade) + '</span></span>' +
        '<span class="cover-meta"><span class="stamp-note">' + icon('checkCircle', 12) + '老师已确认</span><span class="date">' + esc(RY.dateLabel(m.createdAt.slice(0, 10))) + '</span></span>' +
      '</span>' +
      '<span class="mistake-body"><span class="mistake-cause">' + esc(m.rootCause) + '</span>' +
        '<span class="mistake-foot"><span class="ai-chip">' + icon('scan', 12) + 'AI 错因分析</span><span class="images">' + icon('image', 11) + m.images.length + '</span></span>' +
      '</span>' +
    '</button>';
  }
  function renderMistakes() {
    ensureSubject();
    var d = currentData();
    var subs = openSubjects();
    var list = filteredMistakes();
    var chips = subs.length > 1 ? '<div class="chip-scroll"><div class="chips chips--nowrap">' + subs.map(function (s) {
      return '<button type="button" class="chip ' + (UI.mistakeSubject === s ? 'on' : '') + '" data-act="mistake-subject" data-subject="' + s + '">' + RY.SUBJECTS[s].name + ' <span class="n">' + subjectCounts(d.mistakes, s) + '</span></button>';
    }).join('') + '</div></div>' : '';
    var gradeBtn = '<button type="button" class="filter-btn ' + (UI.mistakeGrade !== 'all' ? 'on' : '') + '" data-act="mistake-grade-sheet">' + icon('filter', 13) + (UI.mistakeGrade === 'all' ? '年级' : UI.mistakeGrade) + '</button>';
    var emptyAction = '<button type="button" class="btn btn--secondary btn--sm" data-act="go-records">' + icon('camera', 14) + '去上传</button>';
    return '<div class="page page--wide">' +
      pageHead({ cn: '错题归档', en: 'MISTAKES' }, '错题本',
        '只收录老师确认过的错题。按学科归档，回到最需要弄懂的那一题。',
        '<span class="page-head-note">' + icon('seal', 13) + '已确认错题不可由学生删除</span>') +
      '<div class="filter-bar">' + (chips || '<div class="pill pill--quiet">' + esc(RY.SUBJECTS[subs[0]].name) + ' · 唯一开放学科</div>') + gradeBtn + '</div>' +
      '<div class="section-head" style="margin-top:2px"><h2 class="section-title">' + (subs.length ? RY.SUBJECTS[UI.mistakeSubject].name : '错题') + '</h2>' +
        '<span class="section-count">共 ' + list.length + ' 道' + (UI.mistakeGrade !== 'all' ? ' · ' + esc(UI.mistakeGrade) : '') + '</span></div>' +
      (list.length ? '<div class="mistake-list">' + list.map(mistakeCard).join('') + '</div>' :
        emptyBox('search', '这个学科还没有错题', '上传图片后，AI 会先识别，老师确认后才会出现在这里。', emptyAction)) +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>错题本按「确认入库」口径展示；待处理或审核中的图片请到「记录」查看。题目与错因由 AI 生成、老师确认，如需修正请联系老师。</span></div></section>' +
    '</div>';
  }
  function openMistake(id) {
    var m = currentData().mistakes.find(function (x) { return x.id === id; });
    if (!m) return;
    var urls = photoList(m.images);
    var current = 0;
    var body =
      '<div class="detail-figure"><img id="mistakeMainImage" src="' + urls[0] + '" alt="错题原图">' +
        '<button type="button" class="detail-zoom" data-mk-zoom>' + icon('zoomIn', 16) + '查看原图</button>' +
      '</div>' +
      '<div class="thumbs detail-thumbs">' + urls.map(function (u, i) {
        return '<button type="button" class="thumb-mini ' + (i === 0 ? 'on' : '') + '" data-mk-thumb="' + i + '"><img src="' + u + '" alt="第 ' + (i + 1) + ' 张"></button>';
      }).join('') + '</div>' +
      '<div class="row" style="margin-top:14px;flex-wrap:wrap">' +
        '<span class="status status--completed">' + '已确认入库' + '</span>' +
        RY.subjectTag(m.subject) +
        '<span class="pill">' + esc(m.grade) + '</span>' +
        '<span class="mono small" style="margin-left:auto;color:var(--ink-4)">' + esc(RY.dateLabel(m.createdAt.slice(0, 10))) + '</span>' +
      '</div>' +
      '<div class="card card--quiet" style="margin-top:14px">' +
        '<div class="field-label">' + icon('scan', 13) + '错因分析 · 经老师确认</div>' +
        '<p class="mistake-cause" style="margin-top:8px;font-size:15px;line-height:1.8;-webkit-line-clamp:unset">' + esc(m.rootCause) + '</p>' +
      '</div>' +
      '<dl class="plan-facts">' +
        '<div class="fact"><dt>学科</dt><dd>' + esc(RY.SUBJECTS[m.subject].name) + '</dd></div>' +
        '<div class="fact"><dt>年级</dt><dd>' + esc(m.grade) + '</dd></div>' +
        '<div class="fact"><dt>图片</dt><dd class="mono">' + m.images.length + ' 张</dd></div>' +
        '<div class="fact"><dt>收录时间</dt><dd class="mono">' + esc(RY.dateLabel(m.createdAt.slice(0, 10))) + '</dd></div>' +
      '</dl>' +
      '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>错题由老师确认后收录。若题图或错因需要修正，请联系老师。</span></div>';
    var drawer = RY.openDrawer({
      title: '错题详情', overline: RY.SUBJECTS[m.subject].name + ' · ' + m.grade, body: body,
      onMount: function (bodyEl) {
        var main = bodyEl.querySelector('#mistakeMainImage');
        function setIndex(i) {
          current = (i + urls.length) % urls.length;
          main.src = urls[current];
          bodyEl.querySelectorAll('[data-mk-thumb]').forEach(function (b, idx) { b.classList.toggle('on', idx === current); });
        }
        bodyEl.querySelectorAll('[data-mk-thumb]').forEach(function (b) { b.addEventListener('click', function () { setIndex(+b.dataset.mkThumb); }); });
        main.addEventListener('click', function () { RY.openLightbox(urls, current, { title: '错题原图' }); });
        var zoom = bodyEl.querySelector('[data-mk-zoom]');
        if (zoom) zoom.addEventListener('click', function () { RY.openLightbox(urls, current, { title: '错题原图' }); });
      }
    });
  }
  function openGradeSheet() {
    var grades = RY.GRADES;
    var body = '<div class="sheet-list">' +
      '<button type="button" class="row-item ' + (UI.mistakeGrade === 'all' ? 'on' : '') + '" data-grade="all"><span class="who"><b>全部年级</b><small>不按年级筛选</small></span></button>' +
      grades.map(function (g) {
        return '<button type="button" class="row-item ' + (UI.mistakeGrade === g ? 'on' : '') + '" data-grade="' + esc(g) + '"><span class="who"><b>' + esc(g) + '</b></span>' + (UI.mistakeGrade === g ? icon('check', 16) : '') + '</button>';
      }).join('') + '</div>';
    RY.openDialog({
      title: '按年级筛选', subtitle: '筛选由后端查询参数支持，可与学科组合。', body: body,
      onMount: function (bodyEl, layer) {
        layer.querySelectorAll('[data-grade]').forEach(function (b) {
          b.addEventListener('click', function () {
            UI.mistakeGrade = b.dataset.grade;
            RY.closeDialog();
            RY.refresh();
          });
        });
      }
    });
  }

  /* ----------------------------------------------------------------------
     Homework
     ---------------------------------------------------------------------- */
  function hwKind(h) { return h.type || 'Normal'; }
  function hwGroup(h) {
    if (hwKind(h) === 'PeriodicCheckIn') {
      var c = h.calendar;
      if (c && c.windowEnd < TODAY) return 'reviewed';
      return 'todo';
    }
    if (hwKind(h) === 'VocabularyPlan') {
      var st = h.planStats && h.planStats.status;
      return st === 'Active' ? 'todo' : 'reviewed';
    }
    return h.status === 1 ? 'todo' : h.status === 2 ? 'submitted' : 'reviewed';
  }
  function hwGroupLabel(group) {
    return group === 'todo' ? '进行中' : group === 'submitted' ? '待批阅' : '已批阅';
  }
  function gradingLabel(h) {
    if (h.gradingType === 'Percentage') return '正确率（0–100%）';
    if (h.gradingType === 'CommentOnly') return '仅评语，不打分';
    return '分数制 · 满分 ' + (h.maxScore || 100) + ' 分';
  }
  function reviewLabel(h) {
    if (!h.review) return '';
    if (h.review.gradingType === 'Percentage' || h.gradingType === 'Percentage') return Math.round((h.review.gradeValue || 0) * 100) + '%';
    if (h.gradingType === 'CommentOnly') return '仅评语';
    return String(h.review.gradeValue == null ? '—' : h.review.gradeValue);
  }
  function deadlineText(h) {
    if (!h.deadline) return '不限截止';
    return '截止 ' + RY.dateLabel(h.deadline) + ' 24:00';
  }
  function deadlineLate(h) {
    return h.deadline && h.deadline < TODAY && h.status !== 3;
  }
  function calendarSubmissionFor(h, date) {
    var c = h.calendar;
    if (!c) return null;
    return c.submissions.find(function (s) { return s.date === date; });
  }
  function weekStrip(h) {
    var days = [];
    var today = RY.parseDate(TODAY);
    for (var i = 6; i >= 0; i--) {
      var d = RY.addDays(today, -i);
      var iso = RY.ymd(d);
      var sub = calendarSubmissionFor(h, iso);
      var state = iso === TODAY ? (sub && sub.status === 'submitted' ? 'ok' : 'today') : (sub && sub.status === 'submitted' ? 'ok' : (iso < (h.calendar && h.calendar.windowStart || '') ? 'out' : 'absent'));
      days.push({ iso: iso, d: d, state: state });
    }
    return '<div class="checkin-week">' + days.map(function (x) {
      return '<div class="checkin-day"><span class="wd">' + RY.WEEKDAYS[x.d.getDay()] + '</span><span class="d ' + x.state + '">' + x.d.getDate() + '</span></div>';
    }).join('') + '</div>';
  }
  function checkinCount(h) {
    if (!h.calendar) return 0;
    return h.calendar.submissions.filter(function (s) { return s.status === 'submitted'; }).length;
  }
  function todayChecked(h) {
    var sub = calendarSubmissionFor(h, TODAY);
    return !!(sub && sub.status === 'submitted');
  }
  function inCheckinWindow(h) {
    return h.calendar && TODAY >= h.calendar.windowStart && TODAY <= h.calendar.windowEnd;
  }
  function homeworkCard(h) {
    var kind = hwKind(h);
    var group = hwGroup(h);
    var cls = kind === 'PeriodicCheckIn' ? 'hw-card--checkin' : kind === 'VocabularyPlan' ? 'hw-card--vocab' : 'hw-card--' + (group === 'todo' ? 'pending' : group);
    if (kind === 'VocabularyPlan') {
      var s = h.planStats || {};
      return '<button type="button" class="hw-card ' + cls + '" data-act="hw-vocab">' +
        '<span class="hw-head">' + RY.subjectTag(h.subject) + '<span class="pill pill--accent">背单词</span><span class="time">' + esc(RY.dateLabel(h.createdAt.slice(0, 10))) + '</span></span>' +
        '<span class="hw-title">' + esc(h.title) + '</span>' +
        '<span class="hw-sub"><span>每日 ' + (s.dailyNewWords || 20) + ' 词 · ' + (s.controller === 'Teacher' ? '老师安排' : '自己安排') + '</span></span>' +
        (s.totalWords ? '<div class="hw-progress">' + progressHTML(s.learnedWords || 0, s.totalWords, '') + '<b>' + (s.learnedWords || 0) + ' / ' + s.totalWords + ' 词</b></div>' +
          '<div class="hw-sub" style="margin-top:7px"><span>打卡 ' + (s.checkInDays || 0) + ' / ' + (s.elapsedDays || 0) + ' 天</span><span class="spacer"></span><span class="stamp-note">' + icon('chevronRight', 13) + '进入每日学习</span></div>' : '') +
      '</button>';
    }
    if (kind === 'PeriodicCheckIn') {
      var done = checkinCount(h);
      var total = h.calendar ? h.calendar.requiredDays : h.periodDays;
      return '<button type="button" class="hw-card ' + cls + '" data-act="open-checkin" data-id="' + h.id + '">' +
        '<span class="hw-head">' + RY.subjectTag(h.subject) + '<span class="pill">打卡任务</span><span class="time">' + (h.calendar ? esc(RY.dateLabel(h.calendar.windowStart)) + ' — ' + esc(RY.dateLabel(h.calendar.windowEnd)) : '') + '</span></span>' +
        '<span class="hw-title">' + esc(h.title) + '</span>' +
        '<span class="hw-sub"><span>每天上传一张学习照片</span>' + (todayChecked(h) ? '<span class="stamp-note">' + icon('checkCircle', 12) + '今天已打卡</span>' : '<span class="pill pill--warn" style="height:19px;padding:0 6px;font-size:9px">今天待打卡</span>') + '</span>' +
        weekStrip(h) +
        '<span class="hw-foot"><span class="meta">已打卡 <b class="mono" style="color:var(--ink);font-weight:500">' + done + '</b> / ' + total + ' 天</span><span class="spacer"></span><span class="stamp-note">查看日历 ' + icon('chevronRight', 13) + '</span></span>' +
      '</button>';
    }
    var review = h.review;
    return '<button type="button" class="hw-card ' + cls + '" data-act="open-homework" data-id="' + h.id + '">' +
      '<span class="hw-head">' + RY.subjectTag(h.subject) + RY.statusTag(h.status, RY.HOMEWORK_STATUS[h.status].label) + '<span class="time">' + esc(RY.dateLabel(h.createdAt.slice(0, 10))) + '</span></span>' +
      '<span class="hw-title">' + esc(h.title) + '</span>' +
      '<span class="hw-sub"><span>' + esc(deadlineText(h)) + '</span><span>·</span><span>' + esc(gradingLabel(h)) + '</span>' + (deadlineLate(h) ? '<span class="pill pill--warn" style="height:18px;padding:0 5px;font-size:8.5px">已过截止</span>' : '') + '</span>' +
      (review ? '<span class="hw-score"><b>' + esc(reviewLabel(h)) + '</b><small>' + (h.gradingType === 'Percentage' ? '正确率' : h.gradingType === 'CommentOnly' ? '仅评语' : '/ ' + (h.maxScore || 100) + ' 分') + '</small><span class="hw-score-note">' + esc(RY.dateLabel(review.reviewedAt ? review.reviewedAt.slice(0, 10) : '')) + ' 批阅</span></span>' : '') +
      '<span class="hw-foot"><span class="meta">' + (h.images && h.images.length ? '已提交 ' + h.images.length + ' 张图片' : '尚未提交') + '</span><span class="spacer"></span><span class="stamp-note">' + (h.status === 1 ? '去提交' : '查看详情') + ' ' + icon('chevronRight', 13) + '</span></span>' +
    '</button>';
  }
  function renderHomework() {
    var d = currentData();
    var hws = d.homework;
    var groups = { todo: [], submitted: [], reviewed: [] };
    hws.forEach(function (h) { groups[hwGroup(h)].push(h); });
    var counts = { all: hws.length, todo: groups.todo.length, submitted: groups.submitted.length, reviewed: groups.reviewed.length };
    var filter = UI.homeworkFilter;
    var filters = [
      { key: 'all', label: '全部' }, { key: 'todo', label: '进行中' }, { key: 'submitted', label: '待批阅' }, { key: 'reviewed', label: '已批阅' }
    ];
    var sections = [];
    ['todo', 'submitted', 'reviewed'].forEach(function (g) {
      if (filter !== 'all' && filter !== g) return;
      var items = groups[g];
      if (!items.length) return;
      sections.push('<div class="hw-group"><div class="hw-group-title">' + hwGroupLabel(g) + '<span class="count">' + items.length + '</span></div>' +
        '<div class="hw-grid">' + items.map(homeworkCard).join('') + '</div></div>');
    });
    var empty = emptyBox('ok', filter === 'all' ? '还没有作业' : '这个分组没有作业', '老师布置的作业会显示在这里，完成情况会自动更新。', '');
    return '<div class="page page--wide">' +
      pageHead({ cn: '作业与打卡', en: 'HOMEWORK' }, '作业',
        '从布置到批阅，按自己的节奏完成。截止时间、批阅方式与结果都在详情里。',
        '<span class="page-head-note">' + icon('calendarCheck', 13) + '今天 · 周' + RY.WEEKDAYS[RY.parseDate(TODAY).getDay()] + '</span>') +
      '<div class="filter-bar"><div class="chip-scroll"><div class="chips chips--nowrap">' + filters.map(function (f) {
        return '<button type="button" class="chip ' + (filter === f.key ? 'on' : '') + '" data-act="hw-filter" data-filter="' + f.key + '">' + f.label + ' <span class="n">' + counts[f.key] + '</span></button>';
      }).join('') + '</div></div></div>' +
      (sections.length ? sections.join('') : empty) +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>普通作业每次最多提交 9 张图片，单份作业累计不超过 30 张；打卡任务每天提交一次，只允许当天打卡。</span></div></section>' +
    '</div>';
  }

  function openHomeworkDetail(id) {
    var h = currentData().homework.find(function (x) { return x.id === id; });
    if (!h) return;
    var urls = photoList(h.images);
    var current = 0;
    function bodyHTML() {
      var reviewed = h.status === 3;
      return '<div class="row" style="flex-wrap:wrap;gap:6px"><span class="pill">' + esc(RY.HOMEWORK_STATUS[h.status].label) + '</span>' + RY.subjectTag(h.subject) +
          (deadlineLate(h) ? '<span class="pill pill--warn">已过截止时间</span>' : '') + '</div>' +
        '<h2 class="card-title" style="font-size:21px;margin-top:10px">' + esc(h.title) + '</h2>' +
        '<p class="card-sub" style="margin-top:5px">' + esc(deadlineText(h)) + ' · 由老师布置</p>' +
        (h.instructions ? '<div class="card card--quiet" style="margin-top:14px"><div class="field-label">详情及要求</div><p style="margin-top:6px;font-size:13px;line-height:1.75;white-space:pre-line">' + esc(h.instructions) + '</p></div>' : '') +
        '<dl class="plan-facts" style="margin-top:14px">' +
          '<div class="fact"><dt>批阅方式</dt><dd>' + esc(gradingLabel(h)) + '</dd></div>' +
          '<div class="fact"><dt>截止时间</dt><dd>' + (h.deadline ? esc(RY.dateLabel(h.deadline)) + ' 24:00' : '不限') + '</dd></div>' +
          '<div class="fact"><dt>提交状态</dt><dd>' + esc(h.status === 1 ? '尚未提交' : h.status === 2 ? '待批阅' : '已批阅') + '</dd></div>' +
          '<div class="fact"><dt>提交时间</dt><dd class="mono">' + (h.submittedAt ? esc(dtLabel(h.submittedAt)) : '—') + '</dd></div>' +
        '</dl>' +
        '<div class="section" style="margin-top:20px"><div class="section-head"><h3 class="section-title">已提交内容</h3>' +
          '<span class="section-count">' + (h.images ? h.images.length : 0) + ' / 30 张</span></div>' +
          (urls.length ? '<div class="submit-images">' + urls.map(function (u, i) {
            return '<button type="button" class="submit-image" data-hw-image="' + i + '"><img src="' + u + '" alt="第 ' + (i + 1) + ' 张作业"><span class="n">' + (i + 1) + '</span></button>';
          }).join('') + '</div>' : '<div class="empty" style="padding:24px">' + ART.empty('paper') + '<h3>还没有提交内容</h3><p>可以先拍照提交；提交后还可以继续补充图片。</p></div>') +
          (h.comments ? '<p class="note" style="margin-top:10px">' + icon('edit', 14) + '<span><b>给老师的备注：</b>' + esc(h.comments) + '</span></p>' : '') +
        '</div>' +
        (reviewed && h.review ? '<div class="card card--accent" style="margin-top:16px"><div class="field-label">教师批阅</div>' +
          '<div class="row" style="align-items:flex-end;margin-top:5px"><span class="display-num" style="font-size:40px;font-weight:600;color:var(--accent);line-height:1">' + esc(reviewLabel(h)) + '</span>' +
          (h.gradingType === 'Points' ? '<span class="hint">/ ' + (h.maxScore || 100) + ' 分</span>' : h.gradingType === 'Percentage' ? '<span class="hint">正确率</span>' : '') + '</div>' +
          (h.review.reviewComments ? '<p style="margin-top:8px;font-size:13px;line-height:1.7">' + esc(h.review.reviewComments) + '</p>' : '') +
          '<p class="hint" style="margin-top:8px">' + esc(dtLabel(h.review.reviewedAt || '')) + '</p></div>' : '') +
        '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>提交后仍可继续补充图片，已有批阅结果会保留。单份作业累计最多 30 张，每次最多 9 张。</span></div>';
    }
    function footerHTML() {
      if (h.status === 1) return '<button type="button" class="btn btn--primary" data-hw-submit>' + icon('camera', 15) + '提交作业</button>';
      if ((h.images || []).length < 30) return '<button type="button" class="btn btn--secondary" data-hw-submit>' + icon('plus', 14) + '补充图片</button>';
      return '';
    }
    var drawer = RY.openDrawer({
      title: '作业详情', overline: (RY.SUBJECTS[h.subject] || {}).name + ' · HOMEWORK', body: bodyHTML(), footer: footerHTML(),
      onMount: function (bodyEl, layer) {
        var main = urls;
        bodyEl.querySelectorAll('[data-hw-image]').forEach(function (b) {
          b.addEventListener('click', function () { RY.openLightbox(main, +b.dataset.hwImage, { title: h.title }); });
        });
      }
    });
    var footer = drawer.querySelector('.drawer-foot');
    function bindFooter() {
      var btn = footer && footer.querySelector('[data-hw-submit]');
      if (btn) btn.addEventListener('click', function () {
        RY.closeDrawer();
        setTimeout(function () { openSubmitDialog(h.id); }, 280);
      });
    }
    bindFooter();
  }

  function openSubmitDialog(id) {
    var h = currentData().homework.find(function (x) { return x.id === id; });
    if (!h) return;
    var existing = (h.images || []).length;
    var remaining = Math.max(0, 30 - existing);
    var maxNow = Math.min(9, remaining);
    var selected = [];
    var note = '';
    var submitting = false;
    var dialog = RY.openDialog({
      tall: false,
      title: h.status === 1 ? '提交作业' : '补充图片',
      subtitle: esc(h.title) + (h.status === 1 ? '' : ' · 本次可补充最多 ' + maxNow + ' 张'),
      body: '', footer: ''
    });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    function draw() {
      var now = existing + selected.length;
      bodyEl.innerHTML =
        '<div class="row row--between"><div class="field-label">图片<span class="opt">（本次最多 ' + maxNow + ' 张）</span></div><span class="hint">累计 ' + now + ' / 30</span></div>' +
        '<div class="upload-preview" style="margin-top:8px">' + selected.map(function (im, i) {
          return '<div class="up-tile"><img src="' + photoUrl(im) + '" alt=""><button type="button" class="up-remove" data-sub-remove="' + i + '">' + icon('close', 12) + '</button><span class="up-index">' + (existing + i + 1) + '</span></div>';
        }).join('') +
          (selected.length < maxNow ? '<button type="button" class="up-add" data-sub-add>' + icon('camera', 20) + '<span>添加照片</span></button>' : '') +
        '</div>' +
        '<div class="field" style="margin-top:16px"><div class="field-label">给老师的备注<span class="opt">（可选，最多 500 字）</span></div>' +
          '<textarea class="textarea" data-sub-note maxlength="500" placeholder="例如：第 3 题不太确定，麻烦老师重点看一下。">' + esc(note) + '</textarea>' +
          '<div class="field-help" style="text-align:right" data-sub-count>' + note.length + ' / 500</div></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>图片和备注至少填写一项。提交后仍可继续补充图片；已有批阅结果会保留。</span></div>';
      var textarea = bodyEl.querySelector('[data-sub-note]');
      var count = bodyEl.querySelector('[data-sub-count]');
      textarea.addEventListener('input', function () {
        note = textarea.value;
        if (note.length > 500) { note = note.slice(0, 500); textarea.value = note; }
        count.textContent = note.length + ' / 500';
        var go = footEl && footEl.querySelector('[data-sub-go]');
        if (go) {
          go.disabled = !selected.length && !note.trim();
          if (!selected.length) go.textContent = note.trim() ? '提交备注' : '提交';
        }
      });
      bodyEl.querySelectorAll('[data-sub-remove]').forEach(function (b) {
        b.addEventListener('click', function () { selected.splice(+b.dataset.subRemove, 1); draw(); });
      });
      var add = bodyEl.querySelector('[data-sub-add]');
      if (add) add.addEventListener('click', function () {
        if (selected.length >= maxNow) return;
        selected.push({ subject: h.subject, seed: 90 + existing + selected.length, kind: 'paper' });
        draw();
      });
      if (footEl) {
        footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-sub-cancel>取消</button>' +
          '<button type="button" class="btn btn--primary" data-sub-go ' + (!selected.length && !note.trim() ? 'disabled' : '') + '>' +
            (selected.length ? '提交 ' + selected.length + ' 张' : '提交备注') + '</button>';
        footEl.querySelector('[data-sub-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        var go = footEl.querySelector('[data-sub-go]');
        go.disabled = !selected.length && !note.trim();
        go.addEventListener('click', submit);
      }
    }
    function submit() {
      if (submitting) return;
      if (!selected.length && !note.trim()) { RY.toast('请至少添加一张图片或填写备注', 'bad'); return; }
      submitting = true;
      var go = footEl.querySelector('[data-sub-go]');
      go.disabled = true;
      go.innerHTML = '<span class="spinner spinner--light"></span> 提交中…';
      setTimeout(function () {
        h.images = (h.images || []).concat(selected);
        if (note.trim()) h.comments = h.comments ? h.comments + '\n' + note.trim() : note.trim();
        h.submittedAt = '2026-10-17T19:12:00';
        if (h.status === 1) h.status = 2;
        RY.closeDialog();
        RY.refresh();
        RY.refreshChrome();
        RY.toast(h.status === 2 ? '已提交，等待老师批阅' : '已补充图片', 'ok');
        setTimeout(function () { openHomeworkDetail(h.id); }, 300);
      }, 650);
    }
    draw();
  }

  function openCheckinDetail(id) {
    var h = currentData().homework.find(function (x) { return x.id === id; });
    if (!h) return;
    var cal = h.calendar;
    var urlsByDate = {};
    cal.submissions.forEach(function (s) { urlsByDate[s.date] = photoList(s.images); });
    function stateByDate() {
      var map = {};
      cal.submissions.forEach(function (s) { map[s.date] = s.status; });
      return map;
    }
    function buildCal() {
      var m = RY.parseDate(cal.windowStart);
      var c = RY.buildCalendar({
        year: m.getFullYear(), month: m.getMonth(), today: TODAY,
        stateByDate: stateByDate(), windowStart: cal.windowStart, windowEnd: cal.windowEnd
      });
      c.cells.forEach(function (cell) {
        if (!cell) return;
        if (cell.iso > TODAY && cell.state === 'absent') cell.state = 'future';
      });
      return c;
    }
    function bodyHTML() {
      var done = checkinCount(h);
      var checked = todayChecked(h);
      var canToday = inCheckinWindow(h) && !checked;
      var calHtml = RY.calendarHTML(buildCal());
      return '<div class="row" style="flex-wrap:wrap;gap:6px">' + RY.subjectTag(h.subject) + '<span class="pill">打卡任务</span>' +
          (checked ? '<span class="pill pill--ok">今天已打卡</span>' : inCheckinWindow(h) ? '<span class="pill pill--warn">今天待打卡</span>' : '<span class="pill">不在打卡周期</span>') + '</div>' +
        '<h2 class="card-title" style="font-size:21px;margin-top:10px">' + esc(h.title) + '</h2>' +
        '<p class="card-sub" style="margin-top:5px">' + esc(RY.dateLabel(cal.windowStart)) + ' — ' + esc(RY.dateLabel(cal.windowEnd)) + ' · 连续 ' + cal.requiredDays + ' 天</p>' +
        (h.instructions ? '<div class="card card--quiet" style="margin-top:14px"><div class="field-label">任务要求</div><p style="margin-top:5px;font-size:12.5px;line-height:1.7">' + esc(h.instructions) + '</p></div>' : '') +
        '<div class="row" style="margin-top:16px;align-items:flex-end"><span class="display-num" style="font-size:34px;font-weight:600">' + done + '</span><span class="hint">/ ' + cal.requiredDays + ' 天已打卡</span><span class="spacer"></span><span class="mono small" style="color:var(--ink-3)">' + RY.fmtPercent(done / cal.requiredDays, 0) + '</span></div>' +
        progressHTML(done, cal.requiredDays, '') +
        '<div class="calendar" style="margin-top:16px"><div class="calendar-head"><span class="calendar-title">' + RY.monthLabel(RY.parseDate(cal.windowStart).getFullYear(), RY.parseDate(cal.windowStart).getMonth()) + '</span><span class="calendar-range">' + esc(cal.windowStart) + ' — ' + esc(cal.windowEnd) + '</span></div>' +
          '<div class="calendar-body">' + calHtml + '</div>' +
          '<div class="calendar-legend"><span><i class="legend-dot legend-dot--ok"></i>已打卡，点击看照片</span><span><i class="legend-dot"></i>未打卡</span><span><i class="legend-dot legend-dot--future"></i>未到日期</span><span><i class="legend-dot legend-dot--today"></i>今天</span></div>' +
          '<div class="calendar-summary"><div><b>' + done + '</b> 已打卡</div><div><b>' + (cal.requiredDays - done) + '</b> 待完成</div><div><b>' + cal.requiredDays + '</b> 总天数</div></div>' +
        '</div>' +
        '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>每天只能打卡一次，只允许当天提交。周期结束后仍可回看所有已打卡照片。</span></div>';
    }
    var drawer = RY.openDrawer({
      title: '打卡任务',
      overline: 'CHECK-IN · ' + RY.SUBJECTS[h.subject].name,
      body: bodyHTML(),
      footer: inCheckinWindow(h) ? (todayChecked(h)
        ? '<button type="button" class="btn btn--secondary btn--block" data-ck-view>查看今日照片</button>'
        : '<button type="button" class="btn btn--primary btn--block" data-ck-do>' + icon('camera', 15) + '今日打卡</button>')
        : '<button type="button" class="btn btn--secondary btn--block" disabled>不在打卡周期内</button>',
      onMount: function (bodyEl) {
        bodyEl.querySelectorAll('[data-cal-date]').forEach(function (b) {
          b.addEventListener('click', function () {
            var date = b.dataset.calDate;
            var urls = urlsByDate[date] || [];
            if (urls.length) RY.openLightbox(urls, 0, { title: date + ' 打卡照片' });
            else RY.toast('当天没有照片', 'info');
          });
        });
      }
    });
    var foot = drawer.querySelector('.drawer-foot');
    var view = foot && foot.querySelector('[data-ck-view]');
    if (view) view.addEventListener('click', function () {
      var urls = urlsByDate[TODAY] || [];
      if (urls.length) RY.openLightbox(urls, 0, { title: '今日打卡照片' }); else RY.toast('今天没有照片', 'info');
    });
    var doIt = foot && foot.querySelector('[data-ck-do]');
    if (doIt) doIt.addEventListener('click', function () { RY.closeDrawer(); setTimeout(function () { openCheckinDialog(h.id); }, 280); });
  }

  function openCheckinDialog(id) {
    var h = currentData().homework.find(function (x) { return x.id === id; });
    if (!h || !inCheckinWindow(h)) { RY.toast('今天不在打卡周期内', 'bad'); return; }
    if (todayChecked(h)) { RY.toast('今天已经打卡了', 'info'); return; }
    var selected = [];
    var dialog = RY.openDialog({
      tall: false,
      title: '今日打卡',
      subtitle: esc(h.title) + ' · ' + esc(RY.dateLabel(TODAY)),
      body: '', footer: ''
    });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    function draw() {
      bodyEl.innerHTML =
        '<div class="row row--between"><div class="field-label">今日照片<span class="opt">（1–9 张）</span></div><span class="hint">只允许当天提交</span></div>' +
        '<div class="upload-preview" style="margin-top:8px">' + selected.map(function (im, i) {
          return '<div class="up-tile"><img src="' + photoUrl(im) + '" alt=""><button type="button" class="up-remove" data-ck-remove="' + i + '">' + icon('close', 12) + '</button></div>';
        }).join('') + (selected.length < 9 ? '<button type="button" class="up-add" data-ck-add>' + icon('camera', 20) + '<span>拍摄照片</span></button>' : '') + '</div>' +
        '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>打卡任务不需要填写备注。提交后今天不能再重复打卡，照片可在日历中回看。</span></div>';
      bodyEl.querySelectorAll('[data-ck-remove]').forEach(function (b) {
        b.addEventListener('click', function () { selected.splice(+b.dataset.ckRemove, 1); draw(); });
      });
      var add = bodyEl.querySelector('[data-ck-add]');
      if (add) add.addEventListener('click', function () {
        selected.push({ subject: h.subject, seed: 140 + selected.length, kind: 'checkin' });
        draw();
      });
      if (footEl) {
        footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-ck-cancel>取消</button>' +
          '<button type="button" class="btn btn--primary" data-ck-submit ' + (selected.length ? '' : 'disabled') + '>完成打卡</button>';
        footEl.querySelector('[data-ck-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        footEl.querySelector('[data-ck-submit]').addEventListener('click', function () {
          if (!selected.length) return;
          var sub = h.calendar.submissions.find(function (s) { return s.date === TODAY; });
          if (!sub) {
            sub = { date: TODAY, status: 'absent', images: [] };
            h.calendar.submissions.push(sub);
            h.calendar.submissions.sort(function (a, b) { return a.date < b.date ? -1 : 1; });
          }
          sub.status = 'submitted';
          sub.images = selected.slice();
          sub.imageCount = selected.length;
          RY.closeDialog();
          RY.refresh();
          RY.toast('打卡成功，已记录今天的学习', 'ok');
          setTimeout(function () { openCheckinDetail(h.id); }, 300);
        });
      }
    }
    draw();
  }

  /* ----------------------------------------------------------------------
     Vocabulary
     ---------------------------------------------------------------------- */
  function vocab() { return currentData().vocab; }
  function withInDays(iso, days) {
    if (!iso) return false;
    var diff = RY.daysBetween(iso.slice(0, 10), TODAY);
    return diff >= 0 && diff <= days;
  }
  function teacherAdjustedLine(plan) {
    if (!plan || !plan.teacherAdjustedAt) return '';
    var d = RY.parseDate(plan.teacherAdjustedAt.slice(0, 10));
    return '老师在 ' + (d.getMonth() + 1) + ' 月 ' + d.getDate() + ' 日调整了你的计划';
  }
  function vocabTabs() {
    var tabs = [
      { key: 'today', label: '今日' },
      { key: 'plans', label: '计划' },
      { key: 'stats', label: '统计' }
    ];
    return '<div class="vocab-tabs" role="tablist">' + tabs.map(function (t) {
      return '<button type="button" role="tab" aria-selected="' + (UI.vocabTab === t.key) + '" class="vocab-tab ' + (UI.vocabTab === t.key ? 'on' : '') + '" data-act="vocab-tab" data-sub="' + t.key + '">' + t.label + '</button>';
    }).join('') + '</div>';
  }
  function planBadges(plan) {
    if (!plan) return '';
    return '<span class="pill pill--accent">' + (plan.controller === 'Teacher' ? '老师安排' : '自己安排') + '</span>' +
      '<span class="status status--completed status--dotless">' + (plan.status === 'Active' ? '进行中' : plan.status === 'Completed' ? '已完成' : '已结束') + '</span>';
  }
  function recommendedMode(plan, today) {
    if (!plan || !today) return 'review';
    if (today.newWords.learned < today.newWords.target) return 'new';
    if (today.review.inScopeCompleted < today.review.inScopeRequired || today.review.allDue > 0) return 'review';
    if (today.canLearnExtra) return 'extra';
    return 'new';
  }
  function modeButtons(plan, today) {
    var rec = recommendedMode(plan, today);
    var canExtra = plan && today ? today.canLearnExtra : false;
    var newLeft = plan && today ? Math.max(0, today.newWords.target - today.newWords.learned) : 0;
    var reviewLeft = plan && today ? Math.max(0, today.review.inScopeRequired - today.review.inScopeCompleted) : 0;
    var freeDue = !plan ? vocab().freeReviewDue : 0;
    var modes = plan ? [
      { key: 'new', title: '学习新词', sub: newLeft ? '还剩 ' + newLeft + ' 个' : '今日已完成', icon: 'vocab', disabled: newLeft <= 0 },
      { key: 'review', title: '复习到期', sub: today.review.allDue ? today.review.allDue + ' 个到期' : '暂无到期', icon: 'refresh', disabled: today.review.allDue <= 0 },
      { key: 'extra', title: '再学一组', sub: canExtra ? '额外加练' : '打卡后解锁', icon: 'plus', disabled: !canExtra }
    ] : [
      { key: 'review', title: '开始复习', sub: freeDue ? freeDue + ' 个到期' : '暂无到期', icon: 'refresh', disabled: freeDue <= 0 }
    ];
    return '<div class="mode-grid">' + modes.map(function (m) {
      return '<button type="button" class="mode-card ' + (rec === m.key && !m.disabled ? 'recommended' : '') + '" data-act="start-quiz" data-mode="' + m.key + '" ' + (m.disabled ? 'disabled' : '') + '>' +
        (rec === m.key && !m.disabled ? '<span class="rec-tag">推荐</span>' : '') +
        '<span class="mode-icon">' + icon(m.icon, 15) + '</span><b>' + m.title + '</b><small>' + m.sub + '</small></button>';
    }).join('') + '</div>';
  }
  function dailyCard(plan, today) {
    if (!plan) {
      var v = vocab();
      return '<div class="card daily-card">' +
        '<div class="daily-head"><div class="daily-book"><div class="card-sub">暂无进行中的计划</div><h3>自由复习</h3><p>可以复习到期词，也可以创建新的背单词计划。</p></div><span class="pill">独立复习</span></div>' +
        '<div style="display:flex;align-items:baseline;gap:7px"><span class="display-num" style="font-size:44px;line-height:1;font-weight:600">' + v.freeReviewDue + '</span><span class="hint">个词义已到期</span></div>' +
        '<div class="note" style="margin-top:13px">' + icon('info', 14) + '<span>自由复习不计入计划进度，也不会生成打卡。</span></div>' +
        '<div class="daily-actions"><button type="button" class="btn btn--primary btn--sm" data-act="start-quiz" data-mode="review" ' + (v.freeReviewDue <= 0 ? 'disabled' : '') + '>开始复习</button>' +
          '<button type="button" class="btn btn--secondary btn--sm" data-act="open-plan-editor">创建新计划</button></div>' +
      '</div>';
    }
    var newPct = today.newWords.target ? Math.min(100, Math.round(today.newWords.learned / today.newWords.target * 100)) : 100;
    var reviewPct = today.review.inScopeRequired ? Math.min(100, Math.round(today.review.inScopeCompleted / today.review.inScopeRequired * 100)) : 100;
    var note = withInDays(plan.teacherAdjustedAt, 7) ? teacherAdjustedLine(plan) : '';
    return '<div class="card daily-card">' +
      '<div class="daily-head"><div class="daily-book"><div class="card-sub">今日任务 · ' + (function () { var d = RY.parseDate(TODAY); return (d.getMonth() + 1) + ' 月 ' + d.getDate() + ' 日 · 周' + RY.WEEKDAYS[d.getDay()]; })() + '</div><h3>' + esc(bookTitle(plan)) + '</h3><p>' + esc(planScope(plan)) + ' · 每日 ' + plan.dailyNewWords + ' 词</p></div>' +
        '<div class="plan-status">' + planBadges(plan) + '</div></div>' +
      (note ? '<div class="teacher-line">' + icon('sparkles', 13) + '<span>' + esc(note) + '</span></div>' : '') +
      '<div class="daily-rings"><div class="ring" style="--p:' + newPct + '"><div class="ring-content"><b>' + today.newWords.learned + '/' + today.newWords.target + '</b><small>今日新词</small></div></div>' +
        '<div class="daily-meters">' +
          '<div class="meter"><div class="meter-head"><span>计划范围内复习</span><b>' + today.review.inScopeCompleted + ' / ' + today.review.inScopeRequired + '</b></div>' + progressHTML(today.review.inScopeCompleted, today.review.inScopeRequired, 'ok') + '</div>' +
          '<div class="due-line"><span>全部到期复习</span><b>' + today.review.allDue + ' 个</b><span class="hint">范围外不计入打卡</span></div>' +
        '</div></div>' +
      '<div class="daily-status">' + (today.dayCompleted ? '<span class="stamp stamp--done">' + icon('checkCircle', 14) + '今天已打卡</span>' : '<span class="stamp">' + icon('clock', 14) + '完成两项即可打卡</span>') +
        '<span class="hint">范围外复习不影响打卡要求</span></div>' +
    '</div>';
  }
  function renderQuizIdle(plan, today) {
    return '<div class="quiz card quiz--launch" id="quizCard">' +
      '<div class="quiz-top"><span class="quiz-kind">VOCAB</span><span class="q-desc">' + (plan ? '按建议顺序完成即可打卡' : '没有计划，也可以复习到期词') + '</span><span class="q-index">今日</span></div>' +
      '<div class="quiz-idle"><div class="idle-mark">' + icon('vocab', 24) + '</div><h3>' + (plan ? '从一组词开始' : '开始自由复习') + '</h3>' +
        '<p>进入后全屏专注作答，一屏完成一题；每题作答即保存，随时可以退出。</p>' +
        modeButtons(plan, today) + '</div>' +
    '</div>';
  }
  function quizDirectionLabel(q) {
    return q.direction === 'EnglishToChinese' ? '选择对应的中文释义' : q.direction === 'ChineseToEnglish' ? '选择对应的英文单词' : '填写缺少的字母';
  }
  /* 沉浸式背单词：全屏一屏一题，固定底部操作区，选项本身承担对错反馈 */
  function sessionProgress(plan, today) {
    var q = UI.quiz;
    if (plan && today && q.mode === 'new') return { label: '今日新词', done: today.newWords.learned, total: today.newWords.target };
    if (plan && today && q.mode === 'review' && today.review.inScopeCompleted < today.review.inScopeRequired) {
      return { label: '范围内复习', done: today.review.inScopeCompleted, total: today.review.inScopeRequired };
    }
    if (plan && today && q.mode === 'review') return { label: '到期复习', text: '剩余 ' + today.review.allDue };
    if (q.mode === 'extra') return { label: '再学一组', text: '已答 ' + q.answered };
    return { label: '自由复习', text: '剩余 ' + vocab().freeReviewDue };
  }
  function modeAvailable(mode, plan, today) {
    if (!plan || !today) return mode === 'review' && vocab().freeReviewDue > 0;
    if (mode === 'new') return today.newWords.learned < today.newWords.target;
    if (mode === 'review') return today.review.allDue > 0;
    return !!today.canLearnExtra;
  }
  function modeActionLabel(mode) { return mode === 'new' ? '学习新词' : mode === 'review' ? '复习到期' : '再学一组'; }
  function renderStudyDone(plan, today) {
    var q = UI.quiz;
    var next = ['new', 'review', 'extra'].filter(function (m) { return m !== q.mode && modeAvailable(m, plan, today); })[0];
    return '<main class="study-main study-main--done">' +
        '<div class="study-done"><div class="study-done-mark">' + icon('checkCircle', 30) + '</div>' +
          '<h2>' + esc(q.done) + '</h2>' +
          '<p>本轮作答 <b>' + q.answered + '</b> 题 · 答对 <b>' + q.correct + '</b> 题</p>' +
          (plan && today && today.dayCompleted ? '<span class="stamp stamp--done">' + icon('checkCircle', 14) + '今天已打卡</span>' : '') +
        '</div>' +
      '</main>' +
      '<footer class="study-foot">' +
        (next ? '<button type="button" class="btn btn--primary study-btn" data-act="start-quiz" data-mode="' + next + '">继续 · ' + modeActionLabel(next) + '</button>' : '') +
        '<button type="button" class="btn ' + (next ? 'btn--quiet' : 'btn--primary') + ' study-btn" data-act="exit-study">返回今日</button>' +
      '</footer>';
  }
  function renderStudySession(plan, today) {
    var q = UI.quiz;
    var p = sessionProgress(plan, today);
    var pct = p.total ? Math.min(100, Math.round(p.done / p.total * 100)) : null;
    var head = '<header class="study-head">' +
      '<button type="button" class="study-exit" data-act="exit-study" aria-label="退出背单词">' + icon('close', 20) + '</button>' +
      '<div class="study-progress"><div class="study-progress-text"><span>' + esc(p.label) + '</span><b>' + (p.total ? p.done + ' / ' + p.total : esc(p.text)) + '</b></div>' +
        '<div class="study-bar' + (pct === null ? ' study-bar--idle' : '') + '"><i style="width:' + (pct === null ? 0 : pct) + '%"></i></div></div>' +
    '</header>';
    if (q.done) return head + renderStudyDone(plan, today);
    var question = q.question;
    var dir = question.direction;
    var result = q.result;
    var main = '';
    if (dir === 'FillLetters') {
      var blankIndex = 0;
      var inputs = question.pattern.map(function (ch, pos) {
        if (ch !== null) return '<span class="lt">' + esc(ch) + '</span>';
        var k = blankIndex++;
        var value = q.letters && q.letters[k] ? q.letters[k] : '';
        var cls = '';
        if (result) {
          var correctChar = Array.from(question.word)[pos] || '';
          cls = String(value).toUpperCase() === correctChar.toUpperCase() ? 'ok' : 'bad';
        }
        return '<input class="lt-in ' + cls + '" data-letter="' + k + '" data-pos="' + pos + '" maxlength="1" value="' + esc(value) + '" ' + (result ? 'disabled' : '') + ' autocomplete="off" autocapitalize="off" spellcheck="false" aria-label="第 ' + (k + 1) + ' 个空">';
      }).join('');
      main = '<div class="letter-word" lang="en">' + inputs + '</div>' +
        '<div class="study-answer' + (result && result !== 'Correct' ? '' : ' is-hidden') + '" lang="en">' + icon('check', 14) + esc(question.word) + '</div>';
    } else {
      main = '<div class="options study-options">' + question.options.map(function (opt, i) {
        var cls = '';
        var mark = '';
        if (result) {
          if (i === question.correct) { cls = 'correct'; mark = '<span class="mark" aria-label="正确答案">' + icon('check', 16) + '</span>'; }
          else if (i === q.selected) { cls = 'wrong'; mark = '<span class="mark" aria-label="你的选择">' + icon('close', 16) + '</span>'; }
        }
        return '<button type="button" class="option ' + cls + '" data-act="answer-option" data-index="' + i + '" ' + (result ? 'disabled' : '') + (dir === 'ChineseToEnglish' ? ' lang="en"' : '') + '><span class="key">' + (i + 1) + '</span><span class="text">' + esc(opt) + '</span>' + mark + '</button>';
      }).join('') + '</div>';
    }
    // 中译英与填空题在作答前不能播放读音（会泄露答案），用占位保持布局不跳动
    var showAudio = dir === 'EnglishToChinese' || !!result;
    var audio = '<div class="audio-row' + (showAudio ? '' : ' is-hidden') + '">' +
      '<button type="button" class="audio-btn" data-act="play-audio" data-locale="en-GB" data-word="' + esc(question.word) + '"' + (showAudio ? '' : ' tabindex="-1"') + '>' + icon('sound', 12) + '英</button>' +
      '<button type="button" class="audio-btn" data-act="play-audio" data-locale="en-US" data-word="' + esc(question.word) + '"' + (showAudio ? '' : ' tabindex="-1"') + '>' + icon('sound', 12) + '美</button></div>';
    var foot;
    if (result) foot = '<button type="button" class="btn btn--primary study-btn" data-act="next-question">下一题</button>';
    else if (dir === 'FillLetters') foot = '<button type="button" class="btn btn--quiet study-btn study-btn--half" data-act="answer-unknown">不认识</button><button type="button" class="btn btn--primary study-btn study-btn--half" data-act="submit-fill" disabled>提交</button>';
    else foot = '<button type="button" class="btn btn--quiet study-btn" data-act="answer-unknown">不认识</button>';
    return head +
      '<main class="study-main' + (dir === 'FillLetters' ? ' study-main--fill' : '') + '" data-q="' + q.index + '">' +
        '<div class="study-prompt"><div class="study-dir">' + quizDirectionLabel(question) + '</div>' +
          '<div class="prompt-word ' + (dir !== 'EnglishToChinese' ? 'prompt-word--zh' : '') + '" ' + (dir === 'EnglishToChinese' ? 'lang="en"' : '') + '>' + esc(question.prompt) + '</div>' +
          audio + '</div>' +
        main +
      '</main>' +
      '<footer class="study-foot">' + foot + '<div class="study-keys">' + (dir === 'FillLetters' ? 'Enter 提交 / 下一题' : '1–4 选择 · Enter 下一题') + ' · Esc 退出</div></footer>';
  }
  function syncStudySession(tab) {
    var host = document.getElementById('studySession');
    if (UI.quiz && (tab !== 'vocab' || UI.vocabTab !== 'today')) UI.quiz = null;
    if (!UI.quiz) {
      if (host) host.remove();
      document.body.classList.remove('is-studying');
      return null;
    }
    var fresh = !host;
    if (fresh) {
      host = document.createElement('div');
      host.id = 'studySession';
      host.className = 'study';
      host.setAttribute('role', 'dialog');
      host.setAttribute('aria-modal', 'true');
      host.setAttribute('aria-label', '背单词');
      (document.getElementById('app') || document.body).appendChild(host);
    }
    var previous = host.dataset.q;
    var v = vocab();
    host.innerHTML = renderStudySession(v.plan, v.today);
    var key = UI.quiz.done ? 'done' : String(UI.quiz.index);
    host.dataset.q = key;
    if (fresh) {
      host.classList.add('study--enter');
      setTimeout(function () { host.classList.remove('study--enter'); }, 320);
    } else if (previous !== key) {
      var main = host.querySelector('.study-main');
      if (main) main.classList.add('is-new');
    }
    document.body.classList.add('is-studying');
    return host;
  }
  function exitStudy() {
    if (!UI.quiz) return;
    UI.quiz = null;
    RY.refresh(false);
  }
  function isDesktop() { return window.matchMedia && window.matchMedia('(min-width:1024px)').matches; }
  function nextQuestion(mode) {
    var v = vocab();
    var plan = v.plan;
    var today = v.today;
    var currentMode = mode || (UI.quiz ? UI.quiz.mode : null) || recommendedMode(plan, today);
    if (plan && today) {
      if (currentMode === 'new' && today.newWords.learned >= today.newWords.target) return finishSession(currentMode, '今日新词已学完', '今天的新词已经学完了');
      if (currentMode === 'review' && today.review.allDue <= 0) return finishSession(currentMode, '到期复习已完成', '暂时没有到期复习');
      if (currentMode === 'extra' && !today.canLearnExtra) { RY.toast('完成今日任务后解锁再学一组', 'info'); return; }
    }
    if (!plan && currentMode === 'review' && v.freeReviewDue <= 0) return finishSession(currentMode, '到期复习已完成', '暂无到期复习');
    var previous = UI.quiz ? UI.quiz.count : 0;
    var sameRun = UI.quiz && UI.quiz.mode === currentMode;
    var pool = QUESTION_POOL;
    var question = pool[(previous + (currentMode === 'review' ? 1 : 0)) % pool.length];
    if (currentMode === 'extra' && question.direction !== 'FillLetters') question = pool[2];
    UI.quiz = {
      mode: currentMode,
      question: question,
      index: previous + 1,
      count: previous + 1,
      result: null,
      selected: null,
      letters: [],
      answered: sameRun ? UI.quiz.answered : 0,
      correct: sameRun ? UI.quiz.correct : 0
    };
    RY.refresh(false);
  }
  function finishSession(mode, title, toastText) {
    if (!UI.quiz) { RY.toast(toastText, 'info'); return; }
    var sameRun = UI.quiz.mode === mode;
    UI.quiz = { mode: mode, done: title, count: UI.quiz.count, index: UI.quiz.index, answered: sameRun ? UI.quiz.answered : 0, correct: sameRun ? UI.quiz.correct : 0 };
    RY.refresh(false);
  }
  function answerMode(result) {
    if (!UI.quiz || UI.quiz.result) return;
    UI.quiz.result = result;
    UI.quiz.answered += 1;
    if (result === 'Correct') UI.quiz.correct += 1;
    var v = vocab();
    var plan = v.plan;
    var today = v.today;
    if (plan && today) {
      var was = today.dayCompleted;
      if (UI.quiz.mode === 'new') today.newWords.learned = Math.min(today.newWords.target, today.newWords.learned + 1);
      if (UI.quiz.mode === 'review') {
        today.review.inScopeCompleted = Math.min(today.review.inScopeRequired, today.review.inScopeCompleted + 1);
        today.review.allDue = Math.max(0, today.review.allDue - 1);
      }
      today.dayCompleted = today.newWords.learned >= today.newWords.target && today.review.inScopeCompleted >= today.review.inScopeRequired;
      if (!was && today.dayCompleted) {
        today.canLearnExtra = true;
        setTimeout(function () { RY.toast('今日任务完成，已自动打卡', 'ok'); }, 260);
      }
    } else if (result === 'Correct' && v.freeReviewDue > 0) {
      v.freeReviewDue -= 1;
    }
    RY.refresh(false);
  }
  function openPlanEditor() {
    var v = vocab();
    var plan = v.plan;
    var locked = plan && plan.controller === 'Teacher';
    var originalDaily = plan ? plan.dailyNewWords : 20;
    var state = {
      bookId: plan ? plan.bookId : '',
      unitIds: plan && plan.unitIds ? plan.unitIds.slice() : [],
      daily: plan ? plan.dailyNewWords : 20,
      category: '全部',
      grade: '全部'
    };
    var dialog = RY.openDialog({
      title: plan ? (locked ? '调整每日新词' : '调整计划') : '创建背单词计划',
      subtitle: locked ? '老师在管理这个计划。你只能提高每日新词数量，其他参数请联系老师。' : '选择词书与范围，设定每天的学习量。',
      tall: true, body: '', footer: ''
    });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    function books() {
      return v.catalog.filter(function (b) {
        if (!locked && state.category !== '全部' && b.category !== state.category) return false;
        if (!locked && state.grade !== '全部' && b.grade !== state.grade) return false;
        return true;
      });
    }
    function currentBook() { return v.catalog.find(function (b) { return b.id === state.bookId; }); }
    function scopeWords() {
      var b = currentBook();
      if (!b) return 0;
      if (!state.unitIds.length) return b.units.reduce(function (sum, u) { return sum + u.wordCount; }, 0);
      return b.units.filter(function (u) { return state.unitIds.indexOf(u.id) >= 0; }).reduce(function (sum, u) { return sum + u.wordCount; }, 0);
    }
    function draw() {
      var b = currentBook();
      var totalWords = scopeWords();
      var days = state.daily > 0 ? Math.ceil(totalWords / state.daily) : 0;
      var categories = ['全部'].concat(Array.from(new Set(v.catalog.map(function (x) { return x.category; }))));
      var grades = ['全部'].concat(Array.from(new Set(v.catalog.map(function (x) { return x.grade; }))));
      var filterRow = locked ? '' :
        '<div class="chips" style="margin-bottom:8px">' + categories.map(function (c) {
          return '<button type="button" class="chip ' + (state.category === c ? 'on' : '') + '" data-plan-cat="' + esc(c) + '">' + esc(c) + '</button>';
        }).join('') + '</div>' +
        '<div class="chips" style="margin-bottom:10px">' + grades.map(function (g) {
          return '<button type="button" class="chip ' + (state.grade === g ? 'on' : '') + '" data-plan-grade="' + esc(g) + '">' + esc(g) + '</button>';
        }).join('') + '</div>';
      var bookList = locked ? '<div class="book-option on">' + bookCover(bookTitle(plan), 0) + '<span class="book-meta"><b>' + esc(bookTitle(plan)) + '</b><small>' + esc(planScope(plan)) + ' · 共 ' + plan.totalWords + ' 词</small></span><span class="check">' + icon('check', 11) + '</span></div>' :
        '<div class="book-list">' + (books().length ? books().map(function (bk, i) {
          return '<button type="button" class="book-option ' + (state.bookId === bk.id ? 'on' : '') + '" data-plan-book="' + bk.id + '">' + bookCover(bk.title, i) +
            '<span class="book-meta"><b>' + esc(bk.title) + '</b><small>' + esc(bk.publisher) + ' · ' + bk.units.reduce(function (n, u) { return n + u.wordCount; }, 0) + ' 词</small></span>' +
            '<span class="check">' + icon('check', 11) + '</span></button>';
        }).join('') : '<div class="empty" style="padding:20px"><h3>没有匹配的词书</h3><p>换一个筛选条件试试。</p></div>') + '</div>';
      var unitSection = b && !locked ? '<div class="form-section"><div class="form-section-head"><b>单元范围</b><small>不选即整本书；按点选顺序显示</small></div>' +
          '<div class="unit-list">' + b.units.map(function (u) {
            var order = state.unitIds.indexOf(u.id);
            return '<button type="button" class="unit-option ' + (order >= 0 ? 'on' : '') + '" data-plan-unit="' + u.id + '">' +
              '<span class="order">' + (order >= 0 ? order + 1 : '') + '</span><span>' + esc(u.title) + '</span><span class="words">' + u.wordCount + ' 词</span></button>';
          }).join('') + '</div>' +
          '<div class="row" style="margin-top:8px"><span class="hint">' + (state.unitIds.length ? '已选择 ' + state.unitIds.length + ' 个单元' : '未选择单元，将学习整本书') + '</span><button type="button" class="text-link" style="margin-left:auto" data-plan-clear>清空，学整本书</button></div></div>' : '';
      var dailyMin = locked ? originalDaily : 1;
      var saveDisabled = !state.bookId || state.daily < dailyMin || state.daily > 200 || (locked && state.daily <= originalDaily);
      bodyEl.innerHTML =
        '<div class="form-section"><div class="form-section-head"><b>选择词书</b><small>词库目录</small></div>' + filterRow + bookList + '</div>' +
        unitSection +
        '<div class="form-section"><div class="form-section-head"><b>每日新词</b><small>1–200 个</small></div>' +
          '<div class="row"><div class="stepper"><button type="button" data-plan-step="-5" aria-label="减少 5 个">−</button><input type="number" min="' + dailyMin + '" max="200" value="' + state.daily + '" data-plan-daily><button type="button" data-plan-step="5" aria-label="增加 5 个">+</button></div>' +
            '<div class="presets">' + [10, 20, 30, 50].map(function (n) {
              return '<button type="button" class="preset ' + (state.daily === n ? 'on' : '') + '" data-plan-preset="' + n + '" ' + (n < dailyMin ? 'disabled' : '') + '>' + n + '</button>';
            }).join('') + '</div></div>' +
          '<div class="f-hint" style="margin-top:7px">' + (locked ? '当前计划每日 ' + originalDaily + ' 词，只能提高。' : '每日数量只影响新词，复习会按记忆曲线安排。') + '</div>' +
          (b ? '<div class="note" style="margin-top:10px">' + icon('bookOpen', 14) + '<span>当前范围约 ' + totalWords + ' 词' + (state.unitIds.length ? '（按单元词数相加，服务端会跨单元去重）' : '（整本书）') + '，预计 ' + (days || '—') + ' 天完成。</span></div>' : '') +
        '</div>' +
        (!locked && plan ? '<div class="form-section"><button type="button" class="text-link" style="color:var(--bad)" data-plan-end>结束当前计划</button><span class="hint" style="margin-left:8px">结束后不再安排新词，已学词仍会继续复习。</span></div>' : '') +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>保存后按新参数继续学习。教师安排的计划只能提高每日数量；换书、改范围或结束计划请联系老师。</span></div>';
      if (footEl) {
        footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-plan-cancel>取消</button>' +
          '<button type="button" class="btn btn--primary" data-plan-save ' + (saveDisabled ? 'disabled' : '') + '>' + (plan ? '保存计划' : '创建计划') + '</button>';
        footEl.querySelector('[data-plan-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        footEl.querySelector('[data-plan-save]').addEventListener('click', save);
      }
      bodyEl.querySelectorAll('[data-plan-cat]').forEach(function (btn) { btn.addEventListener('click', function () { state.category = btn.dataset.planCat; state.grade = '全部'; draw(); }); });
      bodyEl.querySelectorAll('[data-plan-grade]').forEach(function (btn) { btn.addEventListener('click', function () { state.grade = btn.dataset.planGrade; draw(); }); });
      bodyEl.querySelectorAll('[data-plan-book]').forEach(function (btn) { btn.addEventListener('click', function () {
        if (state.bookId !== btn.dataset.planBook) { state.bookId = btn.dataset.planBook; state.unitIds = []; }
        draw();
      }); });
      bodyEl.querySelectorAll('[data-plan-unit]').forEach(function (btn) { btn.addEventListener('click', function () {
        var id = btn.dataset.planUnit;
        var idx = state.unitIds.indexOf(id);
        if (idx >= 0) state.unitIds.splice(idx, 1); else state.unitIds.push(id);
        draw();
      }); });
      var clear = bodyEl.querySelector('[data-plan-clear]');
      if (clear) clear.addEventListener('click', function () { state.unitIds = []; draw(); });
      bodyEl.querySelectorAll('[data-plan-step]').forEach(function (btn) { btn.addEventListener('click', function () {
        var delta = +btn.dataset.planStep;
        state.daily = Math.max(locked ? originalDaily : 1, Math.min(200, state.daily + delta));
        draw();
      }); });
      bodyEl.querySelectorAll('[data-plan-preset]').forEach(function (btn) { btn.addEventListener('click', function () {
        state.daily = Math.max(locked ? originalDaily : 1, Math.min(200, +btn.dataset.planPreset));
        draw();
      }); });
      var input = bodyEl.querySelector('[data-plan-daily]');
      if (input) input.addEventListener('change', function () {
        var n = Math.round(+input.value);
        if (!isFinite(n)) n = state.daily;
        state.daily = Math.max(locked ? originalDaily : 1, Math.min(200, n));
        draw();
      });
      var end = bodyEl.querySelector('[data-plan-end]');
      if (end) end.addEventListener('click', function () {
        RY.confirmDialog({
          title: '结束计划', message: '结束后不再安排新词，已学单词的复习仍会继续。确定结束吗？', confirmText: '结束计划', danger: true,
          onConfirm: function () {
            v.latestFinished = Object.assign({}, v.plan, { status: 'Ended' });
            v.plan = null;
            v.today = null;
            v.freeReviewDue = 12;
            RY.closeDialog();
            RY.refresh();
            RY.toast('计划已结束', 'ok');
          }
        });
      });
    }
    function save() {
      if (!state.bookId) { RY.toast('请选择词书', 'bad'); return; }
      if (state.daily < 1 || state.daily > 200) { RY.toast('每日新词需在 1–200 之间', 'bad'); return; }
      if (locked && state.daily <= originalDaily) { RY.toast('只能提高每日新词数量', 'bad'); return; }
      var btn = footEl.querySelector('[data-plan-save]');
      btn.disabled = true;
      btn.innerHTML = '<span class="spinner spinner--light"></span> 保存中…';
      var isNew = !v.plan;
      setTimeout(function () {
        var b = currentBook();
        var total = state.unitIds.length ? b.units.filter(function (u) { return state.unitIds.indexOf(u.id) >= 0; }).reduce(function (n, u) { return n + u.wordCount; }, 0) : b.units.reduce(function (n, u) { return n + u.wordCount; }, 0);
        if (v.plan) {
          if (!locked) {
            v.plan.bookId = b.id;
            v.plan.bookTitle = b.title;
            v.plan.unitIds = state.unitIds.slice();
            v.plan.unitNames = state.unitIds.length ? state.unitIds.map(function (id) { var u = b.units.find(function (x) { return x.id === id; }); return u ? u.title.split(' ').slice(0, 2).join(' ') : id; }) : ['整本书'];
            v.plan.totalWords = total;
          }
          v.plan.dailyNewWords = state.daily;
          v.plan.version = (v.plan.version || 1) + 1;
          if (v.today) v.today.newWords.target = Math.max(v.today.newWords.learned, state.daily);
        } else {
          v.plan = {
            id: 'plan-' + Math.floor(Math.random() * 900 + 100), bookId: b.id, bookTitle: b.title,
            unitIds: state.unitIds.slice(), unitNames: state.unitIds.length ? state.unitIds.map(function (id) { var u = b.units.find(function (x) { return x.id === id; }); return u ? u.title.split(' ').slice(0, 2).join(' ') : id; }) : ['整本书'],
            dailyNewWords: state.daily, controller: 'Student', status: 'Active', startDate: TODAY, totalWords: total, version: 1
          };
          v.today = { newWords: { target: state.daily, learned: 0 }, review: { inScopeRequired: 0, inScopeCompleted: 0, allDue: 0 }, dayCompleted: false, canLearnExtra: false };
        }
        RY.closeDialog();
        RY.refresh();
        RY.toast(isNew ? '计划已创建，今天先学一组' : '计划已保存', 'ok');
      }, 560);
    }
    draw();
  }
  function renderVocabulary(sub) {
    UI.vocabTab = sub || UI.vocabTab || 'today';
    if (['today', 'plans', 'stats'].indexOf(UI.vocabTab) < 0) UI.vocabTab = 'today';
    var v = vocab();
    var body = '';
    if (UI.vocabTab === 'today') {
      body = '<div class="vocab-layout">' +
        '<div class="vocab-side">' + dailyCard(v.plan, v.today) +
          '<div class="mobile-modes">' + modeButtons(v.plan, v.today) + '</div>' +
          (v.plan ? '<div class="vocab-desktop-only" style="margin-top:14px"><div class="card"><div class="plan-book">' + bookCover(bookTitle(v.plan), 0) +
            '<div style="min-width:0;flex:1"><div class="section-count">当前计划</div><h3 class="card-title" style="font-size:16px;margin-top:2px">' + esc(bookTitle(v.plan)) + '</h3><p class="card-sub">' + esc(planScope(v.plan)) + '</p></div>' +
            '<button type="button" class="text-link" data-act="vocab-tab" data-sub="plans">查看计划 ' + icon('chevronRight', 12) + '</button></div>' +
            '<dl class="plan-facts" style="margin-top:12px"><div class="fact"><dt>每日新词</dt><dd>' + v.plan.dailyNewWords + ' 词</dd></div><div class="fact"><dt>计划总词数</dt><dd class="mono">' + v.plan.totalWords + '</dd></div><div class="fact"><dt>开始日期</dt><dd class="mono">' + esc(v.plan.startDate) + '</dd></div><div class="fact"><dt>控制方</dt><dd>' + (v.plan.controller === 'Teacher' ? '老师安排' : '自己安排') + '</dd></div></dl></div></div>' : '') +
          '<div class="vocab-desktop-only" style="margin-top:14px"><div class="note">' + icon('info', 14) + '<span>桌面快捷键：数字 1–4 选择答案，Enter 进入下一题，Esc 退出专注模式。移动端不显示按键提示。</span></div></div>' +
        '</div>' +
        renderQuizIdle(v.plan, v.today) +
      '</div>';
    } else if (UI.vocabTab === 'plans') {
      var plan = v.plan;
      var latest = v.latestFinished;
      body = '<div class="two-col"><div>' +
        (plan ? '<div class="card plan-card"><div class="plan-book">' + bookCover(bookTitle(plan), 0) +
            '<div style="min-width:0;flex:1"><div class="plan-status">' + planBadges(plan) + '</div><h3 class="card-title" style="margin-top:7px;font-size:18px">' + esc(bookTitle(plan)) + '</h3><p class="card-sub">' + esc(planScope(plan)) + ' · 开始于 ' + esc(RY.dateLabel(plan.startDate)) + '</p></div></div>' +
            (teacherAdjustedLine(plan) ? '<div class="note note--accent" style="margin-top:12px">' + icon('sparkles', 14) + '<span>' + esc(teacherAdjustedLine(plan)) + '</span></div>' : '') +
            '<dl class="plan-facts"><div class="fact"><dt>每日新词</dt><dd>' + plan.dailyNewWords + ' 词</dd></div><div class="fact"><dt>计划总词数</dt><dd class="mono">' + plan.totalWords + '</dd></div><div class="fact"><dt>范围</dt><dd>' + (plan.unitIds && plan.unitIds.length ? plan.unitIds.length + ' 个单元' : '整本书') + '</dd></div><div class="fact"><dt>控制方</dt><dd>' + (plan.controller === 'Teacher' ? '老师' : '学生') + '</dd></div></dl>' +
            (teacherAdjustedLine(plan) ? '' : '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>' + (plan.controller === 'Teacher' ? '老师控制的计划只能提高每日数量；换书、改范围和结束计划需要联系老师。' : '你可以换书、调整范围和结束计划；结束后已学单词的复习仍会继续。') + '</span></div>') +
            '<button type="button" class="btn btn--primary btn--block" style="margin-top:14px" data-act="open-plan-editor">' + icon('edit', 14) + (plan.controller === 'Teacher' ? '提高每日新词' : '调整计划') + '</button>' +
          '</div>' : '<div class="card card--quiet" style="padding:24px"><div class="empty" style="border:0;padding:18px 10px"><div class="empty-art">' + ART.empty('paper') + '</div><h3>还没有进行中的计划</h3><p>选一本词书，给自己安排一段每天都能完成的节奏。</p><button type="button" class="btn btn--primary btn--sm" data-act="open-plan-editor">' + icon('plus', 14) + '创建计划</button></div></div>') +
        (latest ? '<div class="section"><div class="section-head"><h3 class="section-title">最近结束的计划</h3><span class="section-count">只读</span></div>' +
          '<div class="card"><div class="plan-book">' + bookCover(bookTitle(latest), 2) + '<div><div class="section-count">' + (latest.status === 'Completed' ? '已完成' : '已结束') + '</div><h3 class="card-title" style="font-size:15px">' + esc(bookTitle(latest)) + '</h3><p class="card-sub">' + esc(planScope(latest)) + ' · 每日 ' + latest.dailyNewWords + ' 词 · 共 ' + latest.totalWords + ' 词</p></div></div></div></div>' : '') +
      '</div><div>' +
        '<div class="card"><div class="card-head"><div class="card-head-main"><h3 class="card-title">计划规则</h3><p class="card-sub">来自真实学习口径</p></div></div>' +
          '<ul class="rule-list" style="margin-top:12px">' +
            '<li>' + icon('check', 13) + '每天完成「新词 + 计划范围内复习」即自动打卡。</li>' +
            '<li>' + icon('check', 13) + '范围外的到期复习不会改变打卡要求。</li>' +
            '<li>' + icon('check', 13) + '每日新词 1–200 个；老师安排的计划只能由老师提高。</li>' +
            '<li>' + icon('check', 13) + '结束计划不再安排新词，已学词继续复习。</li>' +
          '</ul></div>' +
      '</div></div>';
    } else {
      body = renderVocabStats();
    }
    return '<div class="page page--wide">' +
      pageHead({ cn: '词汇学习', en: 'VOCABULARY' }, '背单词',
        '按记忆曲线安排新词与复习，进度全部来自真实记录。',
        '<span class="page-head-note">' + icon('bookOpen', 13) + '数据来自学习记录' + '</span>') +
      vocabTabs() + body +
    '</div>';
  }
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
  function renderVocabStats() {
    var v = vocab();
    var ov = v.overview;
    var ep = v.errorProne;
    var items = ep.items.slice(UI.epPage * 3, UI.epPage * 3 + 3);
    var totalPages = Math.max(1, Math.ceil(ep.items.length / 3));
    function directionRow(label, d) {
      var rate = d.correctRate;
      return '<div class="ep-direction"><span>' + label + '</span><div class="bar"><i style="width:' + (rate == null ? 0 : Math.round(rate * 100)) + '%"></i></div><b>' + (rate == null ? '暂无作答' : RY.fmtPercent(rate, 0)) + '</b></div>';
    }
    var cards = items.length ? items.map(function (item) {
      return '<article class="card ep-card"><div class="ep-head"><div class="ep-word"><h4 lang="en">' + esc(item.word) + '</h4><p>' + esc(item.meaning) + '</p></div>' +
          '<div class="ep-rate"><b>错 ' + item.errorCount + ' / ' + item.attemptCount + '</b><small>错误率 ' + RY.fmtPercent(item.errorRate, 0) + '</small></div></div>' +
        '<div class="ep-directions">' + directionRow('英→中', item.englishToChinese) + directionRow('中→英', item.chineseToEnglish) + directionRow('填字母', item.fillLetters) + '</div>' +
        '<div class="ep-tags">' + item.reasons.map(function (r) { return '<span>' + (r === 'high-error-rate' ? '错误率高' : '反复遗忘') + '</span>'; }).join('') +
          (item.historyInsufficient ? '<span style="color:var(--warn);background:var(--warn-soft)">历史数据不足</span>' : '') + '</div>' +
        '<details class="fold" style="margin-top:10px"><summary>详细记录</summary><div class="fold-body">' +
          '<p>真实作答 ' + item.attemptCount + ' 次，错误 ' + item.errorCount + ' 次；最近作答：' + (item.lastAnsweredAt ? RY.dateLabel(item.lastAnsweredAt.slice(0, 10)) : '暂无作答') + '。</p>' +
          '<p>真实遗忘 <b>' + item.recordedForgetCount + '</b> 次；窗口总次数：' + (item.forgetCount == null ? '未知（历史数据不足）' : item.forgetCount + ' 次') + '。</p>' +
          '<p>状态覆盖起点：' + esc(item.stateCoverageStart || '暂无可验证起点') + ' · 作答覆盖起点：' + esc(item.answerCoverageStart || '暂无可验证起点') + '。</p>' +
        '</div></details></article>';
    }).join('') : '<div class="empty">' + ART.empty('search') + '<h3>当前页没有易错词义</h3><p>继续学习后，系统会根据作答与遗忘记录筛选。</p></div>';
    return '<div class="two-col"><div>' +
        '<div class="card card--pad-lg"><div class="metrics-row">' +
            '<div class="metric"><div class="metric-label">词汇量 · 系统内已掌握</div><div class="metric-value display-num">' + ov.vocabularySize + '<small>词</small></div></div>' +
            '<div class="metric"><div class="metric-label">全部到期复习</div><div class="metric-value display-num" style="color:var(--accent)">' + ov.dueReviews + '<small>个</small></div></div>' +
          '</div>' + stageBlock(ov) +
          '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>新词只统计当前计划范围；其他阶段来自全部学习历史。四阶段相加不等于计划总词数，词汇量也不是真实词汇量估算。</span></div>' +
          (v.plan ? '<p class="hint" style="margin-top:12px">当前计划：' + esc(bookTitle(v.plan)) + ' · 每日 ' + v.plan.dailyNewWords + ' 词 · 共 ' + v.plan.totalWords + ' 词</p>' : '<p class="hint" style="margin-top:12px">没有进行中的计划，统计仍保留全部学习历史。</p>') +
        '</div>' +
        '<div class="section"><div class="section-head"><h3 class="section-title">易错词义</h3><span class="section-count">近 ' + ep.windowDays + ' 天 · 共 ' + ep.total + ' 个</span><button type="button" class="section-link" data-act="refresh-stats">' + icon('refresh', 12) + '刷新</button></div>' +
          '<details class="fold" style="margin-bottom:10px"><summary>判定依据与数据覆盖</summary><div class="fold-body"><p>作答至少 ' + ep.thresholds.minimumAttempts + ' 次且错误率 ≥ ' + RY.fmtPercent(ep.thresholds.errorRateThreshold, 0) + '，或记录到复习→重新学习至少 ' + ep.thresholds.minimumForgetCount + ' 次。</p>' +
            '<p>' + (ep.historyInsufficient ? '历史数据不足，部分易错词义可能尚未识别。' : '历史覆盖完整；空比例显示为「暂无作答」，未知遗忘显示为「未知」。') + '</p></div></details>' +
          '<div class="list-stack">' + cards + '</div>' +
          (ep.items.length > 3 ? '<div class="pagination"><span>第 ' + (UI.epPage + 1) + ' 页 · 共 ' + totalPages + ' 页</span><div class="page-ctrl"><button type="button" data-act="ep-page" data-page="' + Math.max(0, UI.epPage - 1) + '" ' + (UI.epPage === 0 ? 'disabled' : '') + '>上一页</button><button type="button" data-act="ep-page" data-page="' + Math.min(totalPages - 1, UI.epPage + 1) + '" ' + (UI.epPage >= totalPages - 1 ? 'disabled' : '') + '>下一页</button></div></div>' : '') +
        '</div>' +
      '</div><div>' +
        '<div class="card"><div class="field-label">阅读提示</div><p class="hint" style="margin-top:8px;line-height:1.75">词汇量是系统内已掌握的词义数量；到期复习按词义卡计数。易错词义的分页与判定阈值均来自孩子的学习记录。</p></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>切换孩子后，这一页会重新读取对应学生的学习记录。</span></div>' +
      '</div></div>';
  }

  /* ----------------------------------------------------------------------
     Profile
     ---------------------------------------------------------------------- */
  function changePasswordDialog() {
    RY.openDialog({
      title: '修改密码',
      subtitle: '仅账号密码登录的账号可自助修改；修改后请使用新密码重新登录。',
      body: '<div class="field"><div class="field-label">当前密码</div><input class="input" type="password" data-pw-old placeholder="请输入当前密码"></div>' +
        '<div class="field" style="margin-top:12px"><div class="field-label">新密码</div><input class="input" type="password" data-pw-new placeholder="至少 8 位，建议包含字母与数字"></div>' +
        '<div class="field" style="margin-top:12px"><div class="field-label">确认新密码</div><input class="input" type="password" data-pw-confirm placeholder="再次输入新密码"></div>' +
        '<div class="field-help field-help--bad" data-pw-error style="display:none;margin-top:8px"></div>',
      footer: '<button type="button" class="btn btn--secondary" data-pw-cancel>取消</button><button type="button" class="btn btn--primary" data-pw-submit>修改密码</button>',
      onMount: function (bodyEl, layer) {
        layer.querySelector('[data-pw-cancel]').addEventListener('click', function () { RY.closeDialog(); });
        layer.querySelector('[data-pw-submit]').addEventListener('click', function () {
          var old = bodyEl.querySelector('[data-pw-old]').value;
          var nw = bodyEl.querySelector('[data-pw-new]').value;
          var confirm = bodyEl.querySelector('[data-pw-confirm]').value;
          var err = bodyEl.querySelector('[data-pw-error]');
          function fail(msg) { err.style.display = 'block'; err.textContent = msg; }
          if (!old) return fail('请输入当前密码');
          if (nw.length < 8) return fail('新密码至少 8 位');
          if (nw !== confirm) return fail('两次输入的新密码不一致');
          err.style.display = 'none';
          var btn = layer.querySelector('[data-pw-submit]');
          btn.disabled = true;
          btn.innerHTML = '<span class="spinner spinner--light"></span> 修改中…';
          setTimeout(function () {
            RY.closeDialog();
            RY.toast('密码已修改（演示）。正式环境会要求重新登录。', 'ok');
          }, 600);
        });
      }
    });
  }
  function renderMe() {
    var st = currentStudent();
    var acct = DATA.account;
    var d = currentData();
    var settings = [];
    if (acct.authMethod === 'Password') {
      settings.push('<button type="button" class="profile-row" data-act="change-password"><span class="ic">' + icon('lock', 15) + '</span><span class="label">修改密码<small>账号密码登录方式</small></span>' + icon('chevronRight', 14, 'chev') + '</button>');
    }
    if (acct.isTeacher) {
      settings.push('<button type="button" class="profile-row" data-act="teacher-sso"><span class="ic">' + icon('users', 15) + '</span><span class="label">进入教师端<small>当前账号同时具有教师权限</small></span><span class="value">免密跳转</span>' + icon('chevronRight', 14, 'chev') + '</button>');
    }
    settings.push('<button type="button" class="profile-row profile-row--danger" data-act="logout"><span class="ic">' + icon('logout', 15) + '</span><span class="label">退出登录</span>' + icon('chevronRight', 14, 'chev') + '</button>');
    return '<div class="page">' +
      pageHead({ cn: '账号与设置', en: 'ACCOUNT' }, '我的',
        '管理账号、孩子与学习设置。学习记录会跟随当前选中的孩子。',
        '<span class="page-head-note">' + icon('lock', 13) + '账号由管理员统一维护</span>') +
      '<div class="profile-hero"><div class="profile-identity">' + avatar('家长', { className: 'avatar--xl avatar--seal', bg: '#2f6350' }) +
        '<div class="who"><div class="name">家长账号</div><div class="sub mono">' + esc(acct.username) + ' · ' + (acct.authMethod === 'Password' ? '账号密码登录' : '手机验证码登录') + '</div>' +
          '<div class="role-tag"><span class="pill pill--accent">家长</span>' + (acct.isTeacher ? '<span class="pill">教师身份可用</span>' : '') + '<span class="pill">已关联 ' + STUDENTS.length + ' 名学生</span></div></div></div>' +
      '</div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">孩子</h2><span class="section-count">' + STUDENTS.length + ' 位</span><button type="button" class="section-link" data-act="switch-student">切换孩子 ' + icon('chevronRight', 12) + '</button></div>' +
        '<div class="profile-rows">' + STUDENTS.map(function (s) {
          return '<div class="kid-row">' + avatar(s.name, { className: 'avatar--sm' }) + '<div class="who"><b>' + esc(s.name) + (s.isDefault ? '<span class="badge">默认</span>' : '') + (s.id === st.id ? '<span class="badge" style="background:var(--surface-3);color:var(--ink-3)">当前</span>' : '') + '</b><small>' + esc(s.gradeFull || s.grade) + ' · ' + s.subjects.map(function (id) { return RY.SUBJECTS[id].name; }).join(' / ') + '</small></div>' + (s.id === st.id ? '<span style="color:var(--accent)">' + icon('check', 16) + '</span>' : '<button type="button" class="text-link" data-act="switch-to-student" data-id="' + s.id + '">切换</button>') + '</div>';
        }).join('') + '</div>' +
        '<p class="hint" style="margin-top:8px">学生信息由学校或平台管理员维护。</p>' +
      '</div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">账号设置</h2></div><div class="profile-rows">' + settings.join('') + '</div></div>' +
      '<div class="section"><div class="proto-card"><div class="proto-label">Prototype only · 演示入口</div><div class="proto-links">' +
        '<a class="proto-link" href="index.html">设计说明</a>' +
        '<button type="button" class="proto-link" data-act="demo-login">登录页</button>' +
        '<a class="proto-link" href="teacher.html">教师端</a>' +
        '<a class="proto-link" href="assistant.html">助教端</a>' +
      '</div><p class="hint" style="margin-top:9px">这些入口只用于走查原型，不属于家长端产品功能。</p></div></div>' +
    '</div>';
  }

  /* ----------------------------------------------------------------------
     Actions & rendering
     ---------------------------------------------------------------------- */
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
    return '<header class="tutor-heading"><div><span class="tutor-eyebrow">LEARN TO THINK · 一题一解</span><h1>AI 辅导</h1><p>' + subtitles[options.skin] + '</p></div>' + button('new', icon('plus', 16) + ' 开始新题') + '</header>' +
      '<div class="tutor-layout"><aside class="tutor-material"><section class="tutor-card tutor-capture"><div class="tutor-card-heading"><h2>带来一道题</h2><span class="tutor-badge">演示模式</span></div>' +
      '<div class="tutor-drop" data-tutor-drop><span class="tutor-capture-icon">' + icon('camera', 28) + '</span><strong>拍下题目，一起拆解</strong><p>拍清题干与条件，也可以拖入图片</p>' + button('photo', '拍照演示', true) +
      '<div class="tutor-file-actions">' + button('album', icon('image', 15) + ' 上传图片') + button('camera', icon('camera', 15) + ' 使用相机') + button('write', '文字提问') + '</div></div>' +
      '<input type="file" accept="image/*" data-tutor-file="album" hidden><input type="file" accept="image/*" capture="environment" data-tutor-file="camera" hidden>' +
      '<div data-tutor-preview class="tutor-preview"></div><p class="tutor-note">图片仅在本地预览（最多 15 MB）；识别固定使用下方示例题。</p><p class="tutor-error" data-tutor-error role="alert"></p></section>' +
      '<button type="button" class="tutor-example" data-tutor-action="example"><span class="tutor-eyebrow">试一道示例题 · 七年级数学</span><strong>长方形的长和宽 ' + icon('arrowRight', 16) + '</strong><span>' + problem + '</span><span class="tutor-example-foot">一元一次方程 · 点击开始辅导</span></button>' +
      '<section class="tutor-card tutor-question" aria-label="题目卡片"><div class="tutor-card-heading"><h2>题目卡片</h2><span class="tutor-badge" data-tutor-question-status>等待提问</span></div><div data-tutor-question></div></section></aside>' +
      '<section class="tutor-card tutor-classroom" aria-label="AI 辅导对话"><div class="tutor-classroom-heading"><span class="tutor-teacher-icon">' + icon('sparkles', 21) + '</span><div><h2>若愚老师</h2><p>先给思路，再一起解题</p></div><span class="tutor-badge">数学辅导</span></div>' +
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

  var tutor = createTutorDemo({ escape: esc, icon: icon, skin: 'paper', studentKey: function () { return UI.studentId; }, studentName: function () { return currentStudent().name; } });

  function resetChildUi() {
    tutor.reset();
    var d = currentData();
    UI.mistakeSubject = (currentStudent().subjects || [2])[0];
    UI.mistakeGrade = 'all';
    UI.homeworkFilter = 'all';
    UI.recordFilter = 'all';
    UI.quiz = null;
    UI.epPage = 0;
    UI.uploadDraft = [];
    UI.scrollQuiz = false;
    UI.pendingQuizMode = null;
    var _ = d;
  }

  function retakeRecordDirect(id) {
    var record = currentData().records.find(function (r) { return r.id === id; });
    if (!record) return;
    RY.confirmDialog({
      title: '重新拍摄',
      message: '原失败记录会被删除，然后重新选择图片。这样不会留下重复的失败记录。',
      confirmText: '删除并重拍',
      danger: true,
      onConfirm: function () {
        var arr = currentData().records;
        var idx = arr.findIndex(function (r) { return r.id === id; });
        if (idx >= 0) arr.splice(idx, 1);
        UI.uploadDraft = [];
        RY.refresh();
        RY.refreshChrome();
        setTimeout(openUploadDialog, 260);
      }
    });
  }

  function playAudio(el) {
    var word = el.dataset.word || '';
    var locale = el.dataset.locale || 'en-GB';
    if (!word) return;
    if ('speechSynthesis' in window) {
      try {
        window.speechSynthesis.cancel();
        var u = new SpeechSynthesisUtterance(word);
        u.lang = locale;
        u.rate = 0.9;
        window.speechSynthesis.speak(u);
      } catch (e) { /* noop */ }
    } else {
      RY.toast('当前浏览器不支持语音播放（演示）', 'info');
    }
    el.classList.add('playing');
    setTimeout(function () { el.classList.remove('playing'); }, 900);
  }

  function startQuiz(mode) {
    if (RY.state.tab !== 'vocab' || RY.state.sub !== 'today') {
      UI.pendingQuizMode = mode;
      RY.go('vocab', 'today');
      return;
    }
    nextQuestion(mode);
  }

  var actions = {
    'start-upload': function () { openUploadDialog(); },
    'filter-records': function (el) { UI.recordFilter = el.dataset.filter || 'all'; RY.refresh(); },
    'go-mistakes': function () { RY.go('mistakes'); },
    'go-records': function () { RY.go('records'); },
    'open-record': function (el) { openRecord(el.dataset.id); },
    'retake-record': function (el) { retakeRecordDirect(el.dataset.id); },
    'mistake-subject': function (el) { UI.mistakeSubject = +el.dataset.subject; RY.refresh(); },
    'mistake-grade-sheet': function () { openGradeSheet(); },
    'open-mistake': function (el) { openMistake(el.dataset.id); },
    'hw-filter': function (el) { UI.homeworkFilter = el.dataset.filter || 'all'; RY.refresh(); },
    'hw-vocab': function () { RY.go('vocab', 'today'); },
    'open-homework': function (el) { openHomeworkDetail(el.dataset.id); },
    'open-checkin': function (el) { openCheckinDetail(el.dataset.id); },
    'vocab-tab': function (el) { RY.go('vocab', el.dataset.sub || 'today'); },
    'start-quiz': function (el) { startQuiz(el.dataset.mode); },
    'answer-option': function (el) {
      if (!UI.quiz || UI.quiz.result) return;
      var i = +el.dataset.index;
      UI.quiz.selected = i;
      answerMode(i === UI.quiz.question.correct ? 'Correct' : 'Wrong');
    },
    'answer-unknown': function () {
      if (!UI.quiz || UI.quiz.result) return;
      UI.quiz.selected = null;
      answerMode('Unknown');
    },
    'next-question': function () { nextQuestion(); },
    'exit-study': function () { exitStudy(); },
    'submit-fill': function () {
      if (!UI.quiz || UI.quiz.result) return;
      var q = UI.quiz.question;
      var inputs = $$('.lt-in');
      if (!inputs.length) return;
      var letters = inputs.map(function (x) { return x.value || ''; });
      if (letters.some(function (x) { return !x; })) { RY.toast('请填完所有空', 'bad'); return; }
      UI.quiz.letters = letters.slice();
      var blankPositions = [];
      q.pattern.forEach(function (ch, pos) { if (ch === null) blankPositions.push(pos); });
      var ok = blankPositions.every(function (pos, k) {
        return String(letters[k]).toUpperCase() === String(Array.from(q.word)[pos]).toUpperCase();
      });
      answerMode(ok ? 'Correct' : 'Wrong');
    },
    'play-audio': function (el) { playAudio(el); },
    'open-plan-editor': function () { openPlanEditor(); },
    'ep-page': function (el) { UI.epPage = +el.dataset.page; UI.scrollEp = true; RY.refresh(); },
    'refresh-stats': function () { RY.refresh(); RY.toast('已刷新学习统计', 'ok'); },
    'change-password': function () { changePasswordDialog(); },
    'teacher-sso': function () {
      RY.confirmDialog({
        title: '进入教师端',
        message: '当前账号同时具有教师权限。将通过 SSO 免密进入教师端，家长端的登录状态不受影响。',
        confirmText: '进入教师端',
        onConfirm: function () { window.location.href = 'teacher.html?from=sso#/review'; }
      });
    },
    'logout': function () {
      RY.showAuth();
    },
    'switch-to-student': function (el) {
      var s = STUDENTS.find(function (x) { return x.id === el.dataset.id; });
      if (!s) return;
      UI.studentId = s.id;
      resetChildUi();
      RY.refreshChrome();
      RY.refresh();
      RY.toast('已切换到 ' + s.name, 'info');
    },
    'demo-login': function () { RY.showAuth(); }
  };

  function afterRender(view, tab) {
    var studyHost = syncStudySession(tab);
    if (RY.state.tab === 'tutor') tutor.mount(view); else tutor.leave();
    // animate meters
    view.querySelectorAll('[data-meter]').forEach(function (el) {
      var target = el.dataset.meter + '%';
      el.style.width = '0%';
      requestAnimationFrame(function () { el.style.width = target; });
    });
    // fill-letters inputs
    var quiz = UI.quiz;
    if (quiz && quiz.question && quiz.question.direction === 'FillLetters' && !quiz.result) {
      var inputs = $$('.lt-in', studyHost || view);
      var submit = $('[data-act="submit-fill"]', studyHost || view);
      function sync() {
        var values = inputs.map(function (x) { return x.value || ''; });
        var all = values.every(function (x) { return !!x; });
        if (submit) submit.disabled = !all;
        if (UI.quiz) UI.quiz.letters = values.slice();
      }
      inputs.forEach(function (inp, i) {
        inp.addEventListener('input', function () {
          var v = Array.from(inp.value).filter(function (ch) { return /\p{L}/u.test(ch); }).slice(-1)[0] || '';
          inp.value = v;
          sync();
          if (v && inputs[i + 1]) inputs[i + 1].focus();
        });
        inp.addEventListener('keydown', function (e) {
          if (e.key === 'Backspace' && !inp.value && inputs[i - 1]) inputs[i - 1].focus();
          if (e.key === 'Enter') {
            e.preventDefault();
            if (submit && !submit.disabled) submit.click();
          }
        });
        inp.addEventListener('paste', function (e) {
          e.preventDefault();
          var text = (e.clipboardData || window.clipboardData).getData('text') || '';
          var chars = Array.from(text).filter(function (ch) { return /\p{L}/u.test(ch); });
          if (!chars.length) return;
          chars.slice(0, inputs.length - i).forEach(function (ch, k) { inputs[i + k].value = ch; });
          sync();
          var next = inputs[Math.min(inputs.length - 1, i + chars.length)];
          if (next) next.focus();
        });
      });
      sync();
    }
    if (UI.scrollEp) {
      UI.scrollEp = false;
      var section = $('[data-act="ep-page"]', view);
      if (section) setTimeout(function () { section.scrollIntoView({ behavior: 'smooth', block: 'center' }); }, 80);
    }
    if (UI.pendingQuizMode) {
      var mode = UI.pendingQuizMode;
      UI.pendingQuizMode = null;
      setTimeout(function () { nextQuestion(mode); }, 120);
    }
  }

  function renderTab(tab, sub) {
    if (tab === 'tutor') return tutor.render();
    if (tab === 'records') return renderRecords();
    if (tab === 'mistakes') return renderMistakes();
    if (tab === 'homework') return renderHomework();
    if (tab === 'vocab') return renderVocabulary(sub || UI.vocabTab || 'today');
    if (tab === 'me') return renderMe();
    return renderRecords();
  }

  function homeworkTodoCount() {
    return currentData().homework.filter(function (h) { return hwGroup(h) === 'todo'; }).length;
  }

  function onDemo(key) {
    if (key === 'login') { RY.showAuth(); return; }
    if (key === 'upload') { openUploadDialog(); return; }
    if (key === 'record') {
      RY.go('records');
      setTimeout(function () { var r = currentData().records.find(function (x) { return x.status === 'returned'; }) || currentData().records[0]; if (r) openRecord(r.id); }, 260);
      return;
    }
    if (key === 'homework') {
      RY.go('homework');
      setTimeout(function () { var h = currentData().homework.find(function (x) { return x.type === 'Normal' && x.status === 1; }); if (h) openHomeworkDetail(h.id); }, 260);
      return;
    }
    if (key === 'checkin') {
      RY.go('homework');
      setTimeout(function () { var h = currentData().homework.find(function (x) { return x.type === 'PeriodicCheckIn'; }); if (h) openCheckinDetail(h.id); }, 260);
      return;
    }
    if (key === 'quiz') {
      RY.go('vocab', 'today');
      setTimeout(function () { nextQuestion('review'); }, 260);
      return;
    }
    if (key === 'plans') { RY.go('vocab', 'plans'); return; }
    if (key === 'stats') { RY.go('vocab', 'stats'); return; }
    if (key === 'me') { RY.go('me'); return; }
  }

  /* ----------------------------------------------------------------------
     Boot
     ---------------------------------------------------------------------- */
  UI.studentId = (STUDENTS.find(function (s) { return s.isDefault; }) || STUDENTS[0]).id;
  resetChildUi();

  RY.init({
    role: 'parent',
    roleName: '家长端',
    roleEn: 'FAMILY',
    userName: '家长',
    userSubtitle: '家长账号',
    students: STUDENTS,
    currentStudent: currentStudent,
    setStudent: function (s) {
      UI.studentId = s.id;
      resetChildUi();
    },
    canSetDefault: true,
    defaultHint: '设为默认后，下次登录会自动选中这名学生。',
    defaultTab: 'records',
    tabs: [
      { id: 'records', label: '记录', icon: 'records' },
      { id: 'mistakes', label: '错题', icon: 'mistake' },
      { id: 'homework', label: '作业', icon: 'homework' },
      { id: 'vocab', label: '单词', icon: 'vocab' },
      { id: 'tutor', label: 'AI 辅导', icon: 'sparkles' },
      { id: 'me', label: '我的', icon: 'me' }
    ],
    badge: function (tab) {
      if (tab === 'records') return recordActionCount() || null;
      if (tab === 'homework') return homeworkTodoCount() || null;
      return null;
    },
    primaryAction: { act: 'start-upload', icon: 'camera', label: '拍错题' },
    login: {
      title: '欢迎回来',
      subtitle: '登录后查看孩子的错题、作业与背单词进度。一个账号可以关联多名学生。',
      helper: '使用学校或平台设置的家长账号登录。',
      smsHelper: '未注册手机号将自动创建账户。<br>登录即表示同意《用户协议》和《隐私政策》。',
      quote: '把每一次订正，\n都变成下一次的底气。',
      quoteSub: '若愚智库 · 学习记录与错题管理',
      overline: '家长端 · FAMILY'
    },
    demoLinks: [
      { key: 'upload', label: '拍摄 / 上传', icon: 'camera', tag: 'FLOW' },
      { key: 'record', label: '退回记录详情', icon: 'records', tag: 'DETAIL' },
      { key: 'homework', label: '普通作业提交', icon: 'homework', tag: 'SUBMIT' },
      { key: 'checkin', label: '打卡任务与日历', icon: 'calendarCheck', tag: 'CHECK-IN' },
      { key: 'quiz', label: '单词测验', icon: 'vocab', tag: 'QUIZ' },
      { key: 'plans', label: '背单词计划', icon: 'list', tag: 'PLANS' },
      { key: 'stats', label: '词汇统计', icon: 'bookOpen', tag: 'STATS' },
      { key: 'login', label: '登录页', icon: 'lock', tag: 'AUTH' }
    ],
    actions: actions,
    onDemo: onDemo,
    renderTab: renderTab,
    afterRender: afterRender
  });

  document.addEventListener('keydown', function (e) {
    if (e.ctrlKey || e.metaKey || e.altKey) return;
    if (document.body.classList.contains('is-auth')) return;
    if (document.querySelector('.layer.open')) return;
    if (RY.state.tab !== 'vocab' || (RY.state.sub && RY.state.sub !== 'today')) return;
    if (UI.quiz && e.key === 'Escape') { e.preventDefault(); exitStudy(); return; }
    var target = e.target;
    if (target && target.closest && target.closest('input,textarea,select,[contenteditable="true"]')) return;
    if (!UI.quiz) return;
    if (UI.quiz.done) return;
    if (UI.quiz.result) {
      if (e.key === 'Enter') { e.preventDefault(); nextQuestion(); }
      return;
    }
    if (UI.quiz.question.direction === 'FillLetters') return;
    if (/^[1-4]$/.test(e.key)) {
      var idx = +e.key - 1;
      var opt = document.querySelector('[data-act="answer-option"][data-index="' + idx + '"]');
      if (opt) { e.preventDefault(); actions['answer-option'](opt); }
    }
  });
})();
