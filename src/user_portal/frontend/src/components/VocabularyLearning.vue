<template>
  <section class="learning" :aria-label="screening ? '单词筛查' : '每日词汇学习'">
    <div v-if="!screening && !studentId" class="card empty">
      <h2>每日学习</h2>
      <p>登录并选择学生后开始学习。</p>
      <button v-if="!isLoggedIn" class="primary" @click="showLogin()">登录</button><button v-else class="primary" @click="openStudentSelector()">选择学生</button>
    </div>
    <template v-else>
      <div v-if="!screening" class="today" :class="{ 'is-replaced': focusOpen && desktop }" :inert="focusOpen">
        <div ref="tasks" class="daily-tasks">
          <RizhiLandscape v-if="rizhi" class="rizhi-scene" :sun-x="(!today || dailyProgress.total) && !noPlan ? 600 : 720" :sun-y="noPlan ? 60 : 78" />
          <div v-if="today && !noPlan" class="card progress">
            <div class="card-head">
              <span class="card-icon card-icon--book" aria-hidden="true"></span>
              <div class="card-title"><h2>今日任务</h2><small v-if="taskDate" class="card-date">{{ taskDate }}</small></div>
              <span v-if="dailyProgress.total" class="card-percent" :style="{ '--pct': percent(dailyProgress.done, dailyProgress.total) }" aria-hidden="true">{{ displayPercent(dailyProgress.done, dailyProgress.total) }}<small>%</small></span>
            </div>
            <p v-if="teacherAdjusted" class="teacher-note ip-note" data-tone="brand">老师在 {{ teacherAdjusted }}调整了你的计划</p>
            <div v-if="dailyProgress.total" class="meter">
              <div class="meter-label"><span>今日学习进度</span><b>{{ dailyProgress.done }} / {{ dailyProgress.total }}</b></div>
              <div class="bar"><i :style="{ width: percent(dailyProgress.done, dailyProgress.total) + '%' }"></i></div>
              <p class="hint">新词 {{ newWordProgress.total }} 个 · 复习 {{ reviewRequired }} 个<template v-if="wordsRepeat">，<span class="phrase">每个词会练几题</span></template></p>
            </div>
            <div v-if="today.dayCompleted" class="day-done">
              <p class="checkin done"><span aria-hidden="true">✓</span>今天已打卡</p>
              <!-- Short phones have room for the brief part only, beside the check-in. -->
              <p v-if="dailyAvailable" class="hint" data-brief><span class="detail">目标已达成，</span>还有词没学完<span class="detail">，可以接着学。</span></p>
              <p v-if="!entries.length" class="hint">今天的任务都做完了，明天再来。</p>
              <p v-if="canStartExtra && resumesExtra" class="hint" :data-brief="!dailyAvailable || undefined">上次复习到 {{ today.extraReviewBatch!.completed }} / {{ today.extraReviewBatch!.required }}<span class="detail">，可以接着做完。</span></p>
              <p v-else-if="canStartExtra" class="hint">{{ dailyAvailable ? '' : '今天的任务都做完了。' }}再来一组，最多可复习 {{ today.extraReviewBatchSize }} 个词。</p>
            </div>
            <p v-else-if="dailyAvailable && !teacherAdjusted" class="hint">完成今日任务后，还可以再来一组复习。</p>
            <div v-else-if="noTaskToday" class="expand-prompt ip-note" data-tone="brand" role="status">
              <p v-if="today.learning">今天暂无任务。可以在「学习计划」追加词书或单元，明天继续学习。</p>
              <p v-else>计划范围内的新词已经学完，今天也没有范围内的到期复习。可以在「学习计划」追加词书或单元。</p>
            </div>
          </div>
          <!-- First read, and its failure: the card keeps its title and proportions, so nothing jumps when the numbers arrive. -->
          <div v-if="!today && !noPlan" class="card progress" :class="{ 'is-waiting': busy }" :aria-hidden="busy || undefined">
            <div class="card-head">
              <span class="card-icon card-icon--book" aria-hidden="true"></span>
              <div class="card-title"><h2>今日任务</h2><small v-if="busy" class="card-date"><i class="ip-bone" style="--w: 84px; --h: 10px"></i></small></div>
              <span v-if="busy" class="card-percent"><i class="ip-bone" style="--w: 46px; --h: 28px"></i></span>
            </div>
            <div v-if="busy" class="meter">
              <div class="meter-label"><span>今日学习进度</span><i class="ip-bone" style="--w: 38px; --h: 12px"></i></div>
              <div class="bar"></div>
              <i class="ip-bone" style="--w: 116px; --h: 10px"></i>
            </div>
            <p v-if="busy" class="hint"><i class="ip-bone" style="--w: 200px; --h: 10px"></i></p>
          </div>
          <div v-if="noPlan" class="card progress free-review">
            <div class="card-head">
              <span class="card-icon card-icon--review" aria-hidden="true"></span>
              <div class="card-title"><h2>自由复习</h2></div>
            </div>
            <template v-if="reviews?.allDue">
              <p>还没有背单词计划。可以先复习以前学过、现在该复习的词，也可以设置词书，每天学新词。</p>
              <p class="due-count"><b>{{ reviews.allDue }}</b>个词到了复习时间</p>
              <p class="hint">自由复习不计入计划进度，也不算打卡。</p>
            </template>
            <p v-else-if="reviews">还没有背单词计划，也暂无到期复习。设置词书后，每天会安排新词和复习。</p>
            <p v-else>还没有背单词计划。设置词书后，每天会安排新词和复习。</p>
          </div>
          <template v-if="!studying">
            <p v-if="error" class="ip-alert" role="alert">{{ error }} <button :disabled="loading" @click="retryToday">重试</button></p>
            <p v-if="notice" class="message" role="status">{{ notice }}</p>
            <!-- A background re-read stays silent: its line would push the actions down every minute. -->
            <p v-if="busy" class="loading ip-loading ip-loading--center" :class="{ 'is-spoken': !today && !noPlan }" role="status">正在读取…</p>
          </template>
          <div v-if="entries.length" class="modes-row">
            <button v-for="entry in entries" :key="entry.id" type="button" :disabled="busy" :data-recommended="entry.main || undefined" @click="entry.run()">{{ entry.label }}</button>
          </div>
        </div>
        <VocabularyCheckIns :refresh-key="checkInRefreshKey" />
        <button ref="practiceEntry" type="button" class="practice-entry" @click="practice.open">
          <span class="practice-book" aria-hidden="true"><i></i></span>
          <span class="entry-copy"><span class="entry-kicker" aria-hidden="true">UNIT SPRINT</span><strong>单元突击</strong><small><span class="phrase">选一个教材单元，</span><span class="phrase">集中练习</span></small></span>
          <span class="entry-arrow" aria-hidden="true"></span>
        </button>
      </div>
      <!-- Phones and tablets: keep the fixed layer outside PortalShell's scrolling/clipping containers on iOS.
           Desktop: study in place of today's tasks, keeping the portal navigation. -->
      <Teleport to="body" :disabled="desktop">
        <!-- Fill questions size the layer to the visual viewport, whose resize/scroll events arrive after the
             browser has already moved it for the keyboard. This backdrop keeps the page underneath hidden and
             untouchable during that lag. -->
        <div v-if="focusOpen && !desktop" class="study-backdrop" aria-hidden="true"></div>
        <component :is="screening && !desktop ? 'dialog' : 'div'" v-if="focusOpen" ref="layer" @cancel.prevent="exitFocus" class="study" :class="{ 'is-inline': desktop }" :data-compact-fill="compactFill || undefined" :data-one-row="oneRowFill || undefined" :data-prompt-fixed="compactFill && !qResult || undefined" :data-tight="tightFill || undefined" :role="desktop ? 'region' : 'dialog'" :aria-modal="desktop ? undefined : 'true'" :aria-label="screening ? '单词筛查答题' : practice.page === 'closed' ? '背单词' : '单元突击'" :aria-describedby="q && qVisible ? 'study-question' : undefined" tabindex="-1" :style="layerStyle">
          <UnitPracticePanel v-if="practice.page === 'pick' || practice.page === 'summary'" :p="practice" :daily="practiceDaily" />
          <template v-else>
          <header class="study-head">
            <CloseButton variant="quiet" class="study-exit" :aria-label="screening?.reviewing ? '退出复核' : screening ? '退出筛查' : practicing ? '退出单元突击' : '退出背单词'" @click="exitFocus" />
            <div class="study-progress">
              <div v-for="item in focusProgress" :key="item.label" class="study-progress-item">
                <div class="study-progress-text" :class="{ 'screening-progress': screening }">
                  <template v-if="screening"><span>{{ item.label }}</span><span class="screening-book">{{ screening.displayedTask?.bookName }}</span></template>
                  <span v-else>{{ item.label }}</span>
                  <b>{{ 'total' in item ? `${item.done} / ${item.total}` : item.text }}</b>
                </div>
                <div v-if="'total' in item" class="bar" :data-full="item.done >= item.total || undefined"><i :style="{ width: percent(item.done, item.total) + '%' }"></i></div>
              </div>
            </div>
            <button v-if="screening?.active && !screening.reviewing && screening.task?.id === screening.displayedTask?.id" class="secondary switch-book"
              :disabled="screening.busy" @click="screening.pick">更换词书</button>
          </header>
          <!-- A message about a question that stays on screen lies over the card's empty top, so the options never move under a finger. -->
          <div v-if="overlayError" class="study-notice"><p class="ip-alert" role="alert">{{ error }} <button v-if="retryable" :disabled="loading" @click="retry">重试</button></p></div>
          <div v-if="fullSpelling || (q && qVisible)" :key="fullSpelling?.questionId ?? q?.id" ref="questionArea" class="study-main"
            :class="{ fill: fullSpelling || qSpelling, choice: !fullSpelling && !qSpelling, linked: !!link, 'practice-spelling': !!fullSpelling }">
            <div id="study-question" ref="promptBlock" class="study-prompt" :class="{ linked: link, long: longPrompt }">
              <span v-if="kindLabel" class="study-kind" :data-kind="q?.kind">{{ kindLabel }}</span>
              <template v-if="fullSpelling">
                <p class="practice-meta">{{ practice.unitLabel(practice.session!.unitId, practice.session!.bookId) }} · {{ fullSpelling.partOfSpeech || '英文拼写' }}</p>
                <h3 lang="zh" :style="fitText(fullSpelling.meaning ?? '')">{{ fullSpelling.meaning }}</h3>
                <p v-if="fullSpelling.spellingHint" class="practice-hint">拼写提示 <code>{{ fullSpelling.spellingHint }}</code></p>
              </template>
              <!-- Word-family questions draw the relationship: source word → relation → target.
                   Labels stay English until the answer is scored, then gain their Chinese names. -->
              <div v-else-if="q && link" class="link" role="group" :aria-label="link.ask" :data-answered="qResult ? '' : undefined">
                <span class="link-word" lang="en" :style="fitWord(link.source)">{{ link.source }}</span>
                <div class="link-edge">
                  <span v-if="link.tag" class="link-tag" :class="{ answer: q.direction === 'RelationChoice' }"><span lang="en">{{ link.tag.en }}</span><small v-if="qResult && link.tag.zh">{{ link.tag.zh }}</small></span>
                  <span v-else class="link-tag unknown" role="img" aria-label="关系待选择">?</span>
                  <svg width="14" height="16" viewBox="0 0 14 16" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M7 1v13M1.5 8.5 7 14l5.5-5.5" /></svg>
                </div>
                <h3 v-if="q.direction === 'RelationChoice'" class="link-word" lang="en" :style="fitWord(q.prompt)">{{ q.prompt }}</h3>
                <!-- FormFill's target is the letter row below, so its meaning sits just above it. -->
                <p v-else-if="q.direction === 'FormFill'" id="study-meaning" class="link-meaning">{{ link.meaning }}</p>
                <span v-else class="link-slot" :class="{ filled: !!correctOptionText }" :style="fitWord(correctOptionText ?? '')">
                  <small v-if="link.meaning" class="link-slot-meaning">{{ link.meaning }}</small>
                  <span v-if="correctOptionText" lang="en">{{ correctOptionText }}</span>
                  <span v-else role="img" aria-label="待选择的词">?</span>
                </span>
              </div>
              <template v-else-if="q">
                <h3 id="study-meaning" :lang="qShowsTarget ? 'en' : 'zh'" :style="qShowsTarget ? { ...fitWord(q.prompt), ...fitText(q.prompt) } : fitText(q.prompt)">{{ q.prompt }}</h3>
                <p v-if="q.familySource" class="study-dir">来自 <span lang="en">{{ q.familySource.word }}</span> · {{ familyRelationLabel(q.familySource.relationType, q.familySource.direction) }}</p>
              </template>
              <div v-if="qShowsTarget || qResult" class="audio-row">
                <button class="secondary audio" aria-label="播放英音" :aria-disabled="audioLoading === 'en-GB' || undefined" @click="playAudio('en-GB')"><svg class="audio-icon" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 9.5h3.2L12 5.5v13l-4.8-4H4z" /><path d="M15.5 9a4.2 4.2 0 0 1 0 6M18.2 6.4a8 8 0 0 1 0 11.2" /></svg><span>英</span></button>
                <button class="secondary audio" aria-label="播放美音" :aria-disabled="audioLoading === 'en-US' || undefined" @click="playAudio('en-US')"><svg class="audio-icon" width="15" height="15" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.9" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M4 9.5h3.2L12 5.5v13l-4.8-4H4z" /><path d="M15.5 9a4.2 4.2 0 0 1 0 6M18.2 6.4a8 8 0 0 1 0 11.2" /></svg><span>美</span></button>
                <span class="audio-message" aria-live="polite">{{ audioMessage }}</span>
              </div>
              <div v-else class="audio-row reserved" aria-hidden="true"></div>
              <template v-if="qSpelling">
                <div ref="letterRow" class="letter-word" :class="{ phrase: letterGroups.length > 1, stacked: wordsStacked }" role="group" aria-label="填写缺少的字母" :aria-describedby="q?.pattern ? 'study-meaning' : undefined">
                  <span v-for="(group, wordIndex) in letterGroups" :key="group[0]?.position" class="letter-group" lang="en" role="group" :aria-label="`第 ${wordIndex + 1} 个词`">
                    <template v-for="slot in group" :key="slot.position">
                      <span v-if="slot.character !== null" class="visible-letter" :class="{ punctuation: !/^\p{L}$/u.test(slot.character) }">{{ slot.character }}</span>
                      <input v-else :ref="element => setLetterInput(slot.blank, element)" :value="qLetters[slot.blank]"
                        class="letter-input" :class="[letterMark(slot.blank, slot.position), { filled: !!qLetters[slot.blank] }]" :aria-label="blankLabel(wordIndex, group, slot)"
                        :disabled="qBusy || !!qResult || qLocked" autocomplete="off" autocapitalize="off" autocorrect="off"
                        :spellcheck="false" inputmode="text" enterkeyhint="done"
                        @input="inputLetter($event, slot.blank, slot.owner)" @paste="pasteLetters($event, slot.blank, slot.owner)"
                        @keydown="letterKeydown($event, slot.blank, slot.owner)" @compositionstart="startComposition(slot.owner)" @compositionend="endComposition($event, slot.blank, slot.owner)" />
                    </template>
                  </span>
                </div>
                <p v-if="qResult && showsCorrectWord" class="correct-word">正确单词：<strong lang="en">{{ qResult.correctWord }}</strong></p>
                <p v-else class="correct-word typing-hint" :class="{ reserved: !typingHint }" role="status">{{ typingHint }}</p>
              </template>
            </div>
            <template v-if="fullSpelling">
              <input ref="practiceInput" v-model="practice.draft" class="practice-input" :class="{ wrong:practice.feedback?.correct === false, correct:practice.feedback?.correct }"
                :disabled="!!practice.feedback || practice.busy || !!practice.retryAction" aria-label="英文拼写" lang="en" :placeholder="practice.feedback ? '不认识' : '输入完整英文'"
                autocapitalize="none" autocomplete="off" autocorrect="off" :spellcheck="false" enterkeyhint="done"
                @keydown.enter="submitPracticeKey" />
              <p v-if="practice.feedback" class="practice-scored" role="status">{{ practice.feedback.correct ? '拼写正确' : '正确拼写' }} <b lang="en">{{ practice.feedback.target.word }}</b></p>
              <p v-else class="practice-scored reserved" aria-hidden="true"></p>
            </template>
            <div v-else-if="q && !qSpelling" class="options">
              <button v-for="(option, index) in q.options" :key="option.optionId" :disabled="qBusy || !!qResult || qLocked"
                :lang="q.direction === 'EnglishToChinese' ? undefined : 'en'" :class="optionMark(option.optionId)"
                @click="choose(option.optionId)"><span class="key" aria-hidden="true">{{ index + 1 }}</span><span v-if="q.direction === 'RelationChoice'" class="text">{{ familyRelationEnglish(option.text) }}<small v-if="qResult" class="text-zh" lang="zh">{{ familyRelationLabel(option.text) }}</small></span><span v-else class="text">{{ option.text }}</span><span v-if="optionMark(option.optionId) === 'correct'" class="mark" role="img" aria-label="正确答案"><svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg></span><span v-else-if="optionMark(option.optionId) === 'wrong'" class="mark" role="img" aria-label="你的选择"><svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3.2" stroke-linecap="round" aria-hidden="true"><path d="m6 6 12 12M18 6 6 18" /></svg></span><span v-else-if="qBusy && optionMark(option.optionId) === 'selected'" class="mark checking" aria-hidden="true"></span></button>
            </div>
          </div>
          <div v-else-if="finished" class="study-main done">
            <div class="study-done">
              <div v-if="unavailableFinish || !answered" class="done-mark" :data-unavailable="unavailableFinish || undefined" aria-hidden="true">
                <svg v-if="unavailableFinish" width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2" stroke-linecap="round" aria-hidden="true"><path d="M12 7v6.5M12 17.2v.1" /></svg>
                <svg v-else width="30" height="30" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m5 12.5 4.5 4.5L19 7.5" /></svg>
              </div>
              <div v-else class="done-ring" :style="{ '--accuracy': accuracy }" role="img" :aria-label="`本轮正确率 ${accuracy}%`">
                <svg viewBox="0 0 120 120" aria-hidden="true"><circle class="done-ring-track" cx="60" cy="60" r="52" /><circle v-if="accuracy > 0" class="done-ring-value" cx="60" cy="60" r="52" pathLength="100" /></svg>
                <span class="done-ring-text" aria-hidden="true"><b>{{ accuracy }}</b><small>%</small><em>正确率</em></span>
              </div>
              <h2 ref="summaryTitle" tabindex="-1">{{ finishedTitle }}</h2>
              <p v-if="finishedDetail" class="done-detail">{{ finishedDetail }}</p>
              <button v-if="finished === 'scope-exhausted' || noPlan && unavailableFinish" class="secondary" @click="openPlans">{{ noPlan ? '去设置词书' : '去追加词书或单元' }}</button>
              <p v-if="finished === 'extra-batch-completed' && extraBatch" class="done-batch">本组已复习 <b>{{ extraBatch.completed }} / {{ extraBatch.required }}</b> 个词</p>
              <dl v-if="answered" class="done-stats">
                <div><dt>本轮作答</dt><dd><b>{{ answered }}</b>题</dd></div>
                <div><dt>答对</dt><dd><b>{{ answeredCorrect }}</b>题</dd></div>
                <div><dt>答错或不认识</dt><dd><b>{{ Math.max(0, answered - answeredCorrect) }}</b>题</dd></div>
              </dl>
              <p v-if="today?.dayCompleted && !noPlan" class="checkin done stamp"><span aria-hidden="true">✓</span>今天已打卡</p>
            </div>
            <section v-if="missedWords.length" class="missed" aria-label="没答对的词">
              <h3>再看一眼没答对的词<small>{{ missedWords.length }} 个</small></h3>
              <ul><li v-for="word in missedWords" :key="word.word"><b lang="en">{{ word.word }}</b><span>{{ word.meaning }}</span></li></ul>
            </section>
          </div>
          <!-- The first question has nothing on screen yet, so its outline holds the place of the card and options. -->
          <div v-else-if="awaitingQuestion" class="study-main choice is-waiting" aria-hidden="true">
            <div class="study-prompt"><i class="ip-bone" style="--w: 180px; --h: 38px"></i><i class="ip-bone" style="--w: 112px; --h: 28px"></i></div>
            <div class="options"><div v-for="width in [44, 58, 36, 50]" :key="width" class="option-bone"><i class="ip-bone" :style="{ '--w': `${width}%`, '--h': '14px' }"></i></div></div>
          </div>
          <div v-else class="study-main">
            <p v-if="!screening && !loading && !error && !notice" class="study-empty">没有可作答的题目，请返回今日。</p>
            <p v-if="!screening && error" class="ip-alert" role="alert">{{ error }} <button :disabled="loading" @click="retry">重试</button></p>
          </div>
          <p class="spoken" aria-live="polite">{{ spokenResult.text }}<span v-if="spokenResult.word" lang="en">{{ spokenResult.word }}</span></p>
          <p class="loading is-spoken" role="status">{{ longWait ? qResult || expired ? '正在读取…' : '正在提交…' : '' }}</p>
          <footer class="study-foot">
            <template v-if="screening">
              <p v-if="screening.error" class="ip-alert is-alone" role="alert">{{ screening.error }} <button @click="screening.retry">重试</button></p>
              <p v-else-if="!q && screening.busy" class="loading ip-loading ip-loading--center" role="status">正在读取下一词…</p>
              <template v-if="q && !screening.error">
                <button v-if="q.options?.length" class="secondary study-btn" :disabled="qBusy || qLocked" @click="screening.answer({ unknown: true })">想不起来</button>
                <template v-else><p>这个词暂时无法生成选择题。</p><button class="secondary study-btn" :disabled="qBusy || qLocked" @click="screening.answer({ skip: true })">跳过此词</button></template>
                <p v-if="q.options?.length" class="study-keys" aria-hidden="true"><span v-for="hint in keyHints('screening', false)" :key="hint.label"><kbd v-for="key in hint.keys" :key="key">{{ key }}</kbd>{{ hint.label }}</span></p>
              </template>
            </template>
            <template v-else-if="practicing">
              <p v-if="practice.error" class="ip-alert" :class="{ 'is-alone': practice.retryAction }" role="alert">{{ practice.error }} <button v-if="practice.retryAction" @click="practice.retryAction()">重试</button></p>
              <!-- As in daily learning, the alert's 重试 takes the place of the buttons. -->
              <template v-if="!practice.retryAction">
              <button v-if="practice.feedback" ref="practiceNext" class="primary study-btn" :class="{ 'is-checking': practice.busy }" :disabled="practice.busy" @keydown.enter="ignoreRepeat" @click="practice.advance">
                {{ practice.session!.roundAnswered + 1 >= practice.session!.roundTotal ? '查看小结' : '下一题' }}
              </button>
              <template v-else>
                <button class="secondary study-btn" :class="{ half: !practiceChoice, 'is-checking': practice.busy && practice.answeredUnknown }" :disabled="practice.busy || composing" @click="practice.answer(true)">不认识</button>
                <button v-if="!practiceChoice" class="primary study-btn half" :class="{ 'is-checking': practice.busy && !practice.answeredUnknown }" :disabled="practice.busy || composing || !practice.canSubmit" @click="practice.answer()">提交</button>
              </template>
              <p v-if="practiceQuestion || fullSpelling" class="study-keys" aria-hidden="true"><span v-for="hint in keyHints(practiceChoice ? 'choice' : 'fill', !!practice.feedback)" :key="hint.label"><kbd v-for="key in hint.keys" :key="key">{{ key }}</kbd>{{ hint.label }}</span></p>
              </template>
            </template>
            <template v-else>
            <p v-if="error && !overlayError && (finished || question && questionVisible)" class="ip-alert" :class="{ 'is-alone': submitFailed || nextFailed }" role="alert">{{ error }} <button :disabled="loading" @click="retry">重试</button></p>
            <p v-if="notice" class="message" role="status">{{ notice }}</p>
            <p v-if="loading && !(question && questionVisible)" class="loading ip-loading ip-loading--center" role="status">正在读取…</p>
            <template v-if="question && questionVisible">
              <button v-if="(result || expired) && !nextFailed" ref="nextButton" key="next" :disabled="busy || (noPlan && !reviews)" class="primary study-btn" :class="{ 'is-checking': busy }" @keydown.enter="ignoreRepeat" @click="next()">{{ roundOver ? '查看小结' : maybeLast ? '继续' : '下一题' }}</button>
              <!-- A failed submission or next step leaves one thing to do, so the alert's 重试 takes the place of the buttons. -->
              <template v-else-if="!submitFailed && !nextFailed">
                <button key="unknown" :disabled="busy || expired || answerLocked || composing" class="secondary study-btn" :class="{ half: isSpelling, 'is-checking': busy && gaveUp }" @click="answer(null)">不认识</button>
                <button v-if="isSpelling" key="submit" class="primary study-btn half" :class="{ 'is-checking': busy && !gaveUp }"
                  :disabled="!canSubmitLetters || composing || busy || expired || answerLocked" @click="submitLetters">提交</button>
              </template>
              <p v-if="!submitFailed && !nextFailed && !overlayError" class="study-keys" aria-hidden="true"><span v-for="hint in keyHints(isSpelling ? 'fill' : 'choice', !!result || expired)" :key="hint.label"><kbd v-for="key in hint.keys" :key="key">{{ key }}</kbd>{{ hint.label }}</span></p>
            </template>
            <template v-else-if="finished">
              <button v-for="action in finishActions" :key="action.label" :disabled="action.main && busy" class="study-btn" :class="[action.main ? 'primary' : 'secondary', { half: finishActions.length > 1, back: action.back }]" @click="action.run()">{{ action.label }}</button>
            </template>
            <button v-else-if="!loading" key="return" class="secondary study-btn" @click="exit">返回今日</button>
            </template>
          </footer>
          </template>
        </component>
      </Teleport>
    </template>
  </section>
</template>
<script setup lang="ts">
import CloseButton from '@shared/components/common/CloseButton.vue'
import { computed, reactive, nextTick, onBeforeUnmount, onMounted, onUnmounted, ref, watch } from 'vue'
import type { ComponentPublicInstance } from 'vue'
import type { VocabularyAnswer, VocabularyQuestion } from '../types/vocabularyLearning'
import { familyRelationEnglish, familyRelationLabel } from '@shared/components/data/vocabularyFamily'
import { useVocabularyLearning } from '../composables/useVocabularyLearning'
import type { BookScreeningSession } from '../composables/useBookScreening'
import { useBackToClose } from '../composables/useBackToClose'
import { useRepeatedTapGuard } from '../composables/useRepeatedTapGuard'
import { useUnitPractice } from '../composables/useUnitPractice'
import UnitPracticePanel from './UnitPracticePanel.vue'
import VocabularyCheckIns from './VocabularyCheckIns.vue'
import RizhiLandscape from '@shared/components/layout/RizhiLandscape.vue'
import { usePortalSkin } from '@shared/composables/usePortalSkin'
import { DESKTOP_QUERY, useMediaQuery } from '@shared/composables/useMediaQuery'

import { vocabularyPartsOfSpeech } from '@shared/components/data/vocabularyPartsOfSpeech'
const props = defineProps<{ screening?: BookScreeningSession }>()
const emit = defineEmits<{ 'create-plan': []; session: [active: boolean] }>()
// Word-family questions share one diagram whose "?" already marks what to answer, so the question is
// only the group's accessible name. It stays generic so no Chinese relation name leaks before scoring.
const linkAsks: Record<string, string> = {
  FormChoice: '选出对应的词形',
  RelationChoice: '这两个词是什么关系？',
  FormFill: '拼出对应的词形',
  PartOfSpeechChoice: '选出同一词族中对应的词',
}
const { roundOver, nextFailed, retryable, gaveUp, extraBatch, dailyAvailable, dailyWords: practiceDaily, followPractice, dailyProgress, canStartExtra, studying, finished, answered, answeredCorrect, newWordProgress, progress, nextMode, start, exit, letters, composing, isSpelling, canSubmitLetters, submitLetters, audioLoading: dailyAudioLoading, audioMessage: dailyAudioMessage, playAudio: playDailyAudio, isLoggedIn, showLogin, openStudentSelector, studentId, today, reviews, question, result, loading, error, notice, noPlan, expired, mode, selectedOption, answerLocked, recommended, questionVisible, teacherAdjusted, busy, missed, next, answer, shortcut, retry } = useVocabularyLearning(!props.screening)
const practice = reactive(useUnitPractice(studentId))
const practiceEntry = ref<HTMLButtonElement | null>(null)
followPractice(() => practice.page)
watch(() => practice.page, async page => {
  await nextTick()
  if (page === 'closed') practiceEntry.value?.focus({ preventScroll: true })
  if (page === 'pick' || page === 'summary') layer.value?.focus({ preventScroll: true })
})
const practicing = computed(() => practice.page === 'answer')
const audioMessage = computed(() => props.screening ? props.screening.audio.audioMessage : practicing.value ? practice.audio.audioMessage : dailyAudioMessage.value)
const audioLoading = computed(() => props.screening ? props.screening.audio.audioLoading : practicing.value ? practice.audio.audioLoading : dailyAudioLoading.value)
function playAudio(locale: 'en-US' | 'en-GB') {
  // The button is not disabled meanwhile: that would drop the focus, and the next Enter would leave the question.
  if (audioLoading.value === locale) return
  if (props.screening) return props.screening.audio.playAudio(locale)
  return practicing.value ? practice.audio.playAudio(locale) : playDailyAudio(locale)
}
const focusOpen = computed(() => !!props.screening || studying.value || practice.page !== 'closed')
const focusProgress = computed(() => {
  if (props.screening?.reviewing) return [{ label: '错词复核', text: `剩余 ${props.screening.reviewable} 个词` }]
  const book = props.screening?.displayedTask
  if (book) return [{ label: '单词筛查', done: book.answered + book.skipped, total: book.total }]
  const s = practice.session
  // The target can be reached mid-session with assigned words left; the header says so, since the questions go on.
  if (!practicing.value || !s) return today.value?.dayCompleted && dailyAvailable.value && !finished.value && mode.value !== 'extra'
    ? progress.value.map(item => ({ ...item, label: '已打卡，可以随时退出' })) : progress.value
  return [{label:(s.round > 1 ? '错词重练' : '单元突击') + ' · ' + practice.unitLabel(s.unitId,s.bookId),
    done:s.roundAnswered + (practice.feedback ? 1 : 0), total:s.roundTotal}]
})
// Generated unit practice questions reuse the daily question markup in its question and answer shapes.
// Spelling practice keeps its own full-word input above.
const practiceQuestion = computed<VocabularyQuestion | null>(() => {
  const value = practicing.value ? practice.session?.nextQuestion : null
  if (!value?.type || value.type === 'Spelling') return null
  return { id: value.questionId, kind: 'Review', direction: value.type, prompt: value.prompt ?? '', options: value.options,
    pattern: value.pattern, anchorWord: value.anchorWord, partOfSpeech: value.partOfSpeech ?? undefined, expiresAt: '' }
})
const fullSpelling = computed(() => practicing.value && !practiceQuestion.value ? practice.session?.nextQuestion : null)
type ScoredAnswer = Pick<VocabularyAnswer, 'questionId' | 'result' | 'correctOptionId' | 'correctWord'>
const practiceResult = computed<ScoredAnswer | null>(() => {
  const scored = practice.feedback
  return scored ? { questionId: scored.questionId, result: scored.correct ? 'Correct' : practice.answeredUnknown ? 'Unknown' : 'Wrong', correctOptionId: scored.correctOptionId ?? null,
    correctWord: scored.target.word } : null
})
// The question view reads whichever question is active: a generated practice question or the daily one.
const q = computed<VocabularyQuestion | null>(() => {
  if (!props.screening) return practicing.value ? practiceQuestion.value : question.value
  const word = props.screening.question
  return word ? { id: word.questionId, kind: 'Review', direction: 'EnglishToChinese', prompt: word.word, options: word.options, expiresAt: '' } : null
})
const qResult = computed(() => practicing.value ? practiceResult.value : result.value)
const qVisible = computed(() => !!props.screening?.question || !!practiceQuestion.value || questionVisible.value)
const qBusy = computed(() => props.screening ? props.screening.busy : practiceQuestion.value ? practice.busy : busy.value)
const qLocked = computed(() => props.screening ? !!props.screening.error : practiceQuestion.value ? !!practice.retryAction : expired.value || answerLocked.value)
const qLetters = computed(() => practiceQuestion.value ? practice.letters : letters.value)
const qSelected = computed(() => props.screening ? props.screening.chosen : practiceQuestion.value ? practice.selected : selectedOption.value)
const qSpelling = computed(() => q.value?.direction === 'FillLetters' || q.value?.direction === 'FormFill')
const qShowsTarget = computed(() => q.value?.direction === 'EnglishToChinese' || q.value?.direction === 'RelationChoice')
const practiceChoice = computed(() => !!practiceQuestion.value && !qSpelling.value)
function choose(optionId: string) {
  if (props.screening) void props.screening.answer({ optionId })
  else if (practiceQuestion.value) practice.answer(false, optionId)
  else void answer(optionId)
}
function practiceShortcut(key: string) {
  const options = practiceQuestion.value?.options
  const index = Number(key) - 1
  if (options && !practice.feedback && Number.isInteger(index) && index >= 0 && index < options.length) { choose(options[index]!.optionId); return true }
  if (key === 'Enter' && practice.feedback && !practice.busy && !practice.retryAction) { practice.advance(); return true }
  return false
}
const practiceInput = ref<HTMLInputElement | null>(null)
const practiceNext = ref<HTMLButtonElement | null>(null)
watch(() => [practice.page, practice.session?.nextQuestion?.questionId, practice.feedback, practice.busy], () => {
  if (!practicing.value || practice.busy) return
  if (practice.feedback) practiceNext.value?.focus({preventScroll:true})
  else if (!practiceQuestion.value) practiceInput.value?.focus({preventScroll:true})
  else if (qSpelling.value) focusLetter(0)
  else layer.value?.focus({preventScroll:true})
}, {flush:'post'})
function submitPracticeKey(event: KeyboardEvent) {
  if (event.isComposing || event.keyCode === 229) return
  event.preventDefault()
  if (!event.repeat) practice.answer()
}
function exitFocus() {
  if (props.screening) void props.screening.close()
  else if (practicing.value) practice.open()
  else if (practice.page !== 'closed') practice.close()
  else void exit()
}
useBackToClose(() => focusOpen.value, exitFocus)
useRepeatedTapGuard(() => [focusOpen.value, practice.page, finished.value, q.value?.id, !!qResult.value, fullSpelling.value?.questionId, !!practice.feedback].join('|'),
  () => !props.screening && focusOpen.value && !finished.value && (fullSpelling.value ? !practice.feedback : !!q.value && !qResult.value))
const correctOptionText = computed(() => {
  const id = qResult.value?.correctOptionId
  return id ? q.value?.options?.find(option => option.optionId === id)?.text ?? null : null
})
// Exactly correct blanks already spell the word. Show it for a wrong or unknown answer, or when a
// correct answer differs only in letter case and so still teaches the standard spelling.
const showsCorrectWord = computed(() => {
  const word = qResult.value?.correctWord
  if (!word) return false
  if (qResult.value?.result !== 'Correct') return true
  return letterSlots.value.map(slot => slot.character ?? qLetters.value[slot.blank] ?? '').join('') !== word
})
const link = computed(() => {
  const value = q.value
  const ask = value ? linkAsks[value.direction] : undefined
  if (!value || !ask) return null
  const relation = (type: string) => ({ en: familyRelationEnglish(type), zh: familyRelationLabel(type) })
  // RelationChoice asks for the relation itself; the tag stays unknown until the scored answer reveals it.
  const tag = value.direction === 'PartOfSpeechChoice' ? { en: value.partOfSpeech ?? 'word', zh: vocabularyPartsOfSpeech.find(part => part.code === value.partOfSpeech)?.label ?? '' }
    : value.direction === 'RelationChoice' ? (correctOptionText.value ? relation(correctOptionText.value) : null)
      : relation(value.relationType ?? '')
  return {
    ask,
    source: value.direction === 'FormChoice' ? value.prompt : value.anchorWord ?? '',
    tag,
    meaning: value.direction === 'FormFill' || value.direction === 'PartOfSpeechChoice' ? value.prompt : null,
  }
})
const noTaskToday = computed(() => !!today.value && !today.value.dayCompleted && today.value.review.inScopeRequired === 0
  && (today.value.learning ? today.value.learning.required === 0 : !!today.value.newWords.exhausted && today.value.newWords.learned === 0))
// The server's learning date (ADR-0025), shown as a quiet subtitle; device time never chooses the day.
const taskDate = computed(() => {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(today.value?.localDate ?? '')
  if (!match) return ''
  const weekday = '日一二三四五六'[new Date(Date.UTC(+match[1]!, +match[2]! - 1, +match[3]!)).getUTCDay()]
  return `${Number(match[2])} 月 ${Number(match[3])} 日 · 周${weekday}`
})
// The allocation includes reviews that fill empty new-word slots.
const reviewRequired = computed(() => !today.value ? 0
  : (today.value.learning?.fillReviewRequired ?? 0) + today.value.review.inScopeRequired)
// A new word comes back several times a day, so the counter's target can exceed the number of words.
const wordsRepeat = computed(() => dailyProgress.value.total > newWordProgress.value.total + reviewRequired.value)
const resumesExtra = computed(() => today.value?.extraReviewBatch?.completedAt === null && today.value.extraReviewBatch.completed > 0)
// Only what can be done now is offered; when nothing can be studied, the way forward is the learning plan.
const entries = computed(() => {
  const list: { id: string; label: string; main: boolean; run: () => unknown }[] = []
  if (!today.value && !noPlan.value) return error.value ? list : [{ id: 'daily', label: '开始学习', main: true, run: () => start('daily') }]
  if (dailyAvailable.value) list.push({ id: 'daily', label: noPlan.value ? '开始复习' : dailyProgress.value.done > 0 ? '继续学习' : '开始学习',
    main: recommended.value !== 'extra', run: () => start('daily') })
  if (canStartExtra.value) list.push({ id: 'extra', label: resumesExtra.value ? '继续这一组' : '再来一组', main: recommended.value === 'extra', run: () => start('extra') })
  if (noPlan.value || noTaskToday.value) list.push({ id: 'plan', label: noPlan.value ? '去设置词书' : '去追加词书或单元', main: !list.length && !(noPlan.value && !reviews.value), run: openPlans })
  // The recommended action is always the last one, under the thumb, as in the study layer.
  return list.sort((a, b) => Number(a.main) - Number(b.main))
})
// Refresh the check-in strip whenever today's check-in or the study session may have changed it.
const checkInRefreshKey = computed(() => `${today.value?.dayCompleted ?? ''}|${studying.value}`)
function openPlans() {
  exit()
  emit('create-plan')
}
const desktop = useMediaQuery(DESKTOP_QUERY)
const { skin } = usePortalSkin()
const rizhi = computed(() => skin.value === 'rizhi')
// Lets the page give a desktop study session the whole content area.
watch(focusOpen, active => emit('session', active), { immediate: true })
// Emit before unmounting: Vue drops events from an already unmounted component.
onBeforeUnmount(() => emit('session', false))
const layer = ref<HTMLElement | null>(null)
watch([layer, () => props.screening?.question?.questionId], ([element]) => {
  if (!props.screening || !element) return
  if (element instanceof HTMLDialogElement && !element.open) element.showModal()
  element.focus({ preventScroll: true })
}, { flush: 'post' })
const nextButton = ref<HTMLButtonElement | null>(null)
const awaitingQuestion = computed(() => props.screening ? props.screening.busy
  : !practicing.value && loading.value && !finished.value && !(question.value && questionVisible.value))
// Everything but a failed submission or next step leaves the question and its buttons usable.
const overlayError = computed(() => !props.screening && !practicing.value && !!error.value && !finished.value && !!question.value && questionVisible.value && !submitFailed.value && !nextFailed.value)
const submitFailed = computed(() => answerLocked.value && !!error.value && !expired.value && !result.value)
// The answer that reaches the day's target may or may not be the last: only the progress read under way can tell.
const maybeLast = computed(() => loading.value && !!result.value && mode.value !== 'extra' && dailyProgress.value.total > 0 && dailyProgress.value.done === dailyProgress.value.total)
// Two actions share a row, with the primary one at the right edge as on the Today card.
const finishActions = computed(() => {
  const back = { label: '返回今日', main: !nextMode.value, back: true, run: exit }
  return nextMode.value ? [back, { label: '再来一组', main: true, back: false, run: () => start('extra') }] : [back]
})
// The colours and marks on the options, said once for screen readers.
const spokenResult = computed(() => {
  // The title of the summary takes focus, so only what follows it is added here.
  if (finished.value && !practicing.value && !props.screening) return { text: answered.value ? `本轮正确率 ${accuracy.value}%，答对 ${answeredCorrect.value} 题，共 ${answered.value} 题` : '', word: '' }
  const scored = qResult.value
  if (!scored || !q.value) return { text: '', word: '' }
  if (scored.result === 'Correct') return { text: '回答正确', word: '' }
  const chinese = q.value.direction === 'EnglishToChinese' || q.value.direction === 'RelationChoice'
  const expected = q.value.direction === 'RelationChoice' && correctOptionText.value ? familyRelationLabel(correctOptionText.value) : correctOptionText.value ?? scored.correctWord ?? ''
  return { text: `${scored.result === 'Wrong' ? '回答错误，' : ''}正确答案是 ${chinese ? expected : ''}`, word: chinese ? '' : expected }
})
// The word and what was asked about it, one line for each word this round got wrong or skipped.
const missedWords = computed(() => {
  const words = new Map<string, string>()
  for (const { question: asked, answer: scored } of missed.value) {
    const correct = asked.options?.find(option => option.optionId === scored.correctOptionId)?.text ?? ''
    const [word, meaning] = asked.direction === 'EnglishToChinese' ? [asked.prompt, correct]
      : asked.direction === 'FormChoice' ? [correct, `${asked.prompt} 的${familyRelationLabel(asked.relationType ?? '')}`]
        : asked.direction === 'RelationChoice' ? [asked.prompt, `${asked.anchorWord} 的${familyRelationLabel(correct)}`]
          : [correct || scored.correctWord, asked.prompt]
    if (word && !words.has(word)) words.set(word, meaning)
  }
  return [...words].map(([word, meaning]) => ({ word, meaning }))
})
// Lets the stylesheet shrink a long English word to one line instead of breaking it between letters.
const fitWord = (text: string) => ({ '--chars': Math.max(1, ...text.split(/\s+/).map(part => part.length)) })
// A long meaning or phrase takes smaller type, so the options below it stay on the screen. A Chinese character is
// about two Latin letters wide.
function fitText(text: string) {
  const width = Array.from(text).reduce((sum, character) => sum + (character.charCodeAt(0) > 0x2e80 ? 2 : 1), 0)
  return { '--fit': width <= 26 ? 1 : width <= 40 ? 0.85 : width <= 64 ? 0.72 : 0.62 }
}
const longPrompt = computed(() => !!q.value?.prompt && !link.value && fitText(q.value.prompt)['--fit'] < 1)
const letterInputs = new Map<number, HTMLInputElement>()
const questionArea = ref<HTMLElement | null>(null)
const promptBlock = ref<HTMLElement | null>(null)
const letterRow = ref<HTMLElement | null>(null)
const wordsStacked = ref(false)
let layoutObserver: ResizeObserver | null = null
const letterSlots = computed(() => {
  let blank = 0
  return (q.value?.pattern ?? []).map((character, position) => ({ character, position, blank: character === null ? blank++ : -1, owner: q.value }))
})
const letterGroups = computed(() => {
  const groups: (typeof letterSlots.value)[] = []
  let group: typeof letterSlots.value = []
  for (const slot of letterSlots.value) {
    // Visible whitespace is the only word boundary; positions still refer to the original pattern.
    if (slot.character !== null && /^\s$/u.test(slot.character)) { group = []; continue }
    if (!group.length) groups.push(group)
    group.push(slot)
  }
  return groups
})
function fitLetterLayout() {
  const area = questionArea.value, row = letterRow.value, prompt = promptBlock.value
  if (!area?.isConnected || !row?.isConnected || !prompt || !row.clientWidth) return
  const groups = Array.from(row.querySelectorAll<HTMLElement>('.letter-group'))
  const longest = Math.max(1, ...groups.map(group => group.children.length))
  // Given letters keep their natural Inter width; only blanks are fixed tiles, separated so each stays countable.
  // A tile is one em so wide letters such as m, M and w fit inside it. Budget each slot as a tile or a wide
  // glyph plus the gap, inside the word chip's padding and border.
  let size = Math.min(34, (row.clientWidth - 28 - (longest - 1) * 3) / (longest * 0.95))
  row.style.setProperty('--letter-size', `${size}px`)
  // A phone's larger text setting scales the glyphs but not the tiles; the letters are large already, so undo it.
  const glyph = groups[0]?.children[0], drawn = glyph ? parseFloat(getComputedStyle(glyph).fontSize) : size
  if (drawn > size * 1.02) row.style.setProperty('--letter-size', `${size * size / drawn}px`)
  row.style.setProperty('--letter-cell', `${size}px`)
  const style = getComputedStyle(area)
  const otherHeight = prompt.getBoundingClientRect().height - row.getBoundingClientRect().height
  const available = area.clientHeight - parseFloat(style.paddingTop) - parseFloat(style.paddingBottom) - otherHeight
  // One word per row reads best, so a long phrase first gives up some of the space between its rows.
  const wordsHeight = groups.reduce((height, group) => height + group.getBoundingClientRect().height, 0)
  // The compact layout reserves nothing for the answer and its recordings. Count them in, or the words would
  // move into fewer rows once they appear. Above a keyboard the whole layout changes then anyway.
  const answerRoom = compactFill.value && !qResult.value && window.innerHeight - viewportBox.value!.height <= 100 ? 90 : 0
  const rowGap = Math.min(10, Math.floor((available - 4 - answerRoom - wordsHeight) / Math.max(1, groups.length - 1)))
  wordsStacked.value = groups.length > 1 && rowGap >= 6
  row.style.setProperty('--row-gap', `${rowGap}px`)
  void nextTick(() => {
    // Reflow after a keyboard resize can move the already-focused blank out of view.
    // Scroll only the question area, keeping its beginning reachable and actions fixed.
    if (area !== questionArea.value || row !== letterRow.value || !area.isConnected) return
    // Above a keyboard the letters shrink first. What still does not fit scrolls under its meaning.
    while (compactFill.value && !qResult.value && size > 20 && row.scrollHeight > row.clientHeight + 1) {
      size = Math.max(20, size - 2)
      row.style.setProperty('--letter-size', `${size}px`); row.style.setProperty('--letter-cell', `${size}px`)
    }
    const active = document.activeElement
    if (!active || !row.contains(active)) return
    for (const box of [row, area]) {
      const bounds = box.getBoundingClientRect(), focused = active.getBoundingClientRect()
      if (focused.top < bounds.top + 4) box.scrollTop -= bounds.top + 4 - focused.top
      else if (focused.bottom > bounds.bottom - 4) box.scrollTop += focused.bottom - bounds.bottom + 4
    }
  })
}
watch(questionArea, area => {
  layoutObserver?.disconnect()
  if (area && typeof ResizeObserver !== 'undefined') {
    layoutObserver = new ResizeObserver(fitLetterLayout)
    layoutObserver.observe(area)
  }
  void nextTick(fitLetterLayout)
}, { flush: 'post' })
watch([q, qVisible, qResult, audioMessage, error, notice, () => practice.error], () => { void nextTick(fitLetterLayout) }, { flush: 'post' })
// Scoring may wrap a long option onto another line or reveal pronunciation controls.
watch(qResult, scored => {
  const area = questionArea.value
  if (!scored || !qSelected.value || !area?.isConnected) return
  const bounds = area.getBoundingClientRect()
  // Show both in full where they fit; otherwise the pressed option, handled last, stays under the finger.
  for (const mark of ['correct', 'wrong']) {
    const option = area.querySelector(`.options button.${mark}`)?.getBoundingClientRect()
    if (!option) continue
    if (option.bottom > bounds.bottom - 6) area.scrollTop += Math.ceil(option.bottom - bounds.bottom + 6)
    else if (option.top < bounds.top + 4) area.scrollTop -= Math.ceil(bounds.top + 4 - option.top)
  }
}, { flush: 'post' })
// Blanks are counted inside their own word, and a scored one says how it went.
function blankLabel(word: number, group: { blank: number; position: number }[], slot: { blank: number; position: number }) {
  const blanks = group.filter(item => item.blank >= 0), mark = letterMark(slot.blank, slot.position)
  return `第 ${word + 1} 个词，第 ${blanks.indexOf(slot) + 1} 个空，共 ${blanks.length} 个${mark === 'correct' ? '，正确' : mark === 'wrong' ? '，错误' : ''}`
}
const inputsLocked = (owner: VocabularyQuestion | null) => !owner || q.value !== owner || !qVisible.value || qBusy.value || !!qResult.value || qLocked.value
function setLetterInput(index: number, element: Element | ComponentPublicInstance | null) {
  if (element) letterInputs.set(index, element as HTMLInputElement)
  else letterInputs.delete(index)
}
function focusLetter(index: number) {
  const input = letterInputs.get(index)
  input?.focus(); input?.select()
}
const kindLabels: Record<VocabularyQuestion['kind'], string> = { New: '新词', Review: '复习', Extra: '加练' }
// Only daily questions name their group; screening and unit practice questions are not daily cards.
const kindLabel = computed(() => !props.screening && !practicing.value && q.value ? kindLabels[q.value.kind] ?? '' : '')
type KeyHint = { keys: string[]; label: string }
// Only the keys that work right now: answering first, then moving on.
function keyHints(kind: 'choice' | 'fill' | 'screening', scored: boolean): KeyHint[] {
  const hint = scored ? { keys: ['Enter'], label: '继续' } : kind === 'fill' ? { keys: ['Enter'], label: '提交' } : { keys: ['1–4'], label: '选择' }
  return [hint, { keys: ['Esc'], label: '退出' }]
}
// Holding Enter submits a spelling and must not also run through the question that follows.
function ignoreRepeat(event: KeyboardEvent) { if (event.repeat) event.preventDefault() }
const unavailableFinish = computed(() => finished.value === 'no-reviewable-due-cards' || finished.value === 'no-reviewable-words')
const accuracy = computed(() => answered.value > 0 ? Math.round(answeredCorrect.value / answered.value * 100) : 0)
const percent = (done: number, total: number) => total > 0 ? Math.min(100, done * 100 / total) : 100
const displayPercent = (done: number, total: number) => done >= total ? 100 : Math.min(99, Math.round(percent(done, total)))
// The result shows only on the options: correct gets a check, the chosen wrong one a cross.
function optionMark(optionId: string) {
  if (qResult.value) return qResult.value.correctOptionId === optionId ? 'correct' : qSelected.value === optionId ? 'wrong' : ''
  return qSelected.value === optionId ? 'selected' : ''
}
// Optional daily work after a word-count check-in can still stop for a specific reason; name it before the day.
const finishedTitle = computed(() => finished.value === 'extra-batch-completed' ? '本组复习已完成'
  : finished.value === 'no-reviewable-words' ? '暂无可复习的词'
  : finished.value === 'no-reviewable-due-cards' ? '暂时无法出题'
  : finished.value === 'scope-exhausted' && today.value?.dayCompleted ? '计划范围内的新词已学完'
  : !noPlan.value && mode.value !== 'extra' && (today.value?.dayCompleted || ['daily-learning-completed', 'daily-reviews-completed', 'new-words-completed'].includes(finished.value ?? '')) ? '今日学习已完成'
  : finished.value === 'scope-exhausted' ? '计划范围内的新词已学完'
  : finished.value === 'no-due-reviews' ? (answered.value ? '到期复习已完成' : '当前没有到期复习')
    : finished.value === 'no-reviewable-due-cards' ? '暂时无法出题' : '今日新词已学完')
// Plans never complete on their own (ADR-0019 continuous plans): reviews continue and new words need a larger scope.
const finishedDetail = computed(() => finished.value === 'scope-exhausted' ? '计划仍在进行，复习会每天分批安排。可以在计划页追加词书或单元，继续学习新词。'
  : finished.value === 'no-reviewable-due-cards' ? noPlan.value ? '这些词现在还出不了题，可以过一阵再来，也可以先设置词书学新词。' : '这些词现在还出不了题，可以过一阵再来。' : '')
// Fill questions keep the layer inside the visual viewport so 提交 stays above the on-screen keyboard.
const viewportBox = ref<{ top: number; width: number; height: number } | null>(null)
const layerTop = ref(0)
function syncViewport() {
  const viewport = window.visualViewport
  layerTop.value = desktop.value ? layer.value?.getBoundingClientRect().top ?? 0 : 0
  viewportBox.value = viewport && Number.isFinite(viewport.height) && viewport.height > 0 ? { top: viewport.offsetTop || 0, width: viewport.width || 0, height: viewport.height } : null
}
// A low desktop window has no keyboard over it; a tablet held sideways, at the same width, may have one.
const keyboardOverPage = computed(() => desktop.value && !!viewportBox.value && window.innerHeight - viewportBox.value.height > 100)
const layerStyle = computed(() => !viewportBox.value || !(practicing.value || isSpelling.value && questionVisible.value) ? undefined
  : desktop.value ? keyboardOverPage.value ? { flex: 'none', height: `${Math.max(180, viewportBox.value.top + viewportBox.value.height - layerTop.value - 8)}px` } : undefined
  : { top: `${viewportBox.value.top}px`, bottom: 'auto', height: `${viewportBox.value.height}px` })
const compactFill = computed(() => (practicing.value || isSpelling.value && questionVisible.value) && !!viewportBox.value && viewportBox.value.height <= 600
  && (!desktop.value || keyboardOverPage.value))
// A phone held sideways keeps about a finger's height above its keyboard: the meaning and the letters share one row.
const oneRowFill = computed(() => compactFill.value && !desktop.value && viewportBox.value!.height <= 260 && viewportBox.value!.width >= 560)
// With this little room above the keyboard, a word family's diagram becomes a line of text over the letters.
const tightFill = computed(() => compactFill.value && !oneRowFill.value && viewportBox.value!.height <= 360)
// Answers are English words. A Chinese input method can still commit characters, which no blank takes.
const isLetter = (character: string) => /^\p{L}$/u.test(character) && !/^\p{Script=Han}$/u.test(character)
// Full-width letters look right in a blank but are other characters, so they turn into the usual ones.
const characters = (text: string) => Array.from(text.normalize('NFKC'))
const typingHint = ref('')
watch(q, () => { typingHint.value = '' })
// Letters wait for compositionend: moving focus mid-composition lets some WebViews (WeChat) commit the
// pending keystroke into the next blank as well, so one key would fill two blanks.
function inputLetter(event: Event, index: number, owner: VocabularyQuestion | null) {
  if (inputsLocked(owner) || composing.value || (event as InputEvent).isComposing) return
  const input = event.target as HTMLInputElement
  // The letter just typed replaces an existing one wherever the caret was.
  const typed = characters((event as InputEvent).data ?? input.value), latest = typed.filter(isLetter).pop()
  typingHint.value = !latest && typed.some(character => /^\p{Script=Han}$/u.test(character)) ? '请切换到英文输入' : ''
  // Characters that are no answer leave the blank as it was.
  if (typingHint.value) { input.value = qLetters.value[index] ?? ''; return }
  const value = latest ?? characters(input.value).find(isLetter) ?? ''
  qLetters.value[index] = value; input.value = value
  if (value) focusLetter(index + 1)
}
// One letter for each following blank, as many as there are.
function fillLetters(index: number, values: string[]) {
  const filled = Math.min(values.length, qLetters.value.length - index)
  for (let offset = 0; offset < filled; offset++) qLetters.value[index + offset] = values[offset]!
  typingHint.value = ''
  focusLetter(Math.min(index + filled, qLetters.value.length - 1))
}
function pasteLetters(event: ClipboardEvent, index: number, owner: VocabularyQuestion | null) {
  event.preventDefault()
  if (inputsLocked(owner) || composing.value) return
  const values = characters(event.clipboardData?.getData('text') ?? '').filter(isLetter)
  if (values.length) fillLetters(index, values)
}
function startComposition(owner: VocabularyQuestion | null) {
  if (!inputsLocked(owner)) composing.value = true
}
function endComposition(event: CompositionEvent, index: number, owner: VocabularyQuestion | null) {
  if (inputsLocked(owner)) return
  composing.value = false
  // An input method hands over everything typed at once. Some also hand over the letter already in the blank.
  const values = characters(event.data ?? '').filter(isLetter)
  if (values.length > 1 && values[0] === qLetters.value[index]) values.shift()
  if (values.length < 2) { inputLetter(event, index, owner); return }
  ;(event.target as HTMLInputElement).value = values[0]!
  fillLetters(index, values)
}
function letterKeydown(event: KeyboardEvent, index: number, owner: VocabularyQuestion | null) {
  if (event.isComposing || composing.value || event.keyCode === 229 || inputsLocked(owner)) return
  if ((event.key === 'ArrowLeft' || event.key === 'ArrowRight') && !event.shiftKey && !event.ctrlKey && !event.altKey && !event.metaKey) {
    event.preventDefault(); focusLetter(index + (event.key === 'ArrowLeft' ? -1 : 1))
    return
  }
  if (event.key === 'Backspace' && !qLetters.value[index] && index > 0) {
    event.preventDefault(); qLetters.value[index - 1] = ''; focusLetter(index - 1)
  }
  if (event.key === 'Enter') {
    event.preventDefault(); event.stopPropagation()
    if (event.repeat) return
    if (practiceQuestion.value) practice.answer()
    else shortcut('Enter')
  }
}
// Match Rune.ToUpperInvariant: simple scalar uppercase, never a multi-letter expansion.
function upperLetter(value: string) {
  const code = value.codePointAt(0)!
  if (code === 0x131) return value // Invariant casing preserves the Turkish dotless i.
  if (code >= 0x1f80 && code <= 0x1f87 || code >= 0x1f90 && code <= 0x1f97 || code >= 0x1fa0 && code <= 0x1fa7) return String.fromCodePoint(code + 8)
  if (code === 0x1fb3 || code === 0x1fc3 || code === 0x1ff3) return String.fromCodePoint(code + 9)
  const upper = value.toUpperCase()
  return Array.from(upper).length === 1 ? upper : value
}
function letterMark(blank: number, position: number) {
  if (!qResult.value || qResult.value.result === 'Unknown') return ''
  const expected = Array.from(qResult.value.correctWord ?? '')[position], value = qLetters.value[blank]
  return expected && value && upperLetter(value) === upperLetter(expected) ? 'correct' : 'wrong'
}
const tasks = ref<HTMLElement | null>(null)
watch(focusOpen, open => {
  if (!open) {
    // Leaving the layer puts the keyboard back on the action that opened it.
    if (!props.screening) void nextTick(() => { if (document.activeElement === document.body) tasks.value?.querySelector<HTMLElement>('.modes-row button[data-recommended]')?.focus({ preventScroll: true }) })
    return
  }
  syncViewport()
  void nextTick(() => { if (studying.value && !isSpelling.value) layer.value?.focus({ preventScroll: true }) })
})
// Crossing the desktop width moves the layer in the document, which drops the focus.
watch(desktop, () => {
  if (!focusOpen.value) return
  void nextTick(() => {
    if (isSpelling.value && !result.value && studying.value) focusLetter(Math.max(0, letters.value.findIndex(value => !value)))
    else if (document.activeElement === document.body) (nextButton.value ?? practiceNext.value ?? layer.value)?.focus({ preventScroll: true })
  })
}, { flush: 'post' })
// A failure disables or removes whatever was pressed. The keyboard continues on its retry, or on the next step.
const failure = computed(() => props.screening ? props.screening.error : practicing.value ? practice.error : error.value)
watch(() => [failure.value, qBusy.value], ([message, waiting]) => {
  if (!message || waiting || !focusOpen.value) return
  void nextTick(() => {
    const active = document.activeElement
    if (active !== document.body && active !== layer.value) return
    if (isSpelling.value && question.value && !answerLocked.value && !result.value && !expired.value) focusLetter(0)
    else (layer.value?.querySelector<HTMLElement>('.ip-alert button:not(:disabled)') ?? nextButton.value)?.focus({ preventScroll: true })
  })
}, { flush: 'post' })
// The pressed control is disabled while its answer or the next question is on the way: keep the keyboard in the layer, and tell a
// screen reader once the wait is longer than a moment.
const longWait = ref(false)
let waitTimer: ReturnType<typeof setTimeout> | undefined
watch(() => focusOpen.value && (practicing.value ? practice.page === 'answer' && practice.busy : props.screening ? props.screening.view === 'question' && props.screening.busy
  : busy.value && (answerLocked.value || !!result.value || expired.value)), waiting => {
  clearTimeout(waitTimer); longWait.value = false
  if (!waiting) return
  waitTimer = setTimeout(() => { longWait.value = true }, 1000)
  // A disabled control still counts as focused until the browser draws the next frame.
  void nextTick(() => { if (document.activeElement === document.body || (document.activeElement as HTMLButtonElement | null)?.disabled) layer.value?.focus({ preventScroll: true }) })
}, { flush: 'post' })
onUnmounted(() => clearTimeout(waitTimer))
const summaryTitle = ref<HTMLElement | null>(null)
watch(finished, reason => {
  if (reason && studying.value) void nextTick(() => summaryTitle.value?.focus({ preventScroll: true }))
}, { flush: 'post' })
async function retryToday() {
  await retry()
  void nextTick(() => {
    if (document.activeElement === document.body) (tasks.value?.querySelector<HTMLElement>('.ip-alert button') ?? tasks.value?.querySelector<HTMLElement>('.modes-row button[data-recommended]'))?.focus({ preventScroll: true })
  })
}
let focusedQuestion: VocabularyQuestion | null = null
watch([question, busy, questionVisible], ([issued, waiting, visible]) => {
  if (!issued) focusedQuestion = null
  // The pressed 下一题 is gone with the previous question; keep the keyboard inside the layer.
  if (issued && !isSpelling.value) void nextTick(() => { if (studying.value && document.activeElement === document.body) layer.value?.focus({ preventScroll: true }) })
  if (!waiting && visible && issued && isSpelling.value && issued !== focusedQuestion) void nextTick(() => {
    if (question.value !== issued || busy.value || !questionVisible.value || result.value || expired.value || answerLocked.value) return
    focusLetter(0); focusedQuestion = issued
  })
})
// Scoring disables the pressed option or letter box, which drops focus; the next step picks it up.
watch(() => !!result.value && !busy.value, scored => {
  if (scored) void nextTick(() => nextButton.value?.focus({ preventScroll: true }))
})
// The full-screen layer covers the page without a native dialog, so Tab wraps inside it.
function keepTabInside(event: KeyboardEvent) {
  const root = layer.value, active = document.activeElement
  if (!root || desktop.value || root instanceof HTMLDialogElement || active !== document.body && !root.contains(active)) return
  const stops = [...root.querySelectorAll<HTMLElement>('button:not(:disabled), input:not(:disabled), select:not(:disabled), a[href]')].filter(stop => stop.getClientRects().length)
  const edge = event.shiftKey ? stops[0] : stops[stops.length - 1]
  if (!stops.length) { event.preventDefault(); root.focus({ preventScroll: true }) }
  else if (active === edge || active === root && event.shiftKey || active === document.body) {
    event.preventDefault(); (event.shiftKey ? stops[stops.length - 1] : stops[0])!.focus()
  }
}
let screeningShownAt = 0
if (props.screening) watch(q, () => { screeningShownAt = Date.now() })
function onKeydown(event: KeyboardEvent) {
  if (event.key === 'Tab' && focusOpen.value) { keepTabInside(event); return }
  if (event.ctrlKey || event.metaKey || event.altKey || event.repeat || event.isComposing || composing.value || event.keyCode === 229) return
  // Esc leaves the layer even from a letter input.
  if (event.key === 'Escape' && focusOpen.value) { event.preventDefault(); exitFocus(); return }
  if (practice.page !== 'closed' && !practiceQuestion.value) return
  const target = event.target as HTMLElement | null
  // An open menu or another control outside the question owns its keys.
  if (target && target !== document.body && target !== document.documentElement && !layer.value?.contains(target)) return
  if (target?.closest?.('input, textarea, select, [contenteditable="true"]')) return
  // Enter on a focused button keeps its native click.
  if (event.key === 'Enter' && target?.closest?.('button')) return
  if (props.screening) {
    const option = /^[1-4]$/.test(event.key) && q.value?.options?.[Number(event.key) - 1]
    // Screening has no result to pause on, so quick repeated keys must not answer words nobody has read.
    if (option && !qBusy.value && !qLocked.value && Date.now() - screeningShownAt >= 400) { event.preventDefault(); choose(option.optionId) }
    return
  }
  if (practiceQuestion.value ? practiceShortcut(event.key) : shortcut(event.key)) event.preventDefault()
}
onMounted(() => {
  window.addEventListener('keydown', onKeydown)
  window.visualViewport?.addEventListener('resize', syncViewport)
  window.visualViewport?.addEventListener('scroll', syncViewport)
})
onUnmounted(() => {
  window.removeEventListener('keydown', onKeydown)
  window.visualViewport?.removeEventListener('resize', syncViewport)
  window.visualViewport?.removeEventListener('scroll', syncViewport)
  layoutObserver?.disconnect()
  letterInputs.clear()
})
</script>
<style scoped>
/* The study layer teleports out of .learning on phones, so both carry the token. */
.learning, .study { --font-latin: 'Inter', var(--font-sans); }
.learning { width: 100%; color: var(--color-text-primary); }
.today { display: flex; flex-direction: column; gap: 14px; }
/* Today's tasks: one panel holds the plan card, its messages and both study actions. */
.daily-tasks { position: relative; display: grid; align-content: start; gap: 16px; min-width: 0; padding: 22px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-xl); box-shadow: var(--shadow-rest); }
.daily-tasks > .card { padding: 0; background: transparent; border: 0; border-radius: 0; box-shadow: none; gap: 14px; }
.card-icon { flex: none; display: grid; place-items: center; width: 44px; height: 44px; border-radius: 14px; color: var(--paper-high); background: var(--color-brand); box-shadow: inset 0 -2px 0 rgba(0, 0, 0, .14), 0 10px 20px -14px var(--color-brand); }
.card-icon::before { content: ''; width: 22px; height: 22px; background: currentColor; -webkit-mask: var(--icon) center / contain no-repeat; mask: var(--icon) center / contain no-repeat; }
.card-icon--book { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M4 5.5A2.5 2.5 0 0 1 6.5 3H20v17H6.5A2.5 2.5 0 0 1 4 17.5z'/%3E%3Cpath d='M4 17.5A2.5 2.5 0 0 1 6.5 15H20M8 7h8M8 10h5'/%3E%3C/svg%3E"); }
.card-icon--review { --icon: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M20 11a8 8 0 1 0-2.3 5.7M20 4v7h-7'/%3E%3C/svg%3E"); }
.card-title { flex: 1; min-width: 0; display: grid; gap: 1px; }
.card-title h2 { font-family: var(--font-display); font-size: 20px; letter-spacing: .04em; line-height: 1.35; }
.card-date { font-size: 12px; color: var(--color-text-tertiary); font-variant-numeric: tabular-nums; }
.card-percent { flex: none; font-family: var(--font-display); font-size: 34px; font-weight: 600; line-height: 1; color: var(--color-brand); font-variant-numeric: tabular-nums; }
.card-percent small { margin-left: 2px; font-family: var(--font-sans); font-size: 14px; font-weight: 600; color: var(--color-text-tertiary); }
.daily-tasks .meter { gap: 10px; padding: 14px 16px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent); }
.daily-tasks .meter-label { align-items: baseline; }
.daily-tasks .meter-label b { font-size: 15px; }
.daily-tasks .bar { height: 10px; background: color-mix(in srgb, var(--color-border) 70%, transparent); box-shadow: inset 0 1px 2px rgba(32, 43, 38, .06); }
.daily-tasks .bar i { min-width: 0; background: linear-gradient(90deg, var(--color-brand-light), var(--color-brand)); }
.daily-tasks .meter .hint { position: relative; padding-left: 12px; font-size: 12px; color: var(--color-text-secondary); }
.phrase { display: inline-block; }
.daily-tasks .meter .hint::before { content: ''; position: absolute; left: 0; top: calc(.8em - 3px); width: 6px; height: 6px; border-radius: var(--radius-full); background: var(--color-brand-lighter); }
.free-review .due-count { padding: 12px 16px; border-radius: var(--radius-md); background: color-mix(in srgb, var(--color-surface-subtle) 60%, transparent); }
button.practice-entry { position: relative; display: flex; align-items: center; gap: 16px; padding: 16px 18px; text-align: left; color: var(--color-brand); background: radial-gradient(130% 120% at 100% 100%, color-mix(in srgb, var(--color-brand) 14%, transparent), transparent 55%), var(--vocab-tint, var(--color-accent-green-bg)); border: 1px solid var(--tint-brand-border); border-radius: var(--radius-xl); overflow: hidden; isolation: isolate; transition: border-color .2s var(--ease-out-quart), box-shadow .25s var(--ease-out-quart), transform .25s var(--ease-out-quart); }
button.practice-entry::after { content: ''; position: absolute; inset: 0; z-index: -1; pointer-events: none; background: repeating-radial-gradient(circle at 115% 120%, transparent 0 17px, color-mix(in srgb, var(--color-brand) 13%, transparent) 18px, transparent 19px 26px); mask-image: linear-gradient(115deg, transparent 45%, black 95%); }
@media (hover: hover) { button.practice-entry:hover:not(:disabled) { border-color: color-mix(in srgb, var(--color-brand) 45%, transparent); box-shadow: var(--shadow-hover); transform: translateY(-1px); } }
.practice-book { position: relative; flex: none; width: 32px; height: 40px; border-radius: 3px 5px 5px 3px; background: var(--color-brand); border-left: 4px double var(--color-surface-elevated); box-shadow: inset 0 -3px var(--tint-brand-border), 6px 8px 14px -8px rgba(32, 43, 38, .5); transform: rotate(-7deg); transition: transform .35s var(--ease-spring); }
button.practice-entry:active:not(:disabled) { transform: translateY(0) scale(0.99); box-shadow: var(--shadow-active); }
@media (hover: hover) { button.practice-entry:hover .practice-book { transform: rotate(-2deg) translateY(-2px); } }
.practice-book::before { content: ''; position: absolute; left: 6px; top: 12px; width: 12px; height: 6px; border-block: 1px solid var(--color-surface-elevated); }
.practice-book i { position: absolute; top: 0; right: 4px; width: 6px; height: 10px; background: var(--color-accent-yellow-border); clip-path: polygon(0 0,100% 0,100% 100%,50% 76%,0 100%); }
.entry-copy { display: grid; gap: 3px; min-width: 0; }
.entry-kicker { display: none; font: 600 11px var(--font-sans); letter-spacing: .16em; color: var(--color-brand); }
.entry-copy strong { font: 600 19px var(--font-display); letter-spacing: .04em; }
.entry-copy small { font: 13px var(--font-sans); color: var(--color-text-secondary); }
.entry-arrow { flex: none; display: grid; place-items: center; width: 38px; height: 38px; margin-left: auto; border-radius: var(--radius-full); color: var(--paper-high); background: var(--color-brand); transition: transform .25s var(--ease-out-quart); }
@media (hover: hover) { button.practice-entry:hover .entry-arrow { transform: translateX(3px); } }
.entry-arrow::before { content: ''; width: 18px; height: 18px; background: currentColor; -webkit-mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M5 12h14m-6-6 6 6-6 6'/%3E%3C/svg%3E") center / contain no-repeat; mask: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='black' stroke-width='2' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M5 12h14m-6-6 6 6-6 6'/%3E%3C/svg%3E") center / contain no-repeat; }
.card { padding: 20px; background: var(--color-surface-elevated); border: 1px solid var(--color-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); display: flex; flex-direction: column; gap: 12px; }
h2 { font-size: 17px; font-weight: 600; } p { line-height: 1.6; color: var(--color-text-secondary); font-size: 14px; }
.empty { align-items: flex-start; }
.card-head { display: flex; align-items: center; justify-content: space-between; gap: 12px; }
.teacher-note, .expand-prompt { font-size: 13px; }
.meter { display: flex; flex-direction: column; gap: 6px; min-width: 0; }
.meter-label { display: flex; justify-content: space-between; gap: 8px; font-size: 13px; color: var(--color-text-secondary); }
.meter-label b, .study-progress-text b {
  color: var(--color-text-primary);
  font-family: var(--font-sans);
  font-variant-numeric: tabular-nums;
}
.bar { height: 8px; background: var(--color-surface-subtle); border-radius: var(--radius-full); overflow: hidden; }
.bar i { display: block; height: 100%; background: var(--color-brand); border-radius: inherit; transition: width 0.35s var(--ease-out-quart); }
.bar[data-full] i { background: var(--color-accent-green); }
.checkin { font-size: 13px; color: var(--color-text-tertiary); }
.expand-prompt p { font-size: inherit; color: inherit; }
.day-done { display: grid; gap: 6px; justify-items: start; }
.day-done .checkin { margin-bottom: 2px; }
.checkin.done { display: inline-flex; align-self: flex-start; align-items: center; gap: 6px; padding: 6px 12px; font-weight: 600; color: var(--color-accent-green); background: var(--color-accent-green-bg); border: 1px solid var(--color-accent-green-border); border-radius: var(--radius-full); animation: pop 0.4s var(--ease-spring); }
.hint { font-size: 12px; color: var(--color-text-tertiary); }
.due-count { display: flex; align-items: baseline; gap: 8px; } .due-count b { font-size: 32px; color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
button { font: inherit; font-size: 14px; border: 1px solid var(--color-border); border-radius: var(--radius-md); background: var(--color-surface-elevated); color: var(--color-text-primary); padding: 10px 16px; cursor: pointer; overflow-wrap: anywhere; transition: border-color 0.2s var(--ease-out-quart), background 0.2s var(--ease-out-quart), transform 0.2s var(--ease-out-quart); }
@media (hover: hover) { button:hover:not(:disabled) { border-color: var(--color-border-hover); } }
button:active:not(:disabled) { transform: scale(0.98); }
button:disabled { cursor: default; opacity: 0.5; }
button.primary { background: var(--color-brand); border-color: var(--color-brand); color: var(--color-surface-elevated); font-weight: 600; }
@media (hover: hover) { button.primary:hover:not(:disabled) { background: var(--color-brand-light); } }
button.secondary { color: var(--color-text-secondary); }
button.link { padding: 4px 8px; border: none; background: transparent; font-size: 12px; color: var(--color-text-tertiary); }
@media (hover: hover) { button.link:hover:not(:disabled) { color: var(--color-text-primary); } }
.message { padding: 10px 14px; font-size: 13px; background: var(--color-accent-blue-bg); color: var(--color-accent-blue); border: 1px solid var(--color-accent-blue-border); border-radius: var(--radius-md); }
.message button { padding: 6px 12px; font-size: 12px; }
.loading { font-size: 12px; color: var(--color-text-tertiary); text-align: center; }
/* The waiting card says it on screen; this line stays for screen readers only. */
.loading.is-spoken { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
.is-waiting .card-date .ip-bone { margin-block: 4px; }
.is-waiting .meter-label { align-items: center; }
.is-waiting .meter-label { min-height: 22px; }
.is-waiting .meter > .ip-bone { margin-block: 5px; }
.is-waiting > .hint .ip-bone { margin-block: 5px; vertical-align: top; }
.modes-row { display: flex; gap: 10px; }
.modes-row button { flex: 1 1 0; display: inline-flex; align-items: center; justify-content: center; gap: 8px; min-height: 48px; padding: 12px 10px; border-radius: var(--radius-md); font-size: 14px; font-weight: 600; letter-spacing: .04em; white-space: normal; overflow-wrap: anywhere; line-height: 1.4; }
.modes-row button:not([data-recommended]):not(:disabled) { color: var(--color-brand); border-color: color-mix(in srgb, var(--color-brand) 35%, var(--color-border)); }
@media (hover: hover) { .modes-row button:not([data-recommended]):hover:not(:disabled) { background: color-mix(in srgb, var(--color-brand) 6%, var(--color-surface-elevated)); border-color: var(--color-brand); } }
.modes-row button:disabled { color: var(--color-text-muted); background: var(--color-surface-subtle); border-color: transparent; opacity: 1; }
.modes-row button[data-recommended] { flex-grow: 1.4; background: var(--color-brand); border-color: var(--color-brand); color: var(--paper-high); box-shadow: inset 0 -2px 0 rgba(0, 0, 0, .14), 0 12px 22px -14px var(--color-brand); }
@media (hover: hover) { .modes-row button[data-recommended]:hover:not(:disabled) { background: var(--color-brand-light); } }
.modes-row button[data-recommended]:disabled { opacity: .6; box-shadow: none; }
.modes-row button[data-recommended]::after { content: '→' / ''; font-weight: 400; transition: transform .25s var(--ease-out-quart); }
@media (hover: hover) { .modes-row button[data-recommended]:hover:not(:disabled)::after { transform: translateX(3px); } }

/* Focus study layer: covers the app chrome and the today card, one question per screen,
   with the answer slot fixed in the thumb zone. */
.study-backdrop { position: fixed; inset: 0; z-index: 59; background: var(--color-surface); touch-action: none; }
.study { position: fixed; inset: 0; z-index: 60; display: flex; flex-direction: column; height: 100vh; height: 100dvh; padding-top: env(safe-area-inset-top); background: radial-gradient(140% 55% at 50% 0%, color-mix(in srgb, var(--color-brand) 6%, transparent), transparent 70%), var(--color-surface); overscroll-behavior: contain; outline: none; animation: study-in 0.26s var(--ease-out-quart); }
dialog.study { margin: 0; width: 100%; max-width: none; max-height: none; border: 0; color: var(--color-text-primary); }
.study-head .switch-book { flex: none; }
.study-head { flex: none; width: 100%; max-width: 720px; margin: 0 auto; display: flex; align-items: center; gap: 12px; padding: 10px 16px 6px 8px; }
.study-progress { flex: 1; min-width: 0; display: grid; gap: 8px; }
.study-progress-item { display: grid; gap: 4px; }
.study-progress-text { display: flex; align-items: baseline; gap: 8px; font-size: 12px; letter-spacing: .04em; color: var(--color-text-tertiary); }
/* The count keeps the Today card's progress typography at 13px; only the label is quieter. */
.study-progress-text b { font-size: 13px; letter-spacing: 0; }
.screening-book::before { content: '· '; }
@media (max-width: 600px) {
  .study-progress-text.screening-progress { display: grid; grid-template-columns: 1fr auto; gap: 2px 6px; }
  .screening-book { grid-column: 1 / -1; grid-row: 2; overflow-wrap: anywhere; }
  .screening-book::before { content: none; }
}
.study-progress-text b { margin-inline-start: auto; white-space: nowrap; }
.study-progress .bar { height: 6px; background: color-mix(in srgb, var(--color-border) 75%, transparent); box-shadow: inset 0 1px 1px rgba(32, 43, 38, .06); }
.study-progress .bar i { min-width: 0; }
.study-progress .bar[data-full] i { background: var(--color-accent-green); }
/* Overflow starts at the reachable top; focused options keep their borders clear of the footer. */
.study-main { flex: 1; min-height: 0; width: 100%; max-width: 560px; margin: 0 auto; padding: 4px 16px 8px; display: flex; flex-direction: column; justify-content: safe center; gap: clamp(10px, 2.6vh, 22px); overflow-y: auto; scroll-padding-block: 8px; animation: study-q 0.24s var(--ease-out-quart); }
/* The prompt centers in the free space above; options sit next to the answer slot. */
.study-prompt { container-type: inline-size; margin-block: auto; text-align: center; }
/* Inline desktop cards can have less question space than the viewport height suggests. */
.study-main:not(.fill) { container: choice-question / size; }
/* The message lies where the group label is. */
@media (max-width: 1023px) { .study-notice + .study-main:not(.fill) .study-kind { visibility: hidden; } }
/* A fill question has no options to keep still, so its message stands between the card and the buttons. */
@media (max-width: 1023px) {
  .study-notice:has(+ .fill) { order: 1; height: auto; padding-inline: 16px; box-sizing: border-box; }
  .study-notice:has(+ .fill) ~ .study-foot { order: 2; }
  .study-notice:has(+ .fill) .ip-alert { position: static; }
}
/* Fill questions keep the prompt and word together. */
.study-main.fill .study-prompt { margin-block: 0; }
.study-notice { flex: none; position: relative; z-index: 2; width: 100%; max-width: 560px; height: 0; margin: 0 auto; }
.study-notice .ip-alert { position: absolute; top: 18px; inset-inline: 30px; animation: study-in .2s var(--ease-out-quart); }
/* Choice questions sit on a word card: a framed paper flashcard filling the space above the options. */
.study-main.choice .study-prompt { flex: 1 0 auto; display: flex; flex-direction: column; align-items: center; justify-content: center; margin-block: 0; padding: 44px 18px 20px; }
.study-main.choice .study-prompt, .study:not([data-compact-fill]) .study-main.fill:not(.practice-spelling) .study-prompt { position: relative; background: linear-gradient(175deg, var(--paper-high) 30%, color-mix(in srgb, var(--vocab-tint, var(--color-accent-green-bg)) 70%, var(--paper-high))); border: 1px solid var(--color-border); border-radius: var(--radius-xl); box-shadow: 0 1px 0 var(--paper-high) inset, 0 16px 34px -28px rgba(32, 43, 38, .45); isolation: isolate; }
.study-main.choice .study-prompt::before, .study:not([data-compact-fill]) .study-main.fill:not(.practice-spelling) .study-prompt::before { content: ''; position: absolute; inset: 6px; z-index: -1; border: 1px solid color-mix(in srgb, var(--color-border) 70%, transparent); border-radius: calc(var(--radius-xl) - 5px); pointer-events: none; }
.study:not([data-compact-fill]) .study-main.fill:not(.practice-spelling) .study-prompt { padding: 48px 12px 14px; }
.study:not([data-compact-fill]) .study-prompt > .study-kind { position: absolute; top: 16px; left: 16px; margin: 0; }
.study-kind { align-self: center; display: inline-flex; align-items: center; gap: 6px; margin-bottom: 10px; padding: 3px 10px 3px 8px; font: 600 11px/1.5 var(--font-sans); letter-spacing: .14em; color: var(--color-brand); background: var(--vocab-tint, var(--color-accent-green-bg)); border: 1px solid var(--tint-brand-border); border-radius: var(--radius-full); }
.study-kind::before { content: ''; width: 6px; height: 6px; border-radius: var(--radius-full); background: currentColor; }
.study-kind[data-kind='Review'] { color: var(--color-accent-blue); background: var(--color-accent-blue-bg); border-color: var(--color-accent-blue-border); }
.study-kind[data-kind='Extra'] { color: var(--color-accent-yellow); background: var(--color-accent-yellow-bg); border-color: var(--color-accent-yellow-border); }
.study-dir { font-size: 13px; letter-spacing: 0.04em; color: var(--color-text-tertiary); }
/* Word-family relation diagram. The prompt becomes a column so scored audio sits after the target. */
.study-prompt.linked { display: flex; flex-direction: column; }
.study-prompt.linked .audio-row { order: 1; }
.link { display: flex; flex-direction: column; align-items: center; min-width: 0; }
.link .link-word { --word-max: clamp(30px, 9vw, 40px); max-width: 100%; margin: 0; font-family: var(--font-latin); font-weight: 600; line-height: 1.2; font-size: min(var(--word-max), max(16px, 100cqi / (var(--chars, 1) * .6))); color: var(--color-text-primary); overflow-wrap: anywhere; }
.link-edge { display: flex; flex-direction: column; align-items: center; color: var(--color-border-hover); }
.link-edge::before { content: ''; width: 2px; height: 12px; margin-top: 6px; background: currentColor; border-radius: 1px; }
.link-edge svg { margin-bottom: 4px; }
.link-tag { display: inline-flex; align-items: baseline; flex-wrap: wrap; justify-content: center; gap: 2px 8px; max-width: 100%; margin-block: 3px; padding: 4px 14px; font: 600 15px/1.35 var(--font-latin); color: var(--color-brand); background: var(--vocab-tint, var(--color-accent-green-bg)); border: 1px solid var(--tint-brand-border); border-radius: var(--radius-full); }
.link-tag small { font: 500 13px/1.35 var(--font-sans); color: var(--color-text-secondary); animation: pop 0.26s var(--ease-spring); }
.link-tag.unknown { min-width: 64px; justify-content: center; color: var(--color-text-tertiary); background: transparent; border: 1.5px dashed var(--color-border-hover); }
.link-meaning { margin-bottom: 8px; font-size: clamp(20px, 6vw, 24px); font-weight: 600; letter-spacing: 0.04em; line-height: 1.35; color: var(--color-text-primary); overflow-wrap: anywhere; }
.link-slot { display: inline-flex; flex-direction: column; align-items: center; min-width: 104px; max-width: 100%; padding: 4px 18px; --word-max: clamp(26px, 8vw, 34px); font-family: var(--font-latin); font-weight: 600; line-height: 1.25; font-size: min(var(--word-max), max(16px, (100cqi - 40px) / (var(--chars, 1) * .6))); color: var(--color-text-muted); border: 2px dashed var(--color-border-hover); border-radius: var(--radius-md); overflow-wrap: anywhere; transition: background 0.2s var(--ease-out-quart), border-color 0.2s var(--ease-out-quart); }
.link-slot-meaning { padding-top: 4px; font: 600 17px/1.3 var(--font-sans); letter-spacing: 0.04em; color: var(--color-text-primary); }
.link-slot.filled .link-slot-meaning { color: var(--color-text-secondary); }
.link-slot.filled { color: var(--color-accent-green); background: var(--color-accent-green-bg); border: 2px solid var(--color-accent-green-border); }
.link-tag.answer { color: var(--color-accent-green); background: var(--color-accent-green-bg); border-color: var(--color-accent-green-border); }
.study-prompt.linked .letter-word { margin-top: 0; }
.text-zh { display: inline-block; margin-inline-start: 10px; white-space: nowrap; font-size: 13px; color: var(--color-text-tertiary); animation: pop 0.26s var(--ease-spring); }
.correct .text-zh, .wrong .text-zh { color: inherit; }
/* A long word shrinks until it fits the card: --chars is its length, .6em a safe average letter width. */
h3 { --word-max: clamp(34px, 10.5vw, 46px); margin-top: 6px; font-family: var(--font-latin); font-size: min(max(14px, var(--word-max) * max(var(--fit, 1), var(--fit-min, 0))), max(16px, 100cqi / (var(--chars, 1) * .6))); font-weight: 600; letter-spacing: -.015em; line-height: 1.2; overflow-wrap: anywhere; }
/* With height to spare a long prompt shrinks less. */
@media (min-height: 741px) { .study:not([data-compact-fill]) h3 { --fit-min: .78; } }
h3:lang(zh) { --word-max: clamp(26px, 7.5vw, 32px); font-family: var(--font-display); letter-spacing: 0.06em; }
.audio-row { min-height: 34px; margin-top: 12px; display: flex; align-items: center; justify-content: center; flex-wrap: wrap; gap: 8px; font-size: 13px; color: var(--color-text-tertiary); }
.audio-row.reserved { visibility: hidden; }
button.audio { display: inline-flex; align-items: center; gap: 6px; height: 32px; padding: 0 13px 0 10px; font-size: 12px; font-weight: 600; letter-spacing: .06em; white-space: nowrap; color: var(--color-text-secondary); background: color-mix(in srgb, var(--paper-high) 85%, transparent); border-radius: var(--radius-full); box-shadow: var(--shadow-rest); }
@media (hover: hover) { button.audio:hover:not(:disabled) { color: var(--color-brand); border-color: color-mix(in srgb, var(--color-brand) 40%, var(--color-border)); } }
.audio-icon { flex: none; color: var(--color-brand); }
@media (hover: hover) { button.audio:hover:not(:disabled) .audio-icon { color: var(--color-brand); } }
.audio-message:empty { display: none; }
/* A recording that takes longer than a moment shows it is on its way. */
button.audio[aria-disabled] { cursor: default; }
button.audio[aria-disabled]::before { content: ''; width: 15px; height: 15px; margin-right: -21px; box-sizing: border-box; border: 2px solid color-mix(in srgb, var(--color-brand) 25%, transparent); border-top-color: var(--color-brand); border-radius: var(--radius-full); animation: checking-in .2s .35s both, checking .8s linear infinite; }
button.audio[aria-disabled] .audio-icon { animation: arrow-out .2s .35s forwards; }
/* Room below the buttons is already there on a word card, so a message does not move the word. */
.study-main.choice .study-prompt:not(.linked) .audio-row { position: relative; }
.study-main.choice .study-prompt:not(.linked) .audio-message { position: absolute; top: calc(100% + 4px); inset-inline: 0; font-size: 12px; line-height: 20px; }
@media (pointer: coarse) { .audio-row { min-height: 42px; } button.audio { height: 40px; padding: 0 16px 0 13px; font-size: 13px; } }
.letter-word { -webkit-text-size-adjust: 100%; text-size-adjust: 100%; --letter-cell: 28px; --letter-size: 28px; margin-top: 14px; display: flex; flex-wrap: wrap; align-items: center; justify-content: center; gap: 12px; min-width: 0; }
.letter-word.stacked { flex-direction: column; flex-wrap: nowrap; align-items: center; row-gap: var(--row-gap, 10px); }
/* Each word is its own chip: word boundaries never depend on a gap the size of a letter. */
.letter-group { display: inline-flex; flex: none; align-items: center; gap: 3px; padding: 8px 12px; white-space: nowrap; background: var(--color-surface-elevated); border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); box-shadow: var(--shadow-rest); }
.visible-letter, .letter-input { flex: none; width: var(--letter-cell); height: calc(var(--letter-size) * 1.4); box-sizing: border-box; padding: 0; border: 0; border-radius: 8px; font: 600 var(--letter-size)/1 var(--font-latin); letter-spacing: 0; text-align: center; color: var(--color-text-primary); background: transparent; }
.visible-letter { display: grid; place-items: center; width: auto; padding-inline: 0.02em; white-space: pre; }
.visible-letter.punctuation { color: var(--color-text-tertiary); }
.letter-input { min-width: 0; appearance: none; box-shadow: inset 0 0 0 1.5px var(--color-border-hover); background: var(--color-surface-subtle); caret-color: var(--color-brand); transition: box-shadow 0.16s var(--ease-out-quart), background 0.16s var(--ease-out-quart); }
/* Override the shared form-field size so entered glyphs match the surrounding word. */
.letter-input { font-size: var(--letter-size) !important; }
.letter-input.filled { color: var(--color-brand); background: var(--vocab-tint, var(--color-accent-green-bg)); box-shadow: inset 0 0 0 1.5px var(--tint-brand-border); }
.letter-input:focus { outline: none; background: var(--color-surface-elevated); box-shadow: inset 0 0 0 2px var(--color-brand), 0 0 0 3px var(--vocab-tint, var(--color-accent-green-bg)); }
.letter-input:disabled { opacity: 1; -webkit-text-fill-color: currentColor; }
.letter-input.correct { color: var(--color-accent-green); background: var(--color-accent-green-bg); box-shadow: inset 0 0 0 1.5px var(--color-accent-green); }
.letter-input.wrong { color: var(--color-accent-red); background: var(--color-accent-red-bg); box-shadow: inset 0 0 0 1.5px var(--color-accent-red), inset 0 -4px 0 var(--color-accent-red); }
.correct-word { min-height: 34px; margin-top: 10px; line-height: 1.5; text-align: center; overflow-wrap: anywhere; }
/* An answer too long for the label's line moves below it as a whole. */
.correct-word strong { display: inline-block; max-width: 100%; font-family: var(--font-latin); font-weight: 600; font-size: 22px; letter-spacing: 0.01em; color: var(--color-accent-green); }
.correct-word.reserved { visibility: hidden; }
.typing-hint { font-size: 14px; line-height: 34px; color: var(--color-accent-red); }
.options { display: grid; grid-template-columns: 1fr; gap: 10px; }
.options button { position: relative; display: flex; align-items: center; gap: 14px; min-height: 56px; padding: 10px 54px 10px 12px; text-align: left; background: var(--paper-high); border-radius: var(--radius-lg); box-shadow: var(--shadow-rest); transition: border-color .2s var(--ease-out-quart), background .2s var(--ease-out-quart), box-shadow .25s var(--ease-out-quart), transform .2s var(--ease-out-quart), opacity .25s var(--ease-out-quart); }
@media (hover: hover) {
  .options button:hover:not(:disabled) { border-color: color-mix(in srgb, var(--color-brand) 45%, var(--color-border)); box-shadow: var(--shadow-hover); transform: translateY(-1px); }
  .options button:hover:not(:disabled) .key { color: var(--paper-high); background: var(--color-brand); border-color: var(--color-brand); box-shadow: inset 0 -2px 0 rgba(0, 0, 0, .2); }
}
.options button:active:not(:disabled) { transform: scale(.985); box-shadow: var(--shadow-active); }
.study button:focus-visible { outline: 2px solid var(--color-brand); outline-offset: 2px; }
.study-head .study-exit:focus-visible { outline-offset: -5px; }
.options button:disabled { opacity: 1; }
/* The other options step back by losing their frame and depth; their words stay readable. */
.options button:disabled:not(.correct, .wrong, .selected) { color: var(--color-text-muted); background: transparent; border-color: var(--color-border-subtle); box-shadow: none; }
.options button:disabled:not(.correct, .wrong, .selected) .key { opacity: .6; }
/* Keycaps double as the 1–4 shortcuts on desktop. */
.key { flex-shrink: 0; display: inline-grid; place-items: center; width: 28px; height: 28px; box-sizing: border-box; font: 600 12px/1 var(--font-latin); color: var(--color-text-secondary); background: var(--color-surface-subtle); border: 1px solid var(--color-border); border-radius: 8px; box-shadow: inset 0 -2px 0 color-mix(in srgb, var(--color-border-hover) 55%, transparent); transition: color .2s var(--ease-out-quart), background .2s var(--ease-out-quart), border-color .2s var(--ease-out-quart); }
.text { flex: 1; min-width: 0; font-size: 16px; line-height: 1.4; }
.options button.selected { border-color: var(--color-brand); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-brand) 14%, transparent); }
.options button.correct { color: var(--color-accent-green); font-weight: 600; background: var(--color-accent-green-bg); border-color: color-mix(in srgb, var(--color-accent-green) 55%, var(--color-accent-green-border)); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-accent-green) 12%, transparent); }
.options button.correct .key { color: var(--paper-high); background: var(--color-accent-green); border-color: var(--color-accent-green); box-shadow: none; }
.options button.wrong { color: var(--color-accent-red); background: var(--color-accent-red-bg); border-color: color-mix(in srgb, var(--color-accent-red) 45%, var(--color-accent-red-border)); box-shadow: 0 0 0 3px color-mix(in srgb, var(--color-accent-red) 10%, transparent); animation: shake 0.32s var(--ease-out-quart); }
.options button.wrong .key { color: var(--paper-high); background: var(--color-accent-red); border-color: var(--color-accent-red); box-shadow: none; }
/* The mark sits in reserved space, so scoring never wraps an option onto another line. */
.mark { position: absolute; top: calc(50% - 13px); right: 14px; width: 26px; height: 26px; display: grid; place-items: center; color: var(--paper-high); border-radius: var(--radius-full); animation: pop 0.26s var(--ease-spring); }
.correct .mark { background: var(--color-accent-green); box-shadow: 0 6px 14px -6px var(--color-accent-green); } .wrong .mark { background: var(--color-accent-red); box-shadow: 0 6px 14px -6px var(--color-accent-red); }
/* A slow check shows itself on the chosen option; a normal one finishes before this appears. */
.mark.checking { box-sizing: border-box; border: 2.5px solid color-mix(in srgb, var(--color-brand) 22%, transparent); border-top-color: var(--color-brand); animation: checking-in .2s .35s both, checking .8s linear infinite; }
.is-waiting .study-prompt { gap: 18px; }
.option-bone { display: flex; align-items: center; min-height: 56px; padding: 10px 16px; box-sizing: border-box; background: var(--paper-high); border: 1px solid var(--color-border-subtle); border-radius: var(--radius-lg); }
.spoken { position: absolute; width: 1px; height: 1px; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
/* Round summary: an accuracy ring, the three round counts and, once checked in, a seal stamp. */
.study-main.done { text-align: center; }
.study-done { display: flex; flex-direction: column; align-items: center; gap: 12px; animation: study-in .4s var(--ease-out-quart); }
.study-done .checkin.done { align-self: center; font-size: 15px; }
.done-mark { width: 72px; height: 72px; display: grid; place-items: center; color: var(--color-accent-green); background: var(--color-accent-green-bg); border: 1px solid var(--color-accent-green-border); border-radius: var(--radius-full); box-shadow: 0 0 0 8px color-mix(in srgb, var(--color-accent-green-bg) 50%, transparent); animation: pop .4s var(--ease-spring); }
.done-mark[data-unavailable] { color: var(--color-accent-yellow); background: var(--color-accent-yellow-bg); border-color: var(--color-accent-yellow-border); box-shadow: 0 0 0 8px color-mix(in srgb, var(--color-accent-yellow-bg) 50%, transparent); }
.done-ring { position: relative; width: 136px; height: 136px; margin-bottom: 4px; }
.done-ring svg { width: 100%; height: 100%; transform: rotate(-90deg); }
.done-ring circle { fill: none; stroke-width: 9; }
.done-ring-track { stroke: color-mix(in srgb, var(--color-border) 75%, transparent); }
.done-ring-value { stroke: var(--color-brand); stroke-linecap: round; stroke-dasharray: var(--accuracy) 100; animation: ring-draw 1s .1s var(--ease-out-expo) both; }
.done-ring-text { position: absolute; inset: 0; display: grid; place-content: center; grid-template-columns: auto auto; align-items: baseline; column-gap: 1px; }
.done-ring-text b { font: 600 38px/1 var(--font-display); color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.done-ring-text small { font: 600 14px var(--font-sans); color: var(--color-text-tertiary); }
.done-ring-text em { grid-column: 1 / -1; margin-top: 4px; font: 500 11px var(--font-sans); font-style: normal; letter-spacing: .16em; color: var(--color-text-tertiary); }
.study-done h2 { text-wrap: balance; font-family: var(--font-display); font-size: 26px; letter-spacing: .04em; outline: none; }
.study-done .done-detail { max-width: 420px; text-wrap: balance; }
.done-batch b, .done-stats b { font-family: var(--font-latin); color: var(--color-text-primary); font-variant-numeric: tabular-nums; }
.done-stats { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 8px; width: min(100%, 400px); margin: 4px 0 0; }
.done-stats > div { display: grid; gap: 2px; padding: 12px 8px; background: color-mix(in srgb, var(--color-surface-subtle) 65%, transparent); border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); }
.done-stats dt { font-size: 12px; color: var(--color-text-tertiary); }
.done-stats dd { margin: 0; font-size: 12px; color: var(--color-text-tertiary); }
.done-stats dd b { margin-right: 2px; font-size: 24px; font-weight: 600; }
.checkin.done.stamp > span { display: none; }
.checkin.done.stamp { margin-top: 6px; padding: 6px 14px; font-family: var(--font-display); letter-spacing: .14em; color: color-mix(in srgb, var(--seal) 80%, #000); background: color-mix(in srgb, var(--seal) 6%, transparent); border: 1.5px solid var(--seal); border-radius: 6px; box-shadow: inset 0 0 0 2px color-mix(in srgb, var(--seal) 12%, transparent); transform: rotate(-4deg); animation: stamp .5s .35s var(--ease-spring) both; }
.missed { width: min(100%, 400px); margin: 6px auto 0; text-align: left; }
.missed h3 { --word-max: 15px; display: flex; align-items: baseline; justify-content: space-between; gap: 12px; margin: 0 0 8px; font-family: var(--font-sans); letter-spacing: .02em; }
.missed h3 small { font-size: 12px; font-weight: 400; letter-spacing: 0; color: var(--color-text-tertiary); }
.missed ul { margin: 0; padding: 0; list-style: none; background: var(--paper-high); border: 1px solid var(--color-border-subtle); border-radius: var(--radius-md); }
/* A pair too long for one line puts the meaning under its word. */
.missed li { display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between; gap: 2px 16px; padding: 10px 14px; }
.missed li + li { border-top: 1px solid var(--color-border-subtle); }
.missed b { font: 600 16px/1.4 var(--font-latin); color: var(--color-text-primary); overflow-wrap: anywhere; }
.missed span { font-size: 14px; line-height: 1.5; color: var(--color-text-secondary); overflow-wrap: anywhere; }
/* Messages break after a comma, not inside a word. */
@media (max-width: 339.98px) { .learning :deep(.ip-alert), .study .ip-alert { text-wrap: balance; } }
@media (min-width: 340px) { .learning :deep(.ip-alert), .study .ip-alert { word-break: keep-all; overflow-wrap: anywhere; } }
.study-empty { text-align: center; color: var(--color-text-tertiary); }
.study-foot { flex: none; width: 100%; max-width: 560px; margin: 0 auto; display: flex; flex-wrap: wrap; gap: 10px; padding: 10px 16px calc(14px + env(safe-area-inset-bottom)); }
.study-foot .message, .study-foot .ip-alert, .study-foot .loading { flex: 1 1 100%; }
.study-foot .message, .study-foot .ip-alert { order: -2; }
/* A line that stands in for the buttons keeps their height, so the question above stays put. */
.study-foot .loading, .study-foot .ip-alert.is-alone { min-height: 54px; }
.study-btn { flex: 1 1 100%; min-height: 54px; font-size: 16px; font-weight: 600; letter-spacing: .06em; border-radius: var(--radius-lg); }
.study-btn.half { flex: 1 1 0; }
.study-btn.secondary { background: var(--paper-high); }
.study-btn.primary { display: inline-flex; align-items: center; justify-content: center; gap: 8px; box-shadow: inset 0 -2px 0 rgba(0, 0, 0, .14), 0 12px 22px -14px var(--color-brand); }
.study-btn.primary:not(.back)::after { content: '→' / ''; font-weight: 400; transition: transform .25s var(--ease-out-quart); }
@media (hover: hover) { .study-btn.primary:hover:not(:disabled)::after { transform: translateX(3px); } }
.study-btn.primary:disabled:not(.is-checking) { opacity: 1; color: var(--color-text-muted); background: var(--color-surface-subtle); border-color: var(--color-border); box-shadow: none; }
.study-btn.primary.is-checking:disabled { opacity: .8; }
.study-btn.is-checking::after { animation: arrow-out .2s .35s forwards; }
/* The wait shows on the button that started it, only once it is longer than a moment. */
.study-btn.is-checking { position: relative; }
.study-btn.is-checking::before { content: ''; position: absolute; top: calc(50% - 9px); right: 16px; width: 18px; height: 18px; box-sizing: border-box; border: 2.5px solid color-mix(in srgb, currentColor 28%, transparent); border-top-color: currentColor; border-radius: var(--radius-full); animation: checking-in .2s .35s both, checking .8s linear infinite; }
.study-keys { display: none; flex: 1 1 100%; align-items: center; gap: 16px; font-size: 12px; color: var(--color-text-muted); }
.study-keys > span { display: inline-flex; align-items: center; gap: 6px; white-space: nowrap; }
.study-keys kbd { display: inline-grid; place-items: center; min-width: 22px; height: 22px; box-sizing: border-box; padding: 0 6px; font: 600 11px/1 var(--font-latin); color: var(--color-text-secondary); background: var(--paper-high); border: 1px solid var(--color-border); border-bottom-width: 2px; border-radius: 6px; }
/* A mobile keyboard can shrink only the visual viewport, leaving height media queries unchanged. */
.study[data-compact-fill] .study-head { padding-top: 3px; }
.study[data-compact-fill] .study-main { padding-block: 5px; }
.study[data-compact-fill] h3:lang(zh) { --word-max: 22px; }
.study[data-compact-fill] .audio-row { margin-top: 6px; }
.study[data-compact-fill] .audio-row.reserved { min-height: 0; height: 0; margin-top: 0; }
.study[data-compact-fill] .correct-word.reserved { height: 0; min-height: 0; line-height: 0; margin-top: 0; }
.study[data-compact-fill] .letter-word { row-gap: 8px; }
.study[data-compact-fill] .link .link-word { --word-max: 26px; }
.study[data-compact-fill] .link-edge::before { height: 4px; margin-top: 2px; }
.study[data-compact-fill] .link-tag { margin-block: 2px; padding-block: 2px; }
.study[data-compact-fill] .link-meaning { margin-bottom: 4px; font-size: 18px; }
.study[data-compact-fill] .letter-group { padding-block: 4px; }
.study[data-compact-fill] .study-foot { padding-block: 5px calc(10px + env(safe-area-inset-bottom)); }
.study[data-compact-fill] :is(.study-btn, .ip-alert.is-alone) { min-height: 44px; }
.study[data-compact-fill] .study-kind { display: none; }
.study.is-inline[data-compact-fill] .study-head { padding-bottom: 4px; }
.study.is-inline[data-compact-fill] .study-main.fill:not(.practice-spelling) .study-prompt { padding: 0; }
/* The meaning stays in sight above the keyboard; the letters below it scroll when they need more room. */
.study[data-prompt-fixed] .study-main.fill:not(.practice-spelling) .study-prompt { display: flex; flex-direction: column; align-items: center; min-height: 0; }
.study[data-prompt-fixed] .study-main.fill:not(.practice-spelling) .study-prompt > :not(.letter-word) { flex: none; max-width: 100%; }
.study[data-prompt-fixed] .letter-word { align-self: stretch; min-height: 44px; padding: 3px 0; box-sizing: border-box; overflow-y: auto; scrollbar-width: none; }
.study[data-prompt-fixed] .letter-word.stacked { justify-content: safe center; }
.study[data-prompt-fixed] .study-prompt > h3 { margin-top: 0; }
.study[data-prompt-fixed] .study-prompt > .letter-word { margin-top: 6px; }
.study[data-one-row] .study-progress-text { display: none; }
.study[data-one-row] .study-head { padding-bottom: 0; }
.study[data-one-row] .study-exit { min-height: 32px; height: 32px; }
.study[data-one-row] .study-main { padding-block: 2px; }
.study[data-one-row] .study-prompt, .study[data-one-row] .study-main.fill:not(.practice-spelling) .study-prompt { display: flex; flex-direction: row; align-items: center; justify-content: center; gap: 16px; }
.study[data-one-row]:not(.is-inline) .study-main.linked .study-prompt { padding: 0; }
.study[data-one-row] .study-prompt > :is(*, h3, .letter-word) { margin-block: 0; }
.study[data-one-row] h3:lang(zh) { --word-max: 18px; min-width: 0; line-height: 1.3; }
.study:is([data-one-row], [data-tight]) .link { flex-direction: row; gap: 2px 8px; }
.study[data-tight] .link { flex-wrap: wrap; justify-content: center; }
.study[data-tight] h3:lang(zh) { --word-max: 18px; }
.study[data-tight] .link-tag { margin-block: 0; padding-block: 1px; font-size: 14px; }
.study:is([data-one-row], [data-tight]) .link .link-word { --word-max: 20px; white-space: nowrap; }
.study:is([data-one-row], [data-tight]) .link-edge { flex-direction: row; gap: 4px; }
.study:is([data-one-row], [data-tight]) .link-edge::before { display: none; }
.study:is([data-one-row], [data-tight]) .link-edge svg { margin: 0; transform: rotate(-90deg); }
.study:is([data-one-row], [data-tight]) .link-meaning { margin: 0; font-size: 16px; }
.study[data-one-row] .study-main.fill:not(.practice-spelling) .study-prompt > :not(.letter-word) { flex: 0 1 auto; }
.study[data-tight] .link .link-word { line-height: 1.1; }
.study[data-one-row] .study-prompt > .letter-word { flex: none; align-self: center; max-width: 58%; max-height: 100%; }
.study[data-one-row] :is(.audio-row, .correct-word).reserved { display: none; }
@media (min-width: 560px) { .card { padding: 24px; } }
@media (hover: none) { .key { display: none; } .options button { padding-inline-start: 18px; } }
/* On tablets the header lines up with the question column. */
@media (min-width: 592px) and (max-width: 1023px) { .study-head { max-width: 576px; padding-right: 24px; } }
@media (max-width: 480px) { .card { padding: 16px; } }
/* The relation diagram is taller than a single prompt, so common phone heights tighten it first. */
@media (max-height: 740px) {
  .audio-row { min-height: 36px; margin-top: 8px; }
  button.audio { height: 34px; }
  .study:not(.is-inline) .study-main.choice .study-prompt { padding-block: 40px 14px; }
  .study:not(.is-inline, [data-compact-fill]) .study-main.fill:not(.practice-spelling) .study-prompt { padding: 40px 12px 14px; }
  .study:not(.is-inline) .study-main.linked { gap: 10px; }
  .study:not(.is-inline) .study-main.linked .study-prompt { padding: 40px 14px 12px; }
  .study:not(.is-inline) .study-main.linked .options button { min-height: 50px; padding-block: 8px; }
  .study:not(.is-inline) .link .link-word { --word-max: 30px; }
  .study:not(.is-inline) .link-edge::before { height: 8px; margin-top: 4px; }
  .study:not(.is-inline) .link-slot { --word-max: 26px; }
  .study-notice .ip-alert { top: 14px; padding-block: 2px; }
}
/* Short viewports tighten spacing first; only the question area may scroll. */
@media (max-height: 640px) {
  .study-main { gap: 8px; }
  .study:not(.is-inline) .study-main.choice .study-prompt { padding: 12px; border-radius: var(--radius-lg); }
  .study:not(.is-inline) .study-main.choice .study-prompt::before { inset: 4px; border-radius: calc(var(--radius-lg) - 3px); }
  .study:not(.is-inline) .study-main.choice .study-prompt > .study-kind { top: 12px; left: 12px; }
  .study:not(.is-inline) .study-main.choice .study-prompt:is(.linked, .long) > .study-kind { display: none; }
  /* The relation diagram already needs the full height there, so it drops the card chrome. */
  .study:not(.is-inline) .study-main.choice.linked .study-prompt { padding: 0; background: none; border: 0; box-shadow: none; }
  .study:not(.is-inline) .study-main.choice.linked .study-prompt::before { display: none; }
  h3 { --word-max: 30px; }
  .link .link-word { --word-max: 28px; }
  .link-slot { --word-max: 24px; }
  .audio-row { margin-top: 6px; }
  .options { gap: 7px; }
  .options button { min-height: 46px; padding-block: 7px; }
  .text { font-size: 15px; }
  .study-btn { min-height: 48px; }
}
/* Without the card's empty top a message has to take its own line. */
@media (max-height: 640px) and (max-width: 1023px) {
  .study-notice:has(+ .choice.linked) { height: auto; padding-inline: 16px; }
  .study-notice:has(+ .choice.linked) .ip-alert { position: static; }
}
@media (max-height: 600px) and (max-width: 1023px) {
  .study-notice { height: auto; padding-inline: 16px; box-sizing: border-box; }
  .study-notice .ip-alert { position: static; }
}
/* Zoomed in this far, a fixed header and footer would leave no room to read, so everything scrolls. */
@media (max-height: 300px) and (max-width: 1023px) {
  .study .study-prompt > .study-kind { display: none; }
  .study:not([data-compact-fill]) { overflow-y: auto; }
  .study:not([data-compact-fill]) .study-main { flex: none; min-height: 0; overflow: visible; container: none; }
}
/* The same header and footer as a fill question above the keyboard, so nothing jumps between the two. */
@media (max-height: 600px) and (max-width: 1023px) {
  .study-head { padding-top: 3px; }
  .study-foot { padding-block: 5px calc(10px + env(safe-area-inset-bottom)); }
  .study-btn, .study-foot .ip-alert.is-alone, .study-foot .loading { min-height: 44px; }
}
@media (max-height: 600px) {
  .study:not(.is-inline) .study-main.linked { gap: 6px; }
  .study:not(.is-inline) .study-main.linked .options button { min-height: 44px; padding-block: 5px; }
  .study:not(.is-inline) .link :is(.link-word, .link-slot) { --word-max: 24px; }
  .linked .audio-row { margin-top: 7px; }
}
@container choice-question (max-height: 420px) {
  /* Short phones give the space back to the question: the card loses its group label and most padding. */
  .study-main.choice .study-prompt { padding: 14px 12px 12px; }
  .study-main.choice .study-prompt > .study-kind { display: none; }
  h3 { --word-max: 30px; }
  .link .link-word { --word-max: 28px; }
  .link-slot { --word-max: 24px; }
  .audio-row { margin-top: 6px; }
  .options { gap: 7px; }
  .options button { min-height: 44px; padding-block: 6px; }
  .text { font-size: 15px; }
}
/* A phone held sideways has width to spare but no height: the options sit beside the word. */
@media (max-height: 480px) and (min-width: 500px) and (max-width: 1023px) {
  .study-head, .study-main, .study-foot { max-width: 860px; }
  .study-main.choice { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); align-items: safe center; gap: 16px; }
  .study-main.choice .study-prompt { min-height: 100%; box-sizing: border-box; }
  .study-foot { padding-block: 6px calc(8px + env(safe-area-inset-bottom)); }
  /* The letters stand beside the word family's diagram, which leaves room for the answer and its recordings. */
  .study-main.fill .study-prompt.linked { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); align-content: center; align-items: center; column-gap: 24px; }
  .study-main.fill .study-prompt.linked .link { grid-column: 1; grid-row: 1 / span 3; }
  .study-main.fill .study-prompt.linked > :is(.letter-word, .correct-word, .audio-row) { grid-column: 2; }
  .study-main.done:has(.missed) { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); align-items: start; gap: 24px; }
  .study-notice { max-width: 860px; }
  .study-done { gap: 6px; }
  .done-mark { width: 48px; height: 48px; box-shadow: none; }
  .done-ring { width: 84px; height: 84px; margin-bottom: 0; }
  .done-ring-text b { font-size: 24px; }
  .done-ring-text em { margin-top: 1px; }
  .study-done h2 { font-size: 20px; }
  .done-stats > div { padding-block: 6px; }
}
@media (max-height: 480px) and (min-width: 640px) and (max-width: 1023px) {
  /* Today's action stands beside the task, on the first screen. */
  .daily-tasks:has(> .modes-row) { grid-template-columns: minmax(0, 1fr) auto; align-items: start; column-gap: 20px; padding-block: 12px; }
  .daily-tasks > :not(.card, .modes-row, .rizhi-scene) { grid-column: 1 / -1; }
  .daily-tasks > .modes-row button { min-width: 116px; }
  .daily-tasks > .modes-row button:only-child { min-width: 200px; }
  .daily-tasks > .card { gap: 8px; }
  .daily-tasks .meter { padding-block: 8px; gap: 5px; }
  /* A failed read shows its retry beside the title, on the first screen. */
  .daily-tasks:not(:has(> .modes-row)):has(> .ip-alert) { grid-template-columns: auto minmax(0, 1fr); align-items: center; column-gap: 20px; }
  .daily-tasks:not(:has(> .modes-row)) > .ip-alert { grid-column: 2; }
}
/* Without the height for a line of its own, the check-in is stamped beside the ring. */
@media (max-height: 480px) and (min-width: 500px), (max-height: 700px) and (min-width: 1024px) {
  .study-done { position: relative; }
  .done-ring { width: 92px; height: 92px; }
  .done-ring-text b { font-size: 26px; }
  .study-done > :is(.done-ring, .done-mark) ~ .checkin.done.stamp { position: absolute; top: 24px; left: calc(50% + 56px); margin: 0; padding: 4px 9px; font-size: 13px; letter-spacing: .08em; white-space: nowrap; }
  .study-done > .done-mark ~ .checkin.done.stamp { top: 8px; }
}
/* More of a summary or of the options than fits fades out above the buttons until it is scrolled to its end. */
@supports (animation-timeline: scroll()) {
  .study-main.done { mask-image: linear-gradient(#000 calc(100% - var(--summary-fade)), transparent); animation: summary-fade linear both; animation-timeline: scroll(self); }
  .study-main.choice { mask-image: linear-gradient(#000 calc(100% - var(--summary-fade)), transparent); animation: study-q .24s var(--ease-out-quart), summary-fade linear both; animation-timeline: auto, scroll(self); }
  @media (prefers-reduced-motion: reduce) { .study-main.choice { animation-name: none, summary-fade; } }
}
@property --summary-fade { syntax: '<length>'; inherits: false; initial-value: 0px; }
@keyframes summary-fade { from { --summary-fade: 36px; } 90%, to { --summary-fade: 0px; } }
/* A low desktop window keeps the actions on its first screen, as short phones do. */
@media (min-width: 1024px) and (max-height: 640px) { .day-done .checkin ~ .hint:nth-of-type(n + 3) { display: none; } }
/* The inline session inherits the available height from the portal content area. */
.today.is-replaced { display: none; }
@media (min-width: 1024px) {
  .today { display: grid; grid-template-columns: minmax(0, 1.65fr) minmax(220px, 1fr); gap: 16px; }
  .today > .checkins { grid-column: 1 / -1; grid-row: 2; }
  .today { gap: 18px; }
  button.practice-entry { align-items: flex-start; flex-direction: column; justify-content: space-between; gap: 22px; padding: 26px; }
  .practice-book { width: 46px; height: 58px; border-left-width: 6px; }
  .practice-book::before { left: 9px; top: 18px; width: 18px; height: 8px; }
  .practice-book i { right: 6px; width: 8px; height: 14px; }
  .entry-kicker { display: block; margin-bottom: 4px; }
  .entry-arrow { position: absolute; right: 24px; bottom: 24px; width: 44px; height: 44px; }
  .entry-copy { padding-right: 56px; }
  .entry-copy strong { font-size: 26px; }
  .daily-tasks { padding: 26px 28px; }
  .study.is-inline { --desk-pad: clamp(18px, 2.4vw, 36px); position: relative; inset: auto; z-index: auto; flex: 1; min-height: 0; height: auto; padding: 0; border: 1px solid var(--color-border); border-radius: var(--radius-lg); background: linear-gradient(180deg, var(--paper-high), color-mix(in srgb, var(--paper-high) 70%, var(--color-surface))); border-radius: var(--radius-xl); box-shadow: var(--shadow-rest), 0 30px 60px -48px rgba(32, 43, 38, .35); overflow: hidden; }
  .study-head { max-width: none; gap: 16px; padding: 16px var(--desk-pad) 16px calc(var(--desk-pad) - 10px); border-bottom: 1px solid var(--color-border-subtle); }
  .study-progress { grid-auto-columns: minmax(0, 1fr); grid-auto-flow: column; gap: 24px; }
  .study-main { max-width: none; padding: var(--desk-pad); }
  .study-main.choice { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); align-items: safe center; gap: var(--desk-pad); }
  .study-main.choice .study-prompt { min-height: 100%; margin: 0; padding: 52px 28px 30px; }
  .study-main.choice .study-prompt > .study-kind { top: 20px; left: 20px; }
  /* Fill questions keep their natural height so phrase rows can still stack inside the measured area. */
  .study.is-inline .study-main.fill:not(.practice-spelling) .study-prompt { align-self: center; width: min(100%, 680px); box-sizing: border-box; padding: 52px 32px 22px; }
  .choice h3:lang(en):not(.link-word) { --word-max: clamp(42px, 4.4vw, 62px); }
  .choice h3:lang(zh) { --word-max: clamp(30px, 2.8vw, 38px); }
  /* The words to look at again sit beside the result, so both stay visible without scrolling. */
  .study-main.done:has(.missed) { display: grid; grid-template-columns: minmax(0, 1fr) minmax(0, 1fr); align-items: safe center; gap: var(--desk-pad); }
  /* A list longer than the view scrolls past the result, which stays in place. */
  .study-main.done:has(.missed li:nth-child(6)) { align-items: start; }
  .study-main.done:has(.missed) .study-done { position: sticky; top: 0; }
  .study-main.done .missed { margin-block: 0; }
  .choice .audio-row { margin-top: 18px; }
  .options { gap: 12px; }
  .options button, .option-bone { min-height: 60px; }
  .options button { padding-inline: 14px 56px; }
  .study-foot { max-width: none; align-items: center; justify-content: flex-end; padding: 14px var(--desk-pad); background: color-mix(in srgb, var(--color-surface-subtle) 35%, transparent); border-top: 1px solid var(--color-border-subtle); }
  .study-foot .study-btn { flex: 0 1 184px; min-height: 48px; font-size: 15px; }
  .study-keys { order: -1; flex: 1; }
  /* The footer has room beside the button, so the message takes the place of the key hints there. */
  .study-notice { position: static; }
  .study-notice .ip-alert { inset: auto auto 16px var(--desk-pad); min-width: 320px; animation: none; }
  .practice-spelling { display: grid; grid-template-columns: 1fr 1fr; grid-template-rows: 1fr auto 1fr; align-items: center; }
  .practice-spelling .study-prompt { grid-column: 1; grid-row: 1 / -1; align-content: center; align-self: stretch; padding: 20px; background: linear-gradient(175deg, var(--paper-high) 30%, color-mix(in srgb, var(--vocab-tint, var(--color-accent-green-bg)) 70%, var(--paper-high))); border: 1px solid var(--color-border); border-radius: var(--radius-xl); }
  .practice-spelling .practice-hint { margin-top: 10px; }
  .practice-spelling .practice-input { grid-column: 2; grid-row: 2; justify-self: center; max-width: 100%; }
  .practice-spelling .practice-scored { grid-column: 2; grid-row: 3; align-self: start; }
}
@media (min-width: 1024px) and (max-height: 740px) {
  /* A scored fill question shows its answer and recordings without scrolling. */
  .study.is-inline .study-head { padding-block: 10px; }
  .study.is-inline .study-foot { padding-block: 10px; }
  .study.is-inline .study-main.fill { padding-block: 12px; }
  .study.is-inline .study-main.fill:not(.practice-spelling) .study-prompt { padding: 30px 28px 12px; }
  .study.is-inline .study-main.fill :is(.audio-row, .letter-word, .correct-word) { margin-top: 6px; }
  .study.is-inline .study-main.fill .link .link-word { --word-max: 30px; }
  .study.is-inline .study-main.fill .link-edge::before { height: 5px; margin-top: 2px; }
  .study.is-inline .study-main.fill .link-edge svg { margin-bottom: 0; }
  .study.is-inline .study-main.fill .link-meaning { margin-bottom: 2px; }
  .today { gap: 12px; }
  .today { --today-gap: 12px; }
  .daily-tasks { padding-block: 14px; gap: 12px; }
  .daily-tasks > .card { gap: 9px; }
}
.letter-word:has(.letter-group:nth-child(5)) { row-gap: 8px; }
.letter-word:has(.letter-group:nth-child(5)) .letter-group { padding-block: 4px; }
@media (min-width: 1024px) and (hover: hover) { .study-keys { display: flex; } }
/* Forced colours drop shadows and backgrounds, which carry the blanks, the marks and the bars. */
@media (forced-colors: active) {
  .bar { border: 1px solid CanvasText; }
  .bar i { background: Highlight !important; forced-color-adjust: none; }
  .letter-input { border: 1px solid CanvasText; }
  .letter-input:focus { outline: 2px solid Highlight; outline-offset: 1px; }
  .letter-input.wrong { border: 2px dashed CanvasText; text-decoration: line-through; }
  .options button.selected, .options button.correct { outline: 2px solid Highlight; }
  .options button.wrong { border-style: dashed; }
  .mark svg { stroke: CanvasText; }
  .card-icon { forced-color-adjust: none; color: CanvasText; background: Canvas; box-shadow: none; }
  .audio-icon { color: CanvasText; }
}
@keyframes arrow-out { to { opacity: 0; } }
@keyframes checking-in { from { opacity: 0; } }
@keyframes checking { to { transform: rotate(1turn); } }
@keyframes study-in { from { opacity: 0; transform: translateY(14px); } to { opacity: 1; transform: none; } }
@keyframes study-q { from { opacity: 0; transform: translateX(18px); } to { opacity: 1; transform: none; } }
@keyframes pop { 0% { transform: scale(0.6); opacity: 0; } 100% { transform: scale(1); opacity: 1; } }
@keyframes ring-draw { from { stroke-dasharray: 0 100; } }
@keyframes stamp { from { opacity: 0; transform: rotate(-4deg) scale(1.6); } to { opacity: 1; transform: rotate(-4deg) scale(1); } }
@keyframes shake { 0%, 100% { transform: translateX(0); } 25% { transform: translateX(-4px); } 75% { transform: translateX(4px); } }
@media (prefers-reduced-motion: reduce) { .study, .study-main, .study-notice .ip-alert, .options button, .options button.wrong, .mark, .checkin.done, .checkin.done.stamp, .link-tag small, .text-zh, .study-done, .done-mark, .done-ring-value { animation: none; } .options button, .key { transition: none; } }
@media (prefers-reduced-motion: reduce) { button.practice-entry, .practice-book, .entry-arrow, .modes-row button::after { transition: none; transform: none !important; } }
@media (max-width: 480px) { .daily-tasks { padding: 18px 16px 16px; gap: 14px; } .card-icon { width: 40px; height: 40px; border-radius: 12px; } .card-percent { font-size: 28px; } .daily-tasks .meter { padding: 12px 14px; } }
/* On short phones the action still has to clear the tab bar below a teacher's note. */
@media (max-width: 480px) and (max-height: 740px) { .daily-tasks { padding-block: 14px 12px; gap: 10px; } .daily-tasks > .card { gap: 10px; } .daily-tasks .meter { gap: 7px; padding-block: 10px; } .daily-tasks > .card > .hint, .day-done .checkin ~ .hint:nth-of-type(n + 3) { display: none; } .teacher-note { padding-block: 8px; } }
@media (max-width: 480px) and (max-height: 600px) { .free-review p { line-height: 1.45; } .free-review .due-count { padding-block: 4px; } .free-review .due-count b { font-size: 24px; } .free-review .card-icon { width: 32px; height: 32px; } .free-review h2 { font-size: 18px; } .card:has(.day-done, .teacher-note) .meter .hint, .daily-tasks:has(> .modes-row) .day-done :is(.hint:not([data-brief]), .detail) { display: none; } .day-done { gap: 4px; } .daily-tasks:has(> .modes-row) .day-done { display: flex; flex-flow: row wrap; align-items: center; gap: 4px 10px; } .day-done .checkin { margin: 0; padding-block: 3px; } }
.practice-meta,.practice-hint { color:var(--color-text-secondary); font-size:13px; }
.practice-input { flex:none; margin-top:6px; width:min(100%,380px); box-sizing:border-box; align-self:center; min-height:52px; text-align:center; font:500 20px var(--font-latin); color:var(--color-text-primary); background:var(--color-surface-elevated); border:1px solid var(--color-border-hover); border-radius:var(--radius-md); }
.practice-input:focus-visible { outline:2px solid var(--color-brand); }
.practice-input.wrong { background:var(--color-accent-red-bg); border-color:var(--color-accent-red); }
.practice-input.correct { background:var(--color-accent-green-bg); border-color:var(--color-accent-green); }
.practice-scored.reserved { visibility:hidden; }
.study[data-compact-fill] .practice-scored.reserved { display:none; }
.practice-scored { min-height:32px; line-height:32px; text-align:center; overflow-wrap:anywhere; }
.practice-scored b { color:var(--color-brand); font:600 21px var(--font-latin); }
/* 日知 and 明窗: brand tints use the role colour; paper keeps the accent green. */
:root[data-skin="rizhi"] .learning, :root[data-skin="rizhi"] .study, :root[data-skin="mingchuang"] .learning, :root[data-skin="mingchuang"] .study { --vocab-tint: var(--tint-brand); }

/* 日知: today's task is a 青绿山水 hero. The landscape lies under a white wash on the left that keeps
   the text legible; the day's percentage becomes a ring. */
:root[data-skin="rizhi"] .daily-tasks { overflow: hidden; isolation: isolate; border: 0; border-radius: var(--radius-xl); background: #f3f6f0; box-shadow: 0 18px 40px -26px rgba(31, 42, 46, .35); }
:root[data-skin="rizhi"] .rizhi-scene { z-index: -2; }
/* Below the two-column hero the ring sits where the sun would rise. */
@media (max-width: 1023px) { :root[data-skin="rizhi"] .rizhi-scene :deep(.rizhi-sun) { display: none; } }
@media (max-width: 480px) and (max-height: 740px) { :root[data-skin="rizhi"] .daily-tasks .card-percent { width: 52px; height: 52px; font-size: 17px; } }
:root[data-skin="rizhi"] .daily-tasks::after { content: ''; position: absolute; inset: 0; z-index: -1; pointer-events: none; background: linear-gradient(180deg, rgba(255, 255, 255, .9) 0, rgba(255, 255, 255, .78) 55%, rgba(255, 255, 255, .35) 100%); }
:root[data-skin="rizhi"] .daily-tasks .card-icon { border-radius: 12px; box-shadow: none; }
:root[data-skin="rizhi"] .daily-tasks .card-title h2 { font-size: 22px; }
:root[data-skin="rizhi"] .daily-tasks .meter { background: rgba(255, 255, 255, .72); box-shadow: inset 0 0 0 1px rgba(255, 255, 255, .8); backdrop-filter: blur(6px); -webkit-backdrop-filter: blur(6px); }
:root[data-skin="rizhi"] .daily-tasks .bar { background: rgba(31, 42, 46, .08); box-shadow: none; }
:root[data-skin="rizhi"] .daily-tasks .bar i { background: var(--color-brand); }
:root[data-skin="rizhi"] .daily-tasks .meter .hint::before { background: var(--rizhi-citrus); box-shadow: 0 0 0 1px color-mix(in srgb, var(--rizhi-citrus) 60%, #8a9a2a); }
:root[data-skin="rizhi"] .card-percent { display: flex; align-items: center; justify-content: center; width: 64px; height: 64px; border-radius: 50%; font-size: 20px; background: radial-gradient(closest-side, #fff 76%, transparent 78% 100%), conic-gradient(var(--color-brand) calc(var(--pct, 0) * 1%), rgba(31, 42, 46, .1) 0); }
:root[data-skin="rizhi"] .card-percent small { margin: 0.5em 0 0 1px; font-size: 10px; }
:root[data-skin="rizhi"] .modes-row button { border-radius: var(--radius-full); }
:root[data-skin="rizhi"] .modes-row button:not([data-recommended]):not(:disabled) { background: rgba(255, 255, 255, .85); }
:root[data-skin="rizhi"] button.practice-entry { border-radius: var(--radius-xl); }
:root[data-skin="rizhi"] .practice-book { background: var(--seal); }
:root[data-skin="rizhi"] .entry-kicker { display: block; color: var(--color-brand); }
@media (min-width: 1024px) {
  :root[data-skin="rizhi"] .today { grid-template-columns: minmax(0, 1fr) minmax(240px, 300px); grid-template-areas: "hero hero" "checks sprint"; align-items: start; }
  :root[data-skin="rizhi"] .today > .checkins { grid-area: checks; }
  /* The opened calendar reaches under 单元突击 as well: its column is 300px and the gap 18px. */
  :root[data-skin="rizhi"] .today > .checkins :deep(.calendar) { margin-right: calc(-300px - var(--today-gap, 18px)); }
  :root[data-skin="rizhi"] .today > .daily-tasks { grid-area: hero; }
  :root[data-skin="rizhi"] .today > .practice-entry { grid-area: sprint; }
  /* Beside the check-in strip the entry keeps the strip's height, so it stays the phone's single row. */
  :root[data-skin="rizhi"] button.practice-entry { flex-direction: row; align-items: center; height: 84px; gap: 14px; padding: 9px 18px; }
  :root[data-skin="rizhi"] .today > .checkins :deep(.strip) { min-height: 84px; }
  :root[data-skin="rizhi"] .practice-book { width: 32px; height: 40px; border-left-width: 4px; }
  :root[data-skin="rizhi"] .practice-book::before { left: 6px; top: 12px; width: 12px; height: 6px; }
  :root[data-skin="rizhi"] .practice-book i { right: 4px; width: 6px; height: 10px; }
  :root[data-skin="rizhi"] .entry-copy { padding-right: 0; }
  :root[data-skin="rizhi"] .entry-copy strong { font-size: 19px; }
  :root[data-skin="rizhi"] .entry-kicker { margin-bottom: 0; }
  :root[data-skin="rizhi"] .entry-arrow { position: static; width: 38px; height: 38px; }
  :root[data-skin="rizhi"] .daily-tasks { min-height: 290px; align-content: center; padding: 30px 34px; }
  :root[data-skin="rizhi"] .daily-tasks::after { background: linear-gradient(90deg, rgba(255, 255, 255, .92) 0, rgba(255, 255, 255, .8) 38%, rgba(255, 255, 255, .15) 66%, rgba(255, 255, 255, 0) 100%); }
  :root[data-skin="rizhi"] .daily-tasks > .card { position: relative; }
  :root[data-skin="rizhi"] .daily-tasks:has(.card-percent) > .card { padding-right: 210px; }
  :root[data-skin="rizhi"] .daily-tasks:has(.card-percent) > :is(.modes-row, .ip-alert, .loading) { width: calc(100% - 210px); }
  :root[data-skin="rizhi"] .daily-tasks .card-percent { position: absolute; top: 50%; right: 0; width: 168px; height: 168px; margin-top: -84px; font-size: 44px; background: radial-gradient(closest-side, #fff 80%, transparent 81% 100%), conic-gradient(var(--color-brand) calc(var(--pct, 0) * 1%), rgba(255, 255, 255, .6) 0); box-shadow: 0 16px 36px -20px rgba(31, 42, 46, .5); }
  :root[data-skin="rizhi"] .daily-tasks .card-percent small { font-size: 14px; }
}

/* 明窗: today's bars fill with the indigo gradient, and 单元突击 becomes a filled indigo-to-violet card. */
:root[data-skin="mingchuang"] .daily-tasks .bar i { background: linear-gradient(90deg, var(--color-brand-light), var(--color-brand)); }
:root[data-skin="mingchuang"] .modes-row button { border-radius: 12px; }
:root[data-skin="mingchuang"] button.practice-entry { color: #fff; border: 0; background: var(--mingchuang-gradient); box-shadow: 0 14px 30px -18px color-mix(in srgb, var(--color-brand) 80%, transparent); }
:root[data-skin="mingchuang"] button.practice-entry::after { background: repeating-radial-gradient(circle at 115% 120%, transparent 0 17px, rgba(255, 255, 255, .12) 18px, transparent 19px 26px); }
@media (hover: hover) { :root[data-skin="mingchuang"] button.practice-entry:hover:not(:disabled) { border-color: transparent; box-shadow: 0 20px 36px -18px color-mix(in srgb, var(--color-brand) 90%, transparent); } }
:root[data-skin="mingchuang"] .practice-book { background: #fff; border-left-color: color-mix(in srgb, var(--color-brand) 30%, #fff); box-shadow: 6px 8px 14px -8px rgba(15, 21, 38, .5); }
:root[data-skin="mingchuang"] .practice-book::before { border-block-color: var(--color-brand-lighter); }
:root[data-skin="mingchuang"] .entry-kicker { color: rgba(255, 255, 255, .88); }
:root[data-skin="mingchuang"] .entry-copy small { color: rgba(255, 255, 255, .9); }
:root[data-skin="mingchuang"] .entry-arrow { color: #fff; background: rgba(255, 255, 255, .2); }
</style>
