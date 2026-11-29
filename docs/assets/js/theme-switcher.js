(function () {
  const STORAGE_KEY = "browser-picker-theme";
  const mediaQuery = window.matchMedia(
    "(prefers-color-scheme: dark)"
  );

  function getPreference() {
    return localStorage.getItem(STORAGE_KEY) || "system";
  }

  function applyTheme(preference) {
    const theme =
      preference === "system"
        ? (mediaQuery.matches ? "dark" : "light")
        : preference;

    if (window.jtd) {
      window.jtd.setTheme(theme);
    }
  }

  function initialize() {
    const selector = document.getElementById("theme-mode");

    if (!selector) return;

    selector.value = getPreference();
    applyTheme(selector.value);

    selector.addEventListener("change", function () {
      localStorage.setItem(STORAGE_KEY, selector.value);
      applyTheme(selector.value);
    });

    mediaQuery.addEventListener("change", function () {
      if (getPreference() === "system") {
        applyTheme("system");
      }
    });
  }

  document.addEventListener("DOMContentLoaded", initialize);
})();