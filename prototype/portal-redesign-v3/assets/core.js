/* ==========================================================================
   若愚智库 · 纸间 / shared prototype core
   Classic script (no modules) so every page works from file://
   ========================================================================== */
(function (global) {
  'use strict';

  /* ---------- constants ---------- */
  var SUBJECTS = {
    1: { name: '语文', en: 'CHINESE', color: 'var(--s1)', soft: 'var(--s1-soft)' },
    2: { name: '数学', en: 'MATHEMATICS', color: 'var(--s2)', soft: 'var(--s2-soft)' },
    3: { name: '英语', en: 'ENGLISH', color: 'var(--s3)', soft: 'var(--s3-soft)' },
    4: { name: '物理', en: 'PHYSICS', color: 'var(--s4)', soft: 'var(--s4-soft)' },
    5: { name: '化学', en: 'CHEMISTRY', color: 'var(--s5)', soft: 'var(--s5-soft)' },
    6: { name: '生物', en: 'BIOLOGY', color: 'var(--s6)', soft: 'var(--s6-soft)' },
    7: { name: '历史', en: 'HISTORY', color: 'var(--s7)', soft: 'var(--s7-soft)' },
    8: { name: '地理', en: 'GEOGRAPHY', color: 'var(--s8)', soft: 'var(--s8-soft)' },
    9: { name: '政治', en: 'POLITICS', color: 'var(--s9)', soft: 'var(--s9-soft)' }
  };
  var GRADES = ['一年级', '二年级', '三年级', '四年级', '五年级', '六年级', '初一', '初二', '初三', '高一', '高二', '高三'];
  var GRADES_FULL = ['小学一年级', '小学二年级', '小学三年级', '小学四年级', '小学五年级', '小学六年级', '初中一年级', '初中二年级', '初中三年级', '高中一年级', '高中二年级', '高中三年级'];
  var DEMO_TODAY = '2026-10-17';
  var WEEKDAYS = ['日', '一', '二', '三', '四', '五', '六'];

  var UPLOAD_STATUS = {
    pending: { label: '等待处理', cls: 'pending', hint: '已进入处理队列，请稍候。' },
    processing: { label: 'AI 识别中', cls: 'processing', hint: '正在识别题目、学科与错因。' },
    under_review: { label: '待老师确认', cls: 'under_review', hint: 'AI 已完成识别，等待老师审核入库。' },
    failed: { label: '识别失败', cls: 'failed', hint: '图片质量或服务异常，重新上传后可再次识别。' },
    returned: { label: '老师已退回', cls: 'returned', hint: '按退回原因补拍或追加图片后，可再次提交。' },
    completed: { label: '已完成', cls: 'completed', hint: '已归档到错题本。' }
  };

  var HOMEWORK_STATUS = {
    1: { key: 'pending', label: '待提交', cls: 'pending' },
    2: { key: 'submitted', label: '待批阅', cls: 'submitted' },
    3: { key: 'reviewed', label: '已批阅', cls: 'reviewed' }
  };

  var REVIEW_STATUS = {
    1: { label: '待审核', cls: 'under_review' },
    2: { label: '已确认', cls: 'completed' },
    3: { label: '已退回', cls: 'returned' }
  };

  /* ---------- basic utils ---------- */
  function $(sel, root) { return (root || document).querySelector(sel); }
  function $$(sel, root) { return Array.prototype.slice.call((root || document).querySelectorAll(sel)); }
  function esc(value) {
    return String(value == null ? '' : value).replace(/[&<>"']/g, function (m) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[m];
    });
  }
  function clamp(n, min, max) { return Math.min(max, Math.max(min, n)); }
  function uid(prefix) { return (prefix || 'id') + '-' + Math.random().toString(36).slice(2, 8); }
  function parseDate(iso) {
    if (!iso) return null;
    var parts = String(iso).slice(0, 10).split('-').map(Number);
    if (parts.length !== 3 || !parts[0]) return null;
    return new Date(parts[0], parts[1] - 1, parts[2]);
  }
  function ymd(date) {
    return [date.getFullYear(), String(date.getMonth() + 1).padStart(2, '0'), String(date.getDate()).padStart(2, '0')].join('-');
  }
  function addDays(date, n) {
    var d = new Date(date.getFullYear(), date.getMonth(), date.getDate());
    d.setDate(d.getDate() + n);
    return d;
  }
  function daysBetween(a, b) {
    var A = parseDate(a), B = parseDate(b);
    if (!A || !B) return 0;
    return Math.round((B - A) / 86400000);
  }
  function dateLabel(iso, opts) {
    var d = parseDate(iso);
    if (!d) return '';
    var o = opts || {};
    var demoToday = parseDate(o.today || DEMO_TODAY);
    var delta = Math.round((d - demoToday) / 86400000);
    if (o.relative !== false) {
      if (delta === 0) return '今天';
      if (delta === -1) return '昨天';
      if (delta === 1) return '明天';
    }
    var md = (d.getMonth() + 1) + ' 月 ' + d.getDate() + ' 日';
    if (o.year || d.getFullYear() !== demoToday.getFullYear()) return d.getFullYear() + ' 年 ' + md;
    return md;
  }
  function dateWithWeek(iso) {
    var d = parseDate(iso);
    return dateLabel(iso) + ' · 周' + WEEKDAYS[d.getDay()];
  }
  function monthLabel(year, month) { return year + ' 年 ' + (month + 1) + ' 月'; }
  function fmtPercent(value, digits) {
    if (value == null || !isFinite(value)) return '—';
    return (value * 100).toFixed(digits == null ? 0 : digits) + '%';
  }
  function initials(name) {
    return String(name || '?').trim().slice(0, 1) || '?';
  }
  var AVATAR_COLORS = [
    ['#2f6350', '#fbf8f0'], ['#b15a3c', '#fff8f2'], ['#3f5b79', '#f4f8fb'],
    ['#8a6432', '#fffaf0'], ['#6a4f78', '#fbf6fd'], ['#8b4a58', '#fff5f7'],
    ['#3c6b73', '#f2fbfb'], ['#6a6b3a', '#fbfbe9'], ['#4a5e52', '#f7faf7']
  ];
  function avatarColors(name) {
    var sum = 0;
    for (var i = 0; i < String(name || '').length; i++) sum += String(name).charCodeAt(i);
    return AVATAR_COLORS[sum % AVATAR_COLORS.length];
  }
  function avatar(name, opts) {
    var o = opts || {};
    var colors = avatarColors(name);
    var cls = 'avatar' + (o.className ? ' ' + o.className : '');
    var style = '--avatar-bg:' + (o.bg || colors[0]) + ';--avatar-fg:' + (o.fg || colors[1]) + ';' + (o.style || '');
    return '<span class="' + cls + '" style="' + style + '" aria-hidden="true">' + esc(initials(name)) + '</span>';
  }
  function subjectTag(id, extra) {
    var s = SUBJECTS[id];
    if (!s) return '';
    return '<span class="subj subj--' + id + (extra ? ' ' + extra : '') + '"><i class="subject-dot"></i>' + esc(s.name) + '</span>';
  }
  function statusTag(key, label, opts) {
    var info = UPLOAD_STATUS[key] || HOMEWORK_STATUS[key] || REVIEW_STATUS[key] || { label: label || key, cls: key };
    var o = opts || {};
    return '<span class="status status--' + (info.cls || 'plain') + (o.dotless ? ' status--dotless' : '') + '">' + esc(label || info.label) + '</span>';
  }
  function icon(name, size, cls) {
    var s = size || 20;
    var path = ICONS[name] || ICONS.dot || '';
    return '<svg class="' + (cls || '') + '" width="' + s + '" height="' + s + '" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.7" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' + path + '</svg>';
  }
  function countUp(el, target, duration) {
    if (!el) return;
    if (window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
      el.textContent = target;
      return;
    }
    var start = performance.now();
    var dur = duration || 850;
    function tick(now) {
      var p = clamp((now - start) / dur, 0, 1);
      var eased = 1 - Math.pow(1 - p, 4);
      el.textContent = Math.round(target * eased);
      if (p < 1) requestAnimationFrame(tick);
    }
    requestAnimationFrame(tick);
  }

  /* ---------- icons ---------- */
  var ICONS = {
    records: '<path d="M4 5.5A1.5 1.5 0 0 1 5.5 4h9.7L20 8.8v9.7a1.5 1.5 0 0 1-1.5 1.5h-13A1.5 1.5 0 0 1 4 18.5z"/><path d="M15 4v5h5"/><path d="M8 13h6M8 16.5h8"/>',
    mistake: '<path d="M5.5 4.5A2.5 2.5 0 0 1 8 2h10.5v17H8a2.5 2.5 0 0 0-2.5 2.5z"/><path d="M5.5 19.5A2.5 2.5 0 0 1 8 17h10.5"/><path d="M9 7.5h5.5M9 11h4"/>',
    homework: '<path d="M5 4.5A1.5 1.5 0 0 1 6.5 3H18a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H6.5A1.5 1.5 0 0 1 5 19.5z"/><path d="M8 7.5h7M8 11h7M8 14.5h4"/><path d="M15.5 16.5h2"/>',
    sun: '<circle cx="12" cy="12" r="4"/><path d="M12 2.5v2M12 19.5v2M2.5 12h2M19.5 12h2M5.3 5.3l1.4 1.4M17.3 17.3l1.4 1.4M5.3 18.7l1.4-1.4M17.3 6.7l1.4-1.4"/>',
    bulb: '<path d="M9 18h6M10 21h4"/><path d="M12 3a6 6 0 0 0-3.6 10.8c.7.6 1.1 1.4 1.1 2.2h5c0-.8.4-1.6 1.1-2.2A6 6 0 0 0 12 3z"/>',
    headphones: '<path d="M4 14v-2a8 8 0 0 1 16 0v2"/><rect x="3" y="14" width="4.5" height="6.5" rx="1.6"/><rect x="16.5" y="14" width="4.5" height="6.5" rx="1.6"/>',
    vocab: '<rect x="3" y="5" width="12" height="15" rx="2"/><path d="M7 9h4M7 12.5h4"/><path d="M15 8.5a2 2 0 0 1 2-2h2.5a1.5 1.5 0 0 1 1.5 1.5V19a1.5 1.5 0 0 1-1.5 1.5H17a2 2 0 0 0-2 2z"/>',
    me: '<circle cx="12" cy="8" r="3.8"/><path d="M4.8 20.5c1.2-3.8 4.1-5.5 7.2-5.5s6 1.7 7.2 5.5"/>',
    review: '<path d="M12 3l7 3v5.4c0 4.6-3 7.8-7 9.6-4-1.8-7-5-7-9.6V6z"/><path d="m8.7 12 2.2 2.2 4.4-4.5"/>',
    upload: '<path d="M4 16.5V19a1.5 1.5 0 0 0 1.5 1.5h13A1.5 1.5 0 0 0 20 19v-2.5"/><path d="M12 16V3.5"/><path d="m7.5 8 4.5-4.5L16.5 8"/>',
    camera: '<path d="M4 8.5h2.7l1.8-2.5h7l1.8 2.5H20a1 1 0 0 1 1 1V19a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V9.5a1 1 0 0 1 1-1z"/><circle cx="12" cy="14" r="3.5"/>',
    plus: '<path d="M12 5v14M5 12h14"/>',
    minus: '<path d="M5 12h14"/>',
    close: '<path d="m6 6 12 12M18 6 6 18"/>',
    chevronDown: '<path d="m6 9 6 6 6-6"/>',
    chevronRight: '<path d="m9.5 6 6 6-6 6"/>',
    chevronLeft: '<path d="m14.5 6-6 6 6 6"/>',
    arrowLeft: '<path d="M20 12H4"/><path d="m10 6-6 6 6 6"/>',
    arrowRight: '<path d="M4 12h16"/><path d="m14 6 6 6-6 6"/>',
    arrowUpRight: '<path d="M6.5 17.5 17.5 6.5"/><path d="M8 6.5h9.5V16"/>',
    search: '<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5"/>',
    filter: '<path d="M4 6.5h16"/><path d="M6.5 12h11"/><path d="M9.5 17.5h5"/>',
    calendar: '<rect x="3.5" y="5" width="17" height="16" rx="2"/><path d="M7.5 3v4M16.5 3v4M3.5 9.5h17"/><path d="M8 13h2M14 13h2M8 16.5h2M14 16.5h2"/>',
    clock: '<circle cx="12" cy="12" r="8.5"/><path d="M12 7.5V12l3 2"/>',
    check: '<path d="m5 12.5 4.5 4.5L19 6.5"/>',
    checkCircle: '<circle cx="12" cy="12" r="8.5"/><path d="m8.4 12.3 2.4 2.4 4.8-5"/>',
    xCircle: '<circle cx="12" cy="12" r="8.5"/><path d="m9 9 6 6M15 9l-6 6"/>',
    alert: '<path d="M12 3.5 21 20H3z"/><path d="M12 9.5v4.5M12 17.2v.1"/>',
    info: '<circle cx="12" cy="12" r="8.5"/><path d="M12 11v5M12 7.8v.1"/>',
    trash: '<path d="M4 7h16"/><path d="M9.5 7V4.5h5V7"/><path d="m6 7 1 13.5h10L18 7"/><path d="M10.5 11v5.5M13.5 11v5.5"/>',
    refresh: '<path d="M20 12a8 8 0 1 1-2.3-5.6"/><path d="M20 3.5v4h-4"/>',
    rotate: '<path d="M20 12a8 8 0 0 1-13.7 5.7L3 15"/><path d="M3 20v-5h5"/><path d="M4 12a8 8 0 0 1 13.7-5.7L21 9"/><path d="M21 4v5h-5"/>',
    edit: '<path d="M4 20h4l10.5-10.5a2.1 2.1 0 0 0-3-3L5 17z"/><path d="m13.5 5.5 3 3"/>',
    scan: '<path d="M8 3.5H5a1.5 1.5 0 0 0-1.5 1.5v3"/><path d="M16 3.5h3A1.5 1.5 0 0 1 20.5 5v3"/><path d="M8 20.5H5A1.5 1.5 0 0 1 3.5 19v-3"/><path d="M16 20.5h3a1.5 1.5 0 0 0 1.5-1.5v-3"/><path d="M7.5 12h9"/><path d="M12 7.5v9"/>',
    sound: '<path d="M4 9.5h3.5L12 5v14L7.5 14.5H4z"/><path d="M15.5 8.5a5 5 0 0 1 0 7"/><path d="M18.5 6a9 9 0 0 1 0 12"/>',
    eye: '<path d="M2.5 12S6 5.5 12 5.5 21.5 12 21.5 12 18 18.5 12 18.5 2.5 12 2.5 12z"/><circle cx="12" cy="12" r="3"/>',
    eyeOff: '<path d="M3 3l18 18"/><path d="M10.6 6.1A10.7 10.7 0 0 1 12 6c6 0 9.5 6 9.5 6a17 17 0 0 1-3.2 3.9"/><path d="M6.3 6.3C3.8 8 2.5 12 2.5 12s3.5 6 9.5 6c1.2 0 2.3-.2 3.3-.6"/><path d="M9.9 9.9a3 3 0 0 0 4.2 4.2"/>',
    lock: '<rect x="4.5" y="10.5" width="15" height="10" rx="2"/><path d="M8 10.5V7a4 4 0 0 1 8 0v3.5"/><path d="M12 14.5v2.5"/>',
    phone: '<rect x="6.5" y="2.5" width="11" height="19" rx="2.5"/><path d="M10.5 18.5h3"/>',
    user: '<circle cx="12" cy="8" r="3.8"/><path d="M4.8 20.5c1.2-3.8 4.1-5.5 7.2-5.5s6 1.7 7.2 5.5"/>',
    users: '<circle cx="9.2" cy="8.5" r="3.3"/><path d="M2.8 20c.7-3.4 3.3-5 6.4-5s5.7 1.6 6.4 5"/><circle cx="17.2" cy="9.8" r="2.5"/><path d="M17.8 15.4c1.9.4 3.1 1.7 3.4 4.1"/>',
    logout: '<path d="M9 21H5a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h4"/><path d="m16 17 5-5-5-5"/><path d="M21 12H9"/>',
    settings: '<circle cx="12" cy="12" r="3"/><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.9l.1.1-2.8 2.8-.1-.1a1.7 1.7 0 0 0-1.9-.3 1.7 1.7 0 0 0-1 1.6v.2h-4v-.2a1.7 1.7 0 0 0-1-1.6 1.7 1.7 0 0 0-1.9.3l-.1.1L4.2 17l.1-.1a1.7 1.7 0 0 0 .3-1.9 1.7 1.7 0 0 0-1.6-1H2.8v-4H3a1.7 1.7 0 0 0 1.6-1 1.7 1.7 0 0 0-.3-1.9L4.2 7 7 4.2l.1.1A1.7 1.7 0 0 0 9 4.6a1.7 1.7 0 0 0 1-1.6v-.2h4V3a1.7 1.7 0 0 0 1 1.6 1.7 1.7 0 0 0 1.9-.3l.1-.1L19.8 7l-.1.1a1.7 1.7 0 0 0-.3 1.9 1.7 1.7 0 0 0 1.6 1h.2v4H21a1.7 1.7 0 0 0-1.6 1z"/>',
    image: '<rect x="3" y="4.5" width="18" height="15" rx="2"/><circle cx="8.7" cy="9.8" r="1.5"/><path d="m21 16-4.8-4.8L8.5 19"/>',
    more: '<circle cx="5" cy="12" r="1"/><circle cx="12" cy="12" r="1"/><circle cx="19" cy="12" r="1"/>',
    bookOpen: '<path d="M12 6.5C10.5 5 8 4.5 4.5 4.8v14.4c3.5-.3 6 .2 7.5 1.6 1.5-1.4 4-1.9 7.5-1.6V4.8C16 4.5 13.5 5 12 6.5z"/><path d="M12 6.5v14.3"/>',
    book: '<path d="M5.5 4.5A2.5 2.5 0 0 1 8 2h10.5v17H8a2.5 2.5 0 0 0-2.5 2.5z"/><path d="M5.5 19.5A2.5 2.5 0 0 1 8 17h10.5"/>',
    sparkles: '<path d="m12 3 1.6 4.4L18 9l-4.4 1.6L12 15l-1.6-4.4L6 9l4.4-1.6z"/><path d="m19 14 .8 2.2L22 17l-2.2.8L19 20l-.8-2.2L16 17l2.2-.8z"/>',
    flag: '<path d="M5 21V4"/><path d="M5 5h9l-1 3 1 3H5"/>',
    list: '<path d="M8.5 6h12M8.5 12h12M8.5 18h12"/><circle cx="4.5" cy="6" r=".8"/><circle cx="4.5" cy="12" r=".8"/><circle cx="4.5" cy="18" r=".8"/>',
    grid: '<rect x="3.5" y="3.5" width="7" height="7" rx="1"/><rect x="13.5" y="3.5" width="7" height="7" rx="1"/><rect x="3.5" y="13.5" width="7" height="7" rx="1"/><rect x="13.5" y="13.5" width="7" height="7" rx="1"/>',
    zoomIn: '<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5M10.5 7.5v6M7.5 10.5h6"/>',
    zoomOut: '<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 4.5 4.5M7.5 10.5h6"/>',
    brush: '<path d="m14.5 4.5 5 5L10 19H5v-5z"/><path d="m12.5 6.5 5 5"/><path d="M5 19c0-2 1.5-3 3-3"/>',
    pen: '<path d="M12 20h9"/><path d="M16.6 3.6a2.1 2.1 0 0 1 3 3L8 18.2 3.8 19.3 5 15z"/>',
    hand: '<path d="M7.5 11V6.5a1.5 1.5 0 0 1 3 0V11"/><path d="M10.5 10.5V5a1.5 1.5 0 0 1 3 0v5.5"/><path d="M13.5 10.5V6a1.5 1.5 0 0 1 3 0v6"/><path d="M16.5 11V8.5a1.5 1.5 0 0 1 3 0V15a6 6 0 0 1-6 6h-2a6 6 0 0 1-5.4-3.4L4.8 14.5a1.5 1.5 0 0 1 2.5-1.6L9 15"/>',
    cursor: '<path d="M5 3l14 8-6.5 1.5L9.5 19z"/>',
    undo: '<path d="M9 7 4 12l5 5"/><path d="M4 12h9.5a6.5 6.5 0 0 1 0 13"/>',
    seal: '<rect x="3.5" y="3.5" width="17" height="17" rx="3"/><path d="M8 8h8M8 12h8M8 16h5"/>',
    stack: '<path d="m12 3 9 4.5-9 4.5-9-4.5z"/><path d="m3 12 9 4.5 9-4.5"/><path d="m3 16.5 9 4.5 9-4.5"/>',
    sheet: '<path d="M6 2.5h8L18.5 7v14.5H6z"/><path d="M14 2.5V7h4.5"/><path d="M9 11h6M9 14.5h6M9 18h4"/>',
    arrowDown: '<path d="M12 4v16"/><path d="m6 14 6 6 6-6"/>',
    arrowUp: '<path d="M12 19V5"/><path d="m6 11 6-6 6 6"/>',
    download: '<path d="M12 3v12"/><path d="m7 10 5 5 5-5"/><path d="M4 19.5h16"/>',
    play: '<path d="m8 5 11 7-11 7z"/>',
    pause: '<path d="M8 5v14M16 5v14"/>',
    tag: '<path d="M3.5 4h8l9 9-7.5 7.5-9-9z"/><circle cx="8" cy="8.5" r="1.2"/>',
    dot: '<circle cx="12" cy="12" r="1.5"/>',
    cloud: '<path d="M7 18.5a4.5 4.5 0 0 1-.4-9 6 6 0 0 1 11.6 1.5 3.8 3.8 0 0 1-.7 7.5z"/>',
    wifiOff: '<path d="M3 3l18 18"/><path d="M8.5 8.5A10 10 0 0 1 21 9"/><path d="M5 12.5a10 10 0 0 1 3-1.9"/><path d="M8.5 16a4 4 0 0 1 4.5-.6"/><circle cx="12" cy="19.5" r=".8"/>',
    copy: '<rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h2"/>',
    external: '<path d="M14 4h6v6"/><path d="M20 4 10.5 13.5"/><path d="M19 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V6a1 1 0 0 1 1-1h5"/>',
    calendarCheck: '<rect x="3.5" y="5" width="17" height="16" rx="2"/><path d="M7.5 3v4M16.5 3v4M3.5 9.5h17"/><path d="m8.5 14 2.2 2.2 4.3-4.4"/>',
    back: '<path d="M10 7 5 12l5 5"/><path d="M5.5 12H15a4.5 4.5 0 0 1 0 9"/>',
    okC: '<circle cx="12" cy="12" r="8.5"/><path d="m8.3 12.4 2.5 2.5 5-5.2"/>',
    send: '<path d="M21.5 2.5 11 13"/><path d="M21.5 2.5 14.8 21.5l-3.8-8.5-8.5-3.8z"/>',
    sliders: '<path d="M4 6h9M17 6h3M4 12h3M11 12h9M4 18h9M17 18h3"/><circle cx="15" cy="6" r="2"/><circle cx="9" cy="12" r="2"/><circle cx="15" cy="18" r="2"/>'
  };

  /* ---------- overlays ---------- */
  var drawerLayer = null;
  var dialogStack = [];
  var toastRoot = null;

  function manageFocus(layer) {
    layer._previousFocus = document.activeElement;
    var panel = layer.querySelector('[role="dialog"]');
    panel.tabIndex = -1;
    layer._trap = function (e) {
      if (e.key !== 'Tab' || (dialogStack.length && dialogStack[dialogStack.length - 1].layer !== layer)) return;
      var focusable = Array.from(panel.querySelectorAll('button, input, select, textarea, a[href], [tabindex="0"]')).filter(function (el) { return !el.disabled && el.getClientRects().length; });
      if (!focusable.length) { e.preventDefault(); panel.focus(); return; }
      var first = focusable[0], last = focusable[focusable.length - 1];
      if (e.shiftKey && (document.activeElement === first || document.activeElement === panel)) { e.preventDefault(); last.focus(); }
      else if (!e.shiftKey && (document.activeElement === last || !panel.contains(document.activeElement))) { e.preventDefault(); first.focus(); }
    };
    layer.addEventListener('keydown', layer._trap);
    setTimeout(function () { if (layer.isConnected) { labelFields(panel); panel.focus({ preventScroll: true }); } }, 40);
  }
  function releaseFocus(layer) {
    layer.removeEventListener('keydown', layer._trap);
    if (layer._previousFocus && layer._previousFocus.isConnected) layer._previousFocus.focus({ preventScroll: true });
  }

  function layerEl(cls) {
    var el = document.createElement('div');
    el.className = 'layer ' + (cls || '');
    return el;
  }

  function lockScroll() {
    document.documentElement.style.overflow = 'hidden';
    document.body.style.overflow = 'hidden';
  }

  function labelFields(root) {
    root.querySelectorAll('input,textarea,select').forEach(function (input) {
      if (input.hasAttribute('aria-label') || input.labels && input.labels.length) return;
      var field = input.closest('.field,.auth-field,.root-cause,.score-edit');
      var label = field && field.querySelector('.field-label,label');
      if (label) input.setAttribute('aria-label', label.textContent.trim());
    });
  }
  function unlockScroll() {
    if (!drawerLayer && dialogStack.length === 0) {
      document.documentElement.style.overflow = '';
      document.body.style.overflow = '';
    }
  }

  function activateMeters(root) {
    if (!root) return;
    root.querySelectorAll('[data-meter]').forEach(function (el) {
      var target = el.dataset.meter + '%';
      el.style.width = '0%';
      requestAnimationFrame(function () { el.style.width = target; });
    });
  }

  function openDrawer(options) {
    var o = options || {};
    closeDrawer(true);
    var layer = layerEl('drawer-layer');
    layer.innerHTML =
      '<div class="scrim" data-close="1"></div>' +
      '<section class="drawer" role="dialog" aria-modal="true" aria-label="' + esc(o.title || '详情') + '">' +
        '<header class="drawer-head">' +
          '<button type="button" class="drawer-back" data-close="1" aria-label="返回">' + icon('arrowLeft', 17) + '</button>' +
          '<div class="drawer-title"><div class="over">' + esc(o.overline || '') + '</div><h2>' + esc(o.title || '') + '</h2></div>' +
          (o.headActions || '') +
        '</header>' +
        '<div class="drawer-body" id="drawerBody">' + (o.body || '') + '</div>' +
        '<footer class="drawer-foot">' + (o.footer || '') + '</footer>' +
      '</section>';
    document.body.appendChild(layer);
    manageFocus(layer);
    drawerLayer = layer;
    requestAnimationFrame(function () { layer.classList.add('open'); });
    layer.addEventListener('click', function (e) {
      if (e.target.closest('[data-close]')) closeDrawer();
    });
    if (o.onMount) {
      setTimeout(function () { o.onMount(layer.querySelector('.drawer-body'), layer); activateMeters(layer); }, 30);
    } else {
      setTimeout(function () { activateMeters(layer); }, 30);
    }
    lockScroll();
    if (o.onClose) layer._onClose = o.onClose;
    var escHandler = function (e) {
      if (e.key === 'Escape' && dialogStack.length === 0) {
        closeDrawer();
        document.removeEventListener('keydown', escHandler);
      }
    };
    layer._esc = escHandler;
    document.addEventListener('keydown', escHandler);
    return layer;
  }
  function closeDrawer(instant) {
    if (!drawerLayer) return;
    var layer = drawerLayer;
    layer.classList.remove('open');
    layer.style.pointerEvents = 'none';
    releaseFocus(layer);
    document.removeEventListener('keydown', layer._esc);
    drawerLayer = null;
    if (layer._onClose) {
      try { layer._onClose(); } catch (e) { /* noop */ }
    }
    setTimeout(function () { if (layer.parentNode) layer.parentNode.removeChild(layer); }, instant ? 0 : 340);
    unlockScroll();
  }
  function updateDrawer(body, footer) {
    if (!drawerLayer) return;
    var bodyEl = drawerLayer.querySelector('.drawer-body');
    if (bodyEl && body !== undefined) bodyEl.innerHTML = body;
    var footEl = drawerLayer.querySelector('.drawer-foot');
    if (footer !== undefined) {
      if (footer) {
        if (!footEl) {
          footEl = document.createElement('footer');
          footEl.className = 'drawer-foot';
          drawerLayer.querySelector('.drawer').appendChild(footEl);
        }
        footEl.innerHTML = footer;
      } else if (footEl) {
        footEl.remove();
      }
    }
  }

  function openDialog(options) {
    var o = options || {};
    var layer = layerEl('dialog-layer');
    var id = uid('dlg');
    layer.dataset.dialogId = id;
    layer.innerHTML =
      '<div class="dialog-backdrop" data-close="1">' +
        '<section class="dialog ' + (o.tall ? 'dialog--tall' : '') + '" role="dialog" aria-modal="true" aria-label="' + esc(o.title || '') + '" data-stop="1">' +
          '<div class="dialog-handle"></div>' +
          '<header class="dialog-head"><div class="dialog-title"><h2>' + esc(o.title || '') + '</h2>' + (o.subtitle ? '<p>' + o.subtitle + '</p>' : '') + '</div>' +
            '<button type="button" class="icon-btn icon-btn--plain" data-close="1" aria-label="关闭">' + icon('close', 17) + '</button></header>' +
          '<div class="dialog-body">' + (o.body || '') + '</div>' +
          '<footer class="dialog-foot">' + (o.footer || '') + '</footer>' +
        '</section>' +
      '</div>';
    document.body.appendChild(layer);
    dialogStack.push({ layer: layer, onClose: o.onClose });
    manageFocus(layer);
    requestAnimationFrame(function () { layer.classList.add('open'); });
    layer.addEventListener('click', function (e) {
      var close = e.target.closest('[data-close]');
      if (close && (close.tagName === 'BUTTON' || e.target === close)) closeDialog(id);
    });
    if (o.onMount) setTimeout(function () { o.onMount(layer.querySelector('.dialog-body'), layer); activateMeters(layer); }, 30);
    else setTimeout(function () { activateMeters(layer); }, 30);
    lockScroll();
    if (o.onClose) layer._onClose = o.onClose;
    var escHandler = function (e) {
      if (e.key === 'Escape' && dialogStack.length && dialogStack[dialogStack.length - 1].layer === layer) { e.stopImmediatePropagation(); closeDialog(id); }
    };
    layer._esc = escHandler;
    document.addEventListener('keydown', escHandler);
    return layer;
  }
  function closeDialog(id) {
    var index = -1;
    if (id) {
      index = dialogStack.findIndex(function (d) { return d.layer.dataset.dialogId === id; });
    } else {
      index = dialogStack.length - 1;
    }
    if (index < 0) return;
    var entry = dialogStack.splice(index, 1)[0];
    releaseFocus(entry.layer);
    document.removeEventListener('keydown', entry.layer._esc);
    entry.layer.classList.remove('open');
    entry.layer.style.pointerEvents = 'none';
    if (entry.layer._onClose) { try { entry.layer._onClose(); } catch (e) { /* noop */ } }
    var layer = entry.layer;
    setTimeout(function () { if (layer.parentNode) layer.parentNode.removeChild(layer); }, 300);
    unlockScroll();
  }
  function updateDialog(body, footer) {
    var top = dialogStack[dialogStack.length - 1];
    if (!top) return;
    var bodyEl = top.layer.querySelector('.dialog-body');
    if (bodyEl && body !== undefined) bodyEl.innerHTML = body;
    var footEl = top.layer.querySelector('.dialog-foot');
    if (footer !== undefined) {
      if (footer) {
        if (!footEl) {
          footEl = document.createElement('footer');
          footEl.className = 'dialog-foot';
          top.layer.querySelector('.dialog').appendChild(footEl);
        }
        footEl.innerHTML = footer;
      } else if (footEl) footEl.remove();
    }
  }

  function confirmDialog(options) {
    var o = options || {};
    openDialog({
      title: o.title || '确认操作',
      subtitle: o.message ? esc(o.message) : '',
      body: o.body || '',
      footer:
        '<button type="button" class="btn btn--secondary" data-confirm-cancel>取消</button>' +
        '<button type="button" class="btn ' + (o.danger ? 'btn--danger' : 'btn--primary') + '" data-confirm-ok>' + esc(o.confirmText || '确定') + '</button>',
      onMount: function (body, layer) {
        layer.querySelector('[data-confirm-cancel]').addEventListener('click', function () { closeDialog(); if (o.onCancel) o.onCancel(); });
        layer.querySelector('[data-confirm-ok]').addEventListener('click', function () {
          closeDialog();
          if (o.onConfirm) o.onConfirm();
        });
      }
    });
  }

  function toast(message, type) {
    if (!toastRoot) {
      toastRoot = document.getElementById('toastRoot');
      if (!toastRoot) {
        toastRoot = document.createElement('div');
        toastRoot.id = 'toastRoot';
        toastRoot.className = 'toast-root';
        document.body.appendChild(toastRoot);
      }
    }
    var t = document.createElement('div');
    t.className = 'toast toast--' + (type || 'ok');
    t.setAttribute('role', 'status');
    var ic = type === 'bad' ? 'alert' : type === 'info' ? 'info' : 'checkCircle';
    t.innerHTML = icon(ic, 15) + '<span>' + esc(message) + '</span>';
    toastRoot.appendChild(t);
    setTimeout(function () {
      t.classList.add('leaving');
      setTimeout(function () { t.remove(); }, 280);
    }, type === 'bad' ? 3200 : 2300);
  }

  function openLightbox(images, index, opts) {
    var o = opts || {};
    var list = images || [];
    if (!list.length) return;
    var current = clamp(index || 0, 0, list.length - 1);
    var layer = layerEl('lightbox-layer');
    layer.innerHTML =
      '<div class="lightbox">' +
        '<div class="lightbox-head"><span class="count" id="lbCount"></span><span class="small" style="color:rgba(243,239,230,.55)">' + esc(o.title || '查看原图') + '</span>' +
          '<button type="button" class="icon-btn" data-lb-close aria-label="关闭">' + icon('close', 17) + '</button></div>' +
        '<div class="lightbox-stage"><button type="button" class="lightbox-nav prev" data-lb-prev aria-label="上一张">' + icon('chevronLeft', 18) + '</button>' +
          '<img id="lbImage" alt="原图预览"><button type="button" class="lightbox-nav next" data-lb-next aria-label="下一张">' + icon('chevronRight', 18) + '</button></div>' +
        (list.length > 1 ? '<div class="lightbox-thumbs" id="lbThumbs"></div>' : '') +
      '</div>';
    document.body.appendChild(layer);
    requestAnimationFrame(function () { layer.classList.add('open'); });
    var img = layer.querySelector('#lbImage');
    var count = layer.querySelector('#lbCount');
    var thumbs = layer.querySelector('#lbThumbs');
    function draw() {
      img.src = list[current];
      count.textContent = (current + 1) + ' / ' + list.length;
      if (thumbs) {
        thumbs.innerHTML = list.map(function (src, i) {
          return '<button type="button" class="' + (i === current ? 'on' : '') + '" data-lb-i="' + i + '"><img src="' + src + '" alt="第 ' + (i + 1) + ' 张"></button>';
        }).join('');
        $$('[data-lb-i]', thumbs).forEach(function (b) {
          b.addEventListener('click', function () { current = +b.dataset.lbI; draw(); });
        });
      }
    }
    function close() {
      layer.classList.remove('open');
      setTimeout(function () { layer.remove(); }, 200);
    }
    draw();
    layer.querySelector('[data-lb-close]').addEventListener('click', close);
    var prev = layer.querySelector('[data-lb-prev]');
    var next = layer.querySelector('[data-lb-next]');
    if (list.length < 2) { prev.style.display = 'none'; next.style.display = 'none'; }
    prev.addEventListener('click', function () { current = (current - 1 + list.length) % list.length; draw(); });
    next.addEventListener('click', function () { current = (current + 1) % list.length; draw(); });
    function key(e) {
      if (e.key === 'Escape') { close(); document.removeEventListener('keydown', key); }
      if (e.key === 'ArrowLeft') { current = (current - 1 + list.length) % list.length; draw(); }
      if (e.key === 'ArrowRight') { current = (current + 1) % list.length; draw(); }
    }
    document.addEventListener('keydown', key);
    layer.addEventListener('click', function (e) {
      if (e.target === layer || e.target.classList.contains('lightbox-stage')) close();
    });
  }

  /* ---------- calendar helper ---------- */
  function buildCalendar(opts) {
    var o = opts || {};
    var year = o.year;
    var month = o.month;
    var first = new Date(year, month, 1);
    var startOffset = (first.getDay() + 6) % 7; // monday first
    var days = new Date(year, month + 1, 0).getDate();
    var today = o.today || DEMO_TODAY;
    var stateByDate = o.stateByDate || {};
    var windowStart = o.windowStart;
    var windowEnd = o.windowEnd;
    var cells = [];
    for (var i = 0; i < startOffset; i++) cells.push(null);
    for (var d = 1; d <= days; d++) {
      var iso = ymd(new Date(year, month, d));
      var inWindow = (!windowStart || iso >= windowStart) && (!windowEnd || iso <= windowEnd);
      var st = stateByDate[iso] || (inWindow ? 'absent' : 'out');
      cells.push({ day: d, iso: iso, state: st, inWindow: inWindow, today: iso === today, clickable: st === 'submitted' });
    }
    return { year: year, month: month, firstDayOffset: startOffset, days: days, cells: cells, today: today };
  }
  function calendarHTML(cal, opts) {
    var o = opts || {};
    var weekdays = ['一', '二', '三', '四', '五', '六', '日'];
    var body = cal.cells.map(function (cell) {
      if (!cell) return '<span class="calendar-day"></span>';
      var cls = 'calendar-day ' + (cell.inWindow ? 'in-window ' : 'out-of-window ') + cell.state;
      if (cell.today) cls += ' today';
      if (o.clickableStates !== false && cell.state === 'submitted') cls += ' photo';
      var attrs = cell.state === 'submitted' ? ' data-cal-date="' + cell.iso + '"' : '';
      return '<button type="button" class="' + cls.trim() + '"' + attrs + ' aria-label="' + cell.iso + (cell.state === 'submitted' ? '，已提交' : '') + '">' + cell.day + '</button>';
    }).join('');
    return '<div class="calendar-weekdays">' + weekdays.map(function (w) { return '<span>' + w + '</span>'; }).join('') + '</div>' +
      '<div class="calendar-grid">' + body + '</div>';
  }

  /* ---------- portal chrome ---------- */
  var config = null;
  var state = { tab: '', sub: '', loggedIn: true, authReason: '' };
  var viewEl = null;
  var chromeBuilt = false;

  function getStudent() {
    if (!config) return null;
    if (config.currentStudent) return config.currentStudent();
    return config.students[0];
  }

  function ensureShell() {
    if (chromeBuilt) return;
    chromeBuilt = true;
    viewEl = document.getElementById('view');
    var rail = document.getElementById('rail');
    var tabbar = document.getElementById('tabbar');
    var topbar = document.getElementById('topbar');
    if (rail) rail.innerHTML = renderRail();
    if (tabbar) tabbar.innerHTML = renderTabbar();
    if (topbar) topbar.innerHTML = renderTopbar();
  }

  function renderRail() {
    var links = config.tabs.map(function (t, i) {
      var badge = config.badge ? config.badge(t.id) : null;
      return '<button type="button" class="rail-link ' + (state.tab === t.id ? 'on' : '') + '" data-tab="' + t.id + '" aria-current="' + (state.tab === t.id ? 'page' : 'false') + '">' + icon(t.icon, 20) + '<span>' + esc(t.label) + '</span>' + (badge ? '<span class="badge-num">' + badge + '</span>' : '') + '</button>';
    }).join('');
    return '<a class="studio-brand" href="index.html"><span class="studio-logo">' + icon('bookOpen', 24) + '</span><span><b>若愚<span class="brand-dot">.</span></b><small>RUOYU STUDY</small></span></a>' +
      '<div class="rail-context"><span class="live-dot"></span>' + esc(config.roleName) + '<small>' + esc(config.roleEn) + '</small></div>' +
      '<div class="rail-section-label">学习空间 / WORKSPACE</div><nav class="rail-nav" aria-label="主导航">' + links + '</nav>' +
      '<div class="rail-manifesto"><span>日知</span><p>日有所得，<br>学有所成。</p><small>A LITTLE, EVERY DAY.</small><svg viewBox="0 0 180 75" fill="none" aria-hidden="true"><path d="M0 64C30 64 32 12 68 12S110 66 144 66 170 28 180 28" stroke="currentColor"/><circle cx="68" cy="12" r="4" fill="currentColor"/><path d="m62 47 15-18 16 18" stroke="currentColor"/></svg></div>' +
      '<div class="rail-foot"><button type="button" class="rail-student" data-act="go-me">' + avatar(config.userName, { className: 'avatar--sm' }) + '<span class="meta"><b>' + esc(config.userName) + '</b><small>' + esc(config.userSubtitle || config.roleName) + '</small></span>' + icon('chevronRight', 15) + '</button><a class="rail-proto" href="index.html">' + icon('grid', 14) + '切换体验角色<span>V.03</span></a></div>';
  }
  function renderTopbar() {
    var s = getStudent();
    var crossStudent = state.tab === 'review' && config.role !== 'parent';
    var primary = typeof config.primaryActionFor === 'function' ? config.primaryActionFor(state.tab) : config.primaryAction;
    var context = crossStudent
      ? '<div class="queue-context">' + avatar(config.userName, { className: 'avatar--sm' }) + '<span class="meta"><span class="name">' + esc(config.userName) + '</span><span class="sub">全部学生的审核队列</span></span></div>'
      : '<button type="button" class="student-switch" data-act="switch-student" aria-label="切换学生">' + avatar(s.name, { className: 'avatar--sm' }) + '<span class="meta"><span class="name">' + esc(s.name) + icon('chevronDown', 12) + '</span><span class="sub">' + esc(s.gradeFull || s.grade || '') + '</span></span></button>';
    return '<a href="index.html" class="mobile-wordmark" aria-label="若愚原型首页">若愚<span>日知</span></a><div class="desktop-breadcrumb">学习空间<span>/</span>' + esc(config.roleName) + '</div>' + context +
      '<div class="topbar-actions"><span class="preview-label"><i></i>交互原型</span>' + (primary ? '<button type="button" class="topbar-cam" data-act="' + primary.act + '" aria-label="' + esc(primary.label) + '">' + icon(primary.icon || 'camera', 18) + '<span>' + esc(primary.label) + '</span></button>' : '') + '<button type="button" class="topbar-account" data-act="go-me" aria-label="我的">' + icon('user', 19) + '</button></div>';
  }

  function renderTabbar() {
    return config.tabs.map(function (t) {
      var badge = config.badge ? config.badge(t.id) : null;
      return '<button type="button" class="tab ' + (state.tab === t.id ? 'on' : '') + '" data-tab="' + t.id + '" aria-current="' + (state.tab === t.id ? 'page' : 'false') + '">' +
        icon(t.icon, 22) + '<span>' + esc(t.label) + '</span>' +
        (badge ? '<span class="num">' + badge + '</span>' : '') + '</button>';
    }).join('');
  }

  function refreshChrome() {
    var rail = document.getElementById('rail');
    var tabbar = document.getElementById('tabbar');
    var topbar = document.getElementById('topbar');
    if (rail) rail.innerHTML = renderRail();
    if (tabbar) tabbar.innerHTML = renderTabbar();
    if (topbar) topbar.innerHTML = renderTopbar();
  }

  function normalizeRoute() {
    var hash = location.hash.replace(/^#\/?/, '');
    var parts = hash.split('/');
    var tab = parts[0] || config.defaultTab || (config.tabs[0] && config.tabs[0].id);
    if (!config.tabs.some(function (t) { return t.id === tab; })) tab = config.defaultTab || config.tabs[0].id;
    state.tab = tab;
    state.sub = parts[1] || '';
  }

  function route(animate) {
    normalizeRoute();
    ensureShell();
    if (state.tab === 'login') {
      showAuth();
      state.tab = config.defaultTab || config.tabs[0].id;
      normalizeRoute();
    }
    refreshChrome();
    if (!viewEl) return;
    if (config.renderTab) {
      viewEl.innerHTML = config.renderTab(state.tab, state.sub);
      var page = viewEl.querySelector('.page');
      if (page && animate !== false) {
        viewEl.classList.remove('enter');
        void viewEl.offsetWidth;
        viewEl.classList.add('enter');
        setTimeout(function () { viewEl.classList.remove('enter'); }, 700);
      }
      viewEl.scrollTop = 0;
      if (config.afterRender) config.afterRender(viewEl, state.tab, state.sub);
      labelFields(viewEl);
    }
  }

  function go(tab, sub) {
    var hash = '#/' + tab + (sub ? '/' + sub : '');
    if (location.hash === hash) {
      route();
    } else {
      location.hash = hash;
    }
  }
  function refresh(animate) { route(animate || false); }

  function setStudent(student) {
    if (config.setStudent) config.setStudent(student);
    refreshChrome();
    route(false);
    toast('已切换到 ' + student.name, 'info');
    closeDialog();
  }

  function studentSheet(opts) {
    var o = opts || {};
    var students = config.students;
    var current = getStudent();
    var body =
      '<div class="sheet-list">' + students.map(function (s) {
        return '<button type="button" class="row-item ' + (s.id === current.id ? 'on' : '') + '" data-act="choose-student" data-id="' + esc(s.id) + '">' +
          avatar(s.name, { className: 'avatar--sm' }) +
          '<span class="who"><b>' + esc(s.name) + (s.isDefault ? ' <span class="pill pill--accent" style="height:17px;padding:0 5px;font-size:8px">默认</span>' : '') + '</b><small>' + esc(s.gradeFull || s.grade || '') + '</small></span>' +
          (s.id === current.id ? '<span style="color:var(--accent)">' + icon('check', 16) + '</span>' : '<span class="hint">选择</span>') +
        '</button>';
      }).join('') + '</div>' +
      (config.canSetDefault ? '<p class="hint" style="margin-top:10px;text-align:center">' + (config.defaultHint || '可设置默认学生，下次登录时自动选中。') + '</p>' : '') +
      (o.extra || '');
    openDialog({
      title: '切换学生',
      subtitle: config.role === 'parent' ? '一个账号可关联多名学生，数据互不影响。' : '切换后，错题、作业与单词数据将跟随当前学生。',
      body: body,
      footer: config.canSetDefault ? '<button type="button" class="btn btn--secondary" data-act="set-default" ' + (current.isDefault ? 'disabled' : '') + '>设为默认学生</button>' : '',
      onMount: function (bodyEl, layer) {
        layer.querySelectorAll('[data-act="choose-student"]').forEach(function (b) {
          b.addEventListener('click', function () {
            var s = config.students.find(function (x) { return x.id === b.dataset.id; });
            if (s) setStudent(s);
          });
        });
        var def = layer.querySelector('[data-act="set-default"]');
        if (def) def.addEventListener('click', function () {
          config.students.forEach(function (s) { s.isDefault = s.id === current.id; });
          closeDialog();
          refreshChrome();
          toast(current.name + ' 已设为默认学生', 'ok');
        });
      }
    });
  }

  /* ---------- auth ---------- */
  var authLayer = null;
  function showAuth(opts) {
    var o = opts || {};
    if (authLayer) return;
    state.loggedIn = false;
    var login = config.login || {};
    var role = config.role;
    var roleLabel = config.roleName;
    var panel = '<div class="auth-panel">' +
      '<div class="auth-brand"><span class="brand-seal">若</span><span class="brand-text"><b>若愚智库</b><small>RUOYU STUDY</small></span></div>' +
      '<div class="auth-mobile-quote"><span class="seal-small">学</span><p>' + esc((login.quote || '把每一次订正，\n都变成下一次的底气。')).replace(/\n/g, '<br>') + '</p></div>' +
      '<div class="auth-head"><div class="auth-role">' + esc(login.overline || (roleLabel + ' · ' + (config.roleEn || ''))) + '</div>' +
        '<h1 class="auth-title">' + esc(login.title || '登录' + roleLabel) + '</h1>' +
        '<p class="auth-sub">' + (login.subtitle || '') + '</p></div>' +
      '<div class="auth-form">' +
        '<div class="auth-methods"><button type="button" class="auth-method on" data-auth-method="password">账号密码</button><button type="button" class="auth-method" data-auth-method="sms">手机验证码</button></div>' +
        '<form data-auth-form novalidate>' +
          '<div data-auth-pane="password">' +
            '<div class="auth-field"><label for="authUser">账号</label><input class="auth-input" id="authUser" name="username" autocomplete="username" placeholder="请输入账号"></div>' +
            '<div class="auth-field"><label for="authPass">密码</label><div class="auth-input-wrap"><input class="auth-input" id="authPass" name="password" type="password" autocomplete="current-password" placeholder="请输入密码"><button type="button" class="eye" data-auth-eye aria-label="显示密码">' + icon('eye', 16) + '</button></div></div>' +
          '</div>' +
          '<div data-auth-pane="sms" hidden>' +
            '<div class="auth-field"><label for="authPhone">手机号</label><input class="auth-input" id="authPhone" name="phone" inputmode="tel" autocomplete="tel" maxlength="11" placeholder="11 位手机号"></div>' +
            '<div class="auth-field"><label for="authCode">验证码</label><div class="auth-code-row"><input class="auth-input" id="authCode" name="code" inputmode="numeric" maxlength="6" autocomplete="one-time-code" placeholder="6 位验证码"><button type="button" class="btn btn--secondary" data-auth-send>获取验证码</button></div></div>' +
          '</div>' +
          '<div class="auth-error" data-auth-error hidden></div>' +
          '<button type="submit" class="btn btn--primary auth-submit" data-auth-submit>登录</button>' +
          '<p class="auth-helper" data-auth-helper>' + (login.helper || '') + '</p>' +
        '</form>' +
      '</div>' +
      '<div class="auth-demo"><div class="auth-demo-inner"><b>原型演示</b> · 这里只模拟交互，不连接后端。输入任意账号和密码即可进入' + esc(roleLabel) + '。</div>' +
        '<p class="auth-footer">' + esc((config.roleEn || '') + ' PORTAL · PROTOTYPE 2026') + '</p></div>' +
      '</div>';
    var art = '<aside class="auth-art" aria-hidden="true"><div class="auth-art-inner">' +
      ART.contour({ opacity: 0.6 }) +
      '<div class="auth-art-brand">若愚智库<small>RUOYU STUDY</small></div>' +
      '<div class="auth-art-date">二〇二六年 · 秋</div>' +
      '<div class="auth-art-paper">' + ART.loginPaper() + '</div>' +
      '<div class="auth-quote"><div class="seal-mark">学</div><h3>' + esc(login.quote || '把每一次订正，\n都变成下一次的底气。').replace(/\n/g, '<br>') + '</h3><p>' + esc(login.quoteSub || '若愚智库 · 学习记录与错题管理') + '</p></div>' +
      '</div></aside>';
    var layer = document.createElement('div');
    layer.className = 'auth-layer';
    layer.innerHTML = art + panel;
    document.body.appendChild(layer);
    authLayer = layer;
    document.body.classList.add('is-auth');
    var method = 'password';
    var busy = false;
    function setMethod(m) {
      method = m;
      layer.querySelectorAll('[data-auth-method]').forEach(function (b) { b.classList.toggle('on', b.dataset.authMethod === m); });
      layer.querySelectorAll('[data-auth-pane]').forEach(function (p) { p.hidden = p.dataset.authPane !== m; });
      var helper = layer.querySelector('[data-auth-helper]');
      if (helper) helper.innerHTML = m === 'password' ? (login.helper || '') : (login.smsHelper || '未注册手机号将自动创建账户。<br>登录即表示同意《用户协议》和《隐私政策》。');
      var err = layer.querySelector('[data-auth-error]');
      if (err) err.hidden = true;
    }
    layer.querySelectorAll('[data-auth-method]').forEach(function (b) {
      b.addEventListener('click', function () { if (!busy) setMethod(b.dataset.authMethod); });
    });
    layer.querySelector('[data-auth-eye]').addEventListener('click', function () {
      var p = layer.querySelector('#authPass');
      p.type = p.type === 'password' ? 'text' : 'password';
      this.innerHTML = icon(p.type === 'password' ? 'eye' : 'eyeOff', 16);
    });
    var sendBtn = layer.querySelector('[data-auth-send]');
    var timer = null;
    sendBtn.addEventListener('click', function () {
      var phone = layer.querySelector('#authPhone').value.trim();
      if (!/^1\d{10}$/.test(phone)) { showAuthError('请输入 11 位手机号'); return; }
      var left = 60;
      sendBtn.disabled = true;
      sendBtn.textContent = left + 's';
      timer = setInterval(function () {
        left--;
        sendBtn.textContent = left + 's';
        if (left <= 0) { clearInterval(timer); sendBtn.disabled = false; sendBtn.textContent = '获取验证码'; }
      }, 1000);
      toast('验证码已发送（演示）', 'info');
    });
    function showAuthError(msg) {
      var err = layer.querySelector('[data-auth-error]');
      err.hidden = false;
      err.innerHTML = icon('alert', 13) + '<span>' + esc(msg) + '</span>';
    }
    layer.querySelector('[data-auth-form]').addEventListener('submit', function (e) {
      e.preventDefault();
      if (busy) return;
      var err = layer.querySelector('[data-auth-error]');
      err.hidden = true;
      if (method === 'password') {
        if (!layer.querySelector('#authUser').value.trim() || !layer.querySelector('#authPass').value) {
          showAuthError('请输入账号和密码'); return;
        }
      } else {
        var phone = layer.querySelector('#authPhone').value.trim();
        if (!/^1\d{10}$/.test(phone)) { showAuthError('请输入正确的手机号'); return; }
        if (layer.querySelector('#authCode').value.trim().length !== 6) { showAuthError('请输入 6 位验证码'); return; }
      }
      busy = true;
      var btn = layer.querySelector('[data-auth-submit]');
      btn.disabled = true;
      btn.innerHTML = '<span class="spinner spinner--light"></span> 登录中…';
      setTimeout(function () {
        busy = false;
        state.loggedIn = true;
        document.body.classList.remove('is-auth');
        layer.remove();
        authLayer = null;
        if (timer) clearInterval(timer);
        config.loggedIn = true;
        toast('登录成功', 'ok');
        go(config.defaultTab || config.tabs[0].id);
        refreshChrome();
        if (!location.hash) route();
      }, 700);
    });
    setMethod('password');
    layer._esc = function (e) { /* login has no escape */ };
  }

  function hideAuth() {
    if (!authLayer) return;
    authLayer.remove();
    authLayer = null;
    document.body.classList.remove('is-auth');
    state.loggedIn = true;
  }

  /* ---------- prototype dock ---------- */
  function toggleProtoMenu(force) {
    var menu = document.getElementById('protoMenu');
    if (!menu) return;
    var open = force != null ? force : !menu.classList.contains('open');
    menu.classList.toggle('open', open);
  }
  function renderProtoDock() {
    var host = document.getElementById('protoDock');
    if (!host) return;
    var links = (config.demoLinks || []).map(function (l) {
      return '<button type="button" data-demo="' + l.key + '">' + icon(l.icon || 'dot', 13) + '<span>' + esc(l.label) + '</span><span class="tag">' + esc(l.tag || '') + '</span></button>';
    }).join('');
    var portals = '<div class="sep"></div>' +
      (config.role !== 'parent' ? '<a href="parent.html#/mistakes">' + icon('user', 13) + '学生' + '<span class="tag">STUDENT</span></a>' : '') +
      (config.role !== 'teacher' ? '<a href="teacher.html' + (config.role === 'parent' ? '#/review' : '#/review') + '">' + icon('review', 13) + '教师' + '<span class="tag">TEACHER</span></a>' : '') +
      (config.role !== 'assistant' ? '<a href="assistant.html">' + icon('upload', 13) + '助教' + '<span class="tag">ASSISTANT</span></a>' : '') +
      '<a href="index.html">' + icon('bookOpen', 13) + '设计说明' + '<span class="tag">INDEX</span></a>';
    var states = '<div class="proto-states"><small>页面状态 · 仅用于原型预览</small><button type="button" data-demo="state-empty">空列表</button><button type="button" data-demo="state-loading">加载中</button><button type="button" data-demo="state-error">加载失败</button><button type="button" data-demo="state-reset">恢复页面</button></div>';
    host.innerHTML = '<div class="proto-menu" id="protoMenu"><div class="proto-menu-title">原型快捷入口 · PROTOTYPE ONLY</div>' + links + states + portals + '</div>' +
      '<button type="button" class="proto-dock-toggle" data-act="proto-menu" aria-label="打开原型导航">' + icon('grid', 12) + ' 原型</button>';
    host.addEventListener('click', function (e) {
      var demo = e.target.closest('[data-demo]');
      if (demo) {
        toggleProtoMenu(false);
        if (demo.dataset.demo.indexOf('state-') === 0) { showDemoState(demo.dataset.demo); return; }
        if (config.onDemo) config.onDemo(demo.dataset.demo);
        return;
      }
      var toggle = e.target.closest('[data-act="proto-menu"]');
      if (toggle) {
        e.stopPropagation();
        toggleProtoMenu();
      }
    });
    document.addEventListener('click', function (e) {
      if (!e.target.closest('#protoDock') && !e.target.closest('[data-act="proto-menu"]')) toggleProtoMenu(false);
    });
  }

  /* ---------- global delegation ---------- */
  function showDemoState(key) {
    if (key === 'state-reset') { refresh(); return; }
    var body = '';
    if (key === 'state-loading') body = '<div class="prototype-loading" role="status" aria-label="正在加载" aria-busy="true"><div></div><div></div><div></div></div>';
    if (key === 'state-empty') body = '<div class="prototype-error">' + ART.empty('paper') + '<h2>这里还是一页空白</h2><p>有了学习记录，就会在这里相遇。</p><button type="button" class="btn btn--primary" data-act="demo-reset">返回演示数据</button></div>';
    if (key === 'state-error') body = '<div class="prototype-error" role="alert">' + icon('wifiOff',34) + '<h2>暂时没能加载出来</h2><p>已有的学习记录会保留，请稍后重试。</p><button type="button" class="btn btn--primary" data-act="demo-reset">' + icon('refresh',15) + '重新加载</button></div>';
    viewEl.innerHTML = '<div class="page"><div class="eyebrow">页面状态预览 · PROTOTYPE ONLY</div>' + body + '</div>';
  }
  function bindGlobal() {
    document.addEventListener('click', function (e) {
      var tab = e.target.closest('[data-tab]');
      if (tab) {
        e.preventDefault();
        go(tab.dataset.tab);
        return;
      }
      var actEl = e.target.closest('[data-act]');
      if (!actEl) return;
      var act = actEl.dataset.act;
      if (act === 'demo-reset') { refresh(); return; }
      if (act === 'switch-student') {
        studentSheet();
        return;
      }
      if (act === 'go-me') {
        go('me');
        return;
      }
      if (act === 'proto-menu') return; // handled by dock
      if (config.actions && config.actions[act]) {
        e.preventDefault();
        config.actions[act](actEl, e);
      }
    });
    document.addEventListener('keydown', function (e) {
      if (e.key !== 'Enter' && e.key !== ' ') return;
      var t = e.target;
      if (!t || !t.matches || !t.matches('[role="button"][data-act]')) return;
      e.preventDefault();
      t.click();
    });
    window.addEventListener('hashchange', function () {
      closeDrawer(true);
      while (dialogStack.length) closeDialog();
      route();
    });
    window.addEventListener('resize', function () {
      if (config.onResize) config.onResize();
    });
  }

  /* ---------- init ---------- */
  function init(portalConfig) {
    config = portalConfig;
    config.students = config.students || [];
    state.loggedIn = true;
    document.body.classList.add('portal--' + config.role);
    if (!location.hash) {
      location.hash = '#/' + config.defaultTab;
    }
    ensureShell();
    renderProtoDock();
    bindGlobal();
    normalizeRoute();
    refreshChrome();
    if (location.hash === '#/login') {
      showAuth();
      history.replaceState(null, '', '#/' + config.defaultTab);
      normalizeRoute();
      refreshChrome();
    }
    route(true);
    if (config.onReady) config.onReady();
  }

  /* ---------- export ---------- */
  var api = {
    $: $, $$: $$, esc: esc, icon: icon, avatar: avatar, avatarColors: avatarColors, initials: initials,
    subjectTag: subjectTag, statusTag: statusTag, countUp: countUp, clamp: clamp, uid: uid,
    parseDate: parseDate, ymd: ymd, addDays: addDays, daysBetween: daysBetween,
    dateLabel: dateLabel, dateWithWeek: dateWithWeek, monthLabel: monthLabel, fmtPercent: fmtPercent,
    buildCalendar: buildCalendar, calendarHTML: calendarHTML,
    openDrawer: openDrawer, closeDrawer: closeDrawer, updateDrawer: updateDrawer,
    openDialog: openDialog, closeDialog: closeDialog, updateDialog: updateDialog, activateMeters: activateMeters,
    confirmDialog: confirmDialog, toast: toast, openLightbox: openLightbox,
    go: go, refresh: refresh, init: init, state: state,
    showAuth: showAuth, hideAuth: hideAuth,
    getStudent: getStudent, studentSheet: studentSheet, refreshChrome: refreshChrome,
    SUBJECTS: SUBJECTS, GRADES: GRADES, GRADES_FULL: GRADES_FULL, DEMO_TODAY: DEMO_TODAY,
    UPLOAD_STATUS: UPLOAD_STATUS, HOMEWORK_STATUS: HOMEWORK_STATUS, REVIEW_STATUS: REVIEW_STATUS,
    WEEKDAYS: WEEKDAYS
  };
  global.RY = api;
})(window);
