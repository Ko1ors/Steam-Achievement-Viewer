import { defineStore } from 'pinia';
import { ref } from 'vue';

const storageKey = 'steamId';

function readSelection(): string | null {
    try {
        return localStorage.getItem(storageKey);
    } catch {
        return null;
    }
}

// Each tab uses one selection for both the UI and API requests. Storage only seeds a new session.
export const useSteamIdentityStore = defineStore('steamIdentity', () => {
    const steamId = ref(readSelection());

    function select(id: string | null, persist: boolean) {
        steamId.value = id;
        if (!persist) return;

        try {
            if (id) localStorage.setItem(storageKey, id);
            else localStorage.removeItem(storageKey);
        } catch {
            // Restricted storage still permits using the selected profile in this tab.
        }
    }

    return { steamId, select };
});
