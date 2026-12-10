<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref } from 'vue'
import { RouterLink, useRoute } from 'vue-router'
import { emulatorApi } from '@/api/client'
import LoadProfileChart from '@/components/LoadProfileChart.vue'
import MeterFormModal from '@/components/MeterFormModal.vue'
import ProfilePeriodBar, { type ProfileQuery } from '@/components/ProfilePeriodBar.vue'
import { useEmulatorStore } from '@/stores/emulator'
import {
  FAULT_DEFINITIONS,
  type EventDto,
  type FaultType,
  type MeterDto,
  type ProfileEntryDto,
  type ReadingsDto,
} from '@/types/emulator'

const route = useRoute()
const store = useEmulatorStore()

const meterId = computed(() => Number(route.params.id))
const meter = ref<MeterDto | null>(null)
const editOpen = ref(false)
const activeTab = ref<'profile' | 'events' | 'poll'>('profile')

const readings = ref<ReadingsDto | null>(null)
const profile = ref<ProfileEntryDto[]>([])
const events = ref<EventDto[]>([])
const periodQuery = ref<ProfileQuery>({})

const pollLog = ref<{
  endpoint: string
  ok: boolean
  statusText: string
  durationMs: number
  payload: string
} | null>(null)
const polling = ref(false)
const autoRefresh = ref(true)

let timerId: number | undefined
let refreshing = false

function formatDateTime(iso: string): string {
  return iso.replace('T', ' ').slice(0, 19)
}

function eventLabel(raw: string): string {
  if (raw === 'PowerOn') return 'Включение питания'
  if (raw.startsWith('FaultOn:')) return `Включена неисправность: ${raw.slice(8)}`
  if (raw.startsWith('FaultOff:')) return `Отключена неисправность: ${raw.slice(9)}`
  if (raw.startsWith('TimeSync:')) return `Синхронизация часов (коррекция ${raw.slice(9)})`
  return raw
}

async function loadMeterMeta() {
  try {
    meter.value = await emulatorApi.getMeter(meterId.value)
  } catch (err) {
    store.setError(err, 'Не удалось загрузить параметры счётчика')
  }
}

async function onToggleFault(fault: FaultType, event: Event) {
  const checked = (event.target as HTMLInputElement).checked
  const updated = await store.toggleFault(meterId.value, fault, checked)
  if (updated) {
    meter.value = updated
    await loadEventsQuietly()
  }
}

async function onSyncTime() {
  const updated = await store.syncTime(meterId.value)
  if (updated) {
    meter.value = updated
    await Promise.all([loadReadingsQuietly(), loadEventsQuietly()])
  }
}

async function loadReadingsQuietly() {
  try {
    readings.value = await emulatorApi.getReadings(meterId.value)
  } catch {
    // Ошибки активных сбоев (504/500) отображаются во вкладке «Тест опроса API»
  }
}

async function loadProfileQuietly() {
  try {
    profile.value = await emulatorApi.getProfile(
      meterId.value,
      periodQuery.value.from,
      periodQuery.value.to,
      5000,
      periodQuery.value.bucketMinutes,
    )
  } catch {
    // Ошибки активных сбоев отображаются во вкладке «Тест опроса API»
  }
}

async function loadEventsQuietly() {
  try {
    events.value = await emulatorApi.getEvents(meterId.value)
  } catch {
    // Ошибки активных сбоев отображаются во вкладке «Тест опроса API»
  }
}

async function onPeriodChange(q: ProfileQuery) {
  periodQuery.value = q
  await loadProfileQuietly()
}

async function runTestPoll(target: 'readings' | 'profile' | 'events') {
  polling.value = true
  const t0 = performance.now()
  const endpoint = `/meters/${meterId.value}/${target}`

  try {
    let data: unknown
    if (target === 'readings') {
      const res = await emulatorApi.getReadings(meterId.value)
      readings.value = res
      data = res
    } else if (target === 'profile') {
      const res = await emulatorApi.getProfile(
        meterId.value,
        periodQuery.value.from,
        periodQuery.value.to,
        5000,
        periodQuery.value.bucketMinutes,
      )
      profile.value = res
      data = res
    } else {
      const res = await emulatorApi.getEvents(meterId.value)
      events.value = res
      data = res
    }

    pollLog.value = {
      endpoint: `GET ${endpoint}`,
      ok: true,
      statusText: 'HTTP 200 OK',
      durationMs: Math.round(performance.now() - t0),
      payload: JSON.stringify(data, null, 2),
    }
  } catch (err) {
    pollLog.value = {
      endpoint: `GET ${endpoint}`,
      ok: false,
      statusText: err instanceof Error ? err.message : 'Ошибка запроса',
      durationMs: Math.round(performance.now() - t0),
      payload: '',
    }
  } finally {
    polling.value = false
  }
}

async function backgroundRefresh() {
  if (!autoRefresh.value || refreshing) return
  refreshing = true
  try {
    await loadMeterMeta()
    const faults = meter.value?.faults ?? []
    const blockedByFault =
      faults.includes('NoResponse') || faults.includes('Delay') || faults.includes('Error')

    if (!blockedByFault) {
      await Promise.all([loadReadingsQuietly(), loadProfileQuietly(), loadEventsQuietly()])
    }
  } finally {
    refreshing = false
  }
}

async function refreshAll() {
  await loadMeterMeta()
  await Promise.all([loadReadingsQuietly(), loadProfileQuietly(), loadEventsQuietly()])
}

onMounted(() => {
  void refreshAll()
  timerId = window.setInterval(() => {
    void backgroundRefresh()
  }, 2000)
})

onUnmounted(() => {
  if (timerId !== undefined) {
    window.clearInterval(timerId)
  }
})
</script>

<template>
  <div class="details-layout">
    <!-- Шапка прибора -->
    <section class="card">
      <div class="card-header" style="margin-bottom: 0; border-bottom: none; padding-bottom: 0">
        <div class="inline-form">
          <RouterLink to="/" class="btn btn-sm">← К списку</RouterLink>
          <h1 class="card-title mono">
            {{ meter ? meter.serialNumber : `Счётчик #${meterId}` }}
          </h1>
          <span v-if="meter" class="badge badge-info">{{ meter.model }}</span>
          <span v-if="meter && meter.faults.length === 0" class="badge badge-ok">Норма</span>
          <span v-else-if="meter" class="badge badge-danger">
            Сбоев: {{ meter.faults.length }}
          </span>
        </div>

        <div v-if="meter" class="inline-form">
          <label class="inline-form small">
            <input v-model="autoRefresh" type="checkbox" />
            <span>Авто (2 с)</span>
          </label>
          <button type="button" class="btn btn-sm" @click="editOpen = true">Редактировать</button>
          <button type="button" class="btn btn-sm btn-primary" @click="onSyncTime">
            Синхронизировать часы
          </button>
          <button type="button" class="btn btn-sm" :disabled="polling" @click="refreshAll">
            Обновить
          </button>
        </div>
      </div>
    </section>

    <!-- Верхний блок: слева параметры, справа неисправности -->
    <div v-if="meter" class="top-split">
      <section class="card">
        <div class="card-header">
          <h2 class="card-title">Параметры и показания</h2>
        </div>

        <div class="kv-list">
          <div class="kv-row">
            <span class="muted">Тип потребителя</span>
            <strong>{{
              meter.consumerType === 'Factory' ? 'Производство (Factory)' : 'Офис (Office)'
            }}</strong>
          </div>
          <div class="kv-row">
            <span class="muted">Период записи профиля</span>
            <strong class="mono">{{ meter.profilePeriodMinutes }} мин</strong>
          </div>
          <div class="kv-row">
            <span class="muted">Seed генератора</span>
            <strong class="mono">{{ meter.seed }}</strong>
          </div>
          <div class="kv-row">
            <span class="muted">Порт / ID в БД</span>
            <strong class="mono">{{ meter.port }} / #{{ meter.id }}</strong>
          </div>
          <div class="kv-row">
            <span class="muted">Накопленная энергия</span>
            <strong class="mono" style="color: var(--success); font-size: 14px">
              {{ meter.totalEnergyKwh.toFixed(4) }} кВт·ч
            </strong>
          </div>
          <div class="kv-row">
            <span class="muted">Часы прибора</span>
            <strong
              class="mono"
              :style="{
                color: meter.faults.includes('TimeShift') ? 'var(--warning)' : 'var(--text)',
              }"
            >
              {{ readings ? formatDateTime(readings.time) : formatDateTime(meter.lastTime) }}
            </strong>
          </div>
        </div>
      </section>

      <section class="card">
        <div class="card-header">
          <h2 class="card-title">Имитация неисправностей</h2>
          <span class="muted small">Вкл / выкл</span>
        </div>

        <div class="fault-grid-compact">
          <label
            v-for="f in FAULT_DEFINITIONS"
            :key="f.key"
            class="fault-toggle"
            :class="{ active: meter.faults.includes(f.key) }"
            :title="f.description"
          >
            <input
              type="checkbox"
              :checked="meter.faults.includes(f.key)"
              @change="onToggleFault(f.key, $event)"
            />
            <div>
              <div style="font-weight: 600">{{ f.label }}</div>
              <div class="muted small">{{ f.description }}</div>
            </div>
          </label>
        </div>
      </section>
    </div>

    <!-- Нижний блок: вкладки данных -->
    <section class="card">
      <div class="tabs-bar">
        <button
          type="button"
          class="tab-btn"
          :class="{ active: activeTab === 'profile' }"
          @click="activeTab = 'profile'"
        >
          Профиль нагрузки ({{ profile.length }})
        </button>
        <button
          type="button"
          class="tab-btn"
          :class="{ active: activeTab === 'events' }"
          @click="activeTab = 'events'"
        >
          Журнал событий ({{ events.length }})
        </button>
        <button
          type="button"
          class="tab-btn"
          :class="{ active: activeTab === 'poll' }"
          @click="activeTab = 'poll'"
        >
          Тест опроса API
        </button>
      </div>

      <!-- Вкладка 1: Профиль нагрузки -->
      <div v-if="activeTab === 'profile'">
        <ProfilePeriodBar
          :reference-time="meter?.lastTime ?? store.clock?.time"
          @change="onPeriodChange"
        />

        <LoadProfileChart
          :series="
            meter
              ? [
                  {
                    id: meter.id,
                    label: `${meter.serialNumber} (${meter.model})`,
                    entries: profile,
                  },
                ]
              : []
          "
          :daily="Boolean(periodQuery.bucketMinutes && periodQuery.bucketMinutes >= 1440)"
        />

        <div
          v-if="profile.length > 0"
          class="table-wrap"
          style="max-height: 260px; margin-top: 12px"
        >
          <table>
            <thead>
              <tr>
                <th>Время интервала</th>
                <th>Мощность, кВт</th>
                <th>Накопленная энергия, кВт·ч</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="(row, idx) in profile" :key="idx">
                <td class="mono">{{ formatDateTime(row.time) }}</td>
                <td class="mono">{{ row.powerKw.toFixed(3) }}</td>
                <td class="mono">{{ row.totalEnergyKwh.toFixed(4) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>

      <!-- Вкладка 2: Журнал событий -->
      <div v-else-if="activeTab === 'events'">
        <div v-if="events.length === 0" class="muted" style="padding: 12px 0">
          Событий пока нет.
        </div>
        <div v-else class="table-wrap" style="max-height: 360px">
          <table>
            <thead>
              <tr>
                <th>Время</th>
                <th>Код события</th>
                <th>Описание</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="(ev, idx) in events" :key="idx">
                <td class="mono">{{ formatDateTime(ev.time) }}</td>
                <td class="mono">{{ ev.type }}</td>
                <td>{{ eventLabel(ev.type) }}</td>
              </tr>
            </tbody>
          </table>
        </div>
      </div>

      <!-- Вкладка 3: Тест опроса API -->
      <div v-else>
        <p class="muted small" style="margin-top: 0">
          Имитация внешнего запроса от системы АСКУЭ. Если на приборе включены «Нет ответа»,
          «Задержка» или «Ошибка прибора», они проявятся здесь.
        </p>

        <div class="inline-form" style="margin-bottom: 12px">
          <button
            type="button"
            class="btn btn-primary"
            :disabled="polling"
            @click="runTestPoll('readings')"
          >
            Опросить показания (GET /readings)
          </button>
          <button type="button" class="btn" :disabled="polling" @click="runTestPoll('profile')">
            Опросить профиль (GET /profile)
          </button>
          <button type="button" class="btn" :disabled="polling" @click="runTestPoll('events')">
            Опросить события (GET /events)
          </button>
        </div>

        <div v-if="pollLog" style="display: flex; flex-direction: column; gap: 8px">
          <div class="alert" :class="pollLog.ok ? 'alert-ok' : 'alert-danger'">
            <span class="mono small">
              <strong>{{ pollLog.endpoint }}</strong> — {{ pollLog.statusText }}
            </span>
            <span class="mono small">{{ pollLog.durationMs }} мс</span>
          </div>

          <pre v-if="pollLog.payload" class="json-box mono small">{{ pollLog.payload }}</pre>
        </div>
      </div>
    </section>

    <MeterFormModal
      v-if="editOpen && meter"
      :meter="meter"
      @close="editOpen = false"
      @saved="refreshAll"
    />
  </div>
</template>

<style scoped>
.details-layout {
  display: flex;
  flex-direction: column;
  gap: 14px;
}

.top-split {
  display: grid;
  grid-template-columns: 360px 1fr;
  gap: 14px;
  align-items: start;
}

.kv-list {
  display: flex;
  flex-direction: column;
  gap: 8px;
}

.kv-row {
  display: flex;
  justify-content: space-between;
  align-items: baseline;
  gap: 12px;
  padding-bottom: 6px;
  border-bottom: 1px solid #eaeef2;
}

.kv-row:last-child {
  border-bottom: none;
  padding-bottom: 0;
}

.fault-grid-compact {
  display: grid;
  grid-template-columns: repeat(2, 1fr);
  gap: 8px;
}

.tabs-bar {
  display: flex;
  gap: 4px;
  border-bottom: 1px solid #d0d7de;
  margin-bottom: 14px;
}

.tab-btn {
  padding: 7px 14px;
  border: 1px solid transparent;
  border-bottom: none;
  background: #f3f4f6;
  color: var(--muted);
  cursor: pointer;
  font-size: 13px;
  border-radius: 3px 3px 0 0;
  margin-bottom: -1px;
}

.tab-btn:hover {
  color: var(--text);
  background: #e5e7eb;
}

.tab-btn.active {
  background: var(--surface);
  color: var(--text);
  font-weight: 700;
  border-color: #d0d7de;
  border-bottom-color: var(--surface);
}

.json-box {
  margin: 0;
  padding: 10px;
  background: #f6f7f9;
  border: 1px solid #d0d7de;
  border-radius: 3px;
  max-height: 280px;
  overflow: auto;
}

@media (max-width: 960px) {
  .top-split {
    grid-template-columns: 1fr;
  }

  .fault-grid-compact {
    grid-template-columns: 1fr;
  }
}
</style>
