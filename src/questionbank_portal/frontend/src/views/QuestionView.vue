<template>
  <div class="question-view">
    <el-card>
      <template #header>
        <div class="card-header">
          <span class="title">题目管理</span>
        </div>
      </template>

      <el-form :inline="true" :model="searchForm" class="search-form">
        <el-form-item label="学科">
          <el-input v-model.number="searchForm.subject" type="number" placeholder="必填" style="width: 100px" />
        </el-form-item>
        <el-form-item label="年级">
          <el-input v-model.number="searchForm.grade" type="number" placeholder="必填" style="width: 100px" />
        </el-form-item>
        <el-form-item label="难度">
          <el-input v-model.number="searchForm.level" type="number" placeholder="可选" style="width: 80px" />
        </el-form-item>
        <el-form-item label="题型">
          <el-input v-model.number="searchForm.type" type="number" placeholder="可选" style="width: 80px" />
        </el-form-item>
        <el-form-item label="关键字">
          <el-input v-model="searchForm.keyword" placeholder="题干关键字" style="width: 200px" />
        </el-form-item>
        <el-form-item label="标签">
          <el-input v-model="searchForm.tagId" placeholder="Tag UUID" style="width: 240px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="loadList">搜索</el-button>
          <el-button @click="resetSearch">重置</el-button>
        </el-form-item>
      </el-form>

      <el-table :data="list" v-loading="loading" stripe>
        <el-table-column prop="id" label="ID" width="200" show-overflow-tooltip>
          <template #default="{ row }">
            <span class="id-cell">{{ row.id }}</span>
          </template>
        </el-table-column>
        <el-table-column prop="subject" label="学科" width="80" />
        <el-table-column prop="grade" label="年级" width="80" />
        <el-table-column prop="level" label="难度" width="80" />
        <el-table-column prop="type" label="题型" width="80" />
        <el-table-column prop="content" label="题干" min-width="200" show-overflow-tooltip />
        <el-table-column prop="createdAt" label="创建时间" width="180" />
        <el-table-column label="操作" width="180" fixed="right">
          <template #default="{ row }">
            <el-button size="small" @click="viewDetail(row)">查看</el-button>
            <el-button size="small" type="danger" @click="confirmDelete(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>

      <el-pagination
        v-model:current-page="searchForm.page"
        v-model:page-size="searchForm.size"
        :total="total"
        :page-sizes="[10, 20, 50]"
        layout="total, sizes, prev, pager, next"
        class="pagination"
        @size-change="loadList"
        @current-change="loadList"
      />
    </el-card>

    <el-dialog v-model="detailVisible" title="题目详情" width="640px">
      <div v-if="detail">
        <p><strong>ID:</strong> {{ detail.id }}</p>
        <p><strong>学科/年级:</strong> {{ detail.subject }} / {{ detail.grade }}</p>
        <p><strong>难度/题型:</strong> {{ detail.level }} / {{ detail.type }}</p>
        <p><strong>题干:</strong></p>
        <pre class="content-pre">{{ detail.content || '(空)' }}</pre>
        <p><strong>正确答案:</strong></p>
        <pre class="content-pre">{{ detail.correctAnswer || '(空)' }}</pre>
        <p><strong>解析:</strong></p>
        <pre class="content-pre">{{ detail.analysis || '(空)' }}</pre>
        <div v-if="detail.picturePaths.length > 0">
          <p><strong>图片:</strong></p>
          <el-image
            v-for="(url, idx) in detail.picturePaths"
            :key="idx"
            :src="url"
            :preview-src-list="detail.picturePaths"
            fit="contain"
            class="preview-image"
          />
        </div>
      </div>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, reactive, onMounted } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import questionApiClient, { getQuestionAdminApiClient } from '../services/questionApi'
import { getApiErrorMessage } from '../components/ApiErrorHandler'
import type { Question } from '../types'

const list = ref<Question[]>([])
const total = ref(0)
const loading = ref(false)
const detailVisible = ref(false)
const detail = ref<Question | null>(null)

const searchForm = reactive({
  subject: 1,
  grade: 7,
  level: undefined as number | undefined,
  type: undefined as number | undefined,
  keyword: '',
  tagId: '',
  page: 1,
  size: 10,
})

async function loadList() {
  if (!searchForm.subject || !searchForm.grade) {
    ElMessage.warning('请填写学科和年级')
    return
  }
  loading.value = true
  try {
    const result = await getQuestionAdminApiClient().search({
      subject: searchForm.subject,
      grade: searchForm.grade,
      level: searchForm.level,
      type: searchForm.type,
      keyword: searchForm.keyword || undefined,
      tagId: searchForm.tagId || undefined,
      page: searchForm.page,
      size: searchForm.size,
    })
    list.value = result.data
    total.value = result.total
  } catch (e) {
    ElMessage.error(getApiErrorMessage(e))
  } finally {
    loading.value = false
  }
}

function resetSearch() {
  searchForm.level = undefined
  searchForm.type = undefined
  searchForm.keyword = ''
  searchForm.tagId = ''
  searchForm.page = 1
  loadList()
}

async function viewDetail(row: Question) {
  try {
    detail.value = await getQuestionAdminApiClient().getById(row.id)
    detailVisible.value = true
  } catch (e) {
    ElMessage.error(getApiErrorMessage(e))
  }
}

async function confirmDelete(row: Question) {
  try {
    await ElMessageBox.confirm(`确定删除题目 ${row.id} 吗？此操作不可恢复。`, '确认', {
      type: 'warning',
    })
  } catch {
    return
  }
  try {
    await getQuestionAdminApiClient().delete(row.id)
    ElMessage.success('删除成功')
    loadList()
  } catch (e) {
    ElMessage.error(getApiErrorMessage(e))
  }
}

onMounted(loadList)
</script>

<style scoped>
.question-view {
  max-width: 1400px;
}
.card-header {
  display: flex;
  justify-content: space-between;
  align-items: center;
}
.title {
  font-size: 16px;
  font-weight: 600;
}
.search-form {
  margin-bottom: 16px;
}
.id-cell {
  font-family: monospace;
  font-size: 12px;
  color: #666;
}
.pagination {
  margin-top: 16px;
  justify-content: flex-end;
  display: flex;
}
.content-pre {
  background: #f5f5f5;
  padding: 8px 12px;
  border-radius: 4px;
  white-space: pre-wrap;
  word-break: break-word;
  font-family: inherit;
  margin: 4px 0 12px;
}
.preview-image {
  width: 200px;
  height: 150px;
  margin: 4px;
  border: 1px solid #eee;
}
</style>
