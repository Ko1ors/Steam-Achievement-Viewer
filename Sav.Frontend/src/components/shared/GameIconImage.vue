<template>
    <span v-if="failed" class="game-icon-fallback pi pi-gamepad-2" aria-hidden="true"></span>
    <img
        v-else
        :src="source"
        :alt="alt"
        class="game-icon-image"
        loading="lazy"
        @error="advance" />
</template>

<script setup lang="ts">
import { computed, ref, watch } from 'vue';

const props = defineProps<{
    sources: (string | null | undefined)[];
    alt?: string;
}>();

const candidates = computed(() =>
    Array.from(new Set(
        props.sources
            .filter((src): src is string => typeof src === 'string' && src.trim().length > 0)
            .map(src => src.trim()),
    )));

const index = ref(0);
const failed = ref(false);

const source = computed(() => candidates.value[index.value] ?? '');

const advance = () => {
    if (index.value + 1 < candidates.value.length)
        index.value += 1;
    else
        failed.value = true;
};

watch(() => candidates.value.join('|'), () => {
    index.value = 0;
    failed.value = false;
});
</script>

<style scoped lang="scss">
.game-icon-image {
    width: 16px;
    height: 16px;
    flex-shrink: 0;
    object-fit: cover;
}

.game-icon-fallback {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    flex-shrink: 0;
    width: 16px;
    height: 16px;
    color: var(--sav-text-muted, #9894a8);
    font-size: 13px;
}
</style>
