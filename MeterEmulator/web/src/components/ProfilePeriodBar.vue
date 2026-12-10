<script setup lang="ts">
import { ref, watch } from 'vue'

export interface ProfileQuery {
  from?: string
  to?: string
  bucketMinutes?: number
}

const props = defineProps<{
  referenceTime?: string
}>()

const emit = defineEmits<{
  change: [query: ProfileQuery]
}>()

type PeriodMode = 'last24h' | 'day' | 'month' | 'year' | 'custom'
type StepMode = 'auto' | 'raw' | '60' | '360' | '1440'

const mode = ref<PeriodMode>('last24h')
const stepMode = ref<StepMode>('auto')
const touched = ref(false)

const dayValue = ref('2027-01-01')
const monthValue = ref('2027-01')
const yearValue = ref(2027)
const customFrom = ref('')
const customTo = ref('')

watch(
  () => props.referenceTime,
  (iso) => {
    if (!iso || touched.value) return
    const datePart = iso.slice(0, 10)
    if (/^\d{4}-\d{2}-\d{2}$/.test(datePart)) {
      dayValue.value = datePart
      monthValue.value = datePart.slice(0, 7)
      yearValue.value = Number(datePart.slice(0, 4))
    }
  },
  { immediate: true },
)

function pad(n: number): string {
  return String(n).padStart(2, '0')
}

function resolveBucketMinutes(): number | undefined {
  if (stepMode.value === 'raw') return undefined
  if (stepMode.value !== 'auto') return Number(stepMode.value)

  // Автоматический выбор шага с сохранением суточной формы кривой
  if (mode.value === 'year') return 360
  return undefined
}

function buildQuery(): ProfileQuery {
  const bucketMinutes = resolveBucketMinutes()

  if (mode.value === 'last24h') {
    return { bucketMinutes }
  }

  if (mode.value === 'day') {
    const [y = 2027, m = 1, d = 1] = dayValue.value.split('-').map(Number)
    const next = new Date(y, m - 1, d + 1)
    const toStr = `${next.getFullYear()}-${pad(next.getMonth() + 1)}-${pad(next.getDate())}T00:00:00`
    return {
      from: `${dayValue.value}T00:00:00`,
      to: toStr,
      bucketMinutes,
    }
  }

  if (mode.value === 'month') {
    const [y = 2027, m = 1] = monthValue.value.split('-').map(Number)
    const next = new Date(y, m, 1)
    const toStr = `${next.getFullYear()}-${pad(next.getMonth() + 1)}-01T00:00:00`
    return {
      from: `${monthValue.value}-01T00:00:00`,
      to: toStr,
      bucketMinutes,
    }
  }

  if (mode.value === 'year') {
    const y = Math.trunc(yearValue.value)
    if (!Number.isFinite(y) || y < 2000 || y > 2100) return { bucketMinutes }
    return {
      from: `${y}-01-01T00:00:00`,
      to: `${y + 1}-01-01T00:00:00`,
      bucketMinutes,
    }
  }

  return {
    from: customFrom.value || undefined,
    to: customTo.value || undefined,
    bucketMinutes,
  }
}

function selectMode(nextMode: PeriodMode) {
  mode.value = nextMode
  emit('change', buildQuery())
}

function onInputChange() {
  touched.value = true
  emit('change', buildQuery())
}
</script>

<template>
  <div class="inline-form" style="margin-bottom: 12px; gap: 10px">
    <div class="inline-form" style="gap: 4px">
      <button
        type="button"
        class="btn btn-sm"
        :class="{ 'btn-primary': mode === 'last24h' }"
        @click="selectMode('last24h')"
      >
        Сутки (24 ч)
      </button>
      <button
        type="button"
        class="btn btn-sm"
        :class="{ 'btn-primary': mode === 'day' }"
        @click="selectMode('day')"
      >
        День
      </button>
      <button
        type="button"
        class="btn btn-sm"
        :class="{ 'btn-primary': mode === 'month' }"
        @click="selectMode('month')"
      >
        Месяц
      </button>
      <button
        type="button"
        class="btn btn-sm"
        :class="{ 'btn-primary': mode === 'year' }"
        @click="selectMode('year')"
      >
        Год
      </button>
      <button
        type="button"
        class="btn btn-sm"
        :class="{ 'btn-primary': mode === 'custom' }"
        @click="selectMode('custom')"
      >
        Интервал
      </button>
    </div>

    <template v-if="mode === 'day'">
      <input v-model="dayValue" type="date" class="input input-sm mono" @change="onInputChange" />
    </template>

    <template v-else-if="mode === 'month'">
      <input
        v-model="monthValue"
        type="month"
        class="input input-sm mono"
        @change="onInputChange"
      />
    </template>

    <template v-else-if="mode === 'year'">
      <input
        v-model.number="yearValue"
        type="number"
        min="2000"
        max="2100"
        class="input input-sm mono"
        style="width: 86px"
        @change="onInputChange"
      />
    </template>

    <template v-else-if="mode === 'custom'">
      <label class="inline-form">
        <span class="muted small">С:</span>
        <input v-model="customFrom" type="datetime-local" class="input input-sm mono" />
      </label>
      <label class="inline-form">
        <span class="muted small">По:</span>
        <input v-model="customTo" type="datetime-local" class="input input-sm mono" />
      </label>
      <button type="button" class="btn btn-sm btn-primary" @click="onInputChange">Показать</button>
    </template>

    <label class="inline-form" style="margin-left: auto">
      <span class="muted small">Шаг точек:</span>
      <select v-model="stepMode" class="select input-sm" @change="onInputChange">
        <option value="auto">Авто</option>
        <option value="raw">Все точки (без сжатия)</option>
        <option value="60">1 час</option>
        <option value="360">6 часов</option>
        <option value="1440">1 сутки (среднее)</option>
      </select>
    </label>
  </div>
</template>
