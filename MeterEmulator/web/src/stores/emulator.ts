import { ref } from 'vue'
import { defineStore } from 'pinia'
import { emulatorApi } from '@/api/client'
import type { ClockDto, FaultType, MeterDto, SaveMeterRequest } from '@/types/emulator'

export const useEmulatorStore = defineStore('emulator', () => {
  const clock = ref<ClockDto | null>(null)
  const meters = ref<MeterDto[]>([])
  const error = ref<string | null>(null)
  const busy = ref(false)

  function setError(err: unknown, fallback = 'Неизвестная ошибка') {
    error.value = err instanceof Error ? err.message : fallback
  }

  function clearError() {
    error.value = null
  }

  function replaceMeter(updated: MeterDto) {
    const idx = meters.value.findIndex((m) => m.id === updated.id)
    if (idx !== -1) {
      meters.value[idx] = updated
    }
  }

  async function fetchClock() {
    try {
      clock.value = await emulatorApi.getClock()
    } catch (err) {
      setError(err, 'Ошибка получения модельного времени')
    }
  }

  async function setSpeed(speed: number) {
    if (Number.isNaN(speed) || speed < 0) {
      error.value = 'Скорость должна быть числом не меньше нуля'
      return
    }
    busy.value = true
    try {
      clock.value = await emulatorApi.setClockSpeed(speed)
      clearError()
      await fetchMeters()
    } catch (err) {
      setError(err, 'Ошибка установки скорости')
    } finally {
      busy.value = false
    }
  }

  async function fetchMeters() {
    try {
      meters.value = await emulatorApi.listMeters()
    } catch (err) {
      setError(err, 'Ошибка загрузки списка счётчиков')
    }
  }

  async function createMeter(payload: SaveMeterRequest): Promise<MeterDto | null> {
    busy.value = true
    try {
      const created = await emulatorApi.createMeter(payload)
      meters.value.push(created)
      clearError()
      return created
    } catch (err) {
      setError(err, 'Ошибка создания счётчика')
      return null
    } finally {
      busy.value = false
    }
  }

  async function updateMeter(id: number, payload: SaveMeterRequest): Promise<MeterDto | null> {
    busy.value = true
    try {
      const updated = await emulatorApi.updateMeter(id, payload)
      replaceMeter(updated)
      clearError()
      return updated
    } catch (err) {
      setError(err, 'Ошибка обновления счётчика')
      return null
    } finally {
      busy.value = false
    }
  }

  async function deleteMeter(id: number): Promise<boolean> {
    busy.value = true
    try {
      await emulatorApi.deleteMeter(id)
      meters.value = meters.value.filter((m) => m.id !== id)
      clearError()
      return true
    } catch (err) {
      setError(err, 'Ошибка удаления счётчика')
      return false
    } finally {
      busy.value = false
    }
  }

  async function toggleFault(
    id: number,
    fault: FaultType,
    enabled: boolean,
  ): Promise<MeterDto | null> {
    try {
      const updated = await emulatorApi.setFault(id, fault, enabled)
      replaceMeter(updated)
      clearError()
      return updated
    } catch (err) {
      setError(err, 'Ошибка переключения неисправности')
      return null
    }
  }

  async function syncTime(id: number): Promise<MeterDto | null> {
    try {
      const updated = await emulatorApi.syncTime(id)
      replaceMeter(updated)
      clearError()
      return updated
    } catch (err) {
      setError(err, 'Ошибка синхронизации времени')
      return null
    }
  }

  return {
    clock,
    meters,
    error,
    busy,
    setError,
    clearError,
    fetchClock,
    setSpeed,
    fetchMeters,
    createMeter,
    updateMeter,
    deleteMeter,
    toggleFault,
    syncTime,
  }
})
