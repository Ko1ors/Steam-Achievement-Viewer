import { defineStore } from 'pinia'
import { ref } from 'vue'
import { getBuildInfoAsync } from '@/api/api'
import type { BuildInfo } from '@/models/API/BuildInfo'

/** Build identity of the running server, loaded once for the app shell footer. */
export const useBuildInfoStore = defineStore('buildInfo', () => {
    const info = ref<BuildInfo | null>(null)
    const loaded = ref(false)

    const loadAsync = async () => {
        if (loaded.value) return
        loaded.value = true
        const response = await getBuildInfoAsync()
        if (response.success && response.data) {
            info.value = response.data
        }
    }

    return { info, loaded, loadAsync }
})
