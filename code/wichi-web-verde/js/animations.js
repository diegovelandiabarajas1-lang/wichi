/* ==========================================================================
   Wichi — Animaciones al scroll (Intersection Observer)
   ========================================================================== */

document.addEventListener("DOMContentLoaded", () => {
  const items = document.querySelectorAll(".reveal");
  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  // Sin soporte o con movimiento reducido: mostrar todo de inmediato
  if (!("IntersectionObserver" in window) || reduce) {
    items.forEach((el) => el.classList.add("active"));
    return;
  }

  const observer = new IntersectionObserver(
    (entries) => {
      entries.forEach((entry) => {
        if (entry.isIntersecting) {
          entry.target.classList.add("active");
          observer.unobserve(entry.target);
        }
      });
    },
    { threshold: 0.1, rootMargin: "0px 0px -40px 0px" }
  );

  items.forEach((el) => observer.observe(el));
});
