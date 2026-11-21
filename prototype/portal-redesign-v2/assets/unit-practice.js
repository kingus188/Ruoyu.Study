// Standalone fixtures for the spelling design review. Each tuple is one meaning target.
function createUnitPractice(currentStudent, vocabulary, notebook) {
  'use strict';
  const samples = {
    b1u1: [['activity','n.','活动'],['wonderful','adj.','精彩的；绝妙的'],['decide','v.','决定'],['bicycle','n.','自行车'],['below','prep.','在……下面'],['enough','adv.','足够地']],
    b1u2: [['hardly','adv.','几乎不'],['usually','adv.','通常'],['health','n.','健康'],['coffee','n.','咖啡']],
    b1u3: [['outgoing','adj.','外向的'],['quietly','adv.','轻声地'],['both','pron.','两个都'],['fantastic','adj.','精彩的；绝妙的']],
    b1u4: [['theater','n.','剧场'],['seat','n.','座位'],['screen','n.','屏幕']],
    b1u5: [['news','n.','新闻'],['hope','v.','希望'],['plan','v.','计划']],
    b1u6: [['pilot','n.','飞行员'],['engineer','n.','工程师'],['cook','n.','厨师']],
    b2u1: [['achieve','v.','实现'],['depend on','phr.','依靠']], b2u2: [['journey','n.','旅程'],['knowledge','n.','知识']], b2u3: [['patient','adj.','有耐心的'],['nearly','adv.','几乎']],
    b3u1: [['private','adj.','私人的'],['conversation','n.','谈话']], b3u2: [['appear','v.','出现'],['stage','n.','舞台']], b3u3: [['shore','n.','岸'],['storm','n.','暴风雨']],
    b4u1: [['polite','adj.','有礼貌的'],['helpful','adj.','乐于助人的']], b4u2: [['Monday','n.','星期一'],['weekend','n.','周末']], b4u3: [['salad','n.','沙拉'],['fresh','adj.','新鲜的']], b4u4: [['sing','v.','唱歌'],['dance','v.','跳舞']],
    b5u1: [['classroom','n.','教室'],['breakfast','n.','早餐']], b5u2: [['family','n.','家庭'],['friend','n.','朋友']]
  };
  const states = new Map();
  const esc = RY.esc, icon = RY.icon;
  const books = () => vocabulary().catalog;
  const state = () => {
    const id = currentStudent().id;
    if (!states.has(id)) states.set(id, {book: books()[0].id, selected: '', session: null, page: 'pick'});
    return states.get(id);
  };
  const book = id => books().find(b => b.id === id);
  const label = (b, id) => 'Unit ' + (b.units.findIndex(u => u.id === id) + 1);
  const button = (act, caption, cls = 'practice-primary', disabled = false) =>
    '<button type="button" data-up="' + act + '" class="' + cls + '"' + (disabled ? ' disabled' : '') + '>' + caption + '</button>';
  const arrow = icon('arrowRight', 18);
  const num = value => String(value).padStart(2, '0');
  const remaining = s => [...s.misses].filter(i => !s.corrected.has(i));
  const done = s => s.index >= s.items.length && !s.feedback;
  const entry = () => '<button class="practice-entry" data-act="vocab-tab" data-sub="practice"><span>' + icon('bookOpen', 23) + '</span><strong>单元突击<small>自选教材单元，练习英文拼写</small></strong>' + icon('chevronRight', 18) + '</button>';
  function cover(b, switchable) {
    return '<div class="practice-cover"><span class="practice-ribbon" aria-hidden="true"></span><span class="practice-cover-label">' + icon('bookOpen', 15) + ' 练习教材</span><strong>' + esc(b.title) + '</strong><div class="practice-cover-meta">' + esc(b.publisher) + ' · ' + b.units.length + ' 个单元</div>' +
      (switchable ? '<label class="practice-switch">换教材 ' + icon('chevronDown', 14) + '<select aria-label="更换教材">' + books().map(x => '<option value="' + x.id + '"' + (x === b ? ' selected' : '') + '>' + esc(x.title) + '</option>').join('') + '</select></label>' : '') + '</div>';
  }
  function picker(st) {
    const b = book(st.book), s = st.session;
    const resume = s ? button('resume','<span><b>' + (done(s) ? '查看最近练习' : '继续上次练习') + '</b><small>' + esc(book(s.book).title) + ' · ' + label(book(s.book), s.unit) + ' · ' + s.index + '/' + s.items.length + ' 题</small></span>' + arrow, 'practice-resume') : '';
    const rows = b.units.map((u, i) => {
      const checked = st.selected === u.id;
      return '<label class="practice-row"><span class="practice-row-no"><small>UNIT</small>' + num(i+1) + '</span><span class="practice-row-name"><b>' + esc(u.title.replace(/^Unit [0-9]+\s*/i,'')) + '</b></span><input type="radio" name="practice-unit" value="' + u.id + '"' + (checked ? ' checked' : '') + '><span class="practice-check" aria-hidden="true">' + icon('check',14) + '</span></label>';
    }).join('');
    return ['<div class="practice-heading"><h1>单元突击</h1><p>选择一个单元，看中文练英文拼写。</p></div>' + resume + cover(b,true) + '<div class="practice-section"><h2>选择单元</h2><span>全部答完后看小结</span></div><div class="practice-rows">' + rows + '</div>',
      '<div class="practice-selection">' + (st.selected ? '<span>本次练习</span><b>' + label(b,st.selected) + '</b>' : '<span>请选择一个单元</span>') + '</div>' + button('start','开始练习 ' + arrow, 'practice-primary', !st.selected)];
  }
  function isAnswering() {
    const st = state();
    return st.page === 'session' && st.session && !done(st.session);
  }
  function question(studyHeader, frame) {
    const s = state().session, b = book(s.book);
    const pos = s.feedback ? s.index - 1 : s.index;
    const target = s.targets[s.items[pos]];
    const [word, part, meaning] = target;
    const mode = s.round === 1 ? '单元突击' : '错词重练';
    const head = studyHeader({label:mode + ' · ' + label(b,s.unit), done:s.index, total:s.items.length},
      'data-up="back" aria-label="退出单元突击"');
    const prompt = '<div class="study-dir">' + esc([label(b,s.unit), part].filter(Boolean).join(' · ')) +
      '</div><div class="prompt-word prompt-word--zh">' + esc(meaning) + '</div>';
    const feedback = s.feedback;
    const input = '<form id="practice-answer-form"><input id="practice-answer" aria-label="英文拼写" ' +
      'autocomplete="off" autocorrect="off" autocapitalize="none" spellcheck="false" enterkeyhint="done" ' +
      'placeholder="' + (feedback ? '不认识' : '输入完整英文') + '" lang="en"' + (feedback ? ' disabled class="' + (feedback.correct ? 'ok' : 'bad') +
      '" value="' + esc(feedback.answer || '') + '"' : ' value="' + esc(s.draft || '') + '"' ) + '></form>';
    const scored = feedback ? '<div class="study-answer" role="status">' + icon('check', 16) +
      '<span>' + (feedback.correct ? '拼写正确' : '正确拼写') + '</span><b lang="en">' + esc(word) + '</b></div>' : '';
    const next = s.index === s.items.length ? '查看小结' : '下一题';
    const actions = feedback ? button('advance',next,'btn btn--primary study-btn') :
      button('unknown','不认识','btn btn--quiet study-btn study-btn--half') +
      '<button type="submit" class="btn btn--primary study-btn study-btn--half" form="practice-answer-form"' + (s.draft?.trim() ? '' : ' disabled') + '>提交</button>';
    return frame(head, s.round + '-' + pos, ' study-main--fill', prompt, input + scored, actions, 'Enter 提交 / 下一题');
  }
  const inNotebook = ([word,,meaning]) => notebook().some(it => it.status !== 'rejected' && it.word === word && it.meaning === meaning);
  function result(s) {
    const b = book(s.book), pool = s.targets, outstanding = remaining(s);
    const misses = [...s.misses].map(i => {
      const term = pool[i];
      const [word,pos,meaning] = term, added = inNotebook(term);
      return '<div class="practice-mistake"><div><b lang="en">' + esc(word) + '</b><small>' + esc(pos + ' ' + meaning) + (s.corrected.has(i) ? ' · 已订正' : '') + '</small></div>' + button('add-' + i,added ? '已加入' : '+ 生词本','practice-add',added) + '</div>';
    }).join('');
    return ['<div class="practice-heading"><h1>' + (s.round === 1 ? '本次复习小结' : '订正小结') + '</h1><p>' + esc(b.title) + ' · ' + label(b,s.unit) + '</p></div><section class="practice-score practice-cover"><span class="practice-ribbon" aria-hidden="true"></span><span class="practice-cover-label">' + icon('checkCircle',16) + ' 首轮答对</span><div><b>' + (pool.length-s.misses.size) + '</b><em> / ' + pool.length + ' 题</em></div><span class="practice-score-line"></span><small>已订正 ' + s.corrected.size + ' 题　·　待订正 ' + outstanding.length + ' 题</small></section>' +
      '<div class="practice-section"><h2>首轮错词</h2><span>' + s.misses.size + ' 个词义</span></div>' + (misses ? '<div class="practice-rows">' + misses + '</div>' : '<p class="practice-perfect">' + icon('checkCircle',18) + ' 本次复习首轮全部答对。</p>'),
      (outstanding.length ? button('retry','重练 ' + outstanding.length + ' 道错题 ' + arrow) : '') + button('pick','返回选单元',outstanding.length ? 'practice-secondary' : 'practice-primary')];
  }
  function render() {
    const st = state(), choosing = st.page === 'pick', s = st.session;
    if (isAnswering()) return '';
    const [body,foot] = choosing ? picker(st) : result(s);
    return '<section class="up" aria-label="单元突击"><header class="practice-bar">' + button('back',icon('arrowLeft',19) + (choosing ? ' 背单词' : ' 选单元'),'practice-back') + '<span>' + (choosing ? '日常练习' : '单元突击') + '</span></header><div class="practice-scroll"><div class="practice-content">' + body + '</div></div><div class="practice-foot"><div class="practice-actions">' + foot + '</div></div></section>';
  }
  function start(st) {
    const targets = samples[st.selected];
    st.session = {book:st.book, unit:st.selected, targets, round:1, items:targets.map((_,i) => i),
      index:0, feedback:null, misses:new Set(), corrected:new Set()};
    st.page = 'session';
  }
  function submit(s, answer) {
    if (s.feedback || done(s)) return;
    const i = s.items[s.index], correct = answer !== null && answer.trim().toLowerCase() === s.targets[i][0].toLowerCase();
    if (!correct) s.misses.add(i);
    if (correct && s.round > 1) s.corrected.add(i);
    s.draft = '';
    s.index++;
    s.feedback = {correct, answer};
  }
  function confirmStart(root, next, proceed) {
    const dialog = document.createElement('dialog');
    dialog.className = 'practice-dialog';
    dialog.setAttribute('aria-labelledby','practice-confirm-title');
    dialog.innerHTML = '<h2 id="practice-confirm-title">开始 ' + next + '？</h2><p>开始新的复习会替换上一次的答题和订正记录。</p><form method="dialog"><button class="practice-secondary" value="cancel" autofocus>留在这里</button><button class="practice-primary" value="start">开始新一轮</button></form>';
    root.append(dialog);
    dialog.addEventListener('close', () => {dialog.remove(); if (dialog.returnValue === 'start') proceed();}, {once:true});
    dialog.showModal();
  }
  let viewportEvents;
  function bind(view, studyHost) {
    if (viewportEvents) viewportEvents.abort();
    const focusLayer = studyHost?.classList.contains('study--practice') ? studyHost : null;
    const root = focusLayer || view.querySelector('.up');
    if (!root) { state().page = 'pick'; return; }
    const st = state();
    const redraw = () => RY.refresh(false);
    root.onchange = e => {
      if (e.target.matches('select')) { st.book = e.target.value; st.selected = ''; redraw(); }
      if (!e.target.matches('input[type=radio]')) return;
      st.selected = e.target.value;
      root.querySelector('.practice-actions').innerHTML = picker(st)[1];
    };
    root.oninput = e => {
      if (e.target.id !== 'practice-answer') return;
      st.session.draft = e.target.value;
      root.querySelector('[form="practice-answer-form"]').disabled = !e.target.value.trim();
    };
    if (focusLayer) {
      const field = root.querySelector('#practice-answer');
      if (!field.disabled) field.focus({preventScroll:true});
      else root.querySelector('[data-up="advance"]').focus({preventScroll:true});
      root.onkeydown = e => {
        if (e.isComposing || e.keyCode === 229) return;
        if (e.key === 'Escape') { e.preventDefault(); root.querySelector('[data-up="back"]').click(); }
      };
    }
    root.onsubmit = e => {
      if (e.target.id !== 'practice-answer-form') return;
      e.preventDefault();
      const answer = root.querySelector('#practice-answer').value.trim();
      if (answer) { submit(st.session, answer); redraw(); }
    };
    root.onclick = e => {
      const action = e.target.closest('[data-up]')?.dataset.up;
      if (!action) return;
      const s = st.session;
      if (action === 'back' && st.page === 'pick') { RY.go('vocab','today'); return; }
      if (action === 'back' || action === 'pick') { st.page = 'pick'; if (s) s.draft = ''; }
      if (action === 'resume') st.page = 'session';
      if (action === 'start') {
        if (!st.selected) return;
        const proceed = () => { start(st); redraw(); };
        if (s) confirmStart(root,label(book(st.book),st.selected),proceed); else proceed();
        return;
      }
      if (action === 'unknown') submit(s,null);
      if (action === 'advance') s.feedback = null;
      if (action === 'retry') {
        s.items = remaining(s); s.round++; s.index = 0; s.feedback = null;
      }
      if (action.startsWith('add-')) {
        const target = s.targets[Number(action.slice(4))];
        const [word,pos,meaning] = target;
        if (!inNotebook(target)) notebook().unshift({word,pos,meaning,status:'ready',by:'student',learned:false});
      }
      redraw();
    };
    function fit() {
      const vp = window.visualViewport;
      if (!vp) return;
      root.classList.toggle('compact', vp.height < 560);
      root.style.setProperty('--practice-height',vp.height + 'px');
      root.style.setProperty('--practice-offset',vp.offsetTop + 'px');
    }
    fit();
    if (window.visualViewport) {
      viewportEvents = new AbortController();
      for (const event of ['resize','scroll']) {
        window.visualViewport.addEventListener(event, fit, {signal:viewportEvents.signal});
      }
    }
  }
  return {entry,render,bind,isAnswering,question};
}
