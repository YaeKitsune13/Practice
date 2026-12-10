<script setup lang="ts">
import { onMounted, onUnmounted, ref, watch } from 'vue'
import { getApiBaseUrl, setApiBaseUrl } from '@/api/client'
import { useEmulatorStore } from '@/stores/emulator'

const store = useEmulatorStore()

const customSpeed = ref<number>(1)
const apiUrl = ref<string>(getApiBaseUrl())
const editingUrl = ref(false)

const presets = [
  { label: '0× (пауза)', value: 0 },
  { label: '1×', value: 1 },
  { label: '10×', value: 10 },
  { label: '60×', value: 60 },
  { label: '600×', value: 600 },
  { label: '3600×', value: 3600 },
]

let timerId: number | undefined

watch(
  () => store.clock?.speed,
  (speed) => {
    if (speed !== undefined && !store.busy) {
      customSpeed.value = speed
    }
  },
)

async function saveApiUrl() {
  setApiBaseUrl(apiUrl.value)
  apiUrl.value = getApiBaseUrl()
  editingUrl.value = false
  store.clearError()
  await Promise.all([store.fetchClock(), store.fetchMeters()])
}

function formatDateTime(iso: string): string {
  return iso.replace('T', ' ').slice(0, 19)
}

onMounted(() => {
  void store.fetchClock()
  timerId = window.setInterval(() => {
    void store.fetchClock()
  }, 1000)
})

onUnmounted(() => {
  if (timerId !== undefined) {
    window.clearInterval(timerId)
  }
})
</script>

<template>
  <section class="sidebar-panel">
    <div class="sidebar-section-title">Модельное время</div>

    <div class="clock-display">
      <div class="mono clock-value">
        {{ store.clock ? formatDateTime(store.clock.time) : '—' }}
      </div>
      <div class="inline-form" style="justify-content: space-between; margin-top: 4px">
        <span class="muted small">Ускорение:</span>
        <span class="badge badge-info mono">
          {{ store.clock ? `${store.clock.speed}×` : '—' }}
        </span>
      </div>
    </div>

    <div class="preset-grid">
      <button
        v-for="p in presets"
        :key="p.value"
        type="button"
        class="btn btn-sm"
        :class="{ 'btn-primary': store.clock?.speed === p.value }"
        :disabled="store.busy"
        @click="store.setSpeed(p.value)"
      >
        {{ p.label }}
      </button>
    </div>

    <form class="inline-form" style="margin-top: 8px" @submit.prevent="store.setSpeed(customSpeed)">
      <input
        v-model.number="customSpeed"
        type="number"
        step="any"
        min="0"
        class="input input-sm mono"
        style="flex: 1; min-width: 0"
        title="Произвольный множитель скорости"
      />
      <button type="submit" class="btn btn-sm" :disabled="store.busy">Задать</button>
    </form>

    <div class="sidebar-divider"></div>

    <div class="sidebar-section-title">Подключение к API</div>
    <div v-if="!editingUrl" class="api-url-row">
      <span class="muted mono small api-url-text" :title="apiUrl">{{ apiUrl }}</span>
      <button type="button" class="btn btn-sm" @click="editingUrl = true">Изм.</button>
    </div>
    <form v-else class="inline-form" @submit.prevent="saveApiUrl">
      <input
        v-model="apiUrl"
        type="text"
        class="input input-sm mono"
        style="flex: 1; min-width: 0"
      />
      <button type="submit" class="btn btn-sm btn-primary">OK</button>
    </form>
  </section>
</template>
