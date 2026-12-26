<template>
  <GuideArticle :guide="SCREENING_GUIDE">
    <GuideStep :step="1" title="从哪里开始？">
      <p>在「单词筛查」卡片点<strong>选择词书，开始筛查</strong>。选好一本书，再点<strong>开始筛查</strong>。</p>
    </GuideStep>
    <GuideStep :step="2" title="看到英文单词，怎么选？">
      <p>记得就点对应的中文释义，选完会进入下一词。想听读音，可以点单词下方的「英」或「美」。</p>
      <ul>
        <li><strong>选对了</strong><span>这个词不会进入待加入清单。</span></li>
        <li><strong>选错了</strong><span>它会留在清单里，可以稍后复核。</span></li>
        <li><strong>想不起来</strong><span>就点同名按钮。这个词会在清单中预先勾选，并显示释义。</span></li>
      </ul>
    </GuideStep>
    <GuideStep :step="3" title="怎样把词加入生词本？">
      <p>随时退出答题，回到卡片点<strong>查看待加入的词</strong>。点<strong>复核全部错词</strong>，可以把各本词书中还没复核的错词再答一次。答对的词会移出清单；仍然答错或想不起来的词会自动勾选。</p>
      <p>核对勾选项，点<strong>加入所选 … 个词</strong>，这些词才会进入生词本。</p>
    </GuideStep>
    <aside class="ip-note tip" data-tone="brand"><strong>一次筛不完？</strong>进度会自动保存。下次点「继续筛查」就能接着答；中途更换词书，换回来也能继续。</aside>
  </GuideArticle>
</template>

<script setup lang="ts">
import { SCREENING_GUIDE } from '../utils/guides'
import GuideArticle from './guides/GuideArticle.vue'
import GuideStep from './guides/GuideStep.vue'
</script>

<style scoped>
.tip { margin-top: 30px; color: var(--color-text-secondary); font-size: 14px; line-height: 1.75; }
.tip strong { display: block; color: var(--color-text-primary); font-weight: 600; }
</style>
