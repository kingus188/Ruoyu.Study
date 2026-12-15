<template>
  <StudentGuideArticle title="上传错题并收录到错题本" intro="把同一份材料的照片一起上传。保存后就可以离开，原图会留在上传记录里。"
    action-label="去上传错题" :action-url="uploadUrl" demo="worksheet" :demo-height="650"
    demo-alt="从错题本选择照片，调整顺序，提交后从上传记录查看原图。">
    <article aria-label="上传与收录步骤">
      <section>
        <h2>选择照片</h2>
        <p class="path">学生站 › 收录 › 错题本 › 上传错题</p>
        <p>确认当前学生。一次可选 1 到 30 张 JPEG 或 PNG 照片。题目跨页时，把相邻的几页一起拍下来。</p>
      </section>
      <section>
        <h2>保存照片</h2>
        <p>点缩略图可以放大检查，用箭头调整顺序。点「提交」后等到出现上传成功提示。上传失败时，保留当前页面即可再次提交。</p>
      </section>
      <section>
        <h2>查看上传记录</h2>
        <p>点开标有「待审核」的记录，直接核对剩余题目。要把一道题放进错题本，点「确认」再点「确定收录」。不需要收录的题可以移除，原图会保留。</p>
        <p>全部处理后，记录显示「已完成」。点开已完成或还没有识别结果的记录，都可以翻页、放大和查看原图。</p>
      </section>
    </article>
  </StudentGuideArticle>
</template>

<script setup lang="ts">
import StudentGuideArticle from './StudentGuideArticle.vue'
import { buildStudentLink } from '@shared/utils/studentLink'

const uploadUrl = buildStudentLink(window.location.origin, { go: 'worksheet-upload' })
</script>
