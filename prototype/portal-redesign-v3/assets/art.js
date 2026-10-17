/* ==========================================================================
   若愚智库 · 纸间 / paper artwork generator
   All illustrations are self-contained SVG data URIs (no external images).
   ========================================================================== */
(function (global) {
  'use strict';

  var cache = {};

  function escXml(value) {
    return String(value == null ? '' : value).replace(/[&<>"']/g, function (m) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&apos;' }[m];
    });
  }

  function hashSeed(str) {
    var h = 2166136261;
    for (var i = 0; i < String(str).length; i++) {
      h ^= String(str).charCodeAt(i);
      h = Math.imul(h, 16777619);
    }
    return h >>> 0;
  }
  function rng(seed) {
    var s = seed >>> 0;
    return function () {
      s = (Math.imul(s, 1664525) + 1013904223) >>> 0;
      return s / 4294967296;
    };
  }
  function pick(r, arr) { return arr[Math.floor(r() * arr.length) % arr.length]; }

  var CODE = {
    math: [
      ['已知二次函数 y = x² − 4x + 3，求顶点坐标。', 'y = (x − 2)² − 1', '顶点 (2, −1)'],
      ['解方程 x² + 6x + 4 = 0。', 'x = −3 ± √5', '∴ x₁ = −3 + √5，x₂ = −3 − √5'],
      ['若抛物线经过 (2, 8)，求 y = ax² 中 a。', '4a = 8', 'a = 2'],
      ['化简：2(x² + 2x) − 1。', '2x² + 4x − 1', '= 2(x + 1)² − 3'],
      ['已知 ∠A = 35°，求它的余角。', '90° − 35° = 55°', '答：55°']
    ],
    english: [
      ['Reading Comprehension', 'The little library stood at the end of the lane.', 'B. It was open to everyone.', 'Q3  ✓'],
      ['Unit 3 · Grammar', 'She has lived here since 2019.', '→ 现在完成时', 'Choose: B'],
      ['Vocabulary', 'delicious / activity / quite / building', 'Fill: b _ i l d i n g', '✓'],
      ['Cloze Test', 'However, the road was still closed.', 'A. But  B. So  C. Because', 'Answer: A'],
      ['Writing', 'My favourite season is autumn.', 'It is cool and quiet.', 'Checked ✓']
    ],
    physics: [
      ['浮力 · 二力平衡', 'F浮 = G = 6 N', 'V排 = F浮 / ρg', '答：V排 = 6 × 10⁻⁴ m³'],
      ['串联电路', 'R总 = R₁ + R₂ = 12 Ω', 'I = U / R = 0.5 A', '✓'],
      ['压强', 'p = F / S', 'S = 0.02 m²', 'p = 500 Pa'],
      ['滑轮组', 'η = W有用 / W总 × 100%', '= 80%', '订正：有用功'],
      ['密度', 'ρ = m / V = 2.7 g/cm³', '查表：铝', '✓ 单位注意']
    ],
    chinese: [
      ['文言文阅读', '「走」古义为「跑」，非「行走」。', '译文：弃甲曳兵而走。', '订正 ✓'],
      ['古诗默写', '山重水复疑无路，', '柳暗花明又一村。', '字形：柳 / 暗'],
      ['病句修改', '通过这次活动，使我明白了……', '删去「通过」或「使」。', '✓'],
      ['现代文阅读', '该句运用比喻，写出夜的静。', '结合上下文分析。', '答题：3 分']
    ],
    checkin: [
      ['今日晨读', 'The early bird catches the worm.', '朗读 15 分钟 · 完成', '2026.10.17'],
      ['单词听写', 'improve / knowledge / nature', '错 1 个：nuture → nature', '听写完成'],
      ['课文朗读', 'Lesson 5 · A trip to the zoo', '朗读 2 遍，已录音', '今日打卡']
    ],
    general: [
      ['课堂笔记', '重点：先审题，再列式。', '错题整理：第 12 题', '订正完成 ✓'],
      ['作业记录', '完成练习册 P45–47。', '第 3 题需要再想一想。', '已提交']
    ]
  };

  function contentFor(subject, seed) {
    var r = rng(hashSeed(subject + ':' + seed));
    var bag;
    if (subject === 2) bag = CODE.math;
    else if (subject === 3) bag = CODE.english;
    else if (subject === 4) bag = CODE.physics;
    else if (subject === 1) bag = CODE.chinese;
    else bag = CODE.general;
    var item = bag[hashSeed(String(seed)) % bag.length];
    var take = pick(r, [0, 1, 2, 3, 4]);
    return {
      title: item[0],
      lines: item.slice(1),
      accent: subject === 2 ? '#203b68' : subject === 3 ? '#1f4d44' : subject === 4 ? '#3f3862' : '#4f3c2f',
      rotate: (r() * 3 - 1.5).toFixed(2),
      offsetX: Math.round(r() * 24 - 12),
      offsetY: Math.round(r() * 20 - 10),
      mark: take,
      score: 70 + Math.floor(r() * 29)
    };
  }

  function paperSvg(opts) {
    var o = opts || {};
    var subject = o.subject == null ? 2 : Number(o.subject);
    var seed = o.seed == null ? 1 : o.seed;
    var kind = o.kind || 'paper';
    var c = contentFor(subject, seed);
    var r = rng(hashSeed(kind + ':' + subject + ':' + seed));
    var W = 960, H = 720;
    var desk = o.desk || '#c7bfb2';
    var paperTone = '#fdfbf5';
    var ink = '#263345';
    var red = '#b14a33';
    var subjNames = { 1: '语文', 2: '数学', 3: '英语', 4: '物理', 5: '化学' };
    var subjName = subjNames[subject] || '学习';
    var head = kind === 'checkin' ? '学习打卡' : kind === 'mistake' ? '错题整理' : '课堂练习';
    var dateStr = kind === 'checkin' ? '2026 / 10 / 17' : '2026 / 10 / 16';
    var tape = r() > 0.55;
    var pencil = r() > 0.62;
    var redMarks = r() > 0.2;
    var lines = [];
    var lineFont = subject === 3 ? "'Times New Roman', Georgia, serif" : "'Songti SC', 'STSong', serif";
    var zhFont = "'Kaiti SC', 'STKaiti', 'KaiTi', 'Songti SC', serif";

    lines.push(
      '<svg xmlns="http://www.w3.org/2000/svg" width="' + W + '" height="' + H + '" viewBox="0 0 ' + W + ' ' + H + '">',
      '<defs>',
      '<linearGradient id="desk" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#d7d0c4"/><stop offset=".55" stop-color="' + desk + '"/><stop offset="1" stop-color="#b7aea0"/></linearGradient>',
      '<radialGradient id="glow" cx=".42" cy=".38" r=".75"><stop offset="0" stop-color="#fff8ea" stop-opacity=".75"/><stop offset=".7" stop-color="#fff8ea" stop-opacity="0"/></radialGradient>',
      '<linearGradient id="sheet" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#fffefa"/><stop offset=".55" stop-color="' + paperTone + '"/><stop offset="1" stop-color="#f4efe4"/></linearGradient>',
      '<filter id="shadow" x="-20%" y="-20%" width="140%" height="140%"><feDropShadow dx="6" dy="14" stdDeviation="12" flood-color="#3a332b" flood-opacity=".33"/></filter>',
      '<filter id="soft" x="-30%" y="-30%" width="160%" height="160%"><feGaussianBlur stdDeviation="6"/></filter>',
      '<pattern id="fibre" width="26" height="26" patternUnits="userSpaceOnUse"><path d="M0 7h26M0 19h26" stroke="#b8ad9b" stroke-width=".35" opacity=".18"/><path d="M4 0v26M20 0v26" stroke="#b8ad9b" stroke-width=".25" opacity=".09"/></pattern>',
      '</defs>',
      '<rect width="' + W + '" height="' + H + '" fill="url(#desk)"/>',
      '<rect width="' + W + '" height="' + H + '" fill="url(#glow)"/>',
      '<g opacity=".22"><path d="M0 596C160 560 250 630 432 592s270-62 528-26v154H0z" fill="#7b705f"/></g>',
      '<g transform="translate(' + (120 + c.offsetX) + ' ' + (66 + c.offsetY) + ') rotate(' + c.rotate + ' 360 280)">',
      '<rect x="0" y="0" width="720" height="596" rx="3" fill="url(#sheet)" filter="url(#shadow)"/>',
      '<rect x="0" y="0" width="720" height="596" rx="3" fill="url(#fibre)"/>',
      '<rect x="0" y="0" width="720" height="596" rx="3" fill="none" stroke="#e7dfd1" stroke-width="1"/>'
    );

    if (tape) {
      lines.push(
        '<g transform="rotate(-8 60 6)"><rect x="-4" y="-9" width="118" height="32" fill="#e8dfc9" opacity=".72"/></g>',
        '<g transform="rotate(6 658 6)"><rect x="640" y="-8" width="112" height="30" fill="#e8dfc9" opacity=".66"/></g>'
      );
    }

    // header
    lines.push(
      '<text x="48" y="54" font-family="' + zhFont + '" font-size="20" fill="#8a8173" letter-spacing="2">' + subjName + ' · ' + head + '</text>',
      '<text x="48" y="78" font-family="' + lineFont + '" font-size="11" fill="#a79d8e" letter-spacing="2">' + dateStr + '</text>',
      '<path d="M48 94h624" stroke="#d8cfc0" stroke-width="1"/>',
      '<text x="48" y="124" font-family="' + zhFont + '" font-size="17" fill="' + ink + '">' + escXml(c.title) + '</text>'
    );

    // ruled lines
    for (var yy = 146; yy <= 540; yy += 42) {
      lines.push('<path d="M48 ' + yy + 'h624" stroke="#d9d3c6" stroke-width=".8" opacity="' + (0.35 + r() * 0.25).toFixed(2) + '"/>');
    }
    lines.push('<path d="M96 100v450" stroke="#e0b7ad" stroke-width=".9" opacity=".55"/>');

    // handwriting lines
    var lineY = 174;
    c.lines.forEach(function (text, i) {
      var size = i === 0 ? 24 : 18;
      var font = /[A-Za-z]/.test(text) && !/[\u4e00-\u9fa5]/.test(text) ? lineFont : zhFont;
      lines.push('<text x="116" y="' + lineY + '" font-family="' + font + '" font-size="' + size + '" fill="' + (i === 0 ? '#1f3350' : c.accent) + '" transform="rotate(' + ((r() * 1.6 - 0.8).toFixed(2)) + ' 116 ' + lineY + ')">' + escXml(text) + '</text>');
      lineY += 54;
      if (i === 0 && r() > 0.4) {
        lines.push('<path d="M116 ' + (lineY - 32) + 'h' + (150 + Math.round(r() * 150)) + '" stroke="#2d4b74" stroke-width="1.2" opacity=".35"/>');
      }
    });

    // numbering / margin marks
    for (var k = 0; k < 4; k++) {
      lines.push('<circle cx="' + (278 + k * 108 + Math.round(r() * 12)) + '" cy="' + (232 + k * 54) + '" r="9" fill="none" stroke="#b9b1a2" stroke-width=".7" opacity=".55"/>');
    }

    // subject-specific sketch
    if (subject === 4) {
      lines.push(
        '<g transform="translate(500 380)" opacity=".82" stroke="' + ink + '" fill="none" stroke-width="1.4">',
        '<path d="M0 30h44M0 46h44" stroke-width="2"/>',
        '<path d="M-14 20v36M-14 26h-16M-14 32h-16M-14 20l16 8M-14 36l16-8" stroke-width="1.4"/>',
        '<path d="M60 38h36m-8-6 8 6-8 6"/>',
        '<rect x="108" y="20" width="34" height="36"/>',
        '<path d="M114 20v36"/>',
        '<circle cx="180" cy="38" r="13"/><path d="M174 32l12 12M186 32l-12 12"/>',
        '<path d="M44 38h16"/>',
        '</g>'
      );
    } else if (subject === 2) {
      lines.push(
        '<g transform="translate(470 354)" opacity=".55" stroke="' + ink + '" fill="none" stroke-width="1.1">',
        '<path d="M0 100V20M0 100h150"/>',
        '<path d="M10 74C38 74 44 58 60 56s26-26 46-26 34 16 46 16" stroke-dasharray="3 4"/>',
        '<circle cx="60" cy="56" r="3" fill="' + red + '" stroke="none"/><text x="52" y="48" font-family="sans-serif" font-size="9" fill="' + red + '" stroke="none">顶点</text>',
        '</g>'
      );
    } else if (subject === 3) {
      lines.push(
        '<g transform="translate(120 342)" opacity=".7">',
        '<rect x="0" y="0" width="560" height="12" rx="6" fill="#e8dfd1"/>',
        '<rect x="0" y="26" width="450" height="12" rx="6" fill="#e8dfd1"/>',
        '<rect x="0" y="52" width="510" height="12" rx="6" fill="#e8dfd1"/>',
        '<circle cx="18" cy="94" r="7" fill="none" stroke="#8b8377" stroke-width="1"/>',
        '<text x="34" y="99" font-family="sans-serif" font-size="13" fill="#635b50">B. It was open to everyone.</text>',
        '</g>'
      );
    }

    // red teacher marks
    if (redMarks) {
      var mx = 540 + Math.round(r() * 80), my = 250 + Math.round(r() * 120);
      lines.push(
        '<path d="M' + mx + ' ' + my + 'c-16 8-22 28-8 36 18 10 34-12 20-26" fill="none" stroke="' + red + '" stroke-width="2.2" stroke-linecap="round" opacity=".82"/>',
        '<path d="M' + (mx + 52) + ' ' + (my + 36) + 'l12 14 26-34" fill="none" stroke="' + red + '" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" opacity=".85"/>'
      );
      if (r() > 0.4) {
        lines.push('<path d="M116 ' + (lineY - 28) + 'h212" stroke="' + red + '" stroke-width="1.6" opacity=".6"/>');
      }
      lines.push('<text x="626" y="134" font-family="sans-serif" font-size="22" fill="' + red + '" opacity=".7" transform="rotate(4 626 134)">' + c.score + '</text>');
    }

    lines.push('</g>');

    // pencil
    if (pencil) {
      lines.push(
        '<g transform="translate(806 540) rotate(33)" opacity=".85">',
        '<rect x="0" y="0" width="13" height="150" rx="4" fill="#c69a55"/>',
        '<path d="M0 150h13l-6.5 22z" fill="#e7d6b4"/>',
        '<path d="M4.5 164h4l-2 6z" fill="#3b3a37"/>',
        '<rect x="0" y="22" width="13" height="22" fill="#d7b273"/>',
        '</g>'
      );
    }

    // soft highlight
    lines.push(
      '<rect width="' + W + '" height="' + H + '" fill="none" stroke="#ffffff" stroke-opacity=".08"/>',
      '</svg>'
    );

    var svg = lines.join('');
    return 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
  }

  function paperUri(opts) {
    var o = opts || {};
    var key = [o.subject, o.seed, o.kind, o.desk].join('|');
    if (!cache[key]) cache[key] = paperSvg(o);
    return cache[key];
  }

  function paperImg(opts) {
    var o = opts || {};
    return '<img src="' + paperUri(o) + '" alt="' + escXml(o.alt || '作业纸照片') + '" loading="lazy" draggable="false">';
  }

  function paperStack(subject) {
    return '<div class="paper-stack">' + paperImg({ subject: subject || 2, seed: 4, kind: 'mistake' }) + '</div>' +
      '<div class="paper-stack">' + paperImg({ subject: subject || 2, seed: 7, kind: 'paper' }) + '</div>' +
      '<div class="paper-stack">' + paperImg({ subject: subject || 2, seed: 2, kind: 'mistake' }) + '</div>' +
      '<span class="hero-ai-tag">AI 已框选</span>';
  }

  function contour(opts) {
    var o = opts || {};
    var opacity = o.opacity || 0.5;
    return '<svg class="contour" viewBox="0 0 600 400" fill="none" stroke="currentColor" stroke-width="1" preserveAspectRatio="xMidYMid slice" aria-hidden="true">' +
      '<path d="M-50 305c98-82 166-40 232-89s122-106 218-81 162 86 253 47" opacity="' + opacity + '"/>' +
      '<path d="M-42 328c105-82 169-36 236-86s124-99 219-75 159 82 247 45" opacity="' + (opacity * 0.78) + '"/>' +
      '<path d="M-30 351c108-81 174-31 241-82s125-92 220-69 155 78 240 43" opacity="' + (opacity * 0.6) + '"/>' +
      '<path d="M-18 375c112-80 178-27 245-78s126-85 221-63 151 74 233 40" opacity="' + (opacity * 0.44) + '"/>' +
      '<path d="M-5 399c115-78 182-22 249-74s127-79 222-57 147 70 226 37" opacity="' + (opacity * 0.3) + '"/>' +
      '<path d="M78 236c34-22 62-52 105-62s71 18 114 8" opacity="' + (opacity * 0.5) + '"/>' +
      '<circle cx="462" cy="104" r="42" opacity="' + (opacity * 0.45) + '"/>' +
      '<circle cx="462" cy="104" r="61" opacity="' + (opacity * 0.25) + '"/>' +
      '<circle cx="462" cy="104" r="81" opacity="' + (opacity * 0.12) + '"/>' +
      '</svg>';
  }

  function heroContour() {
    return '<svg class="hero-ink-lines" viewBox="0 0 600 260" fill="none" stroke="currentColor" stroke-width=".9" preserveAspectRatio="xMidYMid slice" aria-hidden="true">' +
      '<path d="M-20 208c92-58 152-26 218-62s104-77 186-61 122 65 231 32"/>' +
      '<path d="M-16 228c94-58 156-22 222-58s106-71 188-56 120 61 226 30" opacity=".76"/>' +
      '<path d="M-12 248c96-57 160-19 226-54s108-65 190-51 118 57 222 28" opacity=".55"/>' +
      '<path d="M-8 268c98-56 164-15 230-50s110-59 192-46 116 53 218 26" opacity=".36"/>' +
      '<circle cx="500" cy="68" r="34" opacity=".45"/>' +
      '<circle cx="500" cy="68" r="52" opacity=".24"/>' +
      '<circle cx="500" cy="68" r="72" opacity=".11"/>' +
      '<path d="M46 48c36-16 62-10 88 2" opacity=".4"/>' +
      '</svg>';
  }

  function brushUnderline() {
    return '<svg class="brush-underline" viewBox="0 0 120 10" fill="none" aria-hidden="true"><path d="M2 6c17-4 36-2 54-2 18 0 36-3 62 1" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" opacity=".7"/><path d="M10 9c20-2 38 0 58-.5 14-.3 26-1 38.5-.5" stroke="currentColor" stroke-width="1" stroke-linecap="round" opacity=".35"/></svg>';
  }

  function sealMark(char, opts) {
    var o = opts || {};
    return '<span class="hero-seal" style="' + (o.style || '') + '">' + escXml(char || '学') + '</span>';
  }

  function emptyArt(kind) {
    var k = kind || 'paper';
    if (k === 'search') {
      return '<svg class="empty-art" viewBox="0 0 96 80" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
        '<rect x="18" y="14" width="44" height="54" rx="3" transform="rotate(-4 40 41)"/>' +
        '<path d="M26 26h26M26 34h22M26 42h26M26 50h17" opacity=".55"/>' +
        '<circle cx="65" cy="53" r="14"/><path d="m76 64 10 10"/>' +
        '<path d="M59 53h12M65 47v12" opacity=".5"/>' +
        '</svg>';
    }
    if (k === 'ok') {
      return '<svg class="empty-art" viewBox="0 0 96 80" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
        '<path d="M14 60c12-8 22-6 32-14s22-20 36-16" opacity=".35"/>' +
        '<circle cx="48" cy="39" r="23"/><path d="m37 39 8 8 15-17"/>' +
        '<path d="M31 65h34" opacity=".3"/><circle cx="76" cy="21" r="4" opacity=".4"/>' +
        '</svg>';
    }
    return '<svg class="empty-art" viewBox="0 0 96 80" fill="none" stroke="currentColor" stroke-width="1.3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">' +
      '<path d="M22 18h37l14 14v30H22z"/><path d="M59 18v14h14"/><path d="M31 41h32M31 48h32M31 55h19" opacity=".55"/>' +
      '<path d="M12 64c14-5 24 2 36-2s21-9 36-6" opacity=".32"/>' +
      '<circle cx="72" cy="58" r="9" opacity=".55"/><path d="m68.5 58 2.5 2.5 4.5-4.8" opacity=".7"/>' +
      '</svg>';
  }

  function loginPaper() {
    return '<img src="' + paperUri({ subject: 3, seed: 9, kind: 'paper', desk: '#b3a99a' }) + '" alt="" draggable="false" style="width:100%;display:block">';
  }

  function avatarPattern(name) {
    var r = rng(hashSeed(name || 'x'));
    var circles = '';
    for (var i = 0; i < 5; i++) {
      circles += '<circle cx="' + Math.round(r() * 80) + '" cy="' + Math.round(r() * 80) + '" r="' + Math.round(6 + r() * 20) + '" opacity="' + (0.04 + r() * 0.08).toFixed(2) + '"/>';
    }
    return circles;
  }

  global.ART = {
    paper: paperUri,
    paperImg: paperImg,
    paperStack: paperStack,
    contour: contour,
    heroContour: heroContour,
    brushUnderline: brushUnderline,
    sealMark: sealMark,
    empty: emptyArt,
    loginPaper: loginPaper,
    avatarPattern: avatarPattern
  };
})(window);

/* Original vector artwork: a study notebook, annotation and growing understanding. */
ART.capture = function () {
  return '<svg viewBox="0 0 320 300" fill="none" xmlns="http://www.w3.org/2000/svg"><defs><pattern id="rizhi-grid" width="18" height="18" patternUnits="userSpaceOnUse"><path d="M18 0H0V18" stroke="#E8EBE0" stroke-width=".7"/></pattern><filter id="rizhi-shadow" x="-30%" y="-30%" width="160%" height="170%"><feDropShadow dx="0" dy="10" stdDeviation="10" flood-color="#536849" flood-opacity=".12"/></filter></defs><circle cx="175" cy="150" r="107" stroke="#CCD8B8"/><circle cx="175" cy="150" r="132" stroke="#D8E1CA" stroke-dasharray="3 7"/><path d="M29 247c50 22 173 34 249 1" stroke="#C3D0B0"/><g transform="rotate(10 166 150)"><rect x="88" y="50" width="155" height="206" rx="13" fill="#C6D4AE"/></g><g transform="rotate(-9 164 151)" filter="url(#rizhi-shadow)"><rect x="64" y="35" width="170" height="220" rx="12" fill="#FFFEF7"/><rect x="77" y="50" width="143" height="192" rx="4" fill="url(#rizhi-grid)"/><path d="M90 70h72" stroke="#4D6750" stroke-width="3" stroke-linecap="round"/><path d="M90 81h107" stroke="#BBC6AC" stroke-width="2" stroke-linecap="round"/><rect x="89" y="100" width="113" height="89" rx="5" stroke="#CED8C2"/><path d="M105 169h81M124 177v-60" stroke="#B4C3AA"/><path d="M110 127q32 82 77-9" stroke="#688564" stroke-width="2.5" stroke-linecap="round"/><circle cx="148" cy="157" r="4" fill="#D2AF56"/><path d="M90 209h54M90 220h81" stroke="#C2CDB9" stroke-width="2" stroke-linecap="round"/><path d="m175 206 7 8 16-22" stroke="#A16C45" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"/><path d="M54 59v22M54 59h18M226 211h19v-21M54 211v-22M54 211h18M226 59h19v22" stroke="#698257" stroke-width="2" stroke-linecap="round"/></g><g transform="rotate(26 262 191)"><rect x="252" y="113" width="12" height="130" rx="3" fill="#45654B"/><path d="m252 243 6 18 6-18" fill="#D7BD85"/><path d="m256 254 2 7 2-7" fill="#344F38"/><rect x="252" y="113" width="12" height="14" rx="3" fill="#B2C29B"/><path d="M255 135v95" stroke="#75916F"/></g><g transform="rotate(7 244 77)"><rect x="213" y="55" width="88" height="34" rx="17" fill="#E7D891"/><circle cx="231" cy="72" r="7" stroke="#68734C"/><path d="m228 72 2 2 4-5" stroke="#68734C" stroke-linecap="round"/><text x="245" y="76" fill="#54623D" font-family="sans-serif" font-size="10">一点进步</text></g><path d="m49 99 4-10 4 10 10 4-10 4-4 10-4-10-10-4z" fill="#A0B67C"/><circle cx="267" cy="33" r="4" fill="#C6B772"/><circle cx="43" cy="215" r="3" fill="#B2C391"/><path d="m289 228 3-7 3 7 7 3-7 3-3 7-3-7-7-3z" fill="#A2B789"/></svg>';
};
