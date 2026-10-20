/* Mirrored in both self-contained prototype asset folders; no service or storage access. */
(function () {
  'use strict';
  var mounted = new WeakMap();
  function groups(pattern, render) {
    var words = [], word = [], blank = 0;
    pattern.forEach(function (character, position) {
      if (character !== null && /^\s$/u.test(character)) { word = []; return; }
      if (!word.length) words.push(word);
      word.push({ character: character, position: position, blank: character === null ? blank++ : -1 });
    });
    return words.map(function (word, index) {
      return '<span data-fill-word role="group" aria-label="第 ' + (index + 1) + ' 个词">' + word.map(function (slot) { return render(slot, index); }).join('') + '</span>';
    }).join('');
  }
  function dispose(host) { var cleanup = host && mounted.get(host); if (cleanup) { cleanup(); mounted.delete(host); } }
  function mount(host, frame) {
    dispose(host);
    var main = host.querySelector('[data-fill-main]'), content = host.querySelector('[data-fill-content]'), row = host.querySelector('[data-fill-words]');
    if (!main || !row) return;
    var parent = host.parentElement, viewport = window.visualViewport;
    // A desktop in-page session stays where it is; only full-screen layers follow the visual viewport.
    var inline = host.classList.contains('is-inline');
    if (!inline) document.body.appendChild(host);
    host.setAttribute('data-fill-layout', '');
    function reveal() {
      if (!host.isConnected || !row.contains(document.activeElement)) return;
      var bounds = main.getBoundingClientRect(), active = document.activeElement.getBoundingClientRect();
      if (active.top < bounds.top + 4) main.scrollTop -= bounds.top + 4 - active.top;
      else if (active.bottom > bounds.bottom - 4) main.scrollTop += active.bottom - bounds.bottom + 4;
    }
    function fit() {
      if (!host.isConnected || !row.clientWidth) return;
      var words = Array.from(row.children), longest = Math.max.apply(Math, [1].concat(words.map(function (word) { return word.children.length; })));
      var cell = Math.min(30, (row.clientWidth - (longest - 1) * 3 - 4) / longest);
      row.style.setProperty('--fill-cell', cell + 'px'); row.style.setProperty('--fill-size', Math.min(28, cell * 1.45) + 'px');
      var style = getComputedStyle(main), other = content.getBoundingClientRect().height - row.getBoundingClientRect().height;
      var available = main.clientHeight - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom) - other;
      var height = words.reduce(function (sum, word) { return sum + word.getBoundingClientRect().height; }, 0) + Math.max(0, words.length - 1) * 16;
      row.classList.toggle('fill-stacked', words.length > 1 && height + 4 <= available);
      reveal();
    }
    function sync() {
      if (!host.isConnected) return;
      if (inline) { fit(); return; }
      var top = viewport ? viewport.offsetTop : 0, height = viewport ? viewport.height : innerHeight;
      var left = 0, width = document.documentElement.clientWidth;
      if (frame && frame.isConnected) {
        var bounds = frame.getBoundingClientRect(), bottom = Math.min(top + height, bounds.bottom);
        top = Math.max(top, bounds.top); height = Math.max(1, bottom - top); left = bounds.left; width = bounds.width;
      }
      Object.assign(host.style, { top: top + 'px', bottom: 'auto', height: height + 'px', left: left + 'px', right: 'auto', width: width + 'px' });
      host.toggleAttribute('data-compact-fill', height <= 600);
      fit();
    }
    var observer = new ResizeObserver(fit);
    observer.observe(main); if (frame) observer.observe(frame);
    row.addEventListener('focusin', reveal);
    window.addEventListener('resize', sync);
    if (viewport) { viewport.addEventListener('resize', sync); viewport.addEventListener('scroll', sync); }
    mounted.set(host, function () {
      observer.disconnect(); row.removeEventListener('focusin', reveal); window.removeEventListener('resize', sync);
      if (viewport) { viewport.removeEventListener('resize', sync); viewport.removeEventListener('scroll', sync); }
      host.removeAttribute('data-fill-layout'); host.removeAttribute('data-compact-fill');
      if (!inline) ['top', 'bottom', 'height', 'left', 'right', 'width'].forEach(function (key) { host.style.removeProperty(key); });
      if (!inline && parent && parent.isConnected && host.isConnected) parent.appendChild(host);
    });
    sync();
  }
  function bind(inputs, commit, submit, current) {
    var composing = false;
    function alive() { return current() && inputs.every(function (input) { return input.isConnected && !input.disabled; }); }
    function focus(index) { var input = inputs[index]; if (input) { input.focus({ preventScroll: true }); input.select(); } }
    function sync() { commit(inputs.map(function (input) { return input.value; }), composing); }
    function write(input, index) {
      if (!alive() || composing) return;
      input.value = Array.from(input.value).find(function (letter) { return /^\p{L}$/u.test(letter); }) || '';
      sync(); if (input.value) focus(index + 1);
    }
    inputs.forEach(function (input, index) {
      input.oninput = function (event) { if (!event.isComposing) write(input, index); };
      input.addEventListener('compositionstart', function () { if (alive()) { composing = true; sync(); } });
      input.addEventListener('compositionend', function () { if (alive()) { composing = false; write(input, index); } });
      input.onkeydown = function (event) {
        if (!alive() || composing || event.isComposing || event.keyCode === 229) return;
        if (event.key === 'Backspace' && !input.value && index > 0) { event.preventDefault(); inputs[index - 1].value = ''; sync(); focus(index - 1); }
        if (event.key === 'Enter') { event.preventDefault(); event.stopPropagation(); if (!event.repeat && inputs.every(function (box) { return /^\p{L}$/u.test(box.value); })) submit(); }
      };
      input.onpaste = function (event) {
        event.preventDefault(); if (!alive() || composing) return;
        var letters = Array.from(event.clipboardData.getData('text')).filter(function (letter) { return /^\p{L}$/u.test(letter); });
        letters.slice(0, inputs.length - index).forEach(function (letter, offset) { inputs[index + offset].value = letter; });
        sync(); focus(Math.min(inputs.length - 1, index + letters.length));
      };
    });
    sync(); queueMicrotask(function () { if (alive()) focus(0); });
  }
  var examples = [
    { prompt: '期待；盼望', word: 'look forward to', blanks: [1, 2, 6, 8, 10, 14] },
    { prompt: '事实上', word: 'as a matter of fact', blanks: [1, 6, 8, 13, 16, 18] },
    { prompt: '别放弃', word: "don't give up", blanks: [1, 7, 9, 12] },
    { prompt: '环保的', word: 'environmentally friendly', blanks: [1, 3, 5, 8, 13, 17, 19, 22] },
    { prompt: '图书馆；藏书', word: 'library', blanks: [0, 4] }
  ].map(function (example) {
    return Object.assign({ direction: 'FillLetters', kind: 'Review', phraseDemo: true, pattern: Array.from(example.word).map(function (letter, position) { return example.blanks.includes(position) ? null : letter; }) }, example);
  });
  window.PrototypePhrase = { groups: groups, mount: mount, dispose: dispose, bind: bind, examples: examples };
})();
