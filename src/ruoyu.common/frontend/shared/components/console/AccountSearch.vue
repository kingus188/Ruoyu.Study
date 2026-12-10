<template>
  <div class="account-search">
    <input
      v-model="keyword"
      class="cx-input cx-search"
      type="search"
      placeholder="输入用户名或手机号搜索（至少 2 个字符）"
      aria-label="搜索登录账户"
      @input="schedule"
    >
    <p v-if="message" class="cx-muted account-search-note" role="status">{{ message }}</p>
    <div v-if="visible.length" class="cx-list account-results">
    <div v-for="account in visible" :key="account.userId" class="cx-list-row">
      <div class="cx-who">
        <span class="cx-avatar" :class="avatarTone(account.userId)" aria-hidden="true">{{ accountLabel(account).slice(0, 1).toUpperCase() }}</span>
        <span class="cx-who-copy">
          <strong>{{ accountLabel(account) }}</strong>
          <small>{{ account.phone || '无手机号' }}<template v-if="account.isActive === false"> · 已停用</template></small>
        </span>
      </div>
      <button
        type="button"
        class="cx-link"
        :disabled="busyId === account.userId || account.isActive === false"
        :aria-label="`添加 ${accountLabel(account)}`"
        @click="$emit('pick', account)"
      >{{ busyId === account.userId ? '正在添加…' : '添加' }}</button>
    </div>
    </div>
  </div>
</template>

<script setup lang="ts">
import { computed, onBeforeUnmount, ref } from 'vue'
import { consoleErrorMessage, type ConsoleApi } from '@shared/utils/consoleApi'
import { accountLabel, type ConsoleAccount } from '@shared/utils/consoleAccounts'
import { avatarTone } from '@shared/composables/useConsoleCopy'

const props = withDefaults(defineProps<{
  api: ConsoleApi
  /** The console's account search route; it answers `{ items: ConsoleAccount[] }`. */
  searchPath?: string
  /** Accounts already chosen or linked; they are not offered again. */
  excludeIds: string[]
  busyId?: string | null
}>(), { searchPath: '/api/console/identity-accounts', busyId: null })

defineEmits<{ pick: [account: ConsoleAccount] }>()

const keyword = ref('')
const results = ref<ConsoleAccount[]>([])
const message = ref('')
let timer: ReturnType<typeof setTimeout> | undefined
let sequence = 0

const visible = computed(() => {
  const excluded = new Set(props.excludeIds.map(id => id.toLowerCase()))
  return results.value.filter(a => !excluded.has(a.userId.toLowerCase()))
})

function schedule() {
  clearTimeout(timer)
  timer = setTimeout(search, 300)
}

async function search() {
  const value = keyword.value.trim()
  const current = ++sequence
  if (value.length < 2) {
    results.value = []
    message.value = ''
    return
  }
  message.value = '正在搜索…'
  try {
    const data = await props.api.get<{ items: ConsoleAccount[] }>(`${props.searchPath}?keyword=${encodeURIComponent(value)}`)
    if (current !== sequence) return
    results.value = data.items
    message.value = visible.value.length === 0 ? '没有可添加的账户' : ''
  } catch (error) {
    if (current !== sequence) return
    results.value = []
    message.value = consoleErrorMessage(error)
  }
}

onBeforeUnmount(() => clearTimeout(timer))
</script>

<style scoped>
.account-search .cx-input {
  width: 100%;
}

.account-search-note {
  margin-top: 8px;
  font-size: 12.5px;
}

.account-results {
  margin-top: 8px;
}
</style>
