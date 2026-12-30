/** A short buzz under the finger for everything that can be pressed. iPhones ignore it; Android follows the phone's settings. */
export function watchPresses() {
  if (!("vibrate" in navigator) || window.matchMedia("(prefers-reduced-motion: reduce)").matches) return;
  document.addEventListener("click", (e) => {
    const target = e.target instanceof Element ? e.target.closest("button, a.btn, a.fab, a.tile, a.nav__item") : null;
    if (target) navigator.vibrate(12);
  });
}
