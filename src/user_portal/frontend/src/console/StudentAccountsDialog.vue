<template>
  <ConsoleDialog :open="student !== null" title="关联账户" width="560px" :locked="busyId !== null" @close="$emit('close')">
    <template v-if="student">
      <p class="cx-muted lead">「{{ student.name }}」的家长或学生用这些账户登录学生门户。至少保留一个。</p>
      <p v-if="message" class="cx-alert" :class="tone === 'ok' ? 'cx-alert-ok' : tone === 'warn' ? 'cx-alert-warn' : ''" role="status">{{ message }}</p>

      <div v-if="loading && accounts.length === 0" class="cx-state" aria-busy="true">正在加载…</div>
      <template v-else>
        <div v-for="a in accounts" :key="a.userId" class="cx-list-row">
          <div>
            <strong>{{ accountLabel(a) }}</strong>
            <span class="cx-muted">{{ a.phone || '无手机号' }}</span>
          </div>
          <button
            type="button"
            class="cx-link cx-link-danger"
            :disabled="busyId !== null || accounts.length <= 1"
            :title="accounts.length <= 1 ? '至少保留一个关联账户' : undefined"
            @click="unlink(a)"
          >{{ busyId === a.userId ? '正在解除…' : '解除' }}</button>
        </div>
        <p v-if="accounts.length === 0" class="cx-muted">还没有关联账户</p>

        <h3 class="section">添加账户</h3>
        <AccountSearch :api="api" :exclude-ids="accounts.map(a => a.userId)" :busy-id="busyId" @pick="link" />
      </template>
    </template>
  </ConsoleDialog>
</template>

<script setup lang="ts">
import { ref, watch } from 'vue'
import ConsoleDialog from '@shared/components/layout/ConsoleDialog.vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import AccountSearch from '@shared/components/console/AccountSearch.vue'
import { accountLabel, type ConsoleAccount, type ConsoleStudentRow } from './students'

const props = defineProps<{ api: ConsoleApi, student: ConsoleStudentRow | null }>()
const emit = defineEmits<{ close: [], changed: [] }>()

const accounts = ref<ConsoleAccount[]>([])
const loading = ref(false)
const busyId = ref<string | null>(null)
const message = ref('')
const tone = ref<'ok' | 'warn' | 'error'>('ok')
let sequence = 0

watch(() => props.student, (student) => {
  sequence++
  accounts.value = []
  message.value = ''
  loading.value = false
  if (student) void load(student.id)
})

async function load(studentId: string) {
  const current = ++sequence
  loading.value = true
  try {
    const data = await props.api.get<{ accounts: ConsoleAccount[], identityUnavailable: boolean }>(`/api/console/students/${studentId}/accounts`)
    if (current !== sequence) return
    accounts.value = data.accounts
    if (data.identityUnavailable) show('账户服务暂时不可用，只能显示账户编号', 'warn')
  } catch (e) {
    if (current === sequence) show(consoleErrorMessage(e), 'error')
  } finally {
    if (current === sequence) loading.value = false
  }
}

function show(text: string, kind: 'ok' | 'warn' | 'error') {
  message.value = text
  tone.value = kind
}

async function change(account: ConsoleAccount, action: () => Promise<unknown>, done: string) {
  const student = props.student
  if (!student) return
  busyId.value = account.userId
  try {
    await action()
    message.value = ''
    await load(student.id)
    if (!message.value) show(done, 'ok')
    emit('changed')
  } catch (e) {
    show(consoleErrorMessage(e), 'error')
  } finally {
    busyId.value = null
  }
}

function link(account: ConsoleAccount) {
  const student = props.student
  if (!student) return
  void change(account, () => props.api.post(`/api/console/students/${student.id}/accounts`, { identityAccountId: account.userId }),
    `已关联「${accountLabel(account)}」`)
}

function unlink(account: ConsoleAccount) {
  const student = props.student
  if (!student) return
  void change(account, () => props.api.del(`/api/console/students/${student.id}/accounts/${account.userId}`),
    `已解除「${accountLabel(account)}」`)
}
</script>

<style scoped>
.lead {
  margin-bottom: 12px;
}

.section {
  margin: 18px 0 8px;
  font-size: 14px;
  font-weight: 500;
}
</style>
