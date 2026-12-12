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
  background-color: var(--sav-bg, #171a21);
}

:root {
  --sav-bg: #141318;
  --sav-panel: #1c1b22;
  --sav-panel-raised: #26242f;
  --sav-border: #34313f;
  --sav-text: #f2f1f6;
  --sav-text-soft: #c9c6d4;
  --sav-text-muted: #9894a8;
  --sav-accent: #7c4dff;
  --sav-accent-soft: #b39dff;
  --sav-accent-dim: rgba(124, 77, 255, 0.18);
}

::-webkit-scrollbar {
  width: 10px;
  height: 10px;
}

::-webkit-scrollbar-track {
  background-color: var(--sav-bg, #171a21);
}

::-webkit-scrollbar-thumb {
  background-color: var(--sav-panel-raised, #2a475e);
  border: 2px solid var(--sav-bg, #171a21);
  border-radius: 6px;
}

::-webkit-scrollbar-thumb:hover {
  background-color: var(--sav-border, #3d6a8f);
}

::-webkit-scrollbar-corner {
  background-color: var(--sav-bg, #171a21);
}
</style>