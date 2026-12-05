// 60fps HTML5 Canvas embers replicating Hollow Knight: Silksong's rising angled sparks.
(() => {
  const canvas = document.getElementById("embers-canvas");
  if (!canvas) return;
  const ctx = canvas.getContext("2d");

  let enabled = true;
  let width = 0;
  let height = 0;
  let dpr = 1;
  const embers = [];
  const COUNT = 110;

  function resize() {
    dpr = Math.min(window.devicePixelRatio || 1, 2);
    width = window.innerWidth;
    height = window.innerHeight;
    canvas.width = Math.floor(width * dpr);
    canvas.height = Math.floor(height * dpr);
    ctx.setTransform(dpr, 0, 0, dpr, 0, 0);
  }

  function spawn(randomY) {
    const isForeground = Math.random() < 0.42;
    const speedY = isForeground ? 48 + Math.random() * 64 : 20 + Math.random() * 32;
    const speedX = (isForeground ? 16 : 8) * (0.4 + Math.random() * 0.7) * (Math.random() < 0.8 ? 1 : -0.45);
    return {
      x: Math.random() * width,
      y: randomY ? Math.random() * height : height + 12 + Math.random() * 60,
      vy: -speedY,
      vx: speedX,
      len: isForeground ? 9 + Math.random() * 16 : 5 + Math.random() * 8,
      radius: isForeground ? 1.6 + Math.random() * 1.6 : 1.2 + Math.random() * 1.8,
      alpha: isForeground ? 0.62 + Math.random() * 0.36 : 0.22 + Math.random() * 0.28,
      phase: Math.random() * Math.PI * 2,
      sway: 6 + Math.random() * 12,
      fg: isForeground
    };
  }

  function init() {
    resize();
    embers.length = 0;
    for (let i = 0; i < COUNT; i++) {
      embers.push(spawn(true));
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

      for (let i = 0; i < embers.length; i++) {
        const e = embers[i];
        e.phase += dt * 1.6;
        e.x += (e.vx + Math.sin(e.phase) * e.sway) * dt;
        e.y += e.vy * dt;

        if (e.y < -30 || e.x < -40 || e.x > width + 40) {
          embers[i] = spawn(false);
          continue;
        }

        const heightFade = Math.min(1, Math.max(0.08, 1.08 - (height - e.y) / (height * 1.15)));
        const a = e.alpha * heightFade;

        const angle = Math.atan2(e.vy, e.vx);
        ctx.save();
        ctx.translate(e.x, e.y);
        ctx.rotate(angle);

        if (e.fg) {
          const grad = ctx.createLinearGradient(-e.len, 0, e.len * 0.4, 0);
          grad.addColorStop(0, `rgba(218, 72, 24, 0)`);
          grad.addColorStop(0.55, `rgba(246, 124, 46, ${a * 0.85})`);
          grad.addColorStop(1, `rgba(255, 206, 134, ${a})`);
          ctx.strokeStyle = grad;
          ctx.lineWidth = e.radius;
          ctx.lineCap = "round";
          ctx.beginPath();
          ctx.moveTo(-e.len, 0);
          ctx.lineTo(e.len * 0.35, 0);
          ctx.stroke();
        } else {
          const r = e.radius * 2.2;
          const rg = ctx.createRadialGradient(0, 0, 0, 0, 0, r);
          rg.addColorStop(0, `rgba(242, 108, 42, ${a})`);
          rg.addColorStop(1, `rgba(180, 44, 18, 0)`);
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
