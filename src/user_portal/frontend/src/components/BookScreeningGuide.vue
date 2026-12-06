<template>
  <div class="guide-surface">
    <main>
      <nav class="guide-nav" aria-label="页面导航">
        <a href="index.html">← 使用指南</a>
        <button type="button" class="share-button" @click="share">复制分享链接</button>
      </nav>
      <div v-if="copyState" class="share-feedback" role="status">
        <span v-if="copyState === 'copied'">分享链接已复制</span>
        <label v-else>请长按或选中下方链接复制
          <input ref="urlField" :value="shareUrl" readonly @focus="urlField?.select()" />
        </label>
      </div>
      <header>
        <h1>用单词筛查整理生词本</h1>
        <p class="intro">从一本词书里挑出还不熟的词，核对后再加入自己的生词本。</p>
        <div class="guide-actions">
          <a class="screening-link" :href="screeningUrl">去单词筛查</a>
          <a class="demo-jump" href="#walkthrough">看操作动图 ↓</a>
        </div>
      </header>
      <div class="guide-layout">
        <article aria-label="单词筛查步骤">
          <section>
            <h2>从哪里开始？</h2>
            <p class="path">日常 › 背单词 › 学习计划 › 生词本</p>
            <p>在「单词筛查」卡片点<strong>选择词书，开始筛查</strong>。选好一本书，再点<strong>开始筛查</strong>。</p>
          </section>
          <section>
            <h2>看到英文单词，怎么选？</h2>
            <p>记得就点对应的中文释义，选完会进入下一词。想听读音，可以点单词下方的「英」或「美」。</p>
            <ul>
              <li><strong>选对了</strong>，这个词不会进入待加入清单。</li>
              <li><strong>选错了</strong>，它会留在清单里，可以稍后复核。</li>
              <li><strong>想不起来</strong>，就点同名按钮。这个词会在清单中预先勾选，并显示释义。</li>
            </ul>
          </section>
          <section>
            <h2>怎样把词加入生词本？</h2>
            <p>随时退出答题，回到卡片点<strong>查看待加入的词</strong>。点<strong>复核全部错词</strong>，可以把各本词书中还没复核的错词再答一次。答对的词会移出清单；仍然答错或想不起来的词会自动勾选。</p>
            <p>核对勾选项，点<strong>加入所选 … 个词</strong>，这些词才会进入生词本。</p>
          </section>
          <aside><strong>一次筛不完？</strong>进度会自动保存。下次点「继续筛查」就能接着答；中途更换词书，换回来也能继续。</aside>
        </article>
        <figure id="walkthrough">
          <div class="demo-head">
            <h2>操作演示</h2>
            <button type="button" aria-controls="demo" @click="playing = !playing">{{ playing ? '停止动图' : '播放动图' }}</button>
          </div>
          <img id="demo" :src="playing ? 'screening-demo.gif' : 'screening-preview.png'" width="420" height="604" alt="单词筛查演示：选词书、答题、查看待加入的词，再勾选加入生词本。">
          <figcaption>橙色框标出这一步要点击的按钮。<a href="screening-demo.gif" download>保存 GIF</a></figcaption>
        </figure>
      </div>
      <footer><a class="screening-link" :href="screeningUrl">去单词筛查</a></footer>
    </main>
  </div>
</template>

<script setup lang="ts">
import { nextTick, ref } from 'vue'
import { copyText } from '@shared/utils/shareActions'
import { buildStudentLink } from '@shared/utils/studentLink'

const playing = ref(false)
const copyState = ref<'' | 'copied' | 'manual'>('')
const urlField = ref<HTMLInputElement>()
const shareUrl = new URL(window.location.pathname, window.location.origin).href
const screeningUrl = buildStudentLink(window.location.origin, { go: 'book-screening' })

async function share() {
  copyState.value = await copyText(shareUrl) ? 'copied' : 'manual'
  if (copyState.value === 'manual') {
    await nextTick()
    urlField.value?.focus()
    urlField.value?.select()
  }
}
</script>
