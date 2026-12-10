<script setup lang="ts">
import { onMounted, onUnmounted, ref } from 'vue'
import { emulatorApi } from '@/api/client'
import { useEmulatorStore } from '@/stores/emulator'
import type { RequestLogDto } from '@/types/emulator'

const store = useEmulatorStore()

const items = ref<RequestLogDto[]>([])
const limit = ref(150)
const autoRefresh = ref(true)
const loading = ref(false)

let timerId: number | undefined

function formatDateTime(iso: string): string {
  return iso.replace('T', ' ').slice(0, 23)
}

function statusClass(code: number): string {
  if (code >= 500) return 'badge-danger'
  if (code >= 400) return 'badge-warn'
  return 'badge-ok'
}

async function loadRequests() {
  loading.value = true
  try {
    items.value = await emulatorApi.getRequests(limit.value)
  } catch (err) {
    store.setError(err, 'Ошибка загрузки журнала запросов')
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  void loadRequests()
  timerId = window.setInterval(() => {
    if (autoRefresh.value) {
      void loadRequests()
    }
  }, 3000)
})

onUnmounted(() => {
  if (timerId !== undefined) {
    window.clearInterval(timerId)
  }
})
</script>

<template>
  <section class="card">
    <div class="card-header">
      <div class="inline-form">
        <h1 class="card-title">Журнал запросов к API</h1>
        <span class="badge badge-info mono">{{ items.length }}</span>
      </div>

      <div class="inline-form">
        <label class="inline-form small">
          <input v-model="autoRefresh" type="checkbox" />
          <span>Автообновление (3 с)</span>
        </label>

        <select v-model.number="limit" class="select input-sm" @change="loadRequests">
          <option :value="50">Последние 50</option>
          <option :value="150">Последние 150</option>
          <option :value="500">Последние 500</option>
        </select>

        <button
          type="button"
          class="btn btn-sm btn-primary"
          :disabled="loading"
          @click="loadRequests"
        >
          Обновить
        </button>
      </div>
    </div>

    <div v-if="items.length === 0" class="muted" style="padding: 16px 0">
      Журнал запросов пуст. Выполните любые действия со счётчиками или опрос по API.
    </div>

    <div v-else class="table-wrap">
      <table>
        <thead>
          <tr>
            <th>ID</th>
            <th>Время</th>
            <th>Адрес клиента</th>
            <th>Метод</th>
            <th>Путь запроса</th>
            <th>Код ответа</th>
            <th>Длительность</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="r in items" :key="r.id">
            <td class="mono muted">#{{ r.id }}</td>
            <td class="mono small">{{ formatDateTime(r.time) }}</td>
            <td class="mono small">{{ r.clientAddress }}</td>
            <td>
              <span class="badge badge-info mono">{{ r.method }}</span>
            </td>
            <td class="mono">{{ r.path }}</td>
            <td>
              <span class="badge mono" :class="statusClass(r.statusCode)">
                {{ r.statusCode }}
              </span>
            </td>
            <td
              class="mono"
              :style="{ color: r.durationMs >= 1000 ? 'var(--warning)' : 'var(--text)' }"
            >
              {{ r.durationMs }} мс
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>
</template>
