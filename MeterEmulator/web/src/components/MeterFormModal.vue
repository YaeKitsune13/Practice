<script setup lang="ts">
import { reactive, watch } from 'vue'
import { useEmulatorStore } from '@/stores/emulator'
import type { ConsumerType, MeterDto, SaveMeterRequest } from '@/types/emulator'

const props = defineProps<{
  meter: MeterDto | null
}>()

const emit = defineEmits<{
  close: []
  saved: [meter: MeterDto]
}>()

const store = useEmulatorStore()

const form = reactive<{
  serialNumber: string
  model: string
  consumerType: ConsumerType
  seed: number | null
  port: number | null
  profilePeriodMinutes: number
}>({
  serialNumber: '',
  model: 'Emulator',
  consumerType: 'Office',
  seed: null,
  port: 0,
  profilePeriodMinutes: 30,
})

watch(
  () => props.meter,
  (m) => {
    if (m) {
      form.serialNumber = m.serialNumber
      form.model = m.model
      form.consumerType = m.consumerType
      form.seed = m.seed
      form.port = m.port
      form.profilePeriodMinutes = m.profilePeriodMinutes
    } else {
      form.serialNumber = ''
      form.model = 'Emulator'
      form.consumerType = 'Office'
      form.seed = Math.floor(Math.random() * 1_000_000_000)
      form.port = 0
      form.profilePeriodMinutes = 30
    }
  },
  { immediate: true },
)

function generateSeed() {
  form.seed = Math.floor(Math.random() * 1_000_000_000)
}

async function submit() {
  const payload: SaveMeterRequest = {
    serialNumber: form.serialNumber.trim(),
    model: form.model.trim() || null,
    consumerType: form.consumerType,
    seed: form.seed === null || Number.isNaN(form.seed) ? null : Math.trunc(form.seed),
    port: form.port === null || Number.isNaN(form.port) ? null : Math.trunc(form.port),
    profilePeriodMinutes: form.profilePeriodMinutes,
  }

  const result = props.meter
    ? await store.updateMeter(props.meter.id, payload)
    : await store.createMeter(payload)

  if (result) {
    emit('saved', result)
    emit('close')
  }
}
</script>

<template>
  <div class="modal-backdrop" @click.self="emit('close')">
    <div class="modal">
      <div class="card-header">
        <h2 class="card-title">
          {{ meter ? `Редактирование счётчика #${meter.id}` : 'Новый виртуальный счётчик' }}
        </h2>
        <button type="button" class="btn btn-sm btn-ghost" @click="emit('close')">✕</button>
      </div>

      <form class="form-grid" @submit.prevent="submit">
        <label class="field">
          <span class="muted small">Серийный номер *</span>
          <input
            v-model="form.serialNumber"
            type="text"
            class="input mono"
            required
            placeholder="Например, SN-1001"
          />
        </label>

        <div class="field-row">
          <label class="field">
            <span class="muted small">Модель прибора</span>
            <input v-model="form.model" type="text" class="input" placeholder="Emulator" />
          </label>

          <label class="field">
            <span class="muted small">Тип потребителя</span>
            <select v-model="form.consumerType" class="select">
              <option value="Office">Офис (Office)</option>
              <option value="Factory">Производство (Factory)</option>
            </select>
          </label>
        </div>

        <div class="field-row">
          <label class="field">
            <span class="muted small">Период профиля (мин)</span>
            <input
              v-model.number="form.profilePeriodMinutes"
              type="number"
              min="1"
              max="1440"
              required
              class="input mono"
            />
          </label>

          <label class="field">
            <span class="muted small">Порт опроса</span>
            <input v-model.number="form.port" type="number" min="0" class="input mono" />
          </label>
        </div>

        <label class="field">
          <span class="muted small">Начальное значение генератора (Seed)</span>
          <div class="inline-form">
            <input
              v-model.number="form.seed"
              type="number"
              class="input mono"
              style="flex: 1"
              placeholder="Автоматически"
            />
            <button type="button" class="btn btn-sm" @click="generateSeed">Случайный</button>
          </div>
        </label>

        <div class="modal-actions">
          <button type="button" class="btn" @click="emit('close')">Отмена</button>
          <button type="submit" class="btn btn-primary" :disabled="store.busy">
            {{ meter ? 'Сохранить' : 'Создать' }}
          </button>
        </div>
      </form>
    </div>
  </div>
</template>
