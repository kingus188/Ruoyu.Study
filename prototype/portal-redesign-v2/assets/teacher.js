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

  /* Daily learning per student. Each figure maps to an existing per-student read
     (overview, plan stats, check-ins, error-prone, listening calendar); the roster
     only lines them up side by side. */
  var EP_EXTRA = [
    { wordKey: 'accompany', meaningKey: 'v. 陪伴；伴随', word: 'accompany', meaning: 'v. 陪伴；伴随', attemptCount: 5, errorCount: 3, errorRate: 0.6, lastAnsweredAt: '2026-10-14T14:00:00', englishToChinese: { attempts: 2, errors: 1, correctRate: 0.5 }, chineseToEnglish: { attempts: 2, errors: 1, correctRate: 0.5 }, fillLetters: { attempts: 1, errors: 1, correctRate: 0 }, recordedForgetCount: 1, forgetCount: 1, reasons: ['high-error-rate'], historyInsufficient: false, stateCoverageStart: '2026-08-01', answerCoverageStart: '2026-08-01' },
    { wordKey: 'environment', meaningKey: 'n. 环境', word: 'environment', meaning: 'n. 环境', attemptCount: 6, errorCount: 4, errorRate: 0.667, lastAnsweredAt: '2026-10-16T19:30:00', englishToChinese: { attempts: 2, errors: 0, correctRate: 1 }, chineseToEnglish: { attempts: 2, errors: 2, correctRate: 0 }, fillLetters: { attempts: 2, errors: 2, correctRate: 0 }, recordedForgetCount: 2, forgetCount: 2, reasons: ['high-error-rate', 'recorded-forgetting'], historyInsufficient: false, stateCoverageStart: '2026-10-01', answerCoverageStart: '2026-10-01' },
    { wordKey: 'necessary', meaningKey: 'adj. 必要的', word: 'necessary', meaning: 'adj. 必要的', attemptCount: 5, errorCount: 3, errorRate: 0.6, lastAnsweredAt: '2026-10-15T20:12:00', englishToChinese: { attempts: 2, errors: 0, correctRate: 1 }, chineseToEnglish: { attempts: 1, errors: 1, correctRate: 0 }, fillLetters: { attempts: 2, errors: 2, correctRate: 0 }, recordedForgetCount: 1, forgetCount: 1, reasons: ['high-error-rate'], historyInsufficient: false, stateCoverageStart: '2026-10-01', answerCoverageStart: '2026-10-01' }
  ];
  var VOCAB = {
    'stu-cy': {
      plan: { id: 'plan-77', segments: [{ bookId: 'b1', unitIds: ['b1u1', 'b1u2', 'b1u3'] }], dailyNewWords: 20, controller: 'Teacher', status: 'Active', startDate: '2026-09-28', totalWords: 156, version: 4 },
      stats: { learnedWords: 66, totalWords: 156, learningProgress: 0.423, previouslyLearnedWords: 12 },
      overview: { vocabularySize: 486, dueReviews: 31, stages: { new: 90, learning: 58, familiar: 132, mastered: 486 } },
      ep: EP_ITEMS, epTotal: 4,
      checkIns: { from: '2026-09-28', missed: ['2026-10-02', '2026-10-05', '2026-10-08', '2026-10-12'], todayDone: true }
    },
    'stu-ly': {
      plan: { id: 'plan-81', segments: [{ bookId: 'b3', unitIds: [] }], dailyNewWords: 30, controller: 'Student', status: 'Active', startDate: '2026-09-15', totalWords: 545, version: 1 },
      stats: { learnedWords: 338, totalWords: 545, learningProgress: 0.62, previouslyLearnedWords: 204 },
      overview: { vocabularySize: 1320, dueReviews: 58, stages: { new: 207, learning: 96, familiar: 210, mastered: 1320 } },
      ep: [EP_ITEMS[0], EP_EXTRA[0]], epTotal: 2,
      checkIns: { from: '2026-09-15', missed: ['2026-09-20', '2026-10-04'], todayDone: false }
    },
    'stu-zh': {
      plan: { id: 'plan-84', segments: [{ bookId: 'b1', unitIds: ['b1u1', 'b1u2'] }], dailyNewWords: 15, controller: 'Teacher', status: 'Active', startDate: '2026-10-01', totalWords: 100, version: 2 },
      stats: { learnedWords: 58, totalWords: 100, learningProgress: 0.58, previouslyLearnedWords: 0 },
      overview: { vocabularySize: 210, dueReviews: 96, stages: { new: 42, learning: 71, familiar: 64, mastered: 210 } },
      ep: [EP_ITEMS[0], EP_ITEMS[1], EP_EXTRA[1], EP_ITEMS[3], EP_EXTRA[2], EP_ITEMS[2], EP_EXTRA[0]], epTotal: 7,
      checkIns: { from: '2026-10-01', missed: ['2026-10-03', '2026-10-04', '2026-10-07', '2026-10-08', '2026-10-09', '2026-10-13', '2026-10-14', '2026-10-16'], todayDone: false }
    },
    'stu-ws': {
      plan: { id: 'plan-86', segments: [{ bookId: 'b2', unitIds: ['b2u1'] }], dailyNewWords: 20, controller: 'Teacher', status: 'Active', startDate: '2026-09-22', totalWords: 120, version: 1 },
      stats: { learnedWords: 92, totalWords: 120, learningProgress: 0.767, previouslyLearnedWords: 31 },
      overview: { vocabularySize: 342, dueReviews: 44, stages: { new: 28, learning: 40, familiar: 88, mastered: 342 } },
      ep: [EP_ITEMS[1], EP_EXTRA[1], EP_ITEMS[3]], epTotal: 3,
      checkIns: { from: '2026-09-22', missed: ['2026-09-27', '2026-10-06', '2026-10-14', '2026-10-15', '2026-10-16'], todayDone: false }
    },
    'stu-lm': {
      plan: { id: 'plan-62', segments: [{ bookId: 'b1', unitIds: [] }], dailyNewWords: 20, controller: 'Teacher', status: 'Active', startDate: '2026-09-01', totalWords: 307, version: 6 },
      stats: { learnedWords: 307, totalWords: 307, learningProgress: 1, previouslyLearnedWords: 120 },
      overview: { vocabularySize: 760, dueReviews: 12, stages: { new: 0, learning: 22, familiar: 104, mastered: 760 } },
      ep: [EP_ITEMS[0]], epTotal: 1,
      checkIns: { from: '2026-09-01', missed: ['2026-09-10', '2026-09-25'], todayDone: true }
    },
    'stu-zz': {
      plan: null, stats: null,
      overview: { vocabularySize: 35, dueReviews: 18, stages: { new: 0, learning: 9, familiar: 14, mastered: 35 } },
      ep: [], epTotal: 0,
      checkIns: { from: null, missed: [], todayDone: false }
    }
  };
  function vocabFor(studentId) { return VOCAB[studentId] || VOCAB['stu-zz']; }

  /* Textbook listening: effective minutes for the last seven days (oldest first,
     ending today), the latest lesson and the first tracked date. */
  var LISTEN = {
    'stu-cy': { week: [16, 0, 12, 18, 9, 14, 11], base: 13, book: '人教版八年级上册 · 课文录音', lesson: 'Unit 3 · Section A 2d', file: '2d.mp3' },
    'stu-ly': { week: [22, 25, 19, 30, 21, 24, 0], base: 22, book: '新概念英语 第二册', lesson: 'Lesson 27 · A wet night', file: 'L27.mp3' },
    'stu-zh': { week: [0, 0, 0, 0, 0, 0, 0], base: 4, book: '人教版八年级上册 · 课文录音', lesson: 'Unit 1 · Section B 2b', file: '2b.mp3', lastDate: '2026-10-09' },
    'stu-ws': { week: [8, 11, 6, 0, 9, 7, 4], base: 9, book: '人教版八年级上册 · 课文录音', lesson: 'Unit 2 · Section A 3a', file: '3a.mp3' },
    'stu-lm': { week: [15, 13, 17, 12, 16, 14, 13], base: 15, book: '人教版八年级上册 · 课文录音', lesson: 'Unit 4 · Section A 1b', file: '1b.mp3' },
    'stu-zz': { week: [12, 0, 11, 13, 0, 12, 0], base: 11, book: '人教版八年级上册 · 课文录音', lesson: 'Unit 3 · Section B 1d', file: '1d.mp3' }
  };
  var LISTEN_FROM = '2026-10-01';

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
        ] }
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
    dailyModule: 'vocab',
    dailyFilter: 'all',
    dailyDrawerId: null,
    dailyView: 'overview',
    dailyEpPage: 0,
    dailyMonth: null,
    dailyDay: null,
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
  function pageOverline(cn, en, actions) {
    var label = '<div class="page-overline eyebrow"><span class="cn">' + cn + '</span><span lang="en">' + en + '</span></div>';
    return actions ? '<div class="page-overline-row">' + label + actions + '</div>' : label;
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
      pageOverline('错题审核', 'REVIEW') +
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
      pageOverline('错题归档', 'MISTAKES') +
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
      pageOverline('作业与批阅', 'HOMEWORK', '<button type="button" class="btn btn--primary btn--sm" data-act="new-task">' + icon('plus', 14) + '新建任务</button>') +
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
      var typeTabs = '<div class="segmented" style="width:100%"><button type="button" class="' + (type === 'normal' ? 'on' : '') + '" data-new-type="normal">通用作业</button><button type="button" class="' + (type === 'periodic' ? 'on' : '') + '" data-new-type="periodic">打卡任务</button></div>';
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
        '<div class="note" style="margin-top:14px">' + icon('info', 14) + '<span>逐人创建，结果会逐人显示。背单词在「日常」里为学生开启和调整。</span></div>';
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
     Vocabulary pieces shared by the daily roster and student detail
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
  /* ----------------------------------------------------------------------
     日常 · class roster first
     The page answers "how are all my students doing" before "how is one
     student doing": every row lines up one student's yesterday/today, streak,
     mastery, review backlog and error-prone words; a row opens that student.
     ---------------------------------------------------------------------- */
  var WEEK_CN = ['日', '一', '二', '三', '四', '五', '六'];
  function shiftDay(iso, n) { return RY.ymd(RY.addDays(RY.parseDate(iso), n)); }
  var YESTERDAY = shiftDay(TODAY, -1);
  var STATE_LABEL = { checkedIn: '已完成', missed: '未完成', pending: '今天还没完成', noPlan: '无安排', future: '' };

  function segBooks(plan) {
    return (plan && plan.segments || []).map(function (seg) {
      var b = bookById(seg.bookId) || { title: '词书', units: [] };
      var units = seg.unitIds && seg.unitIds.length ? seg.unitIds.map(function (u) { var x = b.units.find(function (y) { return y.id === u; }); return x ? x.title.split(' ').slice(0, 2).join(' ') : u; }) : [];
      return { book: b, label: b.title + ' · ' + (units.length ? units.join('、') : '整本书') };
    });
  }
  function planLine(plan) {
    if (!plan) return '还没有背单词设置';
    return '每日 ' + plan.dailyNewWords + ' 词 · ' + (plan.controller === 'Teacher' ? '教师安排' : '学生自定');
  }
  function scopeWords(segments) {
    return segments.reduce(function (n, seg) {
      var b = bookById(seg.bookId);
      if (!b) return n;
      return n + b.units.filter(function (u) { return !seg.unitIds.length || seg.unitIds.indexOf(u.id) >= 0; }).reduce(function (m, u) { return m + u.wordCount; }, 0);
    }, 0);
  }
  function names(list) {
    if (!list.length) return '';
    var n = list.map(function (s) { return s.name; });
    return n.length <= 3 ? n.join('、') : n.slice(0, 2).join('、') + ' 等 ' + n.length + ' 人';
  }

  /* ----- vocabulary check-ins ----- */
  function checkInState(id, iso) {
    var c = vocabFor(id).checkIns;
    if (iso > TODAY) return 'future';
    if (!c.from || iso < c.from) return 'noPlan';
    if (iso === TODAY) return c.todayDone ? 'checkedIn' : 'pending';
    return c.missed.indexOf(iso) >= 0 ? 'missed' : 'checkedIn';
  }
  function checkInSummary(id) {
    var c = vocabFor(id).checkIns;
    var out = { total: 0, streak: 0, missedRun: 0, elapsed: 0 };
    if (!c.from) return out;
    var day;
    for (day = TODAY; day >= c.from; day = shiftDay(day, -1)) if (checkInState(id, day) === 'checkedIn') out.total++;
    for (day = c.todayDone ? TODAY : YESTERDAY; day >= c.from && checkInState(id, day) === 'checkedIn'; day = shiftDay(day, -1)) out.streak++;
    for (day = YESTERDAY; day >= c.from && checkInState(id, day) === 'missed'; day = shiftDay(day, -1)) out.missedRun++;
    out.elapsed = RY.daysBetween(c.from, TODAY) + 1;
    return out;
  }
  function vocabFlags(s) {
    var v = vocabFor(s.id), sum = checkInSummary(s.id), flags = [];
    if (!v.plan) flags.push({ key: 'unset', label: '未设置', tone: 'quiet', weight: 2 });
    else if (sum.missedRun >= 3) flags.push({ key: 'missed', label: '已 ' + sum.missedRun + ' 天未完成', tone: 'bad', weight: 5 });
    else if (sum.missedRun >= 1) flags.push({ key: 'missed', label: '昨天未完成', tone: 'warn', weight: 3 });
    if (v.plan && v.overview.dueReviews >= v.plan.dailyNewWords * 3) flags.push({ key: 'backlog', label: '复习积压', tone: 'warn', weight: 2 });
    if (v.epTotal >= 6) flags.push({ key: 'ep', label: '易错词偏多', tone: 'quiet', weight: 1 });
    return flags;
  }

  /* ----- textbook listening ----- */
  function hashOf(text) { var h = 7; for (var i = 0; i < text.length; i++) h = (h * 31 + text.charCodeAt(i)) % 100003; return h; }
  function listenMinutes(id, iso) {
    var L = LISTEN[id];
    if (!L || iso < LISTEN_FROM || iso > TODAY) return null;
    var back = RY.daysBetween(iso, TODAY);
    if (back <= 6) return L.week[6 - back];
    if (L.lastDate && iso > L.lastDate) return 0;
    var h = hashOf(id + iso) % 100;
    if (h < 14) return 0;
    var m = Math.max(0, L.base + (h % 9) - 4);
    return m === 10 ? 11 : m;
  }
  function listenState(id, iso) {
    var m = listenMinutes(id, iso);
    if (iso > TODAY) return 'future';
    if (m == null) return 'noPlan';
    if (m > 10) return 'checkedIn';
    return iso === TODAY ? 'pending' : 'missed';
  }
  function listenSummary(id) {
    var out = { monthDays: 0, monthMinutes: 0, streak: 0, missedRun: 0, weekMinutes: 0 };
    var day;
    for (day = TODAY.slice(0, 8) + '01'; day <= TODAY; day = shiftDay(day, 1)) {
      var m = listenMinutes(id, day) || 0;
      out.monthMinutes += m;
      if (m > 10) out.monthDays++;
    }
    for (day = listenState(id, TODAY) === 'checkedIn' ? TODAY : YESTERDAY; day >= LISTEN_FROM && listenState(id, day) === 'checkedIn'; day = shiftDay(day, -1)) out.streak++;
    for (day = YESTERDAY; day >= LISTEN_FROM && listenState(id, day) === 'missed'; day = shiftDay(day, -1)) out.missedRun++;
    out.weekMinutes = LISTEN[id].week.reduce(function (a, b) { return a + b; }, 0);
    return out;
  }
  function listenFlags(s) {
    var sum = listenSummary(s.id), flags = [];
    if (!sum.weekMinutes) flags.push({ key: 'missed', label: '近 7 天没有听', tone: 'bad', weight: 5 });
    else if (sum.missedRun >= 3) flags.push({ key: 'missed', label: '已 ' + sum.missedRun + ' 天未达标', tone: 'bad', weight: 4 });
    else if (sum.missedRun >= 1) flags.push({ key: 'missed', label: '昨天未达标', tone: 'warn', weight: 3 });
    return flags;
  }
  function listenPasses(id, iso) {
    var m = listenMinutes(id, iso) || 0;
    if (!m) return [];
    var L = LISTEN[id];
    var parts = m > 16 ? [Math.ceil(m * 0.45), Math.floor(m * 0.35), m - Math.ceil(m * 0.45) - Math.floor(m * 0.35)] : m > 8 ? [Math.ceil(m / 2), Math.floor(m / 2)] : [m];
    var start = 19 * 60 + (hashOf(id + iso) % 50);
    return parts.map(function (p, i) {
      var t = start + parts.slice(0, i).reduce(function (a, b) { return a + b + 1; }, 0);
      return { time: String(Math.floor(t / 60)).padStart(2, '0') + ':' + String(t % 60).padStart(2, '0'), book: L.book, lesson: L.lesson, file: L.file, minutes: p };
    });
  }

  /* ----- 生词本 (synthetic): teacher may remove any item; pending items wait for Lexarbor review ----- */
  var NOTEBOOK = {
    'stu-zh': [
      { word: 'serendipity', pos: 'n.', meaning: '意外发现珍宝的运气', status: 'pending', by: 'teacher', learned: false },
      { word: 'curious', pos: 'adj.', meaning: '好奇的', status: 'ready', by: 'student', learned: true }
    ],
    'stu-cy': [{ word: 'library', pos: 'n.', meaning: '图书馆', status: 'ready', by: 'student', learned: false }]
  };
  function notebookOf(id) { return NOTEBOOK[id] || (NOTEBOOK[id] = []); }

  /* ----- roster model ----- */
  function rosterFlags(s) { return T.dailyModule === 'listen' ? listenFlags(s) : vocabFlags(s); }
  function rosterYesterday(s) { return T.dailyModule === 'listen' ? listenState(s.id, YESTERDAY) : checkInState(s.id, YESTERDAY); }
  function rosterToday(s) { return T.dailyModule === 'listen' ? listenState(s.id, TODAY) : checkInState(s.id, TODAY); }
  var FILTERS = {
    all: function () { return true; },
    attention: function (s) { return rosterFlags(s).some(function (f) { return f.weight >= 2; }); },
    missed: function (s) { return rosterYesterday(s) === 'missed'; },
    today: function (s) { return rosterToday(s) === 'pending'; },
    backlog: function (s) { return vocabFlags(s).some(function (f) { return f.key === 'backlog'; }); },
    unset: function (s) { return !vocabFor(s.id).plan; }
  };
  // Students needing attention first; the roster has no other order.
  function sortKey(s) { return -rosterFlags(s).reduce(function (n, f) { return n + f.weight; }, 0); }
  function rosterList() {
    var pass = FILTERS[T.dailyFilter] || FILTERS.all;
    return STUDENTS.filter(pass).sort(function (a, b) { return sortKey(a) - sortKey(b) || STUDENTS.indexOf(a) - STUDENTS.indexOf(b); });
  }

  /* ----- shared bits ----- */
  function flagPills(flags) {
    if (!flags.length) return '';
    return '<span class="rr-flags">' + flags.map(function (f) { return '<span class="rr-flag rr-flag--' + f.tone + '">' + esc(f.label) + '</span>'; }).join('') + '</span>';
  }
  function topFlags(flags) { return flags.slice().sort(function (a, b) { return b.weight - a.weight; }).slice(0, 2); }
  function weekdayOf(i) { return i === 0 ? '今' : WEEK_CN[RY.parseDate(shiftDay(TODAY, -i)).getDay()]; }
  function weekLabels() {
    var html = '';
    for (var i = 6; i >= 0; i--) html += '<span class="wk"><em>' + weekdayOf(i) + '</em></span>';
    return '<div class="wk-row wk-row--labels">' + html + '</div>';
  }
  function weekDots(id) {
    var html = '', aria = [];
    for (var i = 6; i >= 0; i--) {
      var iso = shiftDay(TODAY, -i), st = checkInState(id, iso);
      aria.push(RY.dateLabel(iso) + STATE_LABEL[st]);
      html += '<span class="wk"><i class="wk-dot s-' + st + '">' + (st === 'checkedIn' ? icon('check', 10) : '') + '</i><em>' + weekdayOf(i) + '</em></span>';
    }
    return '<div class="wk-row" role="img" aria-label="近 7 天：' + esc(aria.join('，')) + '">' + html + '</div>';
  }
  function weekBars(id) {
    var html = '', aria = [];
    for (var i = 6; i >= 0; i--) {
      var iso = shiftDay(TODAY, -i), m = listenMinutes(id, iso) || 0, st = listenState(id, iso);
      aria.push(RY.dateLabel(iso) + ' ' + m + ' 分钟');
      html += '<span class="wk"><span class="wb-track"><i class="s-' + (m > 10 ? 'checkedIn' : m > 0 ? 'short' : st) + '" style="height:' + Math.max(m ? 10 : 0, Math.min(100, Math.round(m / 30 * 100))) + '%"></i></span><em>' + weekdayOf(i) + '</em></span>';
    }
    return '<div class="wk-row wk-row--bars" role="img" aria-label="近 7 天每日有效时长：' + esc(aria.join('，')) + '"><span class="wb-line" aria-hidden="true"></span>' + html + '</div>';
  }
  function num(label, value, unit, tone) {
    return '<div class="rr-num' + (tone ? ' rr-num--' + tone : '') + '"><b>' + value + '<small>' + unit + '</small></b><span>' + label + '</span></div>';
  }
  function dayCell(label, state, value) {
    var tone = state === 'checkedIn' ? 'ok' : state === 'missed' ? 'bad' : 'muted';
    return '<div class="rr-num rr-num--' + tone + '"><b>' + value + '<small>分钟</small></b><span>' + label + '</span></div>';
  }

  /* ----- summary band ----- */
  function faces(list, stateFn, labels) {
    return '<div class="dz-faces">' + list.map(function (s) {
      var st = stateFn(s);
      return '<span class="dz-face s-' + st + '" title="' + esc(s.name + ' · ' + labels[st]) + '">' + avatar(s.name, { className: 'avatar--sm' }) +
        '<i aria-hidden="true">' + (st === 'checkedIn' ? icon('check', 9) : st === 'missed' ? icon('close', 9) : '') + '</i><em>' + esc(s.name.slice(-2)) + '</em></span>';
    }).join('') + '</div>';
  }
  function stat(o) {
    var inner = '<span class="dz-stat-label">' + o.label + '</span><span class="dz-stat-value"><b>' + o.value + '</b>' + (o.total != null ? '<i>/ ' + o.total + '</i>' : '') + '<small>' + o.unit + '</small></span><span class="dz-stat-sub">' + esc(o.sub) + '</span>';
    if (!o.filter) return '<div class="dz-stat dz-stat--static">' + inner + '</div>';
    var on = T.dailyFilter === o.filter;
    return '<button type="button" class="dz-stat' + (o.tone ? ' dz-stat--' + o.tone : '') + (on ? ' on' : '') + '" data-act="daily-filter" data-filter="' + (on ? 'all' : o.filter) + '" aria-pressed="' + on + '">' + inner + '</button>';
  }
  function trend(pool, stateFn, label) {
    var bars = '';
    for (var i = 6; i >= 0; i--) {
      var iso = shiftDay(TODAY, -i);
      var counted = pool.filter(function (s) { return stateFn(s, iso) !== 'noPlan'; });
      var done = counted.filter(function (s) { return stateFn(s, iso) === 'checkedIn'; }).length;
      bars += '<span class="dz-tb' + (i === 0 ? ' is-today' : '') + '" title="' + esc(RY.dateLabel(iso) + ' ' + done + ' / ' + counted.length + ' 人') + '"><b>' + done + '</b><span class="dz-tb-track"><i style="height:' + (counted.length ? Math.round(done / counted.length * 100) : 0) + '%"></i></span><em>' + weekdayOf(i) + '</em></span>';
    }
    return '<div class="dz-trend"><span class="dz-kicker">' + label + '</span><div class="dz-trend-bars">' + bars + '</div></div>';
  }
  function hero(o) {
    return '<section class="dz-hero" aria-label="' + esc(o.label) + '">' +
      '<div class="dz-hero-main"><div class="dz-hero-lead"><span class="dz-kicker">' + o.label + '</span>' +
        '<div class="dz-big' + (o.miss.length ? '' : ' dz-big--ok') + '"><b>' + o.value + '</b><i>/ ' + o.total + '</i><small>人</small></div>' +
        o.faces +
        '<p class="dz-hero-note">' + (o.miss.length
          ? '<b>' + esc(names(o.miss)) + '</b> ' + o.missText + ' <button type="button" class="text-link" data-act="daily-filter" data-filter="missed">只看' + (o.miss.length > 1 ? '他们' : 'TA') + '</button>'
          : o.allText) + '</p></div>' + o.trend + '</div>' +
      '<div class="dz-hero-stats">' + o.stats.map(stat).join('') + '</div></section>';
  }
  function vocabHero() {
    var active = STUDENTS.filter(function (s) { return vocabFor(s.id).plan; });
    var yState = function (s) { return checkInState(s.id, YESTERDAY); };
    var tPend = active.filter(function (s) { return checkInState(s.id, TODAY) === 'pending'; });
    var backlog = STUDENTS.filter(FILTERS.backlog), unset = STUDENTS.filter(FILTERS.unset);
    return hero({
      label: '昨天完成背单词', total: active.length,
      value: active.filter(function (s) { return yState(s) === 'checkedIn'; }).length,
      miss: active.filter(function (s) { return yState(s) === 'missed'; }),
      missText: '昨天没有完成', allText: '有安排的学生昨天全部完成。',
      faces: faces(active, yState, { checkedIn: '昨天已完成', missed: '昨天未完成', noPlan: '无安排', pending: '', future: '' }),
      trend: trend(active, function (s, iso) { return checkInState(s.id, iso); }, '近 7 天完成人数'),
      stats: [
        { filter: 'today', label: '今天已完成', value: active.length - tPend.length, total: active.length, unit: '人', sub: tPend.length ? tPend.length + ' 人还在进行' : '全部完成' },
        { filter: 'backlog', label: '复习积压', value: backlog.length, unit: '人', sub: backlog.length ? names(backlog) : '没有积压', tone: backlog.length ? 'warn' : '' },
        { filter: 'unset', label: '未设置', value: unset.length, unit: '人', sub: unset.length ? names(unset) : '都已设置', tone: unset.length ? 'quiet' : '' }
      ]
    });
  }
  function listenHero() {
    var yState = function (s) { return listenState(s.id, YESTERDAY); };
    var tDone = STUDENTS.filter(function (s) { return listenState(s.id, TODAY) === 'checkedIn'; });
    var idle = STUDENTS.filter(function (s) { return !listenSummary(s.id).weekMinutes; });
    var avg = Math.round(STUDENTS.reduce(function (n, s) { return n + listenSummary(s.id).weekMinutes; }, 0) / STUDENTS.length / 7);
    return hero({
      label: '昨天听课文达标', total: STUDENTS.length,
      value: STUDENTS.filter(function (s) { return yState(s) === 'checkedIn'; }).length,
      miss: STUDENTS.filter(function (s) { return yState(s) === 'missed'; }),
      missText: '昨天不足 10 分钟', allText: '全部学生昨天都听满了 10 分钟。',
      faces: faces(STUDENTS, yState, { checkedIn: '昨天达标', missed: '昨天未达标', noPlan: '未开始统计', pending: '', future: '' }),
      trend: trend(STUDENTS, function (s, iso) { return listenState(s.id, iso); }, '近 7 天达标人数'),
      stats: [
        { filter: 'today', label: '今天已达标', value: tDone.length, total: STUDENTS.length, unit: '人', sub: (STUDENTS.length - tDone.length) + ' 人未满 10 分钟' },
        { filter: 'attention', label: '近 7 天没听', value: idle.length, unit: '人', sub: idle.length ? names(idle) : '每个人都在听', tone: idle.length ? 'bad' : '' },
        { label: '人均每天', value: avg, unit: '分钟', sub: '近 7 天有效时长' }
      ]
    });
  }

  /* ----- vocabulary roster ----- */
  function vocabRow(s) {
    var v = vocabFor(s.id), sum = checkInSummary(s.id), flags = vocabFlags(s), plan = v.plan;
    var backlog = flags.some(function (f) { return f.key === 'backlog'; });
    var prog = !plan ? '<span class="rr-prog-none">—</span>'
      : !plan.segments.length ? '<span class="rr-prog-none">未设置词书</span>'
      : '<div class="rr-bar"><i data-meter="' + Math.min(100, Math.round(v.stats.learningProgress * 100)) + '"></i></div><span class="rr-prog-text">' + Math.round(v.stats.learningProgress * 100) + '%</span>';
    return '<article class="rr" data-act="daily-open" data-id="' + s.id + '" role="button" tabindex="0" aria-label="' + esc(s.name) + '，查看背单词">' +
      '<div class="rr-who">' + avatar(s.name) +
        '<div class="rr-name"><b>' + esc(s.name) + '</b><small>' + esc(planLine(plan)) + '</small></div></div>' +
      '<div class="rr-flagcol">' + (flags.length ? flagPills(topFlags(flags)) : '<span class="rr-ok">' + icon('check', 11) + '正常</span>') + '</div>' +
      '<div class="rr-week">' + weekDots(s.id) + '</div>' +
      '<div class="rr-nums">' +
        num('连续打卡', sum.streak, '天', sum.streak >= 7 ? 'ok' : '') +
        num('已掌握', v.overview.vocabularySize, '词') +
        num('待复习', v.overview.dueReviews, '个', backlog ? 'warn' : '') +
        num('易错词', v.epTotal, '个', v.epTotal >= 6 ? 'warn' : '') +
        '<div class="rr-prog"><span class="rr-prog-label">范围进度</span>' + prog + '</div>' +
      '</div>' +
      '<div class="rr-go"><button type="button" class="rr-edit" data-act="daily-adjust" data-id="' + s.id + '">' + (plan ? '调整' : '开启') + '</button>' + icon('chevronRight', 15) + '</div>' +
    '</article>';
  }
  function vocabHead(n) {
    return '<div class="rr rr--head" aria-hidden="true"><div class="rr-who">学生 · ' + n + '</div><div class="rr-flagcol">提醒</div><div class="rr-week">' + weekLabels() + '</div>' +
      '<div class="rr-nums"><div class="rr-num">连续</div><div class="rr-num">已掌握</div><div class="rr-num">待复习</div><div class="rr-num">易错词</div><div class="rr-prog">范围进度</div></div><div class="rr-go"></div></div>';
  }
  function commonErrorWords() {
    var map = {}, list = [];
    STUDENTS.forEach(function (s) {
      vocabFor(s.id).ep.forEach(function (item) {
        var key = item.wordKey + '|' + item.meaningKey;
        if (!map[key]) { map[key] = { item: item, students: [] }; list.push(map[key]); }
        map[key].students.push(s);
      });
    });
    return list.filter(function (x) { return x.students.length >= 2; }).sort(function (a, b) { return b.students.length - a.students.length; });
  }
  function commonErrorSection() {
    var list = commonErrorWords();
    if (!list.length) return '';
    return '<section class="dz-common"><div class="dz-sec-head"><h3>班级共性易错词</h3><span>2 名及以上学生同时易错，适合课上集中讲</span></div>' +
      '<div class="dz-common-grid">' + list.slice(0, 6).map(function (x) {
        return '<div class="dz-word"><div class="dz-word-top"><b lang="en">' + esc(x.item.word) + '</b><span class="dz-word-n">' + x.students.length + '<small> 人</small></span></div>' +
          '<p>' + esc(x.item.meaning) + '</p>' +
          '<div class="dz-word-meter" aria-hidden="true">' + STUDENTS.map(function (s) { return '<i class="' + (x.students.indexOf(s) >= 0 ? 'on' : '') + '"></i>'; }).join('') + '</div>' +
          '<small>' + esc(x.students.map(function (s) { return s.name; }).join('、')) + '</small></div>';
      }).join('') + '</div></section>';
  }

  /* ----- listening roster ----- */
  function listenRow(s) {
    var sum = listenSummary(s.id), flags = listenFlags(s), L = LISTEN[s.id];
    var sub = sum.weekMinutes ? L.lesson : '最近一次 ' + RY.dateLabel(L.lastDate || LISTEN_FROM);
    return '<article class="rr rr--listen" data-act="daily-open" data-id="' + s.id + '" role="button" tabindex="0" aria-label="' + esc(s.name) + '，查看听课文详情">' +
      '<div class="rr-who">' + avatar(s.name) + '<div class="rr-name"><b>' + esc(s.name) + '</b><small>' + esc(sub) + '</small></div></div>' +
      '<div class="rr-flagcol">' + (flags.length ? flagPills(topFlags(flags)) : '<span class="rr-ok">' + icon('check', 11) + '正常</span>') + '</div>' +
      '<div class="rr-week">' + weekBars(s.id) + '</div>' +
      '<div class="rr-nums">' +
        dayCell('昨天', listenState(s.id, YESTERDAY), listenMinutes(s.id, YESTERDAY) || 0) +
        dayCell('今天', listenState(s.id, TODAY), listenMinutes(s.id, TODAY) || 0) +
        num('连续达标', sum.streak, '天', sum.streak >= 7 ? 'ok' : '') +
        num('本月达标', sum.monthDays, '天') +
      '</div>' +
      '<div class="rr-go">' + icon('chevronRight', 15) + '</div>' +
    '</article>';
  }
  function listenHead(n) {
    return '<div class="rr rr--listen rr--head" aria-hidden="true"><div class="rr-who">学生 · ' + n + '</div><div class="rr-flagcol">提醒</div><div class="rr-week">' + weekLabels() + '</div>' +
      '<div class="rr-nums"><div class="rr-num">昨天</div><div class="rr-num">今天</div><div class="rr-num">连续达标</div><div class="rr-num">本月达标</div></div><div class="rr-go"></div></div>';
  }

  /* ----- page ----- */
  function dailyTabs() {
    var vocabActive = STUDENTS.filter(function (s) { return vocabFor(s.id).plan; });
    var vDone = vocabActive.filter(function (s) { return checkInState(s.id, YESTERDAY) === 'checkedIn'; }).length;
    var lDone = STUDENTS.filter(function (s) { return listenState(s.id, YESTERDAY) === 'checkedIn'; }).length;
    var mods = [
      { id: 'vocab', name: '背单词', icon: 'vocab', sub: '昨天 ' + vDone + '/' + vocabActive.length },
      { id: 'listen', name: '听课文', icon: 'headphones', sub: '昨天 ' + lDone + '/' + STUDENTS.length }
    ];
    return '<div class="dz-tabs" role="tablist" aria-label="日常学习模块">' + mods.map(function (m) {
      var on = T.dailyModule === m.id;
      return '<button type="button" role="tab" aria-selected="' + on + '" class="dz-tab' + (on ? ' on' : '') + '" data-act="daily-module" data-module="' + m.id + '">' + icon(m.icon, 17) + '<b>' + m.name + '</b><small>' + esc(m.sub) + '</small></button>';
    }).join('') + '<span class="dz-asof">' + esc(RY.dateLabel(TODAY, { relative: false }) + ' · 周' + RY.WEEKDAYS[RY.parseDate(TODAY).getDay()]) + '</span></div>';
  }
  function rosterToolbar() {
    var listen = T.dailyModule === 'listen';
    var chips = listen
      ? [['all', '全部'], ['attention', '需关注'], ['missed', '昨天未达标'], ['today', '今天未满 10 分钟']]
      : [['all', '全部'], ['attention', '需关注'], ['missed', '昨天未完成'], ['today', '今天未完成'], ['backlog', '复习积压'], ['unset', '未设置']];
    return '<div class="dz-toolbar"><div class="chip-scroll"><div class="dz-filters">' + chips.map(function (c) {
        return '<button type="button" class="dz-filter' + (T.dailyFilter === c[0] ? ' on' : '') + '" data-act="daily-filter" data-filter="' + c[0] + '">' + c[1] + '<span>' + STUDENTS.filter(FILTERS[c[0]]).length + '</span></button>';
      }).join('') + '</div></div></div>';
  }
  function renderDaily() {
    var listen = T.dailyModule === 'listen';
    var list = rosterList();
    var rows = list.length ? (listen ? listenHead(list.length) + list.map(listenRow).join('') : vocabHead(list.length) + list.map(vocabRow).join(''))
      : '<div class="dz-empty"><h3>没有符合条件的学生</h3><p>换一个筛选看看。</p><button type="button" class="text-link" data-act="daily-filter" data-filter="all">查看全部</button></div>';
    return '<div class="page page--wide page--daily">' +
      pageOverline('每日学习', 'DAILY') +
      dailyTabs() +
      (listen ? listenHero() : vocabHero()) +
      rosterToolbar() +
      '<div class="roster' + (listen ? ' roster--listen' : '') + '">' + rows + '</div>' +
      (listen ? '<p class="dz-foot">单日有效时长严格超过 10 分钟记为达标。听什么由学生在学生端选择，这里只看不改。</p>'
        : commonErrorSection() + '<p class="dz-foot">完成 = 当天两组任务做完并打卡；连续打卡跳过无安排的日子；复习积压 = 到期复习 ≥ 3 天的量；已掌握是系统内最高阶段为掌握的词数，不是真实词汇量估算。</p>') +
    '</div>';
  }

  /* ----- student detail ----- */
  function monthGrid(ym, cellFn) {
    var y = ym[0], m = ym[1], off = (new Date(y, m, 1).getDay() + 6) % 7, days = new Date(y, m + 1, 0).getDate(), html = '';
    for (var i = 0; i < off; i++) html += '<span class="mc mc--blank"></span>';
    for (var d = 1; d <= days; d++) html += cellFn(RY.ymd(new Date(y, m, d)), d);
    return '<div class="calendar-weekdays">' + ['一', '二', '三', '四', '五', '六', '日'].map(function (w) { return '<span>' + w + '</span>'; }).join('') + '</div><div class="mc-grid">' + html + '</div>';
  }
  function monthNav() {
    var ym = T.dailyMonth, cur = TODAY.slice(0, 7), here = ym[0] + '-' + String(ym[1] + 1).padStart(2, '0');
    return '<div class="mc-nav"><button type="button" class="icon-btn" data-act="daily-month" data-delta="-1" aria-label="上个月">' + icon('chevronLeft', 15) + '</button><b>' + RY.monthLabel(ym[0], ym[1]) + '</b><button type="button" class="icon-btn" data-act="daily-month" data-delta="1" aria-label="下个月" ' + (here >= cur ? 'disabled' : '') + '>' + icon('chevronRight', 15) + '</button></div>';
  }
  function vocabDetail(s) {
    var v = vocabFor(s.id), sum = checkInSummary(s.id), plan = v.plan, flags = vocabFlags(s);
    var cal = monthGrid(T.dailyMonth, function (iso, d) {
      var st = checkInState(s.id, iso);
      return '<span class="mc s-' + st + (iso === TODAY ? ' today' : '') + '" title="' + esc(RY.dateLabel(iso) + ' ' + STATE_LABEL[st]) + '"><b>' + d + '</b></span>';
    });
    var books = segBooks(plan);
    var settings = plan
      ? '<div class="card sd-plan"><div class="sd-plan-head"><div class="sd-covers">' + (books.length ? books.slice(0, 2).map(function (b, i) { return bookCover(b.book.title, i); }).join('') : '<span class="book-cover book-cover--3"><small>RUOYU · VOCAB</small><span>只<br>复习</span></span>') + '</div>' +
          '<div style="min-width:0;flex:1"><div class="plan-status"><span class="pill pill--accent">' + (plan.controller === 'Teacher' ? '教师安排' : '学生自定') + '</span>' + (plan.segments.length && v.stats.learningProgress >= 1 ? '<span class="pill">新词已学完 · 复习中</span>' : '') + '</div>' +
          (books.length ? books.map(function (b) { return '<p class="sd-scope">' + esc(b.label) + '</p>'; }).join('') : '<p class="sd-scope">未设置词书</p>') + '</div></div>' +
        (plan.segments.length ? '<div class="meter" style="margin-top:14px"><div class="meter-head"><span>范围进度</span><b>' + v.stats.learnedWords + ' / ' + plan.totalWords + ' 词 · ' + RY.fmtPercent(v.stats.learningProgress, 0) + '</b></div><div class="meter-track"><i data-meter="' + Math.min(100, Math.round(v.stats.learningProgress * 100)) + '"></i></div></div>' : '') +
        '<dl class="plan-facts"><div class="fact"><dt>每日词数</dt><dd>' + plan.dailyNewWords + ' 词</dd></div><div class="fact"><dt>打卡率</dt><dd>' + RY.fmtPercent(sum.elapsed ? sum.total / sum.elapsed : 0, 0) + '</dd></div><div class="fact"><dt>开始</dt><dd>' + esc(RY.dateLabel(plan.startDate)) + '</dd></div><div class="fact"><dt>此前已学</dt><dd>' + v.stats.previouslyLearnedWords + ' 词</dd></div></dl>' +
        '<div class="sd-plan-actions"><button type="button" class="btn btn--primary btn--sm" data-act="daily-view" data-view="settings">' + icon('sliders', 14) + '查看 / 调整计划</button>' +
          (plan.controller === 'Teacher' ? '' : '<span class="hint">学生自定的设置，调整后转为由你安排</span>') + '</div></div>'
      : '<div class="card card--quiet sd-plan"><p class="hint" style="margin:0 0 12px">还没有背单词设置。以往的掌握与易错记录保留，可直接开启。</p><button type="button" class="btn btn--primary btn--sm" data-act="daily-view" data-view="settings">' + icon('plus', 14) + '开启背单词</button></div>';
    var per = 3, pages = Math.max(1, Math.ceil(v.ep.length / per));
    if (T.dailyEpPage >= pages) T.dailyEpPage = 0;
    var epItems = v.ep.slice(T.dailyEpPage * per, T.dailyEpPage * per + per);
    return '<div class="sd-hero">' + avatar(s.name, { className: 'avatar--lg' }) + '<div><small>' + esc(s.gradeFull) + ' · ' + esc(planLine(plan)) + '</small>' + flagPills(flags) + '</div></div>' +
      '<div class="sd-metrics">' + num('连续打卡', sum.streak, '天', sum.streak >= 7 ? 'ok' : '') + num('累计打卡', sum.total, '天') + num('已掌握', v.overview.vocabularySize, '词') + num('待复习', v.overview.dueReviews, '个', vocabFlags(s).some(function (f) { return f.key === 'backlog'; }) ? 'warn' : '') + '</div>' +
      '<section class="sd-sec"><div class="sd-sec-head"><h3>打卡日历</h3>' + monthNav() + '</div>' + cal +
        '<div class="mc-legend"><span><i class="s-checkedIn"></i>已完成</span><span><i class="s-missed"></i>未完成</span><span><i class="s-noPlan"></i>无安排</span><span><i class="s-pending"></i>今天</span></div></section>' +
      '<section class="sd-sec"><div class="sd-sec-head"><h3>当前计划</h3></div>' + settings + '</section>' +
      '<section class="sd-sec"><div class="sd-sec-head"><h3>记忆阶段</h3><span class="section-count">全部学习历史</span></div>' + stageBlock(v.overview) + '</section>' +
      '<section class="sd-sec"><div class="sd-sec-head"><h3>易错词</h3><span class="section-count">共 ' + v.epTotal + ' 个</span></div>' +
        (epItems.length ? '<div class="list-stack">' + epItems.map(epCard).join('') + '</div>' : '<p class="hint">暂无易错词。继续学习积累作答后会自动出现。</p>') +
        (v.ep.length > per ? '<div class="pagination"><span>第 ' + (T.dailyEpPage + 1) + ' / ' + pages + ' 页</span><div class="page-ctrl"><button type="button" data-act="daily-ep-page" data-page="' + (T.dailyEpPage - 1) + '" ' + (T.dailyEpPage === 0 ? 'disabled' : '') + '>上一页</button><button type="button" data-act="daily-ep-page" data-page="' + (T.dailyEpPage + 1) + '" ' + (T.dailyEpPage >= pages - 1 ? 'disabled' : '') + '>下一页</button></div></div>' : '') +
      '</section>';
  }
  function listenDetail(s) {
    var sum = listenSummary(s.id);
    var cal = monthGrid(T.dailyMonth, function (iso, d) {
      var st = listenState(s.id, iso), m = listenMinutes(s.id, iso);
      var cls = 'mc mc--listen s-' + (st === 'missed' && m ? 'short' : st) + (iso === TODAY ? ' today' : '') + (iso === T.dailyDay ? ' on' : '');
      if (m == null) return '<span class="' + cls + '"><b>' + d + '</b></span>';
      return '<button type="button" class="' + cls + '" data-act="daily-day" data-date="' + iso + '" aria-label="' + esc(RY.dateLabel(iso)) + ' ' + m + ' 分钟"><b>' + d + '</b><small>' + m + '′</small></button>';
    });
    var passes = listenPasses(s.id, T.dailyDay), total = listenMinutes(s.id, T.dailyDay) || 0;
    return '<div class="sd-hero">' + avatar(s.name, { className: 'avatar--lg' }) + '<div><small>' + esc(s.gradeFull) + ' · 最近：' + esc(LISTEN[s.id].lesson) + '</small>' + flagPills(listenFlags(s)) + '</div></div>' +
      '<div class="sd-metrics">' + num('连续达标', sum.streak, '天', sum.streak >= 7 ? 'ok' : '') + num('本月达标', sum.monthDays, '天') + num('本月累计', sum.monthMinutes, '分钟') + num('近 7 天', sum.weekMinutes, '分钟') + '</div>' +
      '<section class="sd-sec"><div class="sd-sec-head"><h3>听课日历</h3>' + monthNav() + '</div>' + cal +
        '<div class="mc-legend"><span><i class="s-checkedIn"></i>超过 10 分钟</span><span><i class="s-short"></i>不足 10 分钟</span><span><i class="s-missed"></i>没有听</span><span><i class="s-noPlan"></i>开始统计前</span></div></section>' +
      '<section class="sd-sec"><div class="sd-sec-head"><h3>' + esc(RY.dateWithWeek(T.dailyDay)) + '</h3><span class="section-count">有效 ' + total + ' 分钟 · ' + (total > 10 ? '达标' : '未达标') + '</span></div>' +
        (passes.length ? '<div class="pass-list">' + passes.map(function (p) {
          return '<div class="pass"><span class="pass-time">' + p.time + '</span><div class="pass-main"><b>' + esc(p.lesson) + '</b><small>' + esc(p.book) + ' · ' + esc(p.file) + '</small></div><span class="pass-min">' + p.minutes + ' 分钟</span></div>';
        }).join('') + '</div>' : '<p class="hint">这一天没有有效的听课记录。</p>') +
        '<p class="hint" style="margin-top:10px">每一遍单独列出，同一段录音听多遍也分别计时。</p></section>';
  }
  function drawerStudent() { return STUDENTS.find(function (s) { return s.id === T.dailyDrawerId; }); }
  function drawerNav() {
    var list = rosterList(), i = list.findIndex(function (s) { return s.id === T.dailyDrawerId; });
    return '<div class="sd-nav"><button type="button" class="icon-btn" data-act="daily-step" data-delta="-1" aria-label="上一位学生" ' + (i <= 0 ? 'disabled' : '') + '>' + icon('chevronLeft', 15) + '</button><span>' + (i + 1) + ' / ' + list.length + '</span><button type="button" class="icon-btn" data-act="daily-step" data-delta="1" aria-label="下一位学生" ' + (i < 0 || i >= list.length - 1 ? 'disabled' : '') + '>' + icon('chevronRight', 15) + '</button></div>';
  }
  function drawerBody() {
    var s = drawerStudent();
    return s ? (T.dailyModule === 'listen' ? listenDetail(s) : vocabDetail(s)) : '';
  }
  function openDailyStudent(id) {
    if (T.dailyModule !== 'listen') { openVocabStudent(id, 'overview'); return; }
    T.dailyDrawerId = id; T.dailyEpPage = 0;
    T.dailyMonth = [RY.parseDate(TODAY).getFullYear(), RY.parseDate(TODAY).getMonth()];
    T.dailyDay = listenMinutes(id, TODAY) ? TODAY : YESTERDAY;
    var s = drawerStudent();
    RY.openDrawer({
      overline: '听课文 · 学生详情',
      title: s.name,
      headActions: '<span data-sd-nav>' + drawerNav() + '</span>',
      body: drawerBody(),
      footer: '',
      onClose: function () { T.dailyDrawerId = null; }
    });
  }
  var redrawVocabStudent = null;
  function redrawDrawer() {
    if (redrawVocabStudent) { redrawVocabStudent(); return; }
    var layer = document.querySelector('.drawer-layer');
    if (!layer || !T.dailyDrawerId) return;
    RY.updateDrawer(drawerBody());
    var h = layer.querySelector('.drawer-title h2'); if (h) h.textContent = drawerStudent().name;
    var nav = layer.querySelector('[data-sd-nav]'); if (nav) nav.innerHTML = drawerNav();
    RY.activateMeters(layer);
  }

  function notebookPanel(id) {
    var items = notebookOf(id);
    return '<div class="nb-head"><div><h3>生词本<small> · ' + items.length + ' 个</small></h3><p class="hint">为学生加入的词会优先作为每天的新词，学生不能移除老师加入的词。</p></div></div>' +
      '<form class="nb-search" data-nb-search><input class="input" maxlength="100" placeholder="输入英文单词或短语" aria-label="搜索单词"><button type="submit" class="btn btn--primary">搜索</button></form>' +
      '<p class="hint">先在词库里搜索；词库里没有的词，可以自己填写释义提交审核。</p>' +
      (items.length ? '<ul class="nb-items">' + items.map(function (it, i) {
        return '<li><span class="nb-text"><b>' + esc(it.word) + '</b> <i>' + esc(it.pos) + '</i> ' + esc(it.meaning) + '</span><span class="nb-badges">' +
          (it.status === 'pending' ? '<span class="pill pill--warn">审核中</span>' : '') + (it.learned ? '<span class="pill pill--ok">已学</span>' : '') + (it.by === 'teacher' ? '<span class="pill pill--accent">老师加入</span>' : '') +
          '</span><button type="button" class="text-link text-link--muted" data-nb-remove="' + i + '">移除</button></li>';
      }).join('') + '</ul>' : '<p class="hint">生词本还是空的，搜索单词加入吧。</p>');
  }

  /* ----- one vocabulary dialog per student: 学习概览 / 生词本 / 学习设置 (the settings form, laid out like the student settings page) ----- */
  var STUDENT_VIEWS = [['overview', '学习概览'], ['notebook', '生词本'], ['settings', '学习设置']];
  function openVocabStudent(id, view) {
    T.dailyDrawerId = id; T.dailyView = view; T.dailyEpPage = 0;
    T.dailyMonth = [RY.parseDate(TODAY).getFullYear(), RY.parseDate(TODAY).getMonth()];
    openDailySettings([id]);
  }
  function openDailySettings(ids) {
    var id = ids[0], s = STUDENTS.find(function (x) { return x.id === id; });
    var first = vocabFor(id).plan;
    var state = {
      // Ordered books; idx is the book whose units are being edited. A new form starts with one empty book.
      rows: first && first.segments.length ? first.segments.map(function (x) { return { bookId: x.bookId, unitIds: x.unitIds.slice() }; }) : [{ bookId: '', unitIds: [] }],
      idx: 0,
      daily: first ? first.dailyNewWords : 20,
      category: '全部',
      grade: '全部'
    };
    var studentOwned = first && first.controller === 'Student';
    var dialog = RY.openDialog({ title: s.name, subtitle: '背单词 · ' + s.gradeFull + ' · ' + planLine(first), tall: true, body: '', footer: '', onClose: function () { T.dailyDrawerId = null; redrawVocabStudent = null; } });
    var bodyEl = dialog.querySelector('.dialog-body');
    var footEl = dialog.querySelector('.dialog-foot');
    function row() { return state.rows[state.idx]; }
    function usedElsewhere(bookId) { return state.rows.some(function (r, i) { return i !== state.idx && r.bookId === bookId; }); }
    function rowWords(r) { return r.bookId ? scopeWords([r]) : 0; }
    function ready() { return state.rows.every(function (r) { return r.bookId; }) && state.daily >= 1 && state.daily <= 200; }
    function draw() {
      var cur = row(), book = bookById(cur.bookId);
      var categories = ['全部'].concat(Array.from(new Set(BOOKS.map(function (x) { return x.category; }))));
      var grades = ['全部'].concat(Array.from(new Set(BOOKS.map(function (x) { return x.grade; }))));
      var shown = BOOKS.filter(function (bk) {
        return bk.id === cur.bookId || ((state.category === '全部' || bk.category === state.category) && (state.grade === '全部' || bk.grade === state.grade));
      });
      var words = rowWords(cur);
      var students = studentOwned ? '<div class="note note--warn" style="margin-bottom:14px">' + icon('info', 14) + '<span>' + esc(s.name) + ' 的设置原本由学生自己管理，保存后转为由你管理；学习和打卡记录保留。</span></div>' : '';
      var order = '<div class="form-section"><div class="form-section-head"><b>学习顺序</b><small>学完一本再学下一本</small></div><div class="ds-order">' +
        state.rows.map(function (r, i) {
          var b = bookById(r.bookId);
          return '<div class="ds-row"><button type="button" class="unit-option' + (i === state.idx ? ' on' : '') + '" data-ds-row="' + i + '"><span class="order">' + (i + 1) + '</span><span class="ds-row-name">' + (b ? esc(b.title) : '请选择词书') + '<small>' + (r.unitIds.length ? r.unitIds.length + ' 个单元' : '整书') + '</small></span></button>' +
            (state.rows.length > 1 ? '<button type="button" class="text-link" data-ds-remove="' + i + '" aria-label="移除第 ' + (i + 1) + ' 本书">移除</button>' : '') + '</div>';
        }).join('') + '</div>' +
        '<button type="button" class="text-link" style="margin-top:8px" data-ds-add' + (state.rows.some(function (r) { return !r.bookId; }) || state.rows.length >= BOOKS.length ? ' disabled' : '') + '>＋ 追加词书</button></div>';
      var bookStep = '<div class="form-section"><div class="form-section-head"><b><span class="ds-step">1</span>选择词书</b><small>词库目录</small></div>' +
        '<div class="chips" style="margin-bottom:8px">' + categories.map(function (c) { return '<button type="button" class="chip' + (state.category === c ? ' on' : '') + '" data-ds-cat="' + esc(c) + '">' + esc(c) + '</button>'; }).join('') + '</div>' +
        '<div class="chips" style="margin-bottom:10px">' + grades.map(function (g) { return '<button type="button" class="chip' + (state.grade === g ? ' on' : '') + '" data-ds-grade="' + esc(g) + '">' + esc(g) + '</button>'; }).join('') + '</div>' +
        '<div class="book-list ds-books">' + shown.map(function (bk) {
          var i = BOOKS.indexOf(bk), on = bk.id === cur.bookId, taken = usedElsewhere(bk.id);
          return '<button type="button" class="book-option' + (on ? ' on' : '') + '" data-ds-book="' + bk.id + '"' + (taken ? ' disabled' : '') + '>' + bookCover(bk.title, i) +
            '<span class="book-meta"><b>' + esc(bk.title) + '</b><small>' + esc(bk.publisher) + ' · ' + esc(bk.grade) + ' · ' + bk.units.reduce(function (n, u) { return n + u.wordCount; }, 0) + ' 词' + (taken ? ' · 已在计划中' : '') + '</small></span><span class="check">' + icon('check', 11) + '</span></button>';
        }).join('') + '</div></div>';
      var unitStep = book ? '<div class="form-section"><div class="form-section-head"><b><span class="ds-step">2</span>选择单元</b><small>不选即整本书；按点选顺序学习</small></div>' +
        '<div class="unit-list ds-units">' + book.units.map(function (u) {
          var at = cur.unitIds.indexOf(u.id);
          return '<button type="button" class="unit-option' + (at >= 0 ? ' on' : '') + '" data-ds-unit="' + u.id + '"><span class="order">' + (at >= 0 ? at + 1 : '') + '</span><span>' + esc(u.title) + '</span><span class="words">' + u.wordCount + ' 词</span></button>';
        }).join('') + '</div>' +
        '<div class="row" style="margin-top:8px"><span class="hint">' + (cur.unitIds.length ? '已选 ' + cur.unitIds.length + ' 个单元' : '整书') + ' · 约 ' + words + ' 词</span><button type="button" class="text-link" style="margin-left:auto" data-ds-whole' + (cur.unitIds.length ? '' : ' disabled') + '>清空，学整书</button></div></div>' : '';
      var dailyStep = '<div class="form-section"><div class="form-section-head"><b><span class="ds-step">' + (book ? 3 : 2) + '</span>每组词数</b><small>1–200 个</small></div>' +
        '<div class="row"><div class="stepper"><button type="button" data-ds-step="-1" aria-label="减少每组词数">−</button><input type="number" data-ds-daily min="1" max="200" value="' + state.daily + '" aria-label="每组词数"><button type="button" data-ds-step="1" aria-label="增加每组词数">+</button></div>' +
        '<div class="presets">' + [10, 20, 30, 50].map(function (n) { return '<button type="button" class="preset' + (state.daily === n ? ' on' : '') + '" data-ds-preset="' + n + '">' + n + '</button>'; }).join('') + '</div></div>' +
        (words ? '<p class="f-hint">按每组 ' + state.daily + ' 个，约 ' + Math.ceil(words / state.daily) + ' 天学完' + (state.rows.length > 1 ? '这本书' : '所选范围') + '的新词，之后继续复习。</p>' : '') + '</div>';
      var tabs = '<div class="segmented ds-tabs" role="tablist" aria-label="学生背单词">' + STUDENT_VIEWS.map(function (v) {
        return '<button type="button" role="tab" aria-selected="' + (T.dailyView === v[0]) + '"' + (T.dailyView === v[0] ? ' class="on"' : '') + ' data-act="daily-view" data-view="' + v[0] + '">' + v[1] + '</button>';
      }).join('') + '</div>';
      if (T.dailyView !== 'settings') {
        bodyEl.innerHTML = tabs + (T.dailyView === 'overview' ? vocabDetail(s) : notebookPanel(id));
        footEl.innerHTML = '';
        footEl.style.display = 'none';
        RY.activateMeters(dialog);
        var search = bodyEl.querySelector('[data-nb-search]');
        if (search) search.addEventListener('submit', function (e) { e.preventDefault(); RY.toast('演示：在 Lexarbor 全库搜索；搜不到时展开“填写新释义”', 'info'); });
        bodyEl.querySelectorAll('[data-nb-remove]').forEach(function (b) { b.addEventListener('click', function () { notebookOf(id).splice(+b.dataset.nbRemove, 1); draw(); }); });
        return;
      }
      footEl.style.display = '';
      var handBack = first && first.controller === 'Teacher' ? '<p class="ds-hand-back">由你管理的设置可以交还学生自己管理，学习和打卡记录保留。<button type="button" class="text-link text-link--danger" data-act="daily-release" data-id="' + id + '">撤销指派</button></p>' : '';
      bodyEl.innerHTML = tabs + students + order + bookStep + unitStep + dailyStep + handBack;
      footEl.innerHTML = '<button type="button" class="btn btn--secondary" data-ds-cancel>取消</button><button type="button" class="btn btn--primary" data-ds-save' + (ready() ? '' : ' disabled') + '>' + ('保存设置') + '</button>';
      bodyEl.querySelectorAll('[data-ds-row]').forEach(function (b) { b.addEventListener('click', function () { state.idx = +b.dataset.dsRow; draw(); }); });
      bodyEl.querySelectorAll('[data-ds-remove]').forEach(function (b) {
        b.addEventListener('click', function () {
          var i = +b.dataset.dsRemove;
          state.rows.splice(i, 1);
          state.idx = Math.min(i < state.idx ? state.idx - 1 : state.idx, state.rows.length - 1);
          draw();
        });
      });
      var add = bodyEl.querySelector('[data-ds-add]');
      add.addEventListener('click', function () { state.rows.push({ bookId: '', unitIds: [] }); state.idx = state.rows.length - 1; draw(); });
      bodyEl.querySelectorAll('[data-ds-cat]').forEach(function (b) { b.addEventListener('click', function () { state.category = b.dataset.dsCat; draw(); }); });
      bodyEl.querySelectorAll('[data-ds-grade]').forEach(function (b) { b.addEventListener('click', function () { state.grade = b.dataset.dsGrade; draw(); }); });
      bodyEl.querySelectorAll('[data-ds-book]').forEach(function (b) {
        b.addEventListener('click', function () {
          if (row().bookId !== b.dataset.dsBook) { row().bookId = b.dataset.dsBook; row().unitIds = []; }
          draw();
        });
      });
      bodyEl.querySelectorAll('[data-ds-unit]').forEach(function (b) {
        b.addEventListener('click', function () {
          var list = row().unitIds, i = list.indexOf(b.dataset.dsUnit);
          if (i >= 0) list.splice(i, 1); else list.push(b.dataset.dsUnit);
          draw();
        });
      });
      var whole = bodyEl.querySelector('[data-ds-whole]');
      if (whole) whole.addEventListener('click', function () { row().unitIds = []; draw(); });
      bodyEl.querySelectorAll('[data-ds-step]').forEach(function (b) { b.addEventListener('click', function () { state.daily = Math.max(1, Math.min(200, state.daily + +b.dataset.dsStep)); draw(); }); });
      bodyEl.querySelectorAll('[data-ds-preset]').forEach(function (b) { b.addEventListener('click', function () { state.daily = +b.dataset.dsPreset; draw(); }); });
      var input = bodyEl.querySelector('[data-ds-daily]');
      input.addEventListener('change', function () { state.daily = Math.max(1, Math.min(200, Math.round(+input.value) || 20)); draw(); });
      footEl.querySelector('[data-ds-cancel]').addEventListener('click', function () { RY.closeDialog(); });
      footEl.querySelector('[data-ds-save]').addEventListener('click', save);
    }
    function save() {
      if (!ready()) { RY.toast('请为每一本选择词书', 'bad'); return; }
      var segments = state.rows;
      var total = scopeWords(segments);
      ids.forEach(function (id) {
        var v = vocabFor(id);
        var copy = segments.map(function (x) { return { bookId: x.bookId, unitIds: x.unitIds.slice() }; });
        if (v.plan) {
          v.plan.segments = copy; v.plan.dailyNewWords = state.daily; v.plan.controller = 'Teacher'; v.plan.totalWords = total; v.plan.version++;
          v.stats.learnedWords = Math.min(v.stats.learnedWords, total); v.stats.totalWords = total; v.stats.learningProgress = total ? v.stats.learnedWords / total : 0;
        } else {
          v.plan = { id: 'plan-new-' + id, segments: copy, dailyNewWords: state.daily, controller: 'Teacher', status: 'Active', startDate: TODAY, totalWords: total, version: 1 };
          v.stats = { learnedWords: 0, totalWords: total, learningProgress: 0, previouslyLearnedWords: 0 };
          v.checkIns = { from: TODAY, missed: [], todayDone: false };
        }
      });
      RY.closeDialog();
      RY.refresh();
      RY.toast('已保存 ' + stuName(id) + ' 的设置', 'ok');
    }
    // Redraws the open dialog; a tab switch also returns to its top.
    redrawVocabStudent = function (toTop) { draw(); if (toTop) bodyEl.scrollTop = 0; };
    draw();
  }
  function releaseToStudent(id) {
    RY.confirmDialog({
      title: '撤销指派', message: '将学习设置的控制权交还学生，学习和打卡记录保留。是否继续？', confirmText: '撤销指派',
      onConfirm: function () {
        vocabFor(id).plan.controller = 'Student';
        // Like a save, handing back closes the student's dialog.
        RY.closeDialog(); RY.refresh();
        RY.toast('已撤销指派，' + stuName(id) + ' 的学习设置交还学生管理', 'ok');
      }
    });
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
      pageOverline('教师账号', 'ACCOUNT') +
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
        '<a class="proto-link" href="parent.html">学生</a>' +
        '<a class="proto-link" href="assistant.html">助教</a>' +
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
    'open-hw': function (el) { openHomeworkDetail(el.dataset.id); },
    'open-progress': function (el) { openPeriodicProgress(el.dataset.id); },
    'daily-module': function (el) { T.dailyModule = el.dataset.module; T.dailyFilter = 'all'; RY.go('vocab', T.dailyModule === 'listen' ? 'listening' : ''); },
    'daily-filter': function (el) { T.dailyFilter = el.dataset.filter; RY.refresh(); },
    'daily-open': function (el) { openDailyStudent(el.dataset.id); },
    'daily-adjust': function (el) { openVocabStudent(el.dataset.id, 'settings'); },
    'daily-view': function (el) {
      T.dailyView = el.dataset.view;
      if (redrawVocabStudent) redrawVocabStudent(true);
    },
    'daily-release': function (el) { releaseToStudent(el.dataset.id); },
    'daily-step': function (el) {
      var list = rosterList(), i = list.findIndex(function (s) { return s.id === T.dailyDrawerId; }), next = list[i + +el.dataset.delta];
      if (!next) return;
      T.dailyDrawerId = next.id; T.dailyEpPage = 0;
      T.dailyDay = listenMinutes(next.id, TODAY) ? TODAY : YESTERDAY;
      redrawDrawer();
    },
    'daily-month': function (el) {
      var d = new Date(T.dailyMonth[0], T.dailyMonth[1] + +el.dataset.delta, 1);
      if (RY.ymd(d).slice(0, 7) > TODAY.slice(0, 7)) return;
      T.dailyMonth = [d.getFullYear(), d.getMonth()];
      redrawDrawer();
    },
    'daily-day': function (el) { T.dailyDay = el.dataset.date; redrawDrawer(); },
    'daily-ep-page': function (el) { T.dailyEpPage = Math.max(0, +el.dataset.page); redrawDrawer(); },
    'refresh-vocab': function () { RY.refresh(); RY.toast('已刷新词汇概览', 'ok'); },
    'switch-to-teacher-student': function (el) {
      var s = STUDENTS.find(function (x) { return x.id === el.dataset.id; });
      if (!s) return;
      T.studentId = s.id;
      T.mistakeSubj = ACCOUNT.subjects[0]; T.hwFilter = 'all';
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
    if (tab === 'vocab') { T.dailyModule = RY.state.sub === 'listening' ? 'listen' : 'vocab'; return renderDaily(); }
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
    if (key === 'plan') { RY.go('vocab'); setTimeout(function () { openDailyStudent('stu-zh'); }, 250); return; }
    if (key === 'plan-edit') { RY.go('vocab'); setTimeout(function () { openVocabStudent('stu-cy', 'settings'); }, 250); return; }
    if (key === 'listen') { RY.go('vocab', 'listening'); setTimeout(function () { openDailyStudent('stu-ws'); }, 250); return; }
    if (key === 'mistake') { RY.go('mistakes'); return; }
  }
  function hwSubmittedCount() {
    return currentData().homework.filter(function (h) { return h.type === 'Normal' && h.status === 2; }).length;
  }

  RY.init({
    role: 'teacher', roleName: '教师', roleEn: 'TEACHER',
    userName: '教师', userSubtitle: '数学 / 英语', accountColor: '#3f5b79',
    students: STUDENTS, currentStudent: currentStudent,
    setStudent: function (s) {
      T.studentId = s.id;
      T.mistakeSubj = ACCOUNT.subjects[0];
      T.hwFilter = 'all';
    },
    canSetDefault: true, defaultHint: '设为默认后，下次登录会优先选中这名学生。',
    defaultTab: 'review',
    tabs: [
      { id: 'review', label: '审核', icon: 'review' },
      { id: 'mistakes', label: '错题', icon: 'mistake' },
      { id: 'homework', label: '作业', icon: 'homework' },
      { id: 'vocab', label: '日常', icon: 'sun' },
      { id: 'me', label: '我的', icon: 'me' }
    ],
    badge: function (tab) {
      if (tab === 'review') return QUEUE.length || null;
      if (tab === 'homework') return hwSubmittedCount() || null;
      return null;
    },
    classWideTab: function (tab) { return tab === 'vocab'; },
    primaryActionFor: function (tab) { return tab === 'homework' ? { act: 'new-task', icon: 'plus', label: '新建任务' } : null; },
    login: {
      title: '教师工作台',
      subtitle: '仅限已授权教师账号。登录后可审核错题、布置与批阅作业。',
      helper: '使用管理员分配的教师账号登录。',
      smsHelper: '仅限已加入教师名单的手机号。<br>登录即表示同意《用户协议》和《隐私政策》。',
      quote: '让每一次批改，\n都成为下一次教学的线索。',
      quoteSub: '若愚智库 · 教师',
      overline: '教师 · TEACHER'
    },
    demoLinks: [
      { key: 'review', label: '审核详情', icon: 'review', tag: 'REVIEW' },
      { key: 'grade', label: '普通作业批阅', icon: 'homework', tag: 'GRADE' },
      { key: 'annotation', label: '在线批改', icon: 'brush', tag: 'ANNOTATE' },
      { key: 'progress', label: '打卡任务进度', icon: 'calendarCheck', tag: 'PROGRESS' },
      { key: 'new-task', label: '新建任务', icon: 'plus', tag: 'CREATE' },
      { key: 'plan', label: '日常 · 学生详情', icon: 'vocab', tag: 'DAILY' },
      { key: 'plan-edit', label: '背单词设置', icon: 'sliders', tag: 'SETTINGS' },
      { key: 'listen', label: '听课文详情', icon: 'headphones', tag: 'LISTEN' },
      { key: 'mistake', label: '错题本', icon: 'mistake', tag: 'MISTAKES' },
      { key: 'login', label: '登录页', icon: 'lock', tag: 'AUTH' }
    ],
    actions: actions, onDemo: onDemo, renderTab: renderTab, afterRender: afterRender
  });

  if (new URLSearchParams(location.search).get('from') === 'sso') {
    RY.go('review');
    setTimeout(function () { RY.toast('已通过学生端 SSO 进入教师端（演示）', 'ok'); }, 500);
  }
  document.addEventListener('keydown', function (e) {
    if (e.key === 'Escape' && !document.querySelector('.layer.open') && document.querySelector('.anno-studio')) {
      /* handled by studio */
    }
  });
})();
