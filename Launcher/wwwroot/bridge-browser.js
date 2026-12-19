// Linux: the launcher page runs in the player's browser, served by the launcher itself (Launcher.Linux). This gives
// the page the window.chrome.webview it has in the Windows window: messages go over a WebSocket to the launcher, which
// reconnects after a launcher update. The game's menu sounds play here (the Windows launcher plays them itself).
(() => {
  if (window.chrome?.webview) return;   // the Windows window
  document.documentElement.classList.add("browser-mode");

  const token = new URLSearchParams(location.search).get("t") || "";
  const listeners = [];
  const waiting = [];
  let socket = null;
  let connectedBefore = false;

  function connect() {
    const ws = new WebSocket(`ws://${location.host}/bridge?t=${encodeURIComponent(token)}`);
    ws.onopen = () => {
      socket = ws;
      // a launcher that took over after an update starts fresh: it needs the page's hello again
      if (connectedBefore) ws.send(JSON.stringify({ type: "init" }));
      connectedBefore = true;
      while (waiting.length) ws.send(waiting.shift());
    };
    ws.onmessage = event => {
      const data = JSON.parse(event.data);
      for (const listener of listeners) listener({ data });
    };
    ws.onclose = () => {
      socket = null;
      setTimeout(connect, 1000);
    };
  }

  const audio = window.AudioContext ? new AudioContext() : null;
  const clips = {};
  function playSfx(role) {
    if (!audio || !role) return;
    if (audio.state === "suspended") audio.resume();
    // a clip not extracted yet is fetched again next time
    clips[role] ??= fetch(`sfx/${encodeURIComponent(role)}.wav`)
      .then(r => (r.ok ? r.arrayBuffer() : Promise.reject(r.status)))
      .then(bytes => audio.decodeAudioData(bytes))
      .catch(() => { delete clips[role]; return null; });
    clips[role].then(buffer => {
      if (!buffer) return;
      const source = audio.createBufferSource();
      source.buffer = buffer;
      source.connect(audio.destination);
      source.start();
    });
  }

  window.chrome = window.chrome || {};
  window.chrome.webview = {
    postMessage(message) {
      if (message?.type === "playSfx") return playSfx(message.role);
      const json = JSON.stringify(message);
      if (socket?.readyState === WebSocket.OPEN) socket.send(json);
      else waiting.push(json);
    },
    addEventListener(type, listener) {
      if (type === "message") listeners.push(listener);
    }
  };
  connect();
})();
