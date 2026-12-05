// Applies the theme before Angular starts, so a dark page doesn't flash light (ADR 025):
// the choice kept by ThemeService (core/services/theme-service.ts), else the system's.
// Same-origin, so the CSP's script-src 'self' allows it.
(function () {
  var theme = null;
  try {
    theme = localStorage.getItem('cartly.theme');
  } catch (e) {
    // Storage blocked: follow the system.
  }
  if (theme !== 'light' && theme !== 'dark') {
    var dark = window.matchMedia && window.matchMedia('(prefers-color-scheme: dark)').matches;
    theme = dark ? 'dark' : 'light';
  }
  document.documentElement.classList.toggle('dark', theme === 'dark');
})();
