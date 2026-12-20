import { createApp } from 'vue'
import App from './App.vue'
import router from './router'
import PrimeVue from 'primevue/config';
import Tooltip from 'primevue/tooltip';
import ToastService from 'primevue/toastservice';
import ConfirmationService from 'primevue/confirmationservice';

import "primevue/resources/themes/aura-dark-noir/theme.css";
import "primevue/resources/primevue.min.css";
import "primeicons/primeicons.css";
import "./assets/fontawesome/css/all.css";

import { createPinia } from 'pinia';

const pinia = createPinia()
const app = createApp(App)

app.use(pinia)
app.use(router);
app.use(PrimeVue);
app.use(ToastService);
app.use(ConfirmationService);
app.directive('tooltip', Tooltip);

// Leave the boot splash from index.html on screen until the first route resolves; the
// initial guard awaits the current-user request, so mounting earlier paints an empty app.
router.isReady().catch(() => undefined).then(() => app.mount('#app'));
