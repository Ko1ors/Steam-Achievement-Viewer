<template>
  <RouterView />
</template>

<style>
html,
body,
#app {
  height: 100%;
  margin: 0;
}

body {
  overflow: hidden;
  font-family: "Inter var", system-ui, sans-serif;
  color: var(--sav-text, #f5f5fb);
  background-color: var(--sav-bg, #101116);
}

/* App palette: ink canvas, graphite chrome, violet accent. */
:root {
  --sav-shelf: 260px;
  --sav-header-height: 61px;
  --sav-nav-height: calc(62px + env(safe-area-inset-bottom));
  --sav-gap: 12px;
  --sav-radius: 8px;
  --sav-bg: #101116;
  --sav-panel: #15161e;
  --sav-header: #16171e;
  --sav-panel-raised: #262430;
  --sav-border: #282932;
  --sav-input-border: #4d4c5e;
  --sav-hover: #3a3a48;
  --sav-selection: #30284a;
  --sav-text: #f5f5fb;
  --sav-text-soft: #a4a6b6;
  --sav-text-muted: #a4a6b6;
  --sav-text-faint: #8b8d9c;
  --sav-accent: #b299ff;
  --sav-accent-soft: #b8a2ff;
  --sav-accent-dim: rgba(165, 136, 255, 0.18);
  /* PrimeVue widgets (buttons, inputs, toasts) follow the same palette. */
  --font-family: "Inter var", system-ui, sans-serif;
  --primary-color: var(--sav-accent);
  --primary-color-text: #101116;
  --highlight-bg: var(--sav-accent-dim);
  --highlight-text-color: var(--sav-text);
  --surface-ground: var(--sav-bg);
  --surface-section: var(--sav-panel);
  --surface-card: var(--sav-panel);
  --surface-overlay: var(--sav-panel-raised);
  --surface-border: var(--sav-border);
  --surface-hover: var(--sav-hover);
  --text-color: var(--sav-text);
  --text-color-secondary: var(--sav-text-muted);
}

@media (max-width: 768px) {
  :root { --sav-header-height: 54px; }
}

.app-shell :is(button, a):focus-visible {
  outline: 2px solid var(--sav-accent-soft);
  outline-offset: -2px;
}

::-webkit-scrollbar {
  width: 10px;
  height: 10px;
}

::-webkit-scrollbar-track {
  background-color: var(--sav-bg, #101116);
}

::-webkit-scrollbar-thumb {
  background-color: var(--sav-panel-raised, #262430);
  border: 2px solid var(--sav-bg, #101116);
  border-radius: 6px;
}

::-webkit-scrollbar-thumb:hover {
  background-color: var(--sav-hover, #3a3a48);
}

::-webkit-scrollbar-corner {
  background-color: var(--sav-bg, #101116);
}
</style>
<style>
:where(button, a, input, select, textarea, [tabindex]):focus-visible {
  outline: 2px solid var(--sav-accent-soft);
  outline-offset: 2px;
}

@media (prefers-reduced-motion: reduce) {
  *, *::before, *::after {
    animation-duration: 0.01ms !important;
    animation-iteration-count: 1 !important;
    scroll-behavior: auto !important;
    transition-duration: 0.01ms !important;
  }
}
</style>
