<script setup lang="ts">
import { RouterLink, RouterView } from 'vue-router'
import ClockBar from '@/components/ClockBar.vue'
import { useEmulatorStore } from '@/stores/emulator'

const store = useEmulatorStore()
</script>

<template>
  <div class="app-shell">
    <aside class="sidebar">
      <div class="sidebar-brand">
        <span class="brand-dot"></span>
        <span>Эмулятор электросчётчиков</span>
      </div>

      <nav class="sidebar-nav">
        <RouterLink to="/" class="nav-link" active-class="active">Счётчики</RouterLink>
        <RouterLink to="/requests" class="nav-link" active-class="active">
          Журнал запросов API
        </RouterLink>
      </nav>

      <ClockBar />
    </aside>

    <main class="main-area">
      <div v-if="store.error" class="alert alert-danger" role="alert">
        <span>{{ store.error }}</span>
        <button type="button" class="btn btn-sm btn-ghost" @click="store.clearError()">✕</button>
      </div>

      <RouterView />
    </main>
  </div>
</template>
