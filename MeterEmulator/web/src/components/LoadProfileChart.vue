<script setup lang="ts">
import { computed } from 'vue'
import type { ProfileSeries } from '@/types/emulator'

const props = defineProps<{
  series: ProfileSeries[]
  daily?: boolean
}>()

const SERIES_COLORS = [
  '#217346',
  '#1b5dab',
  '#cf222e',
  '#9a6700',
  '#8250df',
  '#0550ae',
  '#bf3989',
  '#2da44e',
]

const width = 880
const height = 260
const padLeft = 54
const padRight = 18
const padTop = 16
const padBottom = 34

const DAY_MS = 24 * 3600 * 1000

const bounds = computed(() => {
  let minTs = Infinity
  let maxTs = -Infinity
  let maxPower = -Infinity
  let totalPoints = 0

  for (const s of props.series) {
    for (const e of s.entries) {
      const ts = Date.parse(e.time)
      if (!Number.isNaN(ts)) {
        if (ts < minTs) minTs = ts
        if (ts > maxTs) maxTs = ts
      }
      if (e.powerKw > maxPower) maxPower = e.powerKw
      totalPoints++
    }
  }

  const spanTs = Number.isFinite(minTs) && Number.isFinite(maxTs) ? maxTs - minTs : 0
  const scaleMax = maxPower <= 0 || !Number.isFinite(maxPower) ? 10 : Math.ceil(maxPower * 1.1)

  return {
    minTs,
    maxTs,
    spanTs,
    scaleMax,
    totalPoints,
  }
})

const isDailyAxis = computed(() => Boolean(props.daily) || bounds.value.spanTs > 2 * DAY_MS)

function formatTickTs(ms: number, dailyAxis: boolean, spanMs: number): string {
  const d = new Date(ms)
  if (Number.isNaN(d.getTime())) return ''
  const pad = (n: number) => String(n).padStart(2, '0')

  if (spanMs > 60 * DAY_MS) {
    return `${pad(d.getDate())}.${pad(d.getMonth() + 1)}.${String(d.getFullYear()).slice(2)}`
  }
  if (dailyAxis) {
    return `${pad(d.getDate())}.${pad(d.getMonth() + 1)}`
  }
  return `${pad(d.getDate())}.${pad(d.getMonth() + 1)} ${pad(d.getHours())}:${pad(d.getMinutes())}`
}

function pointRadius(count: number): number {
  if (count <= 80) return 3.5
  if (count <= 250) return 2.2
  if (count <= 700) return 1.4
  return 0
}

const renderedSeries = computed(() => {
  const plotW = width - padLeft - padRight
  const plotH = height - padTop - padBottom
  const { minTs, spanTs, scaleMax } = bounds.value

  return props.series.map((s, sIdx) => {
    const color = s.color ?? SERIES_COLORS[sIdx % SERIES_COLORS.length]!
    let min = Infinity
    let max = -Infinity
    let sum = 0

    const points = s.entries.map((e) => {
      if (e.powerKw < min) min = e.powerKw
      if (e.powerKw > max) max = e.powerKw
      sum += e.powerKw

      const ts = Date.parse(e.time)
      const x =
        spanTs <= 0 || Number.isNaN(ts)
          ? padLeft + plotW / 2
          : padLeft + ((ts - minTs) / spanTs) * plotW

      const ratio = Math.max(0, Math.min(1, e.powerKw / scaleMax))
      const y = padTop + plotH - ratio * plotH

      return {
        x,
        y,
        time: props.daily ? e.time.slice(0, 10) : e.time.replace('T', ' ').slice(0, 16),
        powerKw: e.powerKw,
        energyKwh: e.totalEnergyKwh,
      }
    })

    const polyline = points.map((p) => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' ')
    const bottomY = (height - padBottom).toFixed(1)
    const first = points[0]
    const last = points[points.length - 1]
    const area =
      first && last && points.length > 1
        ? `${first.x.toFixed(1)},${bottomY} ${polyline} ${last.x.toFixed(1)},${bottomY}`
        : ''

    return {
      id: s.id,
      label: s.label,
      color,
      error: s.error,
      count: s.entries.length,
      radius: pointRadius(s.entries.length),
      min: Number.isFinite(min) ? min : 0,
      max: Number.isFinite(max) ? max : 0,
      avg: s.entries.length > 0 ? sum / s.entries.length : 0,
      points,
      polyline,
      area,
    }
  })
})

const yTicks = computed(() => {
  const { scaleMax } = bounds.value
  const plotH = height - padTop - padBottom
  return [0, 0.5, 1].map((t) => ({
    value: (scaleMax * t).toFixed(1),
    y: padTop + plotH - t * plotH,
  }))
})

const xTicks = computed(() => {
  const { minTs, maxTs, spanTs } = bounds.value
  const dailyAxis = isDailyAxis.value
  if (!Number.isFinite(minTs)) return []

  const plotW = width - padLeft - padRight
  if (!Number.isFinite(maxTs) || spanTs <= 0) {
    return [
      {
        x: padLeft + plotW / 2,
        label: formatTickTs(minTs, dailyAxis, 0),
        anchor: 'middle' as const,
      },
    ]
  }

  const maxSegments = dailyAxis ? Math.min(6, Math.max(1, Math.round(spanTs / DAY_MS))) : 6
  const ticks = []

  for (let i = 0; i <= maxSegments; i++) {
    const ratio = i / maxSegments
    const ts = minTs + ratio * spanTs
    const anchor = i === 0 ? 'start' : i === maxSegments ? 'end' : 'middle'
    ticks.push({
      x: padLeft + ratio * plotW,
      label: formatTickTs(ts, dailyAxis, spanTs),
      anchor: anchor as 'start' | 'middle' | 'end',
    })
  }
  return ticks
})
</script>

<template>
  <div v-if="series.length === 0" class="muted" style="padding: 12px 0">
    Нет выбранных эмуляторов для построения графика.
  </div>

  <div v-else>
    <div class="table-wrap" style="margin-bottom: 12px">
      <table>
        <thead>
          <tr>
            <th>Кривая</th>
            <th>Точек</th>
            <th>Мин., кВт</th>
            <th>Средняя, кВт</th>
            <th>Макс., кВт</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="s in renderedSeries" :key="s.id">
            <td>
              <span
                style="
                  display: inline-block;
                  width: 11px;
                  height: 11px;
                  margin-right: 7px;
                  vertical-align: middle;
                "
                :style="{ background: s.color }"
              ></span>
              <strong class="mono">{{ s.label }}</strong>
            </td>
            <template v-if="s.error">
              <td colspan="4">
                <span class="badge badge-danger">{{ s.error }}</span>
              </td>
            </template>
            <template v-else-if="s.count === 0">
              <td colspan="4" class="muted small">Записей профиля пока нет</td>
            </template>
            <template v-else>
              <td class="mono">{{ s.count }}</td>
              <td class="mono">{{ s.min.toFixed(2) }}</td>
              <td class="mono">{{ s.avg.toFixed(2) }}</td>
              <td class="mono">{{ s.max.toFixed(2) }}</td>
            </template>
          </tr>
        </tbody>
      </table>
    </div>

    <div v-if="bounds.totalPoints === 0" class="muted" style="padding: 10px 0">
      Записей профиля за выбранный интервал пока нет. Увеличьте скорость времени или дождитесь
      очередного интервала записи.
    </div>

    <div v-else style="overflow-x: auto">
      <svg
        :viewBox="`0 0 ${width} ${height}`"
        style="
          width: 100%;
          max-height: 270px;
          display: block;
          background: #fafbfc;
          border: 1px solid #d0d7de;
        "
      >
        <!-- Горизонтальная сетка (мощность, кВт) -->
        <g v-for="tick in yTicks" :key="tick.value">
          <line
            :x1="padLeft"
            :x2="width - padRight"
            :y1="tick.y"
            :y2="tick.y"
            stroke="#d0d7de"
            stroke-dasharray="4 4"
          />
          <text
            :x="padLeft - 8"
            :y="tick.y + 4"
            text-anchor="end"
            fill="#57606a"
            font-size="11"
            font-family="monospace"
          >
            {{ tick.value }}
          </text>
        </g>

        <!-- Вертикальная сетка и шкала времени снизу -->
        <g v-for="(xt, idx) in xTicks" :key="idx">
          <line
            :x1="xt.x"
            :x2="xt.x"
            :y1="padTop"
            :y2="height - padBottom"
            stroke="#e1e4e8"
            stroke-dasharray="3 3"
          />
          <line
            :x1="xt.x"
            :x2="xt.x"
            :y1="height - padBottom"
            :y2="height - padBottom + 5"
            stroke="#8c939d"
          />
          <text
            :x="xt.x"
            :y="height - 10"
            :text-anchor="xt.anchor"
            fill="#57606a"
            font-size="11"
            font-family="monospace"
          >
            {{ xt.label }}
          </text>
        </g>

        <!-- Кривые нагрузки -->
        <g v-for="s in renderedSeries" :key="s.id">
          <polygon
            v-if="renderedSeries.length === 1 && s.points.length > 1"
            :points="s.area"
            fill="rgba(33, 115, 70, 0.12)"
          />
          <polyline
            v-if="s.points.length > 1"
            :points="s.polyline"
            fill="none"
            :stroke="s.color"
            stroke-width="1.75"
          />
          <template v-if="s.radius > 0">
            <circle
              v-for="(p, i) in s.points"
              :key="i"
              :cx="p.x"
              :cy="p.y"
              :r="s.radius"
              :fill="s.color"
            >
              <title>
                {{ s.label }} | {{ p.time }} — {{ p.powerKw.toFixed(2) }} кВт ({{
                  p.energyKwh.toFixed(3)
                }}
                кВт·ч)
              </title>
            </circle>
          </template>
        </g>
      </svg>
    </div>
  </div>
</template>
