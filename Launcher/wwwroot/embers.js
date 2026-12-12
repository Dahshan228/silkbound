// 60fps HTML5 Canvas ocean wind & sea-spray wisps matching Silksong: Sea of Sorrow (Bay_Style).
(() => {
  const canvas = document.getElementById("embers-canvas");
  if (!canvas) return;
  const ctx = canvas.getContext("2d");

  let enabled = true;
  let width = 0;
  let height = 0;
  let dpr = 1;
  const particles = [];
  const COUNT = 105;

  function resize() {
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    width = window.innerWidth;
    height = window.innerHeight;
    canvas.width = Math.floor(width * dpr);
    canvas.height = Math.floor(height * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function spawn(randomPos) {
    const isForeground = Math.random() < 0.42;
    const speedY = isForeground ? 26 + Math.random() * 38 : 12 + Math.random() * 20;
    const speedX = (isForeground ? 26 : 14) + Math.random() * 28;
    return {
      x: randomPos ? Math.random() * width : (Math.random() < 0.45 ? -24 : Math.random() * width),
      y: randomPos ? Math.random() * height : height * (0.25 + Math.random() * 0.78),
      vy: -speedY,
      vx: speedX,
      len: isForeground ? 9 + Math.random() * 14 : 4 + Math.random() * 7,
      radius: isForeground ? 1.5 + Math.random() * 1.4 : 1.3 + Math.random() * 1.9,
      alpha: isForeground ? 0.46 + Math.random() * 0.34 : 0.16 + Math.random() * 0.24,
      phase: Math.random() * Math.PI * 2,
      sway: 6 + Math.random() * 11,
      fg: isForeground
    };
  }

  function init() {
    resize();
    particles.length = 0;
    for (let i = 0; i < COUNT; i++) {
      particles.push(spawn(true));
    }
  }

  let last = performance.now();
  function frame(now) {
    const dt = Math.min((now - last) / 1000, 0.05);
    last = now;

    ctx.clearRect(0, 0, width, height);
    if (enabled) {
      ctx.save();
      ctx.globalCompositeOperation = "lighter";

      for (let i = 0; i < particles.length; i++) {
        const p = particles[i];
        p.phase += dt * 1.45;
        p.x += p.vx * dt;
        p.y += (p.vy + Math.sin(p.phase) * p.sway) * dt;

        if (p.y < -30 || p.x > width + 40) {
          particles[i] = spawn(false);
          continue;
        }

        const heightFade = Math.min(1, Math.max(0.08, 1.08 - (height - p.y) / (height * 1.18)));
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
          const r = p.radius * 2.4;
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
    }

    requestAnimationFrame(frame);
  }

  window.SilkEmbers = {
    setEnabled(val) {
      enabled = !!val;
      if (!enabled) ctx.clearRect(0, 0, width, height);
    }
  };

  window.addEventListener("resize", resize);
  init();
  requestAnimationFrame(frame);
})();
