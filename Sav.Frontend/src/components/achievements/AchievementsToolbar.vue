<template>
    <div class="achievements-toolbar">
        <div class="toolbar-row">
            <slot name="leading" />

            <span v-if="subtitle" class="toolbar-subtitle" aria-live="polite">{{ subtitle }}</span>

            <div class="toolbar-spacer"></div>

            <div v-if="searchable" class="toolbar-search">
                <span class="pi pi-search toolbar-search-icon" aria-hidden="true"></span>
                <input
                    :value="search"
                    type="search"
                    class="toolbar-search-input"
                    :placeholder="searchPlaceholder"
                    aria-label="Search achievements"
                    @input="onSearchInput"
                    @keydown.esc="onClearSearch" />
                <button
                    v-if="search"
                    type="button"
                    class="toolbar-search-clear"
                    aria-label="Clear search"
                    @click="onClearSearch">
                    <span class="pi pi-times" aria-hidden="true"></span>
                </button>
            </div>
        </div>

        <p v-if="search" class="toolbar-result-note" role="status">
            {{ totalCount.toLocaleString() }} result{{ totalCount === 1 ? '' : 's' }} for “{{ search }}”
        </p>
    </div>
</template>

<script setup lang="ts">
withDefaults(defineProps<{
    subtitle?: string;
    searchable?: boolean;
    searchPlaceholder?: string;
    totalCount?: number;
}>(), {
    subtitle: '',
    searchable: false,
    searchPlaceholder: 'Search achievements...',
    totalCount: 0,
});

const search = defineModel<string>('search', { default: '' });

function onSearchInput(event: Event) {
    search.value = (event.target as HTMLInputElement).value;
}

function onClearSearch() {
    search.value = '';
}
</script>

<style scoped lang="scss">
.achievements-toolbar {
    flex-shrink: 0;
    padding: 10px 16px;
    border-bottom: 1px solid var(--sav-border, #34313f);
    background-color: var(--sav-panel, #1c1b22);
    color: var(--sav-text, #f2f1f6);
}

.toolbar-row {
    display: flex;
    align-items: center;
    gap: 12px;
    flex-wrap: wrap;
}

.toolbar-subtitle {
    color: var(--sav-text-muted, #9894a8);
    font-size: 13px;
    font-variant-numeric: tabular-nums;
}

.toolbar-spacer {
    flex: 1;
}

.toolbar-search {
    position: relative;
    width: min(360px, 100%);
    min-width: 180px;
}

.toolbar-search-icon {
    position: absolute;
    left: 12px;
    top: 50%;
    transform: translateY(-50%);
    color: var(--sav-text-muted, #9894a8);
    font-size: 12px;
    pointer-events: none;
}

.toolbar-search-input {
    width: 100%;
    min-height: 44px;
    padding: 0 38px 0 34px;
    box-sizing: border-box;
    border: 1px solid var(--sav-border, #34313f);
    border-radius: 6px;
    background-color: var(--sav-bg, #141318);
    color: var(--sav-text, #f2f1f6);
    font: inherit;
    font-size: 14px;

    &::placeholder {
        color: var(--sav-text-muted, #9894a8);
    }

    &:focus-visible {
        outline: 2px solid var(--sav-accent, #7c4dff);
        outline-offset: 1px;
    }
}

.toolbar-search-clear {
    position: absolute;
    right: 4px;
    top: 50%;
    transform: translateY(-50%);
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 36px;
    height: 36px;
    padding: 0;
    border: none;
    border-radius: 50%;
    background: transparent;
    color: var(--sav-text-muted, #9894a8);
    cursor: pointer;

    &:hover {
        background-color: var(--sav-panel-raised, #26242f);
        color: var(--sav-text, #f2f1f6);
    }
}

.toolbar-result-note {
    margin: 8px 0 0;
    color: var(--sav-text-muted, #9894a8);
    font-size: 12px;
}

@include media-breakpoint-down(md) {
    .achievements-toolbar {
        padding: 10px 12px;
    }

    .toolbar-row {
        gap: 8px;
    }

    .toolbar-search {
        order: 3;
        width: 100%;
    }
}
</style>
