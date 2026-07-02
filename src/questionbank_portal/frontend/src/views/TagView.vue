<template>
  <div class="tag-view">
    <el-card>
      <template #header>
        <div class="card-header">
          <span class="title">标签管理</span>
          <el-button type="primary" @click="openCreate">+ 新增标签</el-button>
        </div>
      </template>

      <el-form :inline="true" :model="searchForm" class="search-form">
        <el-form-item label="名称">
          <el-input v-model="searchForm.name" placeholder="模糊搜索" style="width: 240px" />
        </el-form-item>
        <el-form-item label="排序">
          <el-select v-model="searchForm.sortBy" style="width: 180px" clearable>
            <el-option label="按名称" value="" />
            <el-option label="按引用次数" value="usageCount" />
          </el-select>
        </el-form-item>
        <el-form-item>
          <el-button type="primary" @click="loadList">搜索</el-button>
          <el-button @click="resetSearch">重置</el-button>
        </el-form-item>
      </el-form>

      <el-table :data="list" v-loading="loading" stripe>
        <el-table-column prop="name" label="名称" min-width="160" />
        <el-table-column label="颜色" width="100">
          <template #default="{ row }">
            <div v-if="row.color" class="color-swatch" :style="{ backgroundColor: row.color }" />
            <span v-else class="muted">—</span>
          </template>
        </el-table-column>
        <el-table-column prop="description" label="描述" min-width="200" show-overflow-tooltip />
        <el-table-column prop="createdBy" label="创建者" width="200" show-overflow-tooltip>
          <template #default="{ row }">
            <span class="muted-id">{{ row.createdBy || '—' }}</span>
          </template>
        </el-table-column>
        <el-table-column prop="createdAt" label="创建时间" width="180" />
        <el-table-column prop="usageCount" label="引用次数" width="100" sortable />
        <el-table-column label="操作" width="160" fixed="right">
          <template #default="{ row }">
            <el-button size="small" @click="openEdit(row)">编辑</el-button>
            <el-button size="small" type="danger" :disabled="row.usageCount > 0" @click="confirmDelete(row)">删除</el-button>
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

    <el-dialog v-model="dialogVisible" :title="editingId ? '编辑标签' : '新增标签'" width="500px">
      <el-form :model="form" label-width="80px">
        <el-form-item label="名称" required>
          <el-input v-model="form.name" maxlength="100" show-word-limit />
        </el-form-item>
        <el-form-item label="颜色">
          <el-color-picker v-model="form.color" />
          <span class="hint">HEX 格式（#RRGGBB），可选</span>
        </el-form-item>
        <el-form-item label="描述">
          <el-input v-model="form.description" type="textarea" :rows="3" maxlength="500" />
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
import { ref, reactive, onMounted } from 'vue'
import { ElMessage, ElMessageBox } from 'element-plus'
import { getTagAdminApiClient } from '../services/tagApi'
import { getApiErrorMessage } from '../components/ApiErrorHandler'
import type { Tag, CreateTagRequest } from '../types'

const USER_ID = '00000000-0000-0000-0000-000000000001'

const list = ref<Tag[]>([])
const total = ref(0)
const loading = ref(false)
const dialogVisible = ref(false)
const submitting = ref(false)
const editingId = ref<string | null>(null)

const searchForm = reactive({
  name: '',
  sortBy: '',
  page: 1,
  size: 10,
})

const form = reactive<CreateTagRequest>({
  id: undefined,
  name: '',
  color: undefined,
  description: undefined,
  userId: USER_ID,
})

async function loadList() {
  loading.value = true
  try {
    const result = await getTagAdminApiClient().list({
      name: searchForm.name || undefined,
      sortBy: searchForm.sortBy || undefined,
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
  searchForm.sortBy = ''
  searchForm.page = 1
  loadList()
}

function openCreate() {
  editingId.value = null
  Object.assign(form, { id: undefined, name: '', color: undefined, description: undefined, userId: USER_ID })
  dialogVisible.value = true
}

function openEdit(row: Tag) {
  editingId.value = row.id
  Object.assign(form, { id: row.id, name: row.name, color: row.color || undefined, description: row.description || undefined, userId: USER_ID })
  dialogVisible.value = true
}

async function submit() {
  if (!form.name.trim()) {
    ElMessage.warning('请填写名称')
    return
  }
  if (form.color && !/^#[0-9A-Fa-f]{6}$/.test(form.color)) {
    ElMessage.warning('颜色格式无效（应为 #RRGGBB）')
    return
  }
  submitting.value = true
  try {
    await getTagAdminApiClient().upsert({ ...form, name: form.name.trim() })
    ElMessage.success(editingId.value ? '更新成功' : '创建成功')
    dialogVisible.value = false
    loadList()
  } catch (e) {
    ElMessage.error(getApiErrorMessage(e))
  } finally {
    submitting.value = false
  }
}

async function confirmDelete(row: Tag) {
  try {
    await ElMessageBox.confirm(`确定删除标签「${row.name}」吗？`, '确认', { type: 'warning' })
  } catch {
    return
  }
  try {
    await getTagAdminApiClient().delete(row.id)
    ElMessage.success('删除成功')
    loadList()
  } catch (e) {
    ElMessage.error(getApiErrorMessage(e))
  }
}

onMounted(loadList)
</script>

<style scoped>
.tag-view {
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
.color-swatch {
  display: inline-block;
  width: 24px;
  height: 24px;
  border-radius: 4px;
  border: 1px solid #ddd;
  vertical-align: middle;
}
.muted {
  color: #bbb;
}
.muted-id {
  color: #888;
  font-family: monospace;
  font-size: 12px;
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
