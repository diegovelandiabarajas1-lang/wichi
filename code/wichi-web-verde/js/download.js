/* ==========================================================================
   Wichi — Contadores animados y simulación de descarga
   ========================================================================== */

document.addEventListener("DOMContentLoaded", () => {
  const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

  // ---------- Contadores animados ----------
  const counters = document.querySelectorAll(".stat-number");
  const counterObserver = new IntersectionObserver(
    (entries) => {
      entries.forEach((entry) => {
        if (!entry.isIntersecting) return;
        const counter = entry.target;
        const target = Number(counter.getAttribute("data-target")) || 0;
        counterObserver.unobserve(counter);

        if (reduce) {
          counter.textContent = target;
          return;
        }
        let current = 0;
        const increment = target / 60;
        const timer = setInterval(() => {
          current += increment;
          if (current >= target) {
            counter.textContent = target;
            clearInterval(timer);
          } else {
            counter.textContent = Math.floor(current);
          }
        }, 20);
      });
    },
    { threshold: 0.5 }
  );
  counters.forEach((c) => counterObserver.observe(c));

  // ---------- Aviso emergente (reemplaza al alert) ----------
  let toast;
  const showToast = (message) => {
    if (!toast) {
      toast = document.createElement("div");
      toast.className = "toast";
      toast.setAttribute("role", "status");
      toast.setAttribute("aria-live", "polite");
      document.body.appendChild(toast);
    }
    toast.textContent = message;
    toast.classList.add("show");
    clearTimeout(showToast.t);
    showToast.t = setTimeout(() => toast.classList.remove("show"), 4500);
  };

  // ---------- Simulación de descarga ----------
  window.simulateDownload = (platform) => {
    const btn =
      document.querySelector(`[data-platform="${platform}"] .dl-btn`) ||
      document.querySelector(`button[onclick*="${platform}"]`);
    if (!btn || btn.disabled) return;

    const originalText = btn.textContent;
    btn.disabled = true;
    btn.textContent = "Descargando...";

    let progress = 0;
    const interval = setInterval(() => {
      progress += Math.random() * 15;
      if (progress >= 100) {
        clearInterval(interval);
        btn.style.setProperty("--p", "100%");
        btn.textContent = "✓ Listo";

        setTimeout(() => {
          btn.textContent = originalText;
          btn.disabled = false;
          btn.style.removeProperty("--p");
          showToast(`Descarga de Wichi para ${platform} iniciada. En un entorno real, el archivo comenzaría a bajarse ahora.`);
        }, 1000);
      } else {
        btn.style.setProperty("--p", `${progress}%`);
        btn.textContent = `Descargando... ${Math.floor(progress)}%`;
      }
    }, 200);
  };
});
