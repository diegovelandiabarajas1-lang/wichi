/* ==========================================================================
   Wichi — JavaScript principal (navegación, menú móvil, scroll)
   ========================================================================== */

document.addEventListener("DOMContentLoaded", () => {
  const navbar = document.getElementById("navbar");
  const navToggle = document.getElementById("nav-toggle");
  const navLinks = document.getElementById("nav-links");

  // ---------- Marcar la página actual en el menú ----------
  const current = location.pathname.split("/").pop() || "index.html";
  document.querySelectorAll(".nav-links a").forEach((a) => {
    const href = a.getAttribute("href");
    const isHome = (current === "index.html" || current === "") && href === "#inicio";
    if (href === current || isHome) {
      a.classList.add("active-link");
      a.setAttribute("aria-current", "page");
    }
  });

  // ---------- Menú móvil ----------
  const setMenu = (open) => {
    if (!navToggle || !navLinks) return;
    navLinks.classList.toggle("open", open);
    navToggle.classList.toggle("open", open);
    navToggle.setAttribute("aria-expanded", String(open));
    navToggle.setAttribute("aria-label", open ? "Cerrar menú" : "Abrir menú");
  };

  if (navToggle && navLinks) {
    navToggle.addEventListener("click", () => setMenu(!navLinks.classList.contains("open")));
    navLinks.querySelectorAll("a").forEach((link) => link.addEventListener("click", () => setMenu(false)));
    document.addEventListener("keydown", (e) => {
      if (e.key === "Escape" && navLinks.classList.contains("open")) {
        setMenu(false);
        navToggle.focus();
      }
    });
    window.matchMedia("(min-width: 769px)").addEventListener("change", (e) => e.matches && setMenu(false));
  }

  // ---------- Navbar: ocultar al bajar, mostrar al subir ----------
  if (navbar) {
    let lastScrollY = window.scrollY;
    window.addEventListener(
      "scroll",
      () => {
        const menuOpen = navLinks && navLinks.classList.contains("open");
        const goingDown = window.scrollY > lastScrollY && window.scrollY > 100;
        navbar.classList.toggle("hidden", goingDown && !menuOpen);
        lastScrollY = window.scrollY;
      },
      { passive: true }
    );
  }

  // ---------- Enlaces internos suaves ----------
  document.querySelectorAll('a[href^="#"]').forEach((anchor) => {
    anchor.addEventListener("click", (e) => {
      const id = anchor.getAttribute("href");
      if (id.length < 2) return; // "#" suelto: no hay destino
      const target = document.querySelector(id);
      if (target) {
        e.preventDefault();
        target.scrollIntoView({ behavior: "smooth", block: "start" });
      }
    });
  });
});

// Utilidad: formato de tamaño de archivo
function formatBytes(bytes, decimals = 2) {
  if (bytes === 0) return "0 Bytes";
  const k = 1024;
  const dm = decimals < 0 ? 0 : decimals;
  const sizes = ["Bytes", "KB", "MB", "GB", "TB"];
  const i = Math.floor(Math.log(bytes) / Math.log(k));
  return parseFloat((bytes / Math.pow(k, i)).toFixed(dm)) + " " + sizes[i];
}
