<template>
  <div class="knowledge-view">
    <el-card>
      <template #header>
        <div class="card-header">
          <span class="title">知识点管理</span>
          <el-button type="primary" @click="openCreate">+ 新增知识点</el-button>
        </div>
      </template>

      <el-form :inline="true" :model="searchForm" class="search-form">
        <el-form-item label="名称">
          <el-input v-model="searchForm.name" placeholder="模糊搜索" style="width: 240px" />
        </el-form-item>
        <el-form-item label="学科">
          <el-input v-model.number="searchForm.subject" type="number" style="width: 100px" />
        </el-form-item>
        <el-form-item label="年级">
          <el-input v-model.number="searchForm.grade" type="number" style="width: 100px" />
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="loadList">搜索</el-button>
          <el-button @click="resetSearch">重置</el-button>
        </el-form-item>
      </el-form>

      <el-table :data="list" v-loading="loading" stripe row-key="id" :tree-props="{ children: 'children', hasChildren: 'hasChildren' }">
        <el-table-column prop="name" label="名称" min-width="200" />
        <el-table-column prop="description" label="描述" min-width="200" show-overflow-tooltip />
        <el-table-column prop="subject" label="学科" width="80" />
        <el-table-column prop="grade" label="年级" width="80" />
        <el-table-column label="引用" width="100">
          <template #default="{ row }">
            <el-tag v-if="row.isReferenced" type="success" size="small">是</el-tag>
            <el-tag v-else type="info" size="small">否</el-tag>
          </template>
        </el-table-column>
        <el-table-column prop="createdAt" label="创建时间" width="180" />
        <el-table-column label="操作" width="200" fixed="right">
          <template #default="{ row }">
            <el-button size="small" @click="openEdit(row)">编辑</el-button>
            <el-button size="small" @click="addChild(row)">+ 子级</el-button>
            <el-button size="small" type="danger" :disabled="row.isReferenced" @click="confirmDelete(row)">删除</el-button>
          </template>
        </el-table-column>
      </el-table>

      <el-pagination
        v-if="!isNameSearch"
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

    <el-dialog v-model="dialogVisible" :title="dialogTitle" width="600px">
      <el-form :model="form" label-width="100px">
        <el-form-item label="名称" required>
          <el-input v-model="form.name" maxlength="255" show-word-limit />
        </el-form-item>
        <el-form-item label="父知识点">
          <el-input v-model="form.parentId" placeholder="父节点 ID（可选）" />
          <span class="hint">UUID，留空则为顶级节点</span>
        </el-form-item>
        <el-form-item label="学科">
          <el-input v-model.number="form.subject" type="number" placeholder="可选" style="width: 120px" />
        </el-form-item>
        <el-form-item label="年级">
          <el-input v-model.number="form.grade" type="number" placeholder="可选" style="width: 120px" />
        </el-form-item>
        <el-form-item label="描述">
          <el-input v-model="form.description" type="textarea" :rows="3" maxlength="1000" />
        </el-form-item>
      </el-form>
      <template #footer>
        <el-button @click="dialogVisible = false">取消</el-button>
        <el-button type="primary" @click="submit" :loading="submitting">保存</el-button>
      </template>
    </el-dialog>
  </div>
</template>

<script setup lang="ts">
import { ref, reactive, computed, onMounted } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { getKnowledgeAdminApiClient } from '../services/knowledgeApi'
import { getApiErrorMessage } from '../components/ApiErrorHandler'
import type { Knowledge, CreateKnowledgeRequest } from '../types'

const USER_ID = '00000000-0000-0000-0000-000000000001'

const list = ref<Knowledge[]>([])
const total = ref(0)
const loading = ref(false)
const dialogVisible = ref(false)
const submitting = ref(false)
const editingId = ref<string | null>(null)
const parentOfChild = ref<string | null>(null)

const searchForm = reactive({
  name: '',
  subject: undefined as number | undefined,
  grade: undefined as number | undefined,
  page: 1,
  size: 10,
})

const form = reactive<CreateKnowledgeRequest>({
  id: undefined,
  parentId: undefined,
  name: '',
  description: undefined,
  subject: undefined,
  grade: undefined,
  userId: USER_ID,
})

const isNameSearch = computed(() => !!searchForm.name.trim())
const dialogTitle = computed(() => {
  if (editingId.value) return '编辑知识点'
  if (parentOfChild.value) return '新增子知识点'
  return '新增知识点'
})

async function loadList() {
  loading.value = true
  try {
    const result = await getKnowledgeAdminApiClient().list({
      name: searchForm.name || undefined,
      subject: searchForm.subject,
      grade: searchForm.grade,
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
  searchForm.name = ''
  searchForm.subject = undefined
  searchForm.grade = undefined
  searchForm.page = 1
  loadList()
}

function openCreate() {
  editingId.value = null
  parentOfChild.value = null
  Object.assign(form, { id: undefined, parentId: undefined, name: '', description: undefined, subject: undefined, grade: undefined, userId: USER_ID })
  dialogVisible.value = true
}

function openEdit(row: Knowledge) {
  editingId.value = row.id
  parentOfChild.value = null
  Object.assign(form, {
    id: row.id,
    parentId: row.parentId || undefined,
    name: row.name,
    description: row.description || undefined,
    subject: row.subject || undefined,
    grade: row.grade || undefined,
    userId: USER_ID,
  })
  dialogVisible.value = true
}

function addChild(row: Knowledge) {
  editingId.value = null
  parentOfChild.value = row.id
  Object.assign(form, {
    id: undefined,
    parentId: row.id,
    name: '',
    description: undefined,
    subject: row.subject || undefined,
    grade: row.grade || undefined,
    userId: USER_ID,
  })
  dialogVisible.value = true
}

async function submit() {
  if (!form.name.trim()) {
    ElMessage.warning('请填写名称')
    return
  }
  submitting.value = true
  try {
    await getKnowledgeAdminApiClient().upsert({ ...form, name: form.name.trim() })
    ElMessage.success(editingId.value ? '更新成功' : '创建成功')
    dialogVisible.value = false
    loadList()
  } catch (e) {
    ElMessage.error(getApiErrorMessage(e))
  } finally {
    submitting.value = false
  }
}

async function confirmDelete(row: Knowledge) {
  try {
    await ElMessageBox.confirm(`确定删除知识点「${row.name}」吗？`, '确认', { type: 'warning' })
  } catch {
    return
  }
  try {
    await getKnowledgeAdminApiClient().delete(row.id)
    ElMessage.success('删除成功')
    loadList()
  } catch (e) {
    ElMessage.error(getApiErrorMessage(e))
  }
}

onMounted(loadList)
</script>

<style scoped>
.knowledge-view {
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
.pagination {
  margin-top: 16px;
  justify-content: flex-end;
  display: flex;
}
.hint {
  margin-left: 12px;
  color: #999;
  font-size: 12px;
}
</style>
