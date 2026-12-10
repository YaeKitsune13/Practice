import type {
  ClockDto,
  EventDto,
  FaultType,
  MeterDto,
  ProfileEntryDto,
  ReadingsDto,
  RequestLogDto,
  SaveMeterRequest,
} from '@/types/emulator'

const STORAGE_KEY = 'emulator_api_url'

export function getApiBaseUrl(): string {
  return (
    localStorage.getItem(STORAGE_KEY) ||
    (import.meta.env.VITE_API_URL as string | undefined) ||
    'http://localhost:5000'
  ).replace(/\/+$/, '')
}

export function setApiBaseUrl(url: string): void {
  const trimmed = url.trim().replace(/\/+$/, '')
  if (trimmed) {
    localStorage.setItem(STORAGE_KEY, trimmed)
  } else {
    localStorage.removeItem(STORAGE_KEY)
  }
}

export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

async function request<T>(path: string, init?: RequestInit): Promise<T> {
  const url = `${getApiBaseUrl()}${path}`
  let response: Response

  try {
    response = await fetch(url, {
      ...init,
      headers: {
        'Content-Type': 'application/json',
        ...init?.headers,
      },
    })
  } catch {
    throw new ApiError(0, `Не удалось подключиться к серверу (${getApiBaseUrl()})`)
  }

  if (!response.ok) {
    let details = response.statusText || 'Ошибка запроса'
    const text = await response.text()
    if (text) {
      try {
        const parsed = JSON.parse(text) as { title?: string; detail?: string }
        details = parsed.detail || parsed.title || text
      } catch {
        details = text
      }
    }
    throw new ApiError(response.status, `HTTP ${response.status}: ${details}`)
  }

  if (response.status === 204) {
    return undefined as T
  }

  return (await response.json()) as T
}

export const emulatorApi = {
  getClock: () => request<ClockDto>('/clock'),

  setClockSpeed: (speed: number) =>
    request<ClockDto>('/clock', {
      method: 'PUT',
      body: JSON.stringify({ speed }),
    }),

  listMeters: () => request<MeterDto[]>('/meters'),

  getMeter: (id: number) => request<MeterDto>(`/meters/${id}`),

  createMeter: (payload: SaveMeterRequest) =>
    request<MeterDto>('/meters', {
      method: 'POST',
      body: JSON.stringify(payload),
    }),

  updateMeter: (id: number, payload: SaveMeterRequest) =>
    request<MeterDto>(`/meters/${id}`, {
      method: 'PUT',
      body: JSON.stringify(payload),
    }),

  deleteMeter: (id: number) =>
    request<void>(`/meters/${id}`, {
      method: 'DELETE',
    }),

  setFault: (id: number, fault: FaultType, enabled: boolean) =>
    request<MeterDto>(`/meters/${id}/faults`, {
      method: 'PUT',
      body: JSON.stringify({ fault, enabled }),
    }),

  syncTime: (id: number) =>
    request<MeterDto>(`/meters/${id}/time-sync`, {
      method: 'POST',
    }),

  getReadings: (id: number) => request<ReadingsDto>(`/meters/${id}/readings`),

  getProfile: (id: number, from?: string, to?: string, limit = 5000, bucketMinutes?: number) => {
    const params = new URLSearchParams({ limit: String(limit) })
    if (from) params.set('from', from)
    if (to) params.set('to', to)
    if (bucketMinutes) params.set('bucketMinutes', String(bucketMinutes))
    return request<ProfileEntryDto[]>(`/meters/${id}/profile?${params.toString()}`)
  },

  getEvents: (id: number, from?: string, to?: string, limit = 500) => {
    const params = new URLSearchParams({ limit: String(limit) })
    if (from) params.set('from', from)
    if (to) params.set('to', to)
    return request<EventDto[]>(`/meters/${id}/events?${params.toString()}`)
  },

  getRequests: (limit = 150) => request<RequestLogDto[]>(`/requests?limit=${limit}`),
}
