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
