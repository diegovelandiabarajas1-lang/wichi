/* ==========================================================================
   Wichi — Animaciones al scroll (Intersection Observer)
   ========================================================================== */

document.addEventListener("DOMContentLoaded", () => {
  const observerOptions = {
    threshold: 0.15,
    rootMargin: "0px 0px -50px 0px",
  };

  const observer = new IntersectionObserver((entries) => {
    entries.forEach((entry) => {
      if (entry.isIntersecting) {
        entry.target.classList.add("active");
        observer.unobserve(entry.target);
      }
    });
  }, observerOptions);

  // Observar todos los elementos con clase .reveal
  document.querySelectorAll(".reveal").forEach((el) => {
    observer.observe(el);
  });
});
