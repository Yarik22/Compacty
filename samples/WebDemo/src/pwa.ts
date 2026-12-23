export function registerServiceWorker(): void {
  if (!import.meta.env.PROD || !('serviceWorker' in navigator)) {
    return;
  }
  if (window.location.protocol !== 'http:' && window.location.protocol !== 'https:') {
    return;
  }
  const register = (): void => {
    const hadController = Boolean(navigator.serviceWorker.controller);
    let reloading = false;
    navigator.serviceWorker.addEventListener('controllerchange', () => {
      if (!hadController || reloading) {
        return;
      }
      reloading = true;
      window.location.reload();
    });
    const swUrl = new URL(`${import.meta.env.BASE_URL}sw.js`, window.location.href).href;
    navigator.serviceWorker
      .register(swUrl)
      .then((registration) => registration.update().catch(() => undefined))
      .catch((error) => {
        console.warn('Service worker registration failed:', error);
      });
  };
  if (document.readyState === 'complete') {
    register();
  } else {
    window.addEventListener('load', register, { once: true });
  }
}
