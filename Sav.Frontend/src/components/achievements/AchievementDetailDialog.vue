<template>
    <Teleport to="body">
        <div v-if="achievement" class="detail-backdrop" @click.self="emit('close')">
            <section
                ref="dialog"
                class="detail-dialog"
                role="dialog"
                aria-modal="true"
                :aria-label="`${achievement.name} achievement details`"
                tabindex="-1"
                @keydown.esc.stop="emit('close')">
                <header class="detail-head">
                    <span v-if="achievement.gameIcon" class="detail-game-icon">
                        <img :src="achievement.gameIcon" alt="" />
                    </span>
                    <span class="detail-game-name">{{ achievement.gameName }}</span>
                    <span class="detail-status" :class="{ 'is-unlocked': achievement.unlocked }">
                        {{ achievement.unlocked ? 'Unlocked' : 'Locked' }}
                    </span>
                    <button type="button" class="detail-close" aria-label="Close achievement details" @click="emit('close')">
                        <i class="pi pi-times" aria-hidden="true"></i>
                    </button>
                </header>

                <div class="detail-body">
                    <div class="detail-icon">
                        <img :src="achievement.unlocked ? achievement.iconClosed : achievement.iconOpen"
                            :alt="achievement.name" @error="hideBrokenImage" />
                    </div>

                    <div class="detail-copy">
                        <h2 class="detail-name">{{ achievement.name }}</h2>
                        <p v-if="achievement.description" class="detail-description">{{ achievement.description }}</p>
                        <p v-if="achievement.unlocked && unlockLabel" class="detail-unlock">{{ unlockLabel }}</p>
                    </div>
                </div>

                <div class="detail-rate" :class="{ 'is-unknown': rateIsUnknown }">
                    <p class="detail-rate-text">{{ rateSentence }}</p>
                    <a v-if="achievement.globalStatsLink" class="detail-stats-link"
                        :href="achievement.globalStatsLink" target="_blank" rel="noopener noreferrer">
                        View global stats on Steam
                        <i class="pi pi-external-link" aria-hidden="true"></i>
                    </a>
                </div>
            </section>
        </div>
    </Teleport>
</template>

<script setup lang="ts">
import { computed, nextTick, onUnmounted, ref, watch } from 'vue';
import type { AchievementComposite } from '@/models/API/AchievementComposite';
import { formatGlobalRate } from '@/models/API/AchievementsPage';

const props = defineProps<{
    achievement: AchievementComposite | null;
}>();

const emit = defineEmits<{
    close: [];
}>();

const dialog = ref<HTMLElement | null>(null);

const rateIsUnknown = computed(() => !Number.isFinite(props.achievement?.percent) || (props.achievement?.percent ?? -1) < 0);

// The unlock rate is a share of all Steam players, not of the player's friends.
const rateSentence = computed(() => {
    if (!props.achievement)
        return '';
    if (rateIsUnknown.value)
        return 'Steam does not publish a global unlock rate for this achievement.';
    return `${formatGlobalRate(props.achievement.percent)} of players worldwide have unlocked this achievement.`;
});

const unlockLabel = computed(() => {
    const unlockTime = props.achievement?.unlockTime;
    if (!unlockTime)
        return '';
    const date = new Date(unlockTime);
    return Number.isNaN(date.getTime()) ? '' : `You unlocked this on ${date.toLocaleString('en-US')}.`;
});

const hideBrokenImage = (event: Event) => {
    (event.target as HTMLImageElement).style.visibility = 'hidden';
};

const onKeydown = (event: KeyboardEvent) => {
    if (event.key === 'Escape')
        emit('close');
};

watch(() => props.achievement, async value => {
    if (value) {
        window.addEventListener('keydown', onKeydown);
        await nextTick();
        dialog.value?.focus();
    } else {
        window.removeEventListener('keydown', onKeydown);
    }
});

onUnmounted(() => window.removeEventListener('keydown', onKeydown));
</script>

<style scoped lang="scss">
.detail-backdrop {
    position: fixed;
    inset: 0;
    z-index: 100;
    display: grid;
    place-items: center;
    padding: 16px;
    background-color: rgba(9, 9, 14, 0.72);
}

.detail-dialog {
    width: min(560px, 100%);
    max-height: 100%;
    overflow: auto;
    padding: 18px 20px 20px;
    border: 1px solid var(--sav-border, #282932);
    border-radius: 8px;
    background-color: var(--sav-panel, #15161e);
    color: var(--sav-text, #f5f5fb);

    &:focus-visible {
        outline: 2px solid var(--sav-accent, #a588ff);
        outline-offset: 2px;
    }
}

.detail-head {
    display: flex;
    align-items: center;
    gap: 8px;
    margin-bottom: 16px;
}

.detail-game-icon img {
    display: block;
    width: 20px;
    height: 20px;
    object-fit: contain;
}

.detail-game-name {
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 13px;
}

.detail-status {
    margin-left: auto;
    padding: 2px 8px;
    border: 1px solid var(--sav-border, #282932);
    border-radius: 999px;
    color: var(--sav-text-muted, #a4a6b6);
    font-size: 11px;
    font-weight: 700;
    letter-spacing: 0.04em;
    text-transform: uppercase;

    &.is-unlocked {
        border-color: var(--sav-accent, #a588ff);
        color: var(--sav-accent, #a588ff);
    }
}

.detail-close {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 32px;
    height: 32px;
    padding: 0;
    border: none;
    border-radius: 4px;
    background: transparent;
    color: var(--sav-text-muted, #a4a6b6);
    cursor: pointer;

    &:hover {
        background-color: var(--sav-hover, #3a3a48);
        color: var(--sav-text, #f5f5fb);
    }
}

.detail-body {
    display: flex;
    align-items: flex-start;
    gap: 16px;
}

.detail-icon {
    flex-shrink: 0;
    width: 64px;
    height: 64px;
    border-radius: 8px;
    overflow: hidden;
    background-color: var(--sav-panel-raised, #262430);

    img {
        display: block;
        width: 100%;
        height: 100%;
        object-fit: cover;
    }
}

.detail-copy {
    min-width: 0;
}

.detail-name {
    margin: 0;
    font-size: 20px;
    line-height: 1.25;
    overflow-wrap: anywhere;
}

.detail-description {
    margin: 8px 0 0;
    color: var(--sav-text-soft, #a4a6b6);
    font-size: 14px;
    line-height: 1.45;
    overflow-wrap: anywhere;
    white-space: pre-line;
}

.detail-unlock {
    margin: 8px 0 0;
    color: var(--sav-accent-soft, #b8a2ff);
    font-size: 12px;
}

.detail-rate {
    margin-top: 18px;
    padding-top: 14px;
    border-top: 1px solid var(--sav-border, #282932);

    .detail-rate-text {
        margin: 0;
        color: var(--sav-text, #f5f5fb);
        font-size: 15px;
        font-weight: 600;
        font-variant-numeric: tabular-nums;
    }

    &.is-unknown .detail-rate-text {
        color: var(--sav-text-muted, #a4a6b6);
        font-weight: 500;
    }
}

.detail-stats-link {
    display: inline-flex;
    align-items: center;
    gap: 6px;
    margin-top: 10px;
    color: var(--sav-accent, #a588ff);
    font-size: 14px;
    text-decoration: none;

    &:hover {
        text-decoration: underline;
    }

    .pi {
        font-size: 11px;
    }
}

@include media-breakpoint-down(md) {
    .detail-dialog {
        padding: 14px;
    }

    .detail-name {
        font-size: 18px;
    }
}
</style>
