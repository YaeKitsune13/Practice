<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, watch } from 'vue'
import { RouterLink } from 'vue-router'
import { emulatorApi } from '@/api/client'
import LoadProfileChart from '@/components/LoadProfileChart.vue'
import MeterFormModal from '@/components/MeterFormModal.vue'
import ProfilePeriodBar, { type ProfileQuery } from '@/components/ProfilePeriodBar.vue'
import { useEmulatorStore } from '@/stores/emulator'
import {
  FAULT_DEFINITIONS,
  type FaultType,
  type MeterDto,
  type ProfileSeries,
} from '@/types/emulator'

const store = useEmulatorStore()

const modalOpen = ref(false)
const editingMeter = ref<MeterDto | null>(null)

const selectedIds = ref<number[]>([])
const chartMode = ref<'none' | 'selected' | 'all'>('none')
const chartSeries = ref<ProfileSeries[]>([])
const chartLoading = ref(false)
const periodQuery = ref<ProfileQuery>({})

let pollTimer: number | undefined
let chartRefreshing = false

const allSelected = computed(
  () => store.meters.length > 0 && store.meters.every((m) => selectedIds.value.includes(m.id)),
)

watch(
  () => store.meters,
  (list) => {
    const existing = new Set(list.map((m) => m.id))
    selectedIds.value = selectedIds.value.filter((id) => existing.has(id))
  },
)

function toggleSelectAll(event: Event) {
  const checked = (event.target as HTMLInputElement).checked
  selectedIds.value = checked ? store.meters.map((m) => m.id) : []
  if (chartMode.value === 'selected') {
    void loadChart('selected')
  }
}

function toggleSelect(id: number) {
  if (selectedIds.value.includes(id)) {
    selectedIds.value = selectedIds.value.filter((x) => x !== id)
  } else {
    selectedIds.value = [...selectedIds.value, id]
  }
  if (chartMode.value === 'selected') {
    void loadChart('selected')
  }
}

function onPeriodChange(q: ProfileQuery) {
  periodQuery.value = q
  if (chartMode.value !== 'none') {
    void loadChart(chartMode.value)
  }
}

async function loadChart(mode: 'selected' | 'all', silent = false) {
  chartMode.value = mode
  const targets =
    mode === 'all' ? store.meters : store.meters.filter((m) => selectedIds.value.includes(m.id))

  if (targets.length === 0) {
    chartSeries.value = []
    return
  }

  if (chartRefreshing) return
  chartRefreshing = true
  if (!silent) {
    chartLoading.value = true
  }

  try {
    const results = await Promise.allSettled(
      targets.map((m) =>
        emulatorApi.getProfile(
          m.id,
          periodQuery.value.from,
          periodQuery.value.to,
          5000,
          periodQuery.value.bucketMinutes,
        ),
      ),
    )

    chartSeries.value = targets.map((m, idx) => {
      const res = results[idx]!
      const label = `${m.serialNumber} (${consumerLabel(m.consumerType)})`
      if (res.status === 'fulfilled') {
        return {
          id: m.id,
          label,
          entries: res.value,
        }
      }
      return {
        id: m.id,
        label,
        entries: [],
        error: res.reason instanceof Error ? res.reason.message : 'Ошибка запроса',
      }
    })
  } finally {
    chartRefreshing = false
    if (!silent) {
      chartLoading.value = false
    }
  }
}

function openCreate() {
  editingMeter.value = null
  modalOpen.value = true
}

function openEdit(meter: MeterDto) {
  editingMeter.value = meter
  modalOpen.value = true
}

async function removeMeter(meter: MeterDto) {
  if (!window.confirm(`Удалить счётчик «${meter.serialNumber}» и все его данные?`)) {
    return
  }
  await store.deleteMeter(meter.id)
  if (chartMode.value !== 'none') {
    await loadChart(chartMode.value)
  }
}

function faultLabel(key: FaultType): string {
  return FAULT_DEFINITIONS.find((f) => f.key === key)?.label ?? key
}

function consumerLabel(type: string): string {
  return type === 'Factory' ? 'Производство' : 'Офис'
}

function formatDateTime(iso: string): string {
  return iso.replace('T', ' ').slice(0, 19)
}

onMounted(() => {
  void store.fetchMeters()
  pollTimer = window.setInterval(() => {
    void (async () => {
      await store.fetchMeters()
      if (chartMode.value !== 'none') {
        await loadChart(chartMode.value, true)
      }
    })()
  }, 2000)
})

onUnmounted(() => {
  if (pollTimer !== undefined) {
    window.clearInterval(pollTimer)
  }
})
</script>

<template>
  <section v-if="chartMode !== 'none'" class="card">
    <div class="card-header">
      <div class="inline-form">
        <h2 class="card-title">
          {{
            chartMode === 'all'
              ? 'Кривые работы: все эмуляторы'
              : `Кривые работы: выделенные эмуляторы (${selectedIds.length})`
          }}
        </h2>
      </div>

      <div class="inline-form">
        <button
          type="button"
          class="btn btn-sm"
          :class="{ 'btn-primary': chartMode === 'selected' }"
          :disabled="selectedIds.length === 0 || chartLoading"
          @click="loadChart('selected')"
        >
          Выделенные ({{ selectedIds.length }})
        </button>
        <button
          type="button"
          class="btn btn-sm"
          :class="{ 'btn-primary': chartMode === 'all' }"
          :disabled="store.meters.length === 0 || chartLoading"
          @click="loadChart('all')"
        >
          Все эмуляторы ({{ store.meters.length }})
        </button>
        <button
          type="button"
          class="btn btn-sm"
          :disabled="chartLoading"
          @click="loadChart(chartMode)"
        >
          Обновить кривые
        </button>
        <button type="button" class="btn btn-sm btn-ghost" @click="chartMode = 'none'">
          Закрыть
        </button>
      </div>
    </div>

    <ProfilePeriodBar :reference-time="store.clock?.time" @change="onPeriodChange" />

    <LoadProfileChart
      :series="chartSeries"
      :daily="Boolean(periodQuery.bucketMinutes && periodQuery.bucketMinutes >= 1440)"
    />
  </section>

  <section class="card">
    <div class="card-header">
      <div class="inline-form">
        <h1 class="card-title">Виртуальные счётчики</h1>
        <span class="badge badge-info mono">{{ store.meters.length }}</span>
      </div>

      <div class="inline-form">
        <button
          type="button"
          class="btn"
          :disabled="selectedIds.length === 0 || chartLoading"
          @click="loadChart('selected')"
        >
          График выделенных ({{ selectedIds.length }})
        </button>
        <button
          type="button"
          class="btn"
          :disabled="store.meters.length === 0 || chartLoading"
          @click="loadChart('all')"
        >
          График всех эмуляторов
        </button>
        <button type="button" class="btn" @click="store.fetchMeters()">Обновить</button>
        <button type="button" class="btn btn-primary" @click="openCreate">
          + Добавить счётчик
        </button>
      </div>
    </div>

    <div v-if="store.meters.length === 0" class="muted" style="padding: 20px 0">
      Счётчиков пока нет. Нажмите «+ Добавить счётчик», чтобы создать первый виртуальный прибор.
    </div>

    <div v-else class="table-wrap">
      <table>
        <thead>
          <tr>
            <th style="width: 34px; text-align: center">
              <input
                type="checkbox"
                :checked="allSelected"
                title="Выделить все"
                @change="toggleSelectAll"
              />
            </th>
            <th>ID</th>
            <th>Серийный номер</th>
            <th>Модель</th>
            <th>Потребитель</th>
            <th>Период</th>
            <th>Энергия, кВт·ч</th>
            <th>Модельное время</th>
            <th>Состояние / неисправности</th>
            <th>Действия</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="m in store.meters" :key="m.id">
            <td style="text-align: center">
              <input
                type="checkbox"
                :checked="selectedIds.includes(m.id)"
                @change="toggleSelect(m.id)"
              />
            </td>
            <td class="mono muted">#{{ m.id }}</td>
            <td>
              <RouterLink
                :to="`/meters/${m.id}`"
                class="mono"
                style="color: var(--primary); font-weight: 600"
              >
                {{ m.serialNumber }}
              </RouterLink>
            </td>
            <td>{{ m.model }}</td>
            <td>{{ consumerLabel(m.consumerType) }}</td>
            <td class="mono">{{ m.profilePeriodMinutes }} мин</td>
            <td class="mono">
              <strong>{{ m.totalEnergyKwh.toFixed(4) }}</strong>
            </td>
            <td class="mono small">{{ formatDateTime(m.lastTime) }}</td>
            <td>
              <span v-if="m.faults.length === 0" class="badge badge-ok">Норма</span>
              <div v-else class="inline-form" style="gap: 4px">
                <span v-for="f in m.faults" :key="f" class="badge badge-danger">
                  {{ faultLabel(f) }}
                </span>
              </div>
            </td>
            <td>
              <div class="inline-form" style="gap: 6px">
                <RouterLink :to="`/meters/${m.id}`" class="btn btn-sm btn-primary">
                  Открыть
                </RouterLink>
                <button type="button" class="btn btn-sm" @click="openEdit(m)">Изм.</button>
                <button type="button" class="btn btn-sm btn-danger" @click="removeMeter(m)">
                  Удалить
                </button>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </div>
  </section>

  <MeterFormModal
    v-if="modalOpen"
    :meter="editingMeter"
    @close="modalOpen = false"
    @saved="store.fetchMeters()"
  />
</template>
