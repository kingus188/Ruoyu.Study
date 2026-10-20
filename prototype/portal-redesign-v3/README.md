# Ruoyu · Rizhi / 若愚 · 日知

A standalone, mobile-first interactive prototype for the student, teacher and assistant portals.

- [Open the prototype](index.html)
- [Student](parent.html) · [Teacher](teacher.html) · [Assistant](assistant.html)
- [Design, scope and implementation evidence](design-and-scope.md)
- [Running and verification](verification.md)

Open `index.html` directly in a browser, or serve this repository with the command in the verification guide. No installation or build is required. All data and mutations are simulated in page memory; refresh resets the demonstration. The fixed demonstration date is **2026-10-17**, independent of the current date.

The [K3 source](../portal-KimiK3-prototype/) and [earlier v2 prototype](../portal-redesign-v2/) remain available. Production applications are unchanged.

Students land on [错题](parent.html#/mistakes): photograph mistakes at the top, follow 处理中 below and read confirmed mistakes after it; there is no separate 记录 tab. Student navigation also includes [AI tutoring](parent.html#/tutor): a local conversation that is full-screen on phones, like vocabulary study, and stays in the page beside the rail on desktop, with one image button, a typing indicator and a streamed fixed answer. It is a requested design demonstration, not a production capability. See the scope and verification guides above.

The “原型” menu also opens [phrase fill review](parent.html?phrase=1#/vocab/today). Each word stays together, with one word per row when height permits; a shorter visual viewport packs whole words while keeping the current blank and bottom actions reachable. The five local examples include a three-word phrase, a five-word phrase, an apostrophe, a long word and a single-word regression. No explanatory question labels are shown.
