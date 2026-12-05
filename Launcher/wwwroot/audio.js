// Dispatches menu sound effects to native C# audio playback using Silksong's
// extracted UI WAV clips (no synthetic fallback beeps).
window.SilkAudio = (() => {
  let enabled = true;
  let lastHoverAt = 0;

  function play(role) {
    if (!enabled || !role) return;
    if (window.chrome?.webview) {
      window.chrome.webview.postMessage({ type: "playSfx", role });
    }
  }

  return {
    setEnabled(val) {
      enabled = !!val;
    },
    hover() {
      const now = performance.now();
      if (now - lastHoverAt < 55) return;
      lastHoverAt = now;
      play("select");
    },
    confirm() {
      play("submit");
    },
    back() {
      play("cancel");
    },
    cycle() {
      play("slider");
    },
    pane() {
      play("submit");
    },
    startGame() {
      play("submit");
    }
  };
})();
