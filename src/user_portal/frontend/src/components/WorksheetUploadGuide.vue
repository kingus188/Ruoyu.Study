<template>
  <StudentGuideArticle title="上传错题并收录到错题本" intro="把同一份作业的照片一起提交。识别完成后，对照原题逐道核对，把想保留的题收入错题本。"
    action-label="去上传错题" :action-url="uploadUrl" demo="worksheet" :demo-height="650"
    demo-alt="错题上传演示：选图并提交，打开识别结果，用「修改」核对一道题或用「重新分析」复查整组照片，最后确认收录。">
    <article aria-label="上传与收录步骤">
      <section>
        <h2>从哪里上传？</h2>
        <p class="path">学生站 › 收录 › 错题本 › 上传错题</p>
        <p>先核对当前学生的姓名。如果页面提示「选择学生后上传错题」，点它选好学生。拍照时把题干、自己的作答和批改痕迹拍清楚。题目或解答跨页时，把相邻两页也拍全。</p>
      </section>
      <section>
        <h2>怎样把同一份作业一起提交？</h2>
        <p>点<strong>点击上传或拖入照片</strong>，选择 JPG 或 PNG，一组最多 30 张。漏选了可以点「继续选图」。页面会按当前上传限制调整过大的照片；本机处理失败时，会尝试上传符合接收限制的原图。</p>
        <p>点缩略图可以放大检查。按页码用 ‹ 和 › 调整顺序，用 × 移除选错的照片。顺序和张数都对了，再点<strong>提交 … 张</strong>。</p>
      </section>
      <section>
        <h2>提交后去哪里看？</h2>
        <p>看到「已提交 … 张照片」后，可在<strong>收录 › 错题本 › 上传记录</strong>找到这组照片。在「待分析」卡片上点<strong>分析</strong>开始识别，也可以稍后回来再开始。</p>
        <p>看到「识别完成」后，点开这条记录查看逐题结果。点题目裁图可放大核对，需要时可查看整页原图。展开「查看答案与解题过程」可对照自己的作答和参考答案。</p>
      </section>
      <section>
        <h2>一道题识别有误，怎样用「修改」？</h2>
        <p>先找到那道待确认的错题，点题目卡片右上角的<strong>修改</strong>。如果作答读错了，或裁图少了一行，在输入框写清要核对的地方，例如「第 12 题在第 2 页还有一行验算，请把它补进裁图」。</p>
        <p>写好说明后点<strong>调整题目</strong>。上传记录会显示「单题修改已排队」或「正在修改题目」。处理完成后，重新打开这道题，对照原图核对修改结果，再决定是否收录。</p>
      </section>
      <section>
        <h2>漏题或跨页没接上，怎样用「重新分析」？</h2>
        <p>回到「上传记录详情」顶部，在识别题数旁点<strong>重新分析</strong>。系统会用这次上传的整组原图重新核对。例如清单里找不到某道题，可以写「第 1 页第 15 题也做错了，请补进来」。题目跨页时，可以注明续答在哪一页。</p>
        <p>整卷说明选填，可直接点<strong>开始分析</strong>。上传记录会显示「重新分析已排队」或「正在重新分析」。完成后，再打开记录核对题目清单和裁图。如果分析失败，仍可查看上次的识别结果。</p>
      </section>
      <section>
        <h2>怎样收进错题本？</h2>
        <p>在待确认的题目下点<strong>确认</strong>，核对卡片上的学科、年级和题号，再点<strong>确定收录</strong>。如果这道题不需要保留，点「移除」，再点「确定移除」。</p>
        <p>收录后回到「错题」页，在<strong>错题本</strong>查看题目和裁图。确认或移除最后一道待处理错题后，本次上传会从上传记录中消失。</p>
      </section>
      <aside><strong>遇到处理失败或退回？</strong>照片清楚但处理失败时，打开详情点「用原图重试」。需要重拍时，点「更换照片」并重新选齐整组。看到「老师已退回」时，先读退回原因，再按页序整组重交。</aside>
    </article>
  </StudentGuideArticle>
</template>

<script setup lang="ts">
import StudentGuideArticle from './StudentGuideArticle.vue'
import { buildStudentLink } from '@shared/utils/studentLink'

const uploadUrl = buildStudentLink(window.location.origin, { go: 'worksheet-upload' })
</script>
