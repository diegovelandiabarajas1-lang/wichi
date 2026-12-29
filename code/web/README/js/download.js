/* ==========================================================================
   Wichi — Lógica de descarga y contadores animados
   ========================================================================== */

document.addEventListener("DOMContentLoaded", () => {
  // ---------- Contadores animados ----------
  const counters = document.querySelectorAll(".stat-number");
  const observerOptions = { threshold: 0.5 };

  const counterObserver = new IntersectionObserver((entries) => {
    entries.forEach((entry) => {
      if (entry.isIntersecting) {
        const counter = entry.target;
        const target = +counter.getAttribute("data-target");
        let current = 0;
        const increment = target / 100;
        const timer = setInterval(() => {
          current += increment;
          if (current >= target) {
            counter.textContent = target;
            clearInterval(timer);
          } else {
            counter.textContent = Math.floor(current);
          }
        }, 20);
        counterObserver.unobserve(counter);
      }
    });
  }, counterOptions);

  counters.forEach((c) => counterObserver.observe(c));

  // ---------- Simulación de descarga ----------
  window.simulateDownload = (platform) => {
    const btn = document.querySelector(`button[onclick*="${platform}"]`);
    if (!btn) return;

    const originalText = btn.textContent;
    btn.textContent = "Descargando...";
    btn.disabled = true;
    btn.classList.add("btn-shimmer");

    // Simular progreso
    let progress = 0;
    const interval = setInterval(() => {
      progress += Math.random() * 15;
      if (progress >= 100) {
        progress = 100;
        clearInterval(interval);
        btn.textContent = "✓ Listo";
        btn.style.background = "var(--wichi-green)";
        btn.style.color = "#06210D";

        setTimeout(() => {
          btn.textContent = originalText;
          btn.disabled = false;
          btn.classList.remove("btn-shimmer");
          btn.style.background = "";
          btn.style.color = "";
          alert(
            `Descarga de Wichi para ${platform} iniciada. En un entorno real, el archivo comenzaría a bajarse ahora.`
          );
        }, 1200);
      } else {
        btn.textContent = `Descargando... ${Math.floor(progress)}%`;
      }
    }, 200);
  };
});
