const menuButton = document.querySelector('.menu-toggle');
const navigation = document.querySelector('.nav');

if (menuButton && navigation) {
  const closeMenu = () => {
    navigation.classList.remove('open');
    menuButton.setAttribute('aria-expanded', 'false');
    menuButton.setAttribute('aria-label', 'Open menu');
  };

  menuButton.addEventListener('click', () => {
    const open = navigation.classList.toggle('open');
    menuButton.setAttribute('aria-expanded', String(open));
    menuButton.setAttribute('aria-label', open ? 'Close menu' : 'Open menu');
  });
  navigation.querySelectorAll('a').forEach((link) => link.addEventListener('click', closeMenu));
  document.addEventListener('keydown', (event) => {
    if (event.key === 'Escape') closeMenu();
  });
}

const themeSelect = document.querySelector('#theme-select');
const themeKey = 'orbital-theme';
const colorSchemeQuery = window.matchMedia('(prefers-color-scheme: light)');
let themePreference = 'system';
try {
  const savedTheme = window.localStorage.getItem(themeKey);
  if (['system', 'light', 'dark', 'oled'].includes(savedTheme)) themePreference = savedTheme;
} catch (_) {
  // Theme selection remains available for this page view when storage is blocked.
}

const applyTheme = (preference, persist = false) => {
  themePreference = preference;
  const effectiveTheme = preference === 'system'
    ? (colorSchemeQuery.matches ? 'light' : 'dark')
    : preference;
  document.documentElement.dataset.theme = preference;
  document.documentElement.dataset.colorScheme = effectiveTheme;
  document.documentElement.style.colorScheme = effectiveTheme === 'light' ? 'light' : 'dark';
  const themeColor = document.querySelector('meta[name="theme-color"]');
  if (themeColor) themeColor.content = effectiveTheme === 'light' ? '#f5f7fb' : '#000000';
  if (themeSelect) themeSelect.value = preference;
  if (persist) {
    try {
      window.localStorage.setItem(themeKey, preference);
    } catch (_) {
      // The preference still works for this page view.
    }
  }
};

applyTheme(themePreference);
themeSelect?.addEventListener('change', () => applyTheme(themeSelect.value, true));
colorSchemeQuery.addEventListener?.('change', () => {
  if (themePreference === 'system') applyTheme('system');
});

const revealTargets = document.querySelectorAll('.vision-point, .showcase-card, .platform-row, .faq-list details');
const nightLightButton = document.querySelector('.night-toggle');
const nightLightKey = 'orbital-night-light';
let nightLightEnabled = false;
try {
  nightLightEnabled = window.localStorage.getItem(nightLightKey) === 'on';
} catch (_) {
  // Storage may be unavailable in private or restricted browsing contexts.
}

const applyNightLight = (enabled) => {
  nightLightEnabled = enabled;
  document.documentElement.dataset.nightLight = enabled ? 'on' : 'off';
  if (!nightLightButton) return;
  nightLightButton.setAttribute('aria-pressed', String(enabled));
  nightLightButton.setAttribute('aria-label', enabled ? 'Turn warm night light off' : 'Enable warm night light');
  try {
    window.localStorage.setItem(nightLightKey, enabled ? 'on' : 'off');
  } catch (_) {
    // The preference still works for this page view.
  }
};

applyNightLight(nightLightEnabled);
nightLightButton?.addEventListener('click', () => applyNightLight(!nightLightEnabled));

if ('IntersectionObserver' in window && !window.matchMedia('(prefers-reduced-motion: reduce)').matches) {
  document.documentElement.classList.add('js');
  const observer = new IntersectionObserver((entries, instance) => {
    entries.forEach((entry) => {
      if (entry.isIntersecting) {
        entry.target.classList.add('is-visible');
        instance.unobserve(entry.target);
      }
    });
  }, { threshold: 0.12 });
  revealTargets.forEach((element) => {
    element.classList.add('reveal');
    observer.observe(element);
  });
}
