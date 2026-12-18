(() => {
  const canvas = document.getElementById("embers-canvas");
  if (!canvas) return;
  const reduced = window.matchMedia && window.matchMedia("(prefers-reduced-motion: reduce)");
  if (reduced && reduced.matches) return;

  const ctx = canvas.getContext("2d");
  if (!ctx) return;

  let width = 0;
  let height = 0;
  let dpr = 1;
  const particles = [];
  const COUNT = 64;

  function resize() {
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    width = window.innerWidth;
    height = window.innerHeight;
    canvas.width = Math.floor(width * dpr);
    canvas.height = Math.floor(height * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function spawn(randomPos) {
    const fg = Math.random() < 0.4;
    const speedY = fg ? 24 + Math.random() * 34 : 11 + Math.random() * 18;
    const speedX = (fg ? 22 : 12) + Math.random() * 24;
    return {
      x: randomPos ? Math.random() * width : (Math.random() < 0.45 ? -24 : Math.random() * width),
      y: randomPos ? Math.random() * height : height * (0.28 + Math.random() * 0.75),
      vy: -speedY,
      vx: speedX,
      len: fg ? 8 + Math.random() * 13 : 4 + Math.random() * 6,
      radius: fg ? 1.4 + Math.random() * 1.3 : 1.2 + Math.random() * 1.7,
      alpha: fg ? 0.4 + Math.random() * 0.3 : 0.14 + Math.random() * 0.2,
      phase: Math.random() * Math.PI * 2,
      sway: 6 + Math.random() * 10,
      fg
    };
  }

  function init() {
    resize();
    particles.length = 0;
    for (let i = 0; i < COUNT; i++) particles.push(spawn(true));
  }

  let last = performance.now();
  let rafId = 0;
  function frame(now) {
    const dt = Math.min((now - last) / 1000, 0.05);
    last = now;
    ctx.clearRect(0, 0, width, height);
    ctx.save();
    ctx.globalCompositeOperation = "lighter";

    for (let i = 0; i < particles.length; i++) {
      const p = particles[i];
      p.phase += dt * 1.4;
      p.x += p.vx * dt;
      p.y += (p.vy + Math.sin(p.phase) * p.sway) * dt;
      if (p.y < -30 || p.x > width + 40) {
        particles[i] = spawn(false);
        continue;
      }

      const heightFade = Math.min(1, Math.max(0.08, 1.06 - (height - p.y) / (height * 1.18)));
      const a = p.alpha * heightFade;
      const angle = Math.atan2(p.vy, p.vx);

      ctx.save();
      ctx.translate(p.x, p.y);
      ctx.rotate(angle);
      if (p.fg) {
        const grad = ctx.createLinearGradient(-p.len, 0, p.len * 0.4, 0);
        grad.addColorStop(0, "rgba(73, 158, 163, 0)");
        grad.addColorStop(0.55, `rgba(112, 202, 208, ${a * 0.85})`);
        grad.addColorStop(1, `rgba(220, 248, 250, ${a})`);
        ctx.strokeStyle = grad;
        ctx.lineWidth = p.radius;
        ctx.lineCap = "round";
        ctx.beginPath();
        ctx.moveTo(-p.len, 0);
        ctx.lineTo(p.len * 0.35, 0);
        ctx.stroke();
      } else {
        const r = p.radius * 2.3;
        const rg = ctx.createRadialGradient(0, 0, 0, 0, 0, r);
        rg.addColorStop(0, `rgba(128, 214, 220, ${a})`);
        rg.addColorStop(1, "rgba(42, 118, 126, 0)");
        ctx.fillStyle = rg;
        ctx.beginPath();
        ctx.arc(0, 0, r, 0, Math.PI * 2);
        ctx.fill();
      }
      ctx.restore();
    }
    ctx.restore();
    rafId = requestAnimationFrame(frame);
  }

  window.addEventListener("resize", resize);
  init();
  rafId = requestAnimationFrame(frame);

  if (reduced && reduced.addEventListener) {
    reduced.addEventListener("change", (e) => {
      if (e.matches) {
        cancelAnimationFrame(rafId);
        ctx.clearRect(0, 0, width, height);
      }
    });
  }
})();
