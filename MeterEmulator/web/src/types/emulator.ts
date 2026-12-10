export type ConsumerType = 'Office' | 'Factory'

export type FaultType =
  'NoResponse' | 'Delay' | 'Error' | 'ProfileGap' | 'TimeShift' | 'ReverseEnergy'

export interface FaultMeta {
  key: FaultType
  label: string
  description: string
}

export const FAULT_DEFINITIONS: readonly FaultMeta[] = [
  {
    key: 'NoResponse',
    label: 'Нет ответа (504)',
    description: 'Прибор не отвечает на запросы показаний, профиля и событий',
  },
  {
    key: 'Delay',
    label: 'Задержка ответа (2 с)',
    description: 'Искусственная задержка ответа прибора на 2 секунды',
  },
  {
    key: 'Error',
    label: 'Ошибка прибора (500)',
    description: 'Прибор возвращает внутреннюю ошибку при опросе',
  },
  {
    key: 'ProfileGap',
    label: 'Потеря профиля',
    description: 'Пропуск записи интервалов в профиль нагрузки',
  },
  {
    key: 'TimeShift',
    label: 'Сдвиг часов (+1 ч)',
    description: 'Внутренние часы прибора спешат на 1 час',
  },
  {
    key: 'ReverseEnergy',
    label: 'Обратный ход',
    description: 'Накопительная энергия уменьшается вместо роста',
  },
]

export interface MeterDto {
  id: number
  serialNumber: string
  model: string
  port: number
  consumerType: ConsumerType
  seed: number
  profilePeriodMinutes: number
  totalEnergyKwh: number
  lastTime: string
  faults: FaultType[]
}

export interface SaveMeterRequest {
  serialNumber: string
  model: string | null
  consumerType: ConsumerType
  seed: number | null
  port: number | null
  profilePeriodMinutes: number | null
}

export interface ReadingsDto {
  time: string
  totalEnergyKwh: number
}

export interface ProfileEntryDto {
  time: string
  powerKw: number
  totalEnergyKwh: number
}

export interface EventDto {
  time: string
  type: string
}

export interface ClockDto {
  time: string
  speed: number
}

export interface RequestLogDto {
  id: number
  time: string
  method: string
  path: string
  statusCode: number
  durationMs: number
  clientAddress: string
}

export interface ProfileSeries {
  id: number
  label: string
  color?: string
  entries: ProfileEntryDto[]
  error?: string
}
