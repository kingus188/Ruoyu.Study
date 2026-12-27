<template>
  <GuideArticle :guide="WORKSHEET_GUIDE">
    <GuideStep :step="1" title="选择照片">
      <p>确认当前学生。一次可选 1 到 30 张 JPEG 或 PNG 照片。题目跨页时，把相邻的几页一起拍下来。</p>
    </GuideStep>
    <GuideStep :step="2" title="保存照片">
      <p>点缩略图可以放大检查，用箭头调整顺序。点「提交」后等到出现上传成功提示。</p>
      <p>上传失败时，保留当前页面即可再次提交。</p>
    </GuideStep>
    <GuideStep :step="3" title="查看上传记录">
      <p>点开标有「待审核」的记录，直接核对剩余题目。要把一道题放进错题本，点「确认」再点「确定收录」。不需要收录的题可以移除，原图会保留。</p>
      <p>全部处理后，记录显示「已完成」。点开已完成或还没有识别结果的记录，都可以翻页、放大和查看原图。</p>
    </GuideStep>
  </GuideArticle>
</template>

<script setup lang="ts">
import { WORKSHEET_GUIDE } from '../utils/guides'
import GuideArticle from './guides/GuideArticle.vue'
import GuideStep from './guides/GuideStep.vue'
</script>
