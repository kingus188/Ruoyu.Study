/* ==========================================================================
   若愚智库 · 学生端 / STUDENT PORTAL
   Grounded in user_portal: mistakes (upload, in-progress, confirmed) / homework / vocabulary / account.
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
    homeworkStart: '',
    homeworkEnd: TODAY,
    homeworkDraftStart: '',
    homeworkDraftEnd: TODAY,
    homeworkRangeError: '',
    quiz: null,
    epPage: 0,
    uploadDraft: [],
    nb: null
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
  function pageOverline(cn, en) {
    return '<div class="page-overline eyebrow"><span class="cn">' + cn + '</span><span lang="en">' + en + '</span></div>';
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
      '<p>拍下错题 · 试卷、作业、错题本都可以。自动去重与识别，确认后归入错题本。</p></div>' +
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
  function renderProcessing() {
    var recs = currentData().records;
    var actionCount = recordActionCount();
    var attention = actionCount ? '<div class="attention">' +
      '<span class="attention-icon">' + icon('flag', 15) + '</span>' +
      '<div style="min-width:0"><b>' + actionCount + ' 条需要你处理</b><p>退回的记录补拍后可再次提交；识别失败的记录可以删除后重新拍摄。</p></div>' +
    '</div>' : '';
    var body = recs.length ? attention + '<div class="record-grid" style="margin-top:12px">' + recs.map(recordCard).join('') + '</div>' :
      '<p class="hint" data-processing-empty style="margin-top:6px">暂无处理中的图片，上传后会显示在这里。</p>';
    return '<section class="section" id="processingSection" data-processing>' +
      '<div class="section-head"><h2 class="section-title">处理中</h2><span class="section-count">' + recs.length + ' 条</span></div>' +
      (recs.length ? '<p class="hint" style="margin:2px 0 10px">识别中、待老师确认和需要补拍的图片。老师确认后会收进下方错题本。</p>' : '') +
      body +
    '</section>';
  }
  function scrollToProcessing() {
    var el = document.getElementById('processingSection');
    if (el) el.scrollIntoView({ behavior: 'smooth', block: 'start' });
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
      onClose: function () { if (!uploadState.success) UI.uploadDraft = draft; else RY.refresh(); }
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
            '<p class="hint" style="text-align:center;margin-top:14px">上传完成后，可在错题页的「处理中」查看识别与审核状态。</p>' +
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
            '<div class="note note--accent" style="margin-top:18px;text-align:left">' + icon('info', 14) + '<span>可以在错题页的「处理中」查看处理状态。如果被退回，退回原因会附在这条图片上。</span></div>' +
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
          if (footEl) footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-up-more>继续上传</button><button type="button" class="btn btn--primary" data-up-done>查看处理进度</button>';
          var done = footEl.querySelector('[data-up-done]');
          if (done) done.addEventListener('click', function () {
            RY.closeDialog();
            if (RY.state.tab !== 'mistakes') RY.go('mistakes'); else RY.refresh();
            setTimeout(scrollToProcessing, 120);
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
    var emptyAction = '<button type="button" class="btn btn--secondary btn--sm" data-act="start-upload">' + icon('camera', 14) + '拍错题</button>';
    return '<div class="page page--wide">' +
      pageOverline('错题本', 'MISTAKES') +
      renderHero() +
      renderProcessing() +
      '<div class="section-head" style="margin-top:6px"><h2 class="section-title">已确认错题</h2>' +
        '<span class="section-count">' + (subs.length ? RY.SUBJECTS[UI.mistakeSubject].name + ' · ' : '') + '共 ' + list.length + ' 道' + (UI.mistakeGrade !== 'all' ? ' · ' + esc(UI.mistakeGrade) : '') + '</span></div>' +
      '<div class="filter-bar">' + (chips || '<div class="pill pill--quiet">' + esc(RY.SUBJECTS[subs[0]].name) + ' · 唯一开放学科</div>') + gradeBtn + '</div>' +
      (list.length ? '<div class="mistake-list">' + list.map(mistakeCard).join('') + '</div>' :
        emptyBox('search', '这个学科还没有错题', '上传图片后，AI 会先识别，老师确认后才会出现在这里。', emptyAction)) +
      '<section class="section"><div class="note">' + icon('info', 14) + '<span>错题本按「确认入库」口径展示；待处理或审核中的图片显示在上方「处理中」。题目与错因由 AI 生成、老师确认，如需修正请联系老师。</span></div></section>' +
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
    return group === 'todo' ? '待提交' : group === 'submitted' ? '已提交' : '已批阅';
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
  function resetHomeworkRange() {
    UI.homeworkStart = RY.ymd(RY.addDays(RY.parseDate(TODAY), -13));
    UI.homeworkEnd = TODAY;
    UI.homeworkDraftStart = UI.homeworkStart;
    UI.homeworkDraftEnd = UI.homeworkEnd;
    UI.homeworkRangeError = '';
  }
  function applyHomeworkRange() {
    var start = UI.homeworkDraftStart;
    var end = UI.homeworkDraftEnd;
    var error = '';
    if (!start || !end) error = '请选择完整的起止日期。';
    else if (start > end) error = '开始日期不能晚于结束日期。';
    else if (end > TODAY) error = '结束日期不能晚于今天。';
    else if (RY.daysBetween(start, end) + 1 > 90) error = '单次最多查询 90 天，请缩短日期范围。';
    UI.homeworkRangeError = error;
    if (!error) {
      UI.homeworkStart = start;
      UI.homeworkEnd = end;
    }
    RY.refresh();
  }
  function renderHomework() {
    var d = currentData();
    var startDate = UI.homeworkStart;
    var endDate = UI.homeworkEnd;
    var hws = d.homework.filter(function (h) {
      var date = h.createdAt.slice(0, 10);
      return date >= startDate && date <= endDate;
    }).sort(function (a, b) { return b.createdAt.localeCompare(a.createdAt); });
    var groups = { todo: [], submitted: [], reviewed: [] };
    hws.forEach(function (h) { groups[h.status === 1 ? 'todo' : h.status === 2 ? 'submitted' : 'reviewed'].push(h); });
    var counts = { all: hws.length, todo: groups.todo.length, submitted: groups.submitted.length, reviewed: groups.reviewed.length };
    var filter = UI.homeworkFilter;
    var filters = [
      { key: 'all', label: '全部' }, { key: 'todo', label: '待提交' }, { key: 'submitted', label: '已提交' }, { key: 'reviewed', label: '已批阅' }
    ];
    var sections = [];
    ['todo', 'submitted', 'reviewed'].forEach(function (g) {
      if (filter !== 'all' && filter !== g) return;
      var items = groups[g];
      if (!items.length) return;
      sections.push('<div class="hw-group"><div class="hw-group-title">' + hwGroupLabel(g) + '<span class="count">' + items.length + '</span></div>' +
        '<div class="hw-grid">' + items.map(homeworkCard).join('') + '</div></div>');
    });
    var shortcuts = [{ days: 14, label: '最近 2 周' }, { days: 30, label: '最近一月' }];
    var empty = emptyBox('search', '当前条件下没有作业', '试试调整日期范围或作业状态。', '<button type="button" class="btn btn--secondary btn--sm" data-act="hw-reset">重置筛选</button>');
    return '<div class="page page--wide">' +
      pageOverline('作业与批阅', 'HOMEWORK') +
      '<section class="hw-filters" aria-label="作业筛选">' +
        '<div class="hw-filter-row hw-filter-row--range"><span class="hw-filter-label" id="hw-time-label">布置时间</span>' +
          '<div class="hw-range-control" role="group" aria-labelledby="hw-time-label">' +
            '<div class="hw-range-fields">' +
              '<input class="hw-date" type="date" aria-label="开始日期" aria-describedby="hw-range-help hw-range-error" max="' + TODAY + '" value="' + esc(UI.homeworkDraftStart) + '" data-hw-start required>' +
              '<span class="hw-range-separator" aria-hidden="true">至</span>' +
              '<input class="hw-date" type="date" aria-label="结束日期" aria-describedby="hw-range-help hw-range-error" max="' + TODAY + '" value="' + esc(UI.homeworkDraftEnd) + '" data-hw-end required>' +
            '</div>' +
            '<div class="hw-range-tools"><div class="hw-range-shortcuts" role="group" aria-label="快捷日期范围">' + shortcuts.map(function (shortcut) {
              var active = startDate === RY.ymd(RY.addDays(RY.parseDate(TODAY), 1 - shortcut.days)) && endDate === TODAY;
              return '<button type="button" class="chip ' + (active ? 'on' : '') + '" aria-pressed="' + active + '" data-act="hw-shortcut" data-days="' + shortcut.days + '">' + shortcut.label + '</button>';
            }).join('') + '</div><p class="hw-range-help" id="hw-range-help">单次最多查询 90 天</p></div>' +
            '<p class="hw-range-error" id="hw-range-error" role="alert"' + (UI.homeworkRangeError ? '' : ' hidden') + '>' + esc(UI.homeworkRangeError) + '</p>' +
          '</div>' +
        '</div>' +
      '</section>' +
      '<div class="filter-bar hw-status-filters"><div class="chip-scroll"><div class="chips chips--nowrap" role="group" aria-label="作业状态">' + filters.map(function (f) {
        return '<button type="button" class="chip ' + (filter === f.key ? 'on' : '') + '" aria-pressed="' + (filter === f.key) + '" data-act="hw-filter" data-filter="' + f.key + '">' + f.label + ' <span class="n">' + counts[f.key] + '</span></button>';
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

  /* ----- 生词本 (synthetic, ADR-0027): search the Lexarbor catalogue, add a meaning, or submit a new one for review ----- */
  var CATALOG = [
    { word: 'apple', phonetic: 'ˈæpl', meanings: [{ pos: 'n.', meaning: '苹果', book: '人教版七年级上册' }, { pos: 'n.', meaning: '苹果树', book: '新概念英语 第一册' }] },
    { word: 'library', phonetic: 'ˈlaɪbreri', meanings: [{ pos: 'n.', meaning: '图书馆', book: '人教版八年级上册' }] },
    { word: 'running', phonetic: 'ˈrʌnɪŋ', meanings: [{ pos: 'n.', meaning: '跑步', book: '中考英语核心词汇' }] }
  ];
  var NOTEBOOKS = {};
  function notebook() {
    var id = currentStudent().id;
    return NOTEBOOKS[id] || (NOTEBOOKS[id] = [
      { word: 'curious', pos: 'adj.', meaning: '好奇的', status: 'ready', by: 'teacher', learned: true },
      { word: 'serendipity', pos: 'n.', meaning: '意外发现珍宝的运气', status: 'pending', by: 'student', learned: false },
      { word: 'gonna', pos: 'v.', meaning: '将要', status: 'rejected', by: 'student', learned: false, comment: '口语缩写，请填写 going to 的释义' },
      { word: 'zeal', pos: 'n.', meaning: '热情', status: 'ready', by: 'student', learned: false, comment: '“热情心”不是常用说法，改为“热情”', original: { word: 'zeal', pos: 'n.', meaning: '热情心' } }
    ]);
  }
  // Lexarbor's key: trimmed, ASCII letters lowered. The search also lists longer words with the same prefix.
  function catalogKey(text) { return String(text || '').trim().replace(/[A-Z]/g, function (c) { return c.toLowerCase(); }); }
  // A word review approved with changed text: what was entered (原来填写) and the note, or a generic line without one.
  function nbRevision(it) {
    if (!it.original) return '';
    var o = it.original;
    return '<small class="nb-revision">原来填写：' + esc([o.word, o.pos, o.meaning].filter(Boolean).join(' ')) + '</small>' +
      '<small class="nb-revision">' + esc(it.comment || '审核时修正了内容') + '</small>';
  }
  // editing: index of the rejected word whose edit form is open, -1 when none.
  function nbState() { return UI.nb || (UI.nb = { keyword: '', searched: '', matches: [], showSubmit: false, draft: { word: '', pos: '', meaning: '' }, editing: -1, edit: { word: '', pos: '', meaning: '' } }); }
  function nbSearch(keyword) {
    var nb = nbState(), key = catalogKey(keyword);
    nb.keyword = keyword; nb.searched = keyword.trim();
    nb.matches = [];
    CATALOG.filter(function (g) { return g.word.indexOf(key) === 0; }).forEach(function (g) {
      g.meanings.forEach(function (m) { nb.matches.push({ word: g.word, phonetic: g.phonetic, pos: m.pos, meaning: m.meaning, book: m.book }); });
    });
    var exact = nb.matches.some(function (m) { return m.word === key; });
    nb.showSubmit = !exact;
    nb.draft = { word: nb.searched, pos: '', meaning: '' };
  }
  function renderVocabNotebook() {
    var nb = nbState(), items = notebook(), key = catalogKey(nb.searched);
    // A rejected word does not count: adding the catalog meaning replaces it.
    var inNotebook = function (m) { return items.some(function (it) { return it.status !== 'rejected' && catalogKey(it.word) === m.word && it.meaning === m.meaning; }); };
    var exact = nb.matches.some(function (m) { return m.word === key; });
    var groups = [];
    nb.matches.forEach(function (m, i) {
      var g = groups.find(function (x) { return x.word === m.word; });
      if (!g) groups.push(g = { word: m.word, phonetic: m.phonetic, rows: [] });
      g.rows.push('<div class="nb-meaning"><span class="nb-text"><b>' + esc(m.pos) + '</b> ' + esc(m.meaning) + '<small>' + esc(m.book) + '</small></span>' +
        (inNotebook(m) ? '<button type="button" class="btn btn--secondary btn--sm" disabled>已在生词本</button>' : '<button type="button" class="btn btn--secondary btn--sm" data-act="nb-add" data-index="' + i + '">加入</button>') + '</div>');
    });
    var results = nb.searched ? '<div class="card nb-results" aria-label="词库中的释义">' +
        (exact ? '' : '<p class="hint">词库里没有「' + esc(nb.searched) + '」' + (groups.length ? '，下面是拼写相近的词' : '') + '。</p>') +
        groups.map(function (g) { return '<div class="nb-group"><h4>' + esc(g.word) + '<small> /' + esc(g.phonetic) + '/</small></h4>' + g.rows.join('') + '</div>'; }).join('') +
        (nb.showSubmit ? '' : '<button type="button" class="btn btn--secondary btn--sm nb-add-new" data-act="nb-open-submit">' + (exact ? '没有我要的释义，自己填写' : '自己填写「' + esc(nb.searched) + '」的释义') + '</button>') +
      '</div>' : '<p class="hint">先在词库里搜索；词库里没有的词，可以自己填写释义提交审核。</p>';
    var submit = nb.showSubmit ? '<form class="card nb-submit" data-nb-submit><h4>填写新释义</h4>' +
        '<label class="field"><span class="field-label">单词或短语</span><input class="input" data-nb-draft="word" maxlength="100" value="' + esc(nb.draft.word) + '"></label>' +
        '<label class="field"><span class="field-label">词性</span><input class="input" data-nb-draft="pos" maxlength="32" placeholder="可选，如 n. / v." value="' + esc(nb.draft.pos) + '"></label>' +
        '<label class="field"><span class="field-label">中文释义</span><input class="input" data-nb-draft="meaning" maxlength="500" value="' + esc(nb.draft.meaning) + '"></label>' +
        '<p class="hint">新释义要经管理员审核，审核前就可以先学；审核通过后才对其他同学可见；没通过的词会留在生词本里并显示原因，不再安排学习，可以修改后重新提交。全新单词审核通过前没有音标和发音。</p>' +
        '<div class="nb-actions"><button type="submit" class="btn btn--primary">提交并加入</button><button type="button" class="btn btn--secondary" data-act="nb-cancel-submit">取消</button></div></form>' : '';
    var list = items.length ? '<ul class="nb-items" aria-label="生词本里的词">' + items.map(function (it, i) {
      return '<li><span class="nb-text"><b>' + esc(it.word) + '</b> <i>' + esc(it.pos || '') + '</i> ' + esc(it.meaning) + (it.status === 'rejected' ? '<small class="nb-review">' + esc(it.comment ? '未通过原因：' + it.comment : '审核未通过，未说明原因') + '</small>' : nbRevision(it)) + '</span><span class="nb-badges">' +
        (it.status === 'pending' ? '<span class="pill pill--warn">审核中</span>' : '') + (it.status === 'rejected' ? '<span class="pill pill--bad">未通过</span>' : '') + (it.status !== 'rejected' && it.original ? '<span class="pill">审核时已修改</span>' : '') + (it.learned ? '<span class="pill pill--ok">已学</span>' : '') + (it.by === 'teacher' ? '<span class="pill pill--accent">老师加入</span>' : '') +
        '</span>' + (it.status === 'rejected' && nb.editing !== i ? '<button type="button" class="text-link" data-act="nb-edit" data-index="' + i + '" aria-label="修改并重新提交 ' + esc(it.word) + '">修改并重新提交</button>' : '') +
        (it.by === 'student' ? '<button type="button" class="text-link text-link--muted" data-act="nb-remove" data-index="' + i + '" aria-label="移除 ' + esc(it.word) + '">移除</button>' : '') +
        (nb.editing === i ? nbEditForm(nb.edit, it.word) : '') + '</li>';
    }).join('') + '</ul>' : '<p class="hint">生词本还是空的，搜索单词加入吧。</p>';
    return '<div class="nb-page">' +
      '<div class="nb-head"><div><h3>生词本<small> · ' + items.length + ' 个</small></h3><p class="hint">加入的词会优先作为每天的新词；已经学过的词只记在清单里。</p></div></div>' +
      '<form class="nb-search" role="search" data-nb-search><input class="input" data-nb-keyword maxlength="100" placeholder="输入英文单词或短语" aria-label="搜索单词" value="' + esc(nb.keyword) + '"><button type="submit" class="btn btn--primary">搜索</button></form>' +
      results + submit + list +
    '</div>';
  }
  // Inline form for a rejected word: prefilled with its text, resubmitted for review (either the student or a teacher may do it).
  function nbEditForm(edit, word) {
    return '<form class="card nb-submit nb-edit" data-nb-edit aria-label="修改 ' + esc(word) + '">' +
      '<label class="field"><span class="field-label">单词或短语</span><input class="input" data-nb-edit-field="word" maxlength="100" value="' + esc(edit.word) + '"></label>' +
      '<label class="field"><span class="field-label">词性</span><input class="input" data-nb-edit-field="pos" maxlength="32" placeholder="可选，如 n. / v." value="' + esc(edit.pos) + '"></label>' +
      '<label class="field"><span class="field-label">中文释义</span><input class="input" data-nb-edit-field="meaning" maxlength="500" value="' + esc(edit.meaning) + '"></label>' +
      '<p class="hint">修改后重新提交给管理员审核，审核前就可以先学。</p>' +
      '<div class="nb-actions"><button type="submit" class="btn btn--primary">重新提交</button><button type="button" class="btn btn--secondary" data-act="nb-cancel-edit">取消</button></div></form>';
  }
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
      { key: 'notebook', label: '生词本' },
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
      { key: 'new', title: '开始学习', sub: newLeft ? '还剩 ' + newLeft + ' 个' : '今日已完成', icon: 'vocab', disabled: newLeft <= 0 },
      { key: 'review', title: '开始复习', sub: today.review.allDue ? today.review.allDue + ' 个到期' : '暂无到期', icon: 'refresh', disabled: today.review.allDue <= 0 },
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
    var note = withInDays(plan.teacherAdjustedAt, 7) ? teacherAdjustedLine(plan) : '';
    return '<div class="card daily-card">' +
      '<div class="daily-head"><div class="daily-book"><div class="card-sub">今日任务 · ' + (function () { var d = RY.parseDate(TODAY); return (d.getMonth() + 1) + ' 月 ' + d.getDate() + ' 日 · 周' + RY.WEEKDAYS[d.getDay()]; })() + '</div><h3>' + esc(bookTitle(plan)) + '</h3><p>' + esc(planScope(plan)) + ' · 每日 ' + plan.dailyNewWords + ' 词</p></div>' +
        '<div class="plan-status">' + planBadges(plan) + '</div></div>' +
      (note ? '<div class="teacher-line">' + icon('sparkles', 13) + '<span>' + esc(note) + '</span></div>' : '') +
      '<div class="today-meters">' +
        '<div class="meter"><div class="meter-head"><span>今日学习</span><b>' + today.newWords.learned + ' / ' + today.newWords.target + '</b></div>' + progressHTML(today.newWords.learned, today.newWords.target, 'accent') + '</div>' +
        '<div class="meter"><div class="meter-head"><span>今日复习</span><b>' + today.review.inScopeCompleted + ' / ' + today.review.inScopeRequired + '</b></div>' + progressHTML(today.review.inScopeCompleted, today.review.inScopeRequired, 'ok') + '</div>' +
      '</div>' +
      (today.dayCompleted ? '<div class="daily-status"><span class="stamp stamp--done">' + icon('checkCircle', 14) + '今天已打卡</span></div>' : '') +
    '</div>';
  }
  function renderQuizIdle(plan, today) {
    return '<div class="quiz card quiz--launch" id="quizCard">' +
      '<div class="quiz-top"><span class="quiz-kind">VOCAB</span><span class="q-desc">' + (plan ? '按建议顺序完成即可打卡' : '没有计划，也可以复习到期词') + '</span><span class="q-index">今日</span></div>' +
      '<div class="quiz-idle"><div class="idle-mark">' + icon('vocab', 24) + '</div><h3>' + (plan ? '从一组词开始' : '开始自由复习') + '</h3>' +
        '<p>进入后专注作答，一屏完成一题；每题作答即保存，随时可以退出。</p>' +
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
  function studyHeader(p, exitAttrs) {
    var pct = p.total ? Math.min(100, Math.round(p.done / p.total * 100)) : null;
    return '<header class="study-head">' +
      '<button type="button" class="study-exit" ' + exitAttrs + '>' + icon('close', 20) + '</button>' +
      '<div class="study-progress"><div class="study-progress-text"><span>' + esc(p.label) + '</span><b>' + (p.total ? p.done + ' / ' + p.total : esc(p.text)) + '</b></div>' +
        '<div class="study-bar' + (pct === null ? ' study-bar--idle' : '') + '"><i style="width:' + (pct === null ? 0 : pct) + '%"></i></div></div>' +
    '</header>';
  }
  function studyQuestionFrame(head, index, directionClass, prompt, answer, actions, keys) {
    return head + '<main class="study-main' + directionClass + '" data-q="' + esc(String(index)) + '">' +
      '<div class="study-prompt">' + prompt + '</div>' + answer + '</main>' +
      '<footer class="study-foot">' + actions + '<div class="study-keys">' + keys + ' · Esc 退出</div></footer>';
  }
  function renderStudySession(plan, today) {
    var q = UI.quiz;
    var head = studyHeader(sessionProgress(plan, today), 'data-act="exit-study" aria-label="退出背单词"');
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
    var prompt = '<div class="study-dir">' + quizDirectionLabel(question) + '</div>' +
      '<div class="prompt-word ' + (dir !== 'EnglishToChinese' ? 'prompt-word--zh' : '') + '" ' +
      (dir === 'EnglishToChinese' ? 'lang="en"' : '') + '>' + esc(question.prompt) + '</div>' + audio;
    return studyQuestionFrame(head, q.index, dir === 'FillLetters' ? ' study-main--fill' : '',
      prompt, main, foot, dir === 'FillLetters' ? 'Enter 提交 / 下一题' : '1–4 选择 · Enter 下一题');
  }
  function syncStudySession(tab) {
    var practice = tab === 'vocab' && RY.state.sub === 'practice' && unitPractice.isAnswering();
    var host = document.getElementById('studySession');
    if (UI.quiz && (tab !== 'vocab' || UI.vocabTab !== 'today')) UI.quiz = null;
    if (!UI.quiz && !practice) {
      if (host) host.remove();
      PrototypeLayer.release('is-studying');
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
    }
    PrototypeLayer.place(host, 'is-studying');
    var previous = host.dataset.q;
    var v = vocab();
    host.classList.toggle('study--practice', practice);
    host.setAttribute('aria-label', practice ? '单元突击' : '背单词');
    host.innerHTML = practice ? unitPractice.question(studyHeader, studyQuestionFrame) : renderStudySession(v.plan, v.today);
    var key = practice ? host.querySelector('.study-main').dataset.q : UI.quiz.done ? 'done' : String(UI.quiz.index);
    host.dataset.q = key;
    if (fresh) {
      host.classList.add('study--enter');
      setTimeout(function () { host.classList.remove('study--enter'); }, 320);
    } else if (previous !== key) {
      var main = host.querySelector('.study-main');
      if (main) main.classList.add('is-new');
    }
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
      grade: '全部',
      // The plan's book shows by default; units open on 调整单元 and the catalog only to choose or replace the book.
      adjusting: false,
      picking: false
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
      var picking = !state.bookId || state.picking;
      var row = b ? '<div class="sb-rows"><div class="sb-row' + (state.adjusting ? ' open' : '') + '"><div class="sb-row-main"><span class="sb-order">1</span><div class="sb-body"><b>' + esc(b.title) + '</b>' +
        '<div class="sb-meta"><small>' + (state.unitIds.length ? state.unitIds.length + ' 个单元' : '整本书') + (locked ? ' · 老师安排' : '') + '</small>' +
        (locked ? '' : '<span class="sb-actions"><button type="button" class="text-link" data-plan-adjust aria-expanded="' + state.adjusting + '">' + (state.adjusting ? '收起' : '调整单元') + '</button><button type="button" class="text-link" data-plan-replace>换书</button></span>') +
        '</div></div></div>' +
        (state.adjusting && !locked ? '<div class="sb-units"><div class="row"><span class="hint">不勾选单元表示整本书；所选单元按勾选顺序学习。</span><button type="button" class="text-link" style="margin-left:auto" data-plan-clear' + (state.unitIds.length ? '' : ' disabled') + '>清空，学整本书</button></div>' +
          '<div class="unit-list">' + b.units.map(function (u) {
            var order = state.unitIds.indexOf(u.id);
            return '<button type="button" class="unit-option ' + (order >= 0 ? 'on' : '') + '" data-plan-unit="' + u.id + '">' +
              '<span class="order">' + (order >= 0 ? order + 1 : '') + '</span><span>' + esc(u.title) + '</span><span class="words">' + u.wordCount + ' 词</span></button>';
          }).join('') + '</div>' +
          '<div class="row"><span class="hint">' + (state.unitIds.length ? '已选 ' + state.unitIds.length + ' 个单元' : '整本书') + ' · 约 ' + totalWords + ' 词</span><button type="button" class="btn btn--secondary btn--sm" style="margin-left:auto" data-plan-done>完成</button></div></div>' : '') +
        '</div></div>' : '';
      var categories = ['全部'].concat(Array.from(new Set(v.catalog.map(function (x) { return x.category; }))));
      var grades = ['全部'].concat(Array.from(new Set(v.catalog.map(function (x) { return x.grade; }))));
      var picker = picking && !locked ? '<div class="sb-picker"><div class="sb-picker-head"><b>' + (b ? '换掉「' + esc(b.title) + '」' : '选择词书') + '</b>' + (b ? '<button type="button" class="text-link" data-plan-cancel-pick>取消</button>' : '') + '</div>' +
        '<input class="sb-search" type="search" placeholder="搜索词书名称" aria-label="搜索词书名称" data-plan-keyword>' +
        '<div class="sb-filters"><select data-plan-cat aria-label="分类">' + categories.map(function (c) { return '<option value="' + esc(c) + '"' + (state.category === c ? ' selected' : '') + '>' + (c === '全部' ? '分类' : esc(c)) + '</option>'; }).join('') + '</select>' +
        '<select data-plan-grade aria-label="年级">' + grades.map(function (g) { return '<option value="' + esc(g) + '"' + (state.grade === g ? ' selected' : '') + '>' + (g === '全部' ? '年级' : esc(g)) + '</option>'; }).join('') + '</select></div>' +
        '<div class="sb-choices">' + (books().length ? books().map(function (bk) {
          var current = bk.id === state.bookId;
          return '<button type="button" class="sb-choice" data-plan-book="' + bk.id + '" data-title="' + esc(bk.title) + '"' + (current ? ' disabled' : '') + '><span>' + esc(bk.title) + '</span>' + (current ? '<small>当前词书</small>' : '') + '</button>';
        }).join('') : '<p class="hint">没有符合条件的词书。</p>') + '</div></div>' : '';
      var dailyMin = locked ? originalDaily : 1;
      var saveDisabled = !state.bookId || state.daily < dailyMin || state.daily > 200 || (locked && state.daily <= originalDaily);
      bodyEl.innerHTML =
        '<div class="form-section"><div class="form-section-head"><b>学习的词书</b></div>' + row + picker + '</div>' +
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
      bodyEl.querySelectorAll('[data-plan-cat], [data-plan-grade]').forEach(function (select) {
        select.addEventListener('change', function () { state[select.hasAttribute('data-plan-cat') ? 'category' : 'grade'] = select.value; draw(); });
      });
      var keyword = bodyEl.querySelector('[data-plan-keyword]');
      if (keyword) keyword.addEventListener('input', function () {
        var text = keyword.value.trim().toLowerCase();
        bodyEl.querySelectorAll('[data-plan-book]').forEach(function (btn) { btn.hidden = !!text && btn.dataset.title.toLowerCase().indexOf(text) < 0; });
      });
      [['[data-plan-adjust]', function () { state.picking = false; state.adjusting = !state.adjusting; }],
        ['[data-plan-replace]', function () { state.adjusting = false; state.picking = true; }],
        ['[data-plan-cancel-pick]', function () { state.picking = false; }],
        ['[data-plan-done]', function () { state.adjusting = false; }]].forEach(function (pair) {
        var btn = bodyEl.querySelector(pair[0]);
        if (btn) btn.addEventListener('click', function () { pair[1](); draw(); });
      });
      bodyEl.querySelectorAll('[data-plan-book]').forEach(function (btn) { btn.addEventListener('click', function () {
        if (state.bookId !== btn.dataset.planBook) { state.bookId = btn.dataset.planBook; state.unitIds = []; }
        state.picking = false;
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
  function dailyModules() {
    var v = vocab(), t = v.today;
    var status = !v.plan || !t ? (v.freeReviewDue ? v.freeReviewDue + ' 个到期复习' : '暂无计划')
      : t.dayCompleted ? '今天已打卡' : '新词 ' + t.newWords.learned + '/' + t.newWords.target;
    var mods = [
      { name: '背单词', icon: 'vocab', sub: status },
      { name: '每日知识点', icon: 'bulb', soon: true },
      { name: '听课文', icon: 'headphones', soon: true }
    ];
    return '<div class="daily-mods" aria-label="日常学习内容">' + mods.map(function (m) {
      var inner = '<span class="dm-ic">' + icon(m.icon, 20) + '</span><span class="dm-name">' + m.name + '</span><span class="dm-sub">' + esc(m.soon ? '即将上线' : m.sub) + '</span>';
      return m.soon ? '<div class="daily-mod soon" aria-disabled="true">' + inner + '</div>' : '<button type="button" class="daily-mod on" aria-current="true" data-act="vocab-tab" data-sub="today">' + inner + '</button>';
    }).join('') + '</div>';
  }
  var unitPractice = createUnitPractice(currentStudent, vocab, notebook);

  function renderVocabulary(sub) {
    if (sub === 'practice') return unitPractice.render();
    UI.vocabTab = sub || UI.vocabTab || 'today';
    if (['today', 'plans', 'notebook', 'stats'].indexOf(UI.vocabTab) < 0) UI.vocabTab = 'today';
    var v = vocab();
    var body = '';
    if (UI.vocabTab === 'today') {
      body = '<div class="vocab-layout">' +
        '<div class="vocab-side">' + dailyCard(v.plan, v.today) +
          '<div class="mobile-modes">' + modeButtons(v.plan, v.today) + '</div>' +
          unitPractice.entry() +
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
    } else if (UI.vocabTab === 'notebook') {
      body = renderVocabNotebook();
    } else {
      body = renderVocabStats();
    }
    return '<div class="page page--wide">' +
      pageOverline('每日学习', 'DAILY') +
      dailyModules() + vocabTabs() + body +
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
        '<div class="card"><div class="field-label">阅读提示</div><p class="hint" style="margin-top:8px;line-height:1.75">词汇量是系统内已掌握的词义数量；到期复习按词义卡计数。易错词义的分页与判定阈值均来自学生的学习记录。</p></div>' +
        '<div class="note" style="margin-top:12px">' + icon('info', 14) + '<span>切换学生后，这一页会重新读取对应学生的学习记录。</span></div>' +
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
      pageOverline('学生账号', 'ACCOUNT') +
      '<div class="profile-hero"><div class="profile-identity">' + avatar('学生', { className: 'avatar--xl avatar--seal', bg: '#2f6350' }) +
        '<div class="who"><div class="name">学生账号</div><div class="sub mono">' + esc(acct.username) + ' · ' + (acct.authMethod === 'Password' ? '账号密码登录' : '手机验证码登录') + '</div>' +
          '<div class="role-tag"><span class="pill pill--accent">学生</span>' + (acct.isTeacher ? '<span class="pill">教师身份可用</span>' : '') + '<span class="pill">已关联 ' + STUDENTS.length + ' 名学生</span></div></div></div>' +
      '</div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">关联学生</h2><span class="section-count">' + STUDENTS.length + ' 位</span><button type="button" class="section-link" data-act="switch-student">切换学生 ' + icon('chevronRight', 12) + '</button></div>' +
        '<div class="profile-rows">' + STUDENTS.map(function (s) {
          return '<div class="kid-row">' + avatar(s.name, { className: 'avatar--sm' }) + '<div class="who"><b>' + esc(s.name) + (s.isDefault ? '<span class="badge">默认</span>' : '') + (s.id === st.id ? '<span class="badge" style="background:var(--surface-3);color:var(--ink-3)">当前</span>' : '') + '</b><small>' + esc(s.gradeFull || s.grade) + ' · ' + s.subjects.map(function (id) { return RY.SUBJECTS[id].name; }).join(' / ') + '</small></div>' + (s.id === st.id ? '<span style="color:var(--accent)">' + icon('check', 16) + '</span>' : '<button type="button" class="text-link" data-act="switch-to-student" data-id="' + s.id + '">切换</button>') + '</div>';
        }).join('') + '</div>' +
        '<p class="hint" style="margin-top:8px">学生信息由学校或平台管理员维护。</p>' +
      '</div>' +
      '<div class="section"><div class="section-head"><h2 class="section-title">账号设置</h2></div><div class="profile-rows">' + settings.join('') + '</div></div>' +
      '<div class="section"><div class="proto-card"><div class="proto-label">Prototype only · 演示入口</div><div class="proto-links">' +
        '<a class="proto-link" href="index.html">设计说明</a>' +
        '<button type="button" class="proto-link" data-act="demo-login">登录页</button>' +
        '<a class="proto-link" href="teacher.html">教师</a>' +
        '<a class="proto-link" href="assistant.html">助教</a>' +
      '</div><p class="hint" style="margin-top:9px">这些入口只用于走查原型，不属于学生端产品功能。</p></div></div>' +
    '</div>';
  }

  /* ----------------------------------------------------------------------
     Actions & rendering
     ---------------------------------------------------------------------- */
/* Phones and tablets show vocabulary study and AI tutoring as full-screen layers. Desktop keeps them
   in the page beside the navigation rail, in place of the scrolling view, as production does. */
var PrototypeLayer = (function () {
  var query = window.matchMedia('(min-width: 1024px)');
  function place(host, bodyClass) {
    var inline = query.matches, view = document.getElementById('view');
    if (inline && view) { if (view.nextElementSibling !== host) view.insertAdjacentElement('afterend', host); }
    else if (host.parentNode !== (document.getElementById('app') || document.body)) (document.getElementById('app') || document.body).appendChild(host);
    host.classList.toggle('is-inline', inline);
    if (view) view.classList.toggle('is-covered', inline);
    document.body.classList.toggle(bodyClass, !inline);
    return inline;
  }
  function release(bodyClass) {
    var view = document.getElementById('view');
    if (view) view.classList.remove('is-covered');
    document.body.classList.remove(bodyClass);
  }
  return { query: query, place: place, release: release };
})();

/* Local tutoring scenario, shared by the paper and Rizhi prototypes: a full-screen conversation
   layer like vocabulary study, mirroring the production AI 辅导 page. All replies are fixed text. */
function createTutorDemo(options) {
  'use strict';
  var esc = options.escape, icon = options.icon, owner = options.studentKey();
  var host = null, timer = null, generation = 0, model;
  var answer = '**思路**：设宽为 x cm，则长为 (x + 5) cm。\n\n1. 列方程：2 × (x + x + 5) = 34\n2. 化简：4x + 10 = 34，所以 4x = 24，x = 6\n3. 求长：6 + 5 = 11 cm\n\n> 验算：2 × (11 + 6) = 34 ✓，11 − 6 = 5 ✓\n\n**答**：长 11 cm，宽 6 cm。';
  var why = '周长把**两条长和两条宽**都加了一遍，所以 34 ÷ 2 = 17 就是“一条长 + 一条宽”。\n\n1. 长 + 宽 = 17\n2. 长 − 宽 = 5\n3. 两式相加：2 × 长 = 22，长 = 11 cm，宽 = 6 cm\n\n两种方法结果一致。';
  var more = '换个角度看：先把长比宽多出的 5 cm 去掉，剩下的周长是 34 − 2 × 5 = 24 cm，正好是 **4 条宽**。\n\n1. 宽 = 24 ÷ 4 = 6 cm\n2. 长 = 6 + 5 = 11 cm\n\n还有哪一步想再看看？';

  function reset() {
    generation++;
    clearTimeout(timer);
    if (model && model.image && model.image.local) URL.revokeObjectURL(model.image.url);
    model = { busy: false, image: null, messages: [], error: '', confirming: false };
    if (host) { var input = find('#tutorInput'); if (input) { input.value = ''; fit(input); } }
  }
  reset();
  function later(fn, delay) {
    var ticket = generation;
    timer = setTimeout(function () { if (ticket === generation) fn(); }, delay);
  }
  function find(selector) { return host && host.querySelector(selector); }

  // A tiny formatter for the fixed demo replies: paragraphs, numbered steps, quotes and bold.
  function format(text, streaming) {
    if (streaming && (text.match(/\*\*/g) || []).length % 2) text += '**';
    return text.split(/\n{2,}/).map(function (block) {
      var html = esc(block).replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
      var lines = html.split('\n');
      if (lines.every(function (line) { return /^\d+\. /.test(line); })) return '<ol>' + lines.map(function (line) { return '<li>' + line.replace(/^\d+\. /, '') + '</li>'; }).join('') + '</ol>';
      if (/^&gt; /.test(html)) return '<blockquote>' + html.replace(/^&gt; /, '') + '</blockquote>';
      return '<p>' + lines.join('<br>') + '</p>';
    }).join('');
  }
  function messageHtml(message, index) {
    if (message.role === 'user') {
      return '<article class="tutor-message tutor-message--user" aria-label="我的提问">' +
        (message.image ? '<img class="tutor-message-image" src="' + esc(message.image) + '" alt="本次提交的题目图片">' : '') +
        (message.text ? '<p>' + esc(message.text) + '</p>' : '') + '</article>';
    }
    var body = message.state === 'pending' && !message.text
      ? '<span class="tutor-typing" data-tutor-typing><i></i><i></i><i></i><span class="tutor-sr">正在思考</span></span>'
      : '<div class="tutor-answer' + (message.state === 'pending' ? ' is-streaming' : '') + '" data-tutor-answer="' + index + '">' + format(message.text, message.state === 'pending') + '</div>';
    return '<article class="tutor-message tutor-message--ai" aria-label="AI 回答">' + body +
      (message.state === 'stopped' ? '<small>已停止 · 未完成</small>' : '') + '</article>';
  }
  function drawThread() {
    var thread = find('[data-tutor-thread]');
    if (!thread) return;
    var follow = nearLatest(thread);
    thread.querySelector('.tutor-column').innerHTML = model.messages.length
      ? model.messages.map(messageHtml).join('') + (model.error ? '<p class="tutor-error" role="alert">' + esc(model.error) + '</p>' : '')
      : '<div class="tutor-intro"><h2>有什么想问的？</h2></div>' + (model.error ? '<p class="tutor-error" role="alert">' + esc(model.error) + '</p>' : '');
    if (follow) thread.scrollTop = thread.scrollHeight;
    find('[data-tutor-jump]').hidden = nearLatest(thread);
  }
  function drawChrome() {
    if (!host) return;
    host.dataset.busy = String(model.busy);
    find('[data-tutor-new]').hidden = !model.messages.length;
    find('[data-tutor-new-spacer]').hidden = !!model.messages.length;
    var input = find('#tutorInput');
    input.placeholder = model.messages.length ? '继续追问…' : '写下题目，或拍一张照片';
    find('[data-tutor-send]').hidden = model.busy;
    find('[data-tutor-send]').disabled = !input.value.trim() && !model.image;
    find('[data-tutor-stop]').hidden = !model.busy;
    find('[data-tutor-image]').disabled = model.busy;
    find('[data-tutor-preview]').innerHTML = model.image
      ? '<div class="tutor-preview"><img src="' + esc(model.image.url) + '" alt="待发送的题目图片"><span>' + esc(model.image.name) + '</span><button type="button" class="tutor-remove" data-tutor-remove aria-label="移除图片">' + icon('close', 14) + '</button></div>' : '';
    find('[data-tutor-student]').innerHTML = esc(options.studentName()) + ' ' + icon('chevronDown', 11);
    find('[data-tutor-confirm]').hidden = !model.confirming;
  }
  function draw() { drawThread(); drawChrome(); }
  function nearLatest(thread) { return thread.scrollHeight - thread.scrollTop - thread.clientHeight <= 70; }
  function fit(input) { input.style.height = 'auto'; input.style.height = Math.min(input.scrollHeight, 140) + 'px'; }

  function reply(text) {
    var message = { role: 'ai', text: '', state: 'pending' }, chars = Array.from(text), index = 0;
    model.messages.push(message); model.busy = true; draw();
    var thread = find('[data-tutor-thread]'); if (thread) thread.scrollTop = thread.scrollHeight;
    later(function type() {
      message.text += chars.slice(index, index + 2).join(''); index += 2;
      var el = find('[data-tutor-answer="' + (model.messages.length - 1) + '"]');
      if (el) {
        var follow = nearLatest(thread);
        el.innerHTML = format(message.text, true);
        if (follow) thread.scrollTop = thread.scrollHeight;
        find('[data-tutor-jump]').hidden = nearLatest(thread);
      } else drawThread();
      if (index < chars.length) later(type, 30);
      else { message.state = 'done'; model.busy = false; draw(); find('[data-tutor-announce]').textContent = 'AI 回复已接收。'; }
    }, 900);
  }
  function send() {
    var input = find('#tutorInput'), text = input.value.trim().slice(0, 2000);
    if (model.busy || (!text && !model.image)) return;
    var asked = model.messages.filter(function (m) { return m.role === 'user'; }).length;
    model.error = '';
    model.messages.push({ role: 'user', text: text, image: model.image && model.image.url });
    model.image = null; input.value = ''; fit(input);
    reply(!asked ? answer : /为什么|除以|÷/.test(text) ? why : more);
  }
  function stop() {
    generation++; clearTimeout(timer);
    var last = model.messages[model.messages.length - 1];
    if (last && last.state === 'pending') last.state = 'stopped';
    model.busy = false; draw();
  }
  function upload(file) {
    if (model.busy || !file) return;
    if (!/^image\//.test(file.type) || file.size > 15 * 1024 * 1024) { model.error = '请选择 15 MB 以内的图片文件。'; draw(); return; }
    if (model.image && model.image.local) URL.revokeObjectURL(model.image.url);
    model.error = '';
    model.image = { url: URL.createObjectURL(file), name: file.name, local: true };
    drawChrome();
  }
  function requestExit() {
    if (model.messages.length || model.busy || model.image || find('#tutorInput').value.trim()) {
      model.confirming = true; drawChrome(); find('[data-tutor-stay]').focus();
    } else exit();
  }
  function exit() { reset(); remove(); options.exit(); }
  function keydown(event) {
    if (event.key !== 'Escape' || !host || document.querySelector('.dialog-layer.open')) return;
    // On desktop the tutor is an ordinary page; Escape only dismisses an open confirmation.
    if (host.classList.contains('is-inline') && !model.confirming) return;
    event.preventDefault();
    if (model.confirming) { model.confirming = false; drawChrome(); } else requestExit();
  }

  function skeleton() {
    return '<header class="tutor-bar">' +
        '<button type="button" class="tutor-icon" data-tutor-exit aria-label="退出答疑">' + icon('close', 20) + '</button><span class="tutor-icon" data-tutor-exit-spacer aria-hidden="true" hidden></span>' +
        '<div class="tutor-title"><h1 id="tutorTitle">答疑</h1><button type="button" class="tutor-student" data-act="switch-student" data-tutor-student aria-label="切换学生"></button></div>' +
        '<button type="button" class="tutor-icon" data-tutor-new aria-label="新对话" title="新对话" hidden>' + icon('plus', 20) + '</button><span class="tutor-icon" data-tutor-new-spacer aria-hidden="true"></span>' +
      '</header>' +
      '<div class="tutor-stage"><div class="tutor-thread" data-tutor-thread role="log" aria-label="答疑对话" aria-live="off" tabindex="0"><div class="tutor-column"></div></div>' +
        '<button type="button" class="tutor-jump" data-tutor-jump aria-label="回到最新内容" hidden>' + icon('arrowDown', 18) + '</button></div>' +
      '<form class="tutor-composer"><div class="tutor-column"><div data-tutor-preview></div><div class="tutor-field">' +
        '<button type="button" class="tutor-attach" data-tutor-image aria-label="添加图片：拍照或从相册选择" title="拍照或选择图片">' + icon('camera', 21) + '</button>' +
        '<label class="tutor-sr" for="tutorInput">写下题目或继续追问</label><textarea id="tutorInput" rows="1"></textarea>' +
        '<button type="submit" class="tutor-send" data-tutor-send aria-label="发送">' + icon('arrowUp', 19) + '</button>' +
        '<button type="button" class="tutor-send tutor-stop" data-tutor-stop aria-label="停止生成" hidden><span aria-hidden="true"></span></button>' +
      '</div></div><input type="file" accept="image/*" data-tutor-file hidden></form>' +
      '<div class="tutor-confirm" data-tutor-confirm hidden><div class="tutor-confirm-card" role="alertdialog" aria-modal="true" aria-labelledby="tutorConfirmTitle">' +
        '<h2 id="tutorConfirmTitle">结束这次辅导？</h2><p>对话不会保存。</p><div><button type="button" class="tutor-confirm-stay" data-tutor-stay>继续辅导</button><button type="button" class="tutor-confirm-leave" data-tutor-leave>结束</button></div></div></div>' +
      '<p class="tutor-sr" aria-live="polite" data-tutor-announce></p>';
  }
  function create() {
    host = document.createElement('section');
    host.className = 'tutor-layer tutor--' + options.skin + ' tutor--enter';
    host.setAttribute('role', 'dialog'); host.setAttribute('aria-modal', 'true'); host.setAttribute('aria-labelledby', 'tutorTitle');
    host.setAttribute('data-tutor', ''); host.tabIndex = -1;
    host.innerHTML = skeleton();
    setTimeout(function () { if (host) host.classList.remove('tutor--enter'); }, 320);
    host.addEventListener('click', function (event) {
      var target = event.target.closest('button');
      if (!target || target.disabled) return;
      if (target.matches('[data-tutor-exit]')) requestExit();
      else if (target.matches('[data-tutor-new]')) { reset(); draw(); find('#tutorInput').focus({ preventScroll: true }); }
      else if (target.matches('[data-tutor-image]')) find('[data-tutor-file]').click();
      else if (target.matches('[data-tutor-remove]')) { if (model.image && model.image.local) URL.revokeObjectURL(model.image.url); model.image = null; drawChrome(); }
      else if (target.matches('[data-tutor-stop]')) stop();
      else if (target.matches('[data-tutor-jump]')) { var thread = find('[data-tutor-thread]'); thread.scrollTo({ top: thread.scrollHeight, behavior: 'smooth' }); }
      else if (target.matches('[data-tutor-stay]')) { model.confirming = false; drawChrome(); }
      else if (target.matches('[data-tutor-leave]')) exit();
    });
    find('[data-tutor-confirm]').addEventListener('click', function (event) { if (event.target === event.currentTarget) { model.confirming = false; drawChrome(); } });
    find('[data-tutor-thread]').addEventListener('scroll', function () { find('[data-tutor-jump]').hidden = nearLatest(this); });
    var input = find('#tutorInput');
    input.oninput = function () { fit(input); drawChrome(); };
    input.onkeydown = function (event) { if (event.key === 'Enter' && !event.shiftKey && !event.isComposing && event.keyCode !== 229) { event.preventDefault(); send(); } };
    find('form').onsubmit = function (event) { event.preventDefault(); send(); };
    var file = find('[data-tutor-file]');
    file.onchange = function () { var chosen = file.files[0]; file.value = ''; upload(chosen); };
    var form = find('form');
    form.ondragover = function (event) { event.preventDefault(); form.classList.add('is-over'); };
    form.ondragleave = function () { form.classList.remove('is-over'); };
    form.ondrop = function (event) { event.preventDefault(); form.classList.remove('is-over'); upload(event.dataTransfer.files[0]); };
    document.addEventListener('keydown', keydown);
    host.focus({ preventScroll: true });
  }
  function remove() {
    document.removeEventListener('keydown', keydown);
    PrototypeLayer.release('is-tutoring');
    if (host) host.remove();
    host = null;
  }
  function render() {
    if (owner !== options.studentKey()) { owner = options.studentKey(); reset(); }
    return '<section class="page tutor-page" data-tutor-host></section>';
  }
  function mount() {
    if (!host) create();
    var inline = PrototypeLayer.place(host, 'is-tutoring');
    host.setAttribute('role', inline ? 'region' : 'dialog');
    if (inline) host.removeAttribute('aria-modal'); else host.setAttribute('aria-modal', 'true');
    find('[data-tutor-exit]').hidden = inline;
    find('[data-tutor-exit-spacer]').hidden = !inline;
    find('[data-tutor-student]').hidden = inline;
    draw();
  }
  function leave() { if (host) { reset(); remove(); } }
  window.addEventListener('pagehide', reset);
  return { render: render, mount: mount, reset: reset, leave: leave };
}

  var tutor = createTutorDemo({ escape: esc, icon: icon, skin: 'paper', studentKey: function () { return UI.studentId; }, studentName: function () { return currentStudent().name; }, exit: function () { RY.go(tabBeforeTutor); } });
  var tabBeforeTutor = 'mistakes';

  function resetChildUi() {
    tutor.reset();
    var d = currentData();
    UI.mistakeSubject = (currentStudent().subjects || [2])[0];
    UI.mistakeGrade = 'all';
    UI.homeworkFilter = 'all';
    resetHomeworkRange();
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
    'open-record': function (el) { openRecord(el.dataset.id); },
    'retake-record': function (el) { retakeRecordDirect(el.dataset.id); },
    'mistake-subject': function (el) { UI.mistakeSubject = +el.dataset.subject; RY.refresh(); },
    'mistake-grade-sheet': function () { openGradeSheet(); },
    'open-mistake': function (el) { openMistake(el.dataset.id); },
    'hw-filter': function (el) { UI.homeworkFilter = el.dataset.filter || 'all'; RY.refresh(); },
    'hw-shortcut': function (el) {
      var days = +el.dataset.days;
      if (days !== 14 && days !== 30) return;
      UI.homeworkDraftStart = RY.ymd(RY.addDays(RY.parseDate(TODAY), 1 - days));
      UI.homeworkDraftEnd = TODAY;
      applyHomeworkRange();
    },
    'hw-reset': function () { resetHomeworkRange(); UI.homeworkFilter = 'all'; RY.refresh(); },
    'hw-vocab': function () { RY.go('vocab', 'today'); },
    'open-homework': function (el) { openHomeworkDetail(el.dataset.id); },
    'open-checkin': function (el) { openCheckinDetail(el.dataset.id); },
    'vocab-tab': function (el) { RY.go('vocab', el.dataset.sub || 'today'); },
    'nb-add': function (el) {
      var m = nbState().matches[+el.dataset.index];
      if (!m) return;
      notebook().unshift({ word: m.word, pos: m.pos, meaning: m.meaning, status: 'ready', by: 'student', learned: false });
      RY.refresh(); RY.toast('已加入「' + m.word + '」', 'ok');
    },
    'nb-open-submit': function () { var nb = nbState(); nb.showSubmit = true; nb.draft = { word: nb.searched, pos: '', meaning: '' }; RY.refresh(); },
    'nb-cancel-submit': function () { nbState().showSubmit = false; RY.refresh(); },
    'nb-remove': function (el) { notebook().splice(+el.dataset.index, 1); nbState().editing = -1; RY.refresh(); },
    'nb-edit': function (el) {
      var nb = nbState(), it = notebook()[+el.dataset.index];
      if (!it) return;
      nb.editing = +el.dataset.index; nb.edit = { word: it.word, pos: it.pos || '', meaning: it.meaning }; RY.refresh();
    },
    'nb-cancel-edit': function () { nbState().editing = -1; RY.refresh(); },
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
        message: '当前账号同时具有教师权限。将通过 SSO 免密进入教师端，学生端的登录状态不受影响。',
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
      UI.studentId = s.id; UI.nb = null;
      resetChildUi();
      RY.refreshChrome();
      RY.refresh();
      RY.toast('已切换到 ' + s.name, 'info');
    },
    'demo-login': function () { RY.showAuth(); }
  };

  function afterRender(view, tab) {
    var nbSearchForm = view.querySelector('[data-nb-search]');
    if (nbSearchForm) nbSearchForm.addEventListener('submit', function (e) {
      e.preventDefault();
      var keyword = nbSearchForm.querySelector('[data-nb-keyword]').value;
      if (!keyword.trim()) return;
      nbSearch(keyword); RY.refresh();
    });
    var nbSubmitForm = view.querySelector('[data-nb-submit]');
    if (nbSubmitForm) {
      nbSubmitForm.querySelectorAll('[data-nb-draft]').forEach(function (input) {
        input.addEventListener('input', function () { nbState().draft[input.dataset.nbDraft] = input.value; });
      });
      nbSubmitForm.addEventListener('submit', function (e) {
        e.preventDefault();
        var d = nbState().draft, word = d.word.trim(), meaning = d.meaning.trim();
        if (!word || !meaning) { RY.toast('请填写单词和中文释义', 'bad'); return; }
        notebook().unshift({ word: word, pos: d.pos.trim(), meaning: meaning, status: 'pending', by: 'student', learned: false });
        nbState().showSubmit = false;
        RY.refresh(); RY.toast('已提交「' + word + '」，审核前就可以先学', 'ok');
      });
    }
    var nbEditForm = view.querySelector('[data-nb-edit]');
    if (nbEditForm) {
      nbEditForm.querySelectorAll('[data-nb-edit-field]').forEach(function (input) {
        input.addEventListener('input', function () { nbState().edit[input.dataset.nbEditField] = input.value; });
      });
      nbEditForm.addEventListener('submit', function (e) {
        e.preventDefault();
        var nb = nbState(), it = notebook()[nb.editing], word = nb.edit.word.trim(), meaning = nb.edit.meaning.trim();
        if (!it) return;
        if (!word || !meaning) { RY.toast('请填写单词和中文释义', 'bad'); return; }
        // Same adder and time; the item becomes pending with a new submission and the reason is cleared.
        it.word = word; it.pos = nb.edit.pos.trim(); it.meaning = meaning; it.status = 'pending'; it.comment = '';
        nb.editing = -1;
        RY.refresh(); RY.toast('已重新提交「' + word + '」，审核前就可以先学', 'ok');
      });
    }
    var rangeControl = view.querySelector('.hw-range-control');
    if (rangeControl) {
      var startInput = rangeControl.querySelector('[data-hw-start]');
      var endInput = rangeControl.querySelector('[data-hw-end]');
      function updateRange() {
        UI.homeworkDraftStart = startInput.value;
        UI.homeworkDraftEnd = endInput.value;
        applyHomeworkRange();
      }
      startInput.addEventListener('change', updateRange);
      endInput.addEventListener('change', updateRange);
    }
    var studyHost = syncStudySession(tab);
    unitPractice.bind(view, studyHost);
    if (RY.state.tab === 'tutor') tutor.mount(view); else { tabBeforeTutor = RY.state.tab; tutor.leave(); }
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
    if (tab === 'mistakes') return renderMistakes();
    if (tab === 'homework') return renderHomework();
    if (tab === 'vocab') return renderVocabulary(sub || UI.vocabTab || 'today');
    if (tab === 'me') return renderMe();
    return renderMistakes();
  }

  function homeworkTodoCount() {
    return currentData().homework.filter(function (h) { return hwGroup(h) === 'todo'; }).length;
  }

  function onDemo(key) {
    if (key === 'login') { RY.showAuth(); return; }
    if (key === 'upload') { openUploadDialog(); return; }
    if (key === 'record') {
      RY.go('mistakes');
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
    if (key === 'notebook') { RY.go('vocab', 'notebook'); return; }
    if (key === 'stats') { RY.go('vocab', 'stats'); return; }
    if (key === 'me') { RY.go('me'); return; }
  }

  /* ----------------------------------------------------------------------
     Boot
     ---------------------------------------------------------------------- */
  UI.studentId = (STUDENTS.find(function (s) { return s.isDefault; }) || STUDENTS[0]).id;
  resetChildUi();

  // Re-place an open study or tutor layer when crossing the desktop breakpoint; other pages keep their state.
  PrototypeLayer.query.addEventListener('change', function () { if (document.getElementById('studySession') || document.querySelector('[data-tutor]')) RY.refresh(false); });

  RY.init({
    role: 'parent',
    roleName: '学生',
    roleEn: 'STUDENT',
    userName: '学生账号',
    userSubtitle: '学生',
    students: STUDENTS,
    currentStudent: currentStudent,
    setStudent: function (s) {
      UI.studentId = s.id; UI.nb = null;
      resetChildUi();
    },
    canSetDefault: true,
    defaultHint: '设为默认后，下次登录会自动选中这名学生。',
    defaultTab: 'mistakes',
    tabs: [
      { id: 'tutor', label: '答疑', icon: 'sparkles' },
      { id: 'mistakes', label: '错题', icon: 'mistake' },
      { id: 'homework', label: '作业', icon: 'homework' },
      { id: 'vocab', label: '日常', icon: 'sun' },
      { id: 'me', label: '我的', icon: 'me' }
    ],
    badge: function (tab) {
      if (tab === 'mistakes') return recordActionCount() || null;
      if (tab === 'homework') return homeworkTodoCount() || null;
      return null;
    },
    primaryAction: { act: 'start-upload', icon: 'camera', label: '拍错题' },
    login: {
      title: '欢迎回来',
      subtitle: '登录后查看自己的错题、作业与背单词进度。一个账号可以关联多名学生。',
      helper: '使用学校或平台设置的学生账号登录。',
      smsHelper: '未注册手机号将自动创建账户。<br>登录即表示同意《用户协议》和《隐私政策》。',
      quote: '把每一次订正，\n都变成下一次的底气。',
      quoteSub: '若愚智库 · 学习记录与错题管理',
      overline: '学生 · STUDENT'
    },
    demoLinks: [
      { key: 'upload', label: '拍摄 / 上传', icon: 'camera', tag: 'FLOW' },
      { key: 'record', label: '退回记录详情', icon: 'records', tag: 'DETAIL' },
      { key: 'homework', label: '普通作业提交', icon: 'homework', tag: 'SUBMIT' },
      { key: 'checkin', label: '打卡任务与日历', icon: 'calendarCheck', tag: 'CHECK-IN' },
      { key: 'quiz', label: '单词测验', icon: 'vocab', tag: 'QUIZ' },
      { key: 'plans', label: '背单词计划', icon: 'list', tag: 'PLANS' },
      { key: 'notebook', label: '生词本', icon: 'bookOpen', tag: 'NOTEBOOK' },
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
