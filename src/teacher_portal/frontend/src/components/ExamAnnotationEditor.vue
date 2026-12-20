<template>
  <ImageAnnotationEditor visible scale-text :page-key="page" :thumbnail-url="thumbnail" :image-index="index" :image-count="count"
    :load-page="loadPage" :save-page="savePage" @navigate="navigate" @close="close" />
</template>

<script setup lang="ts">
import ImageAnnotationEditor from './ImageAnnotationEditor.vue'
import { readExamAnnotation } from '@shared/utils/examAnnotation'
import type { EmendaFetcher } from '@shared/types/emenda'

const props = defineProps<{
  page: string
  thumbnail?: string
  index: number
  count: number
  fetcher: EmendaFetcher
  navigate: (index: number) => void
  close: () => void
}>()

async function loadPage() {
  const [image, annotation] = await Promise.all([
    props.fetcher(props.page),
    readExamAnnotation(props.fetcher, props.page),
  ])
  if (!image.ok) throw new Error('Image unavailable')
  return { image: await image.blob(), ...annotation }
}

async function savePage(documentJson: string, baseEditToken?: string): Promise<string> {
  const response = await props.fetcher(props.page + '/annotation', {
    method: 'PUT',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ document: JSON.parse(documentJson), baseEditToken }),
  })
  if (response.status === 409) {
    const conflict = new Error('批注已更新，请重新加载后继续批改')
    conflict.name = 'AnnotationConflict'
    throw conflict
  }
  if (response.status === 413 || response.status === 400) throw new Error('批注过大或格式不正确，请撤销后重试')
  if (!response.ok) throw new Error('批注保存失败，请检查网络后重试')
  const { data } = await response.json()
  if (!data?.editToken) throw new Error('未收到批注保存确认')
  return data.editToken
}
</script>
