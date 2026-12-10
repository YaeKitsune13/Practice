import { createRouter, createWebHistory } from 'vue-router'
import MetersView from '@/components/MetersView.vue'
import MeterDetailsView from '@/components/MeterDetailsView.vue'
import RequestsView from '@/components/RequestsView.vue'

const router = createRouter({
  history: createWebHistory(import.meta.env.BASE_URL),
  routes: [
    {
      path: '/',
      name: 'meters',
      component: MetersView,
    },
    {
      path: '/meters/:id',
      name: 'meter-details',
      component: MeterDetailsView,
      props: true,
    },
    {
      path: '/requests',
      name: 'requests',
      component: RequestsView,
    },
  ],
})

export default router
