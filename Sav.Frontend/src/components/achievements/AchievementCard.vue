<template>
    <article
        class="achievement-card"
        :class="{ 'is-unlocked': achievement.unlocked }"
        tabindex="-1"
        :data-achievement-key="rowKey"
        :aria-label="`${achievement.name}, ${achievement.unlocked ? 'unlocked' : 'locked'}`">
        <div class="achievement-icon-container">
            <img
                :src="achievement.unlocked ? achievement.iconClosed : achievement.iconOpen"
                :alt="achievement.name"
                class="achievement-icon"
                loading="lazy"
                @error="hideBrokenImage" />
            <span v-if="achievement.unlocked" class="unlock-mark" aria-hidden="true">
                <i class="pi pi-check"></i>
            </span>
        </div>

        <div class="achievement-details">
            <div v-if="showGame && achievement.gameName" class="achievement-game">
                <img v-if="achievement.gameIcon" :src="achievement.gameIcon" alt="" class="game-icon" loading="lazy" />
                <span class="game-name" :title="achievement.gameName">{{ achievement.gameName }}</span>
            </div>
            <h3 class="achievement-name" :title="achievement.name">{{ achievement.name }}</h3>
            <p v-if="achievement.description" class="achievement-description">{{ achievement.description }}</p>
            <p v-if="showUnlockTime && unlockLabel" class="achievement-unlock-time">{{ unlockLabel }}</p>
        </div>

        <div class="achievement-rate" :class="{ 'is-unknown': rateIsUnknown }">
            <span class="achievement-percent">{{ rateLabel }}</span>
            <span class="achievement-percent-caption">{{ rateIsUnknown ? 'global rate' : 'have this' }}</span>
        </div>
    </article>
</template>

<script setup lang="ts">
import { computed } from 'vue';
import type { AchievementComposite } from '@/models/API/AchievementComposite';
import { formatGlobalRate } from '@/models/API/AchievementsPage';

const props = withDefaults(defineProps<{
    achievement: AchievementComposite;
    showUnlockTime?: boolean;
    iconField?: string;
    showGame?: boolean;
}>(), {
    showUnlockTime: false,
    iconField: 'iconOpen',
    showGame: false,
});

const rowKey = computed(() => `${props.achievement.appID}:${props.achievement.apiname}`);
const rateIsUnknown = computed(() => props.achievement.percent < 0);
const rateLabel = computed(() => formatGlobalRate(props.achievement.percent));

const unlockLabel = computed(() => {
    const unlockTime = props.achievement.unlockTime;
    if (!unlockTime)
        return '';
    const date = new Date(unlockTime);
    return Number.isNaN(date.getTime()) ? '' : `Unlocked ${date.toLocaleString('en-US')}`;
});

const hideBrokenImage = (event: Event) => {
    (event.target as HTMLImageElement).style.visibility = 'hidden';
};
</script>

<style scoped lang="scss">
.achievement-card {
    display: flex;
    align-items: center;
    gap: 10px;
    width: 100%;
    max-width: 960px;
    margin: 0;
    padding: 6px 14px;
    box-sizing: border-box;
    border-bottom: 1px solid var(--sav-border, #34313f);
    background-color: var(--sav-panel, #1c1b22);
    color: var(--sav-text, #f2f1f6);

    &.is-unlocked {
        box-shadow: inset 3px 0 0 var(--sav-accent, #7c4dff);
    }

    &:focus-visible {
        outline: 2px solid var(--sav-accent, #7c4dff);
        outline-offset: -2px;
    }
}

.achievement-icon-container {
    position: relative;
    flex-shrink: 0;
    width: 40px;
    height: 40px;
    border-radius: 6px;
    overflow: hidden;
    background-color: var(--sav-panel-raised, #26242f);
}

.achievement-icon {
    display: block;
    width: 40px;
    height: 40px;
    object-fit: cover;
}

.unlock-mark {
    position: absolute;
    right: 2px;
    bottom: 2px;
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 18px;
    height: 18px;
    border-radius: 50%;
    background-color: var(--sav-accent, #7c4dff);
    color: #ffffff;
    font-size: 10px;
}

.achievement-details {
    flex: 1;
    min-width: 0;
}

.achievement-game {
    display: flex;
    align-items: center;
    gap: 6px;
    margin-bottom: 2px;
    color: var(--sav-text-muted, #9894a8);
    font-size: 11px;

    .game-icon {
        width: 16px;
        height: 16px;
        flex-shrink: 0;
        object-fit: contain;
    }

    .game-name {
        overflow: hidden;
        max-width: 100%;
        white-space: nowrap;
        text-overflow: ellipsis;
    }
}

.achievement-name {
    margin: 0;
    overflow-wrap: anywhere;
    color: var(--sav-text, #f2f1f6);
    font-size: 14px;
    font-weight: 700;
    line-height: 1.25;
}

.achievement-description {
    margin: 3px 0 0;
    overflow-wrap: anywhere;
    color: var(--sav-text-soft, #c9c6d4);
    font-size: 12px;
    line-height: 1.35;
}

.achievement-unlock-time {
    margin: 3px 0 0;
    color: var(--sav-accent-soft, #b39dff);
    font-size: 12px;
}

.achievement-rate {
    flex-shrink: 0;
    min-width: 84px;
    text-align: right;

    .achievement-percent {
        display: block;
        margin: 0;
        color: var(--sav-text, #f2f1f6);
        font-size: 15px;
        font-weight: 700;
        font-variant-numeric: tabular-nums;
    }

    .achievement-percent-caption {
        display: block;
        color: var(--sav-text-muted, #9894a8);
        font-size: 11px;
    }

    &.is-unknown .achievement-percent {
        color: var(--sav-text-muted, #9894a8);
        font-size: 13px;
        font-weight: 600;
    }
}

@include media-breakpoint-down(md) {
    .achievement-card {
        padding: 10px 12px;
        gap: 10px;
        min-height: 44px;
    }

    .achievement-icon-container,
    .achievement-icon {
        width: 44px;
        height: 44px;
    }

    .achievement-name {
        font-size: 15px;
    }

    .achievement-description {
        font-size: 13px;
    }
}
</style>
