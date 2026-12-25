(() => {
  const CURSOR_SHAPE = `<path d="M29 12 C21 10 15 6 12 1.8 C13 6 12.6 8.6 8.4 8.2 C10.8 9.8 11.4 10.6 3.5 12 C11.4 13.4 10.8 14.2 8.4 15.8 C12.6 15.4 13 18 12 22.2 C15 18 21 14 29 12 Z" fill="#f6f1eb"/>
    <path d="M10.5 5.6 C7 3.2 3.2 4.6 4.8 7.8 C6.4 8.5 8.8 7.6 10.5 5.6 Z M10.5 18.4 C7 20.8 3.2 19.4 4.8 16.2 C6.4 15.5 8.8 16.4 10.5 18.4 Z" fill="#f6f1eb" opacity="0.92"/>`;
  const CURSOR_LEFT = `<svg class="cursor-svg cursor-left" viewBox="0 0 32 24" fill="none" aria-hidden="true">${CURSOR_SHAPE}</svg>`;
  const CURSOR_RIGHT = `<svg class="cursor-svg cursor-right" viewBox="0 0 32 24" fill="none" aria-hidden="true">${CURSOR_SHAPE}</svg>`;

  const CORNERS_SVG = "";

  const WINGED_DIVIDER = `<svg class="winged-divider" viewBox="0 0 560 40" fill="none" aria-hidden="true">
    <line x1="24" y1="20" x2="232" y2="20" stroke="#f5f0ea" stroke-opacity="0.58" stroke-width="1.4"/>
    <line x1="328" y1="20" x2="536" y2="20" stroke="#f5f0ea" stroke-opacity="0.58" stroke-width="1.4"/>
    <path d="M262 20 C248 18 232 13 218 19 C229 22 246 25 262 22" fill="#f5f0ea" opacity="0.9"/>
    <path d="M298 20 C312 18 328 13 342 19 C331 22 314 25 298 22" fill="#f5f0ea" opacity="0.9"/>
    <ellipse cx="280" cy="17" rx="9" ry="10.5" stroke="#f5f0ea" stroke-width="1.8" fill="rgba(245,240,234,0.1)"/>
    <path d="M273 14 Q280 10 287 14 M272 18 Q280 22 288 18 M274 22 Q280 25 286 22 M280 27 L280 35" stroke="#f5f0ea" stroke-width="1.3" stroke-linecap="round"/>
  </svg>`;

  function hornetSvg(hex, large = false) {
    const uid = large ? "lg" : "sm";
    return `<svg class="hornet-cloak-svg ${large ? "large" : ""}" viewBox="0 0 84 96" fill="none" aria-hidden="true">
      <defs>
        <linearGradient id="cloak_${uid}" x1="20" y1="42" x2="64" y2="90" gradientUnits="userSpaceOnUse">
          <stop offset="0%" stop-color="${hex}" stop-opacity="0.95"/>
          <stop offset="68%" stop-color="${hex}" stop-opacity="0.68"/>
          <stop offset="100%" stop-color="#0d0607" stop-opacity="0.95"/>
        </linearGradient>
      </defs>
      <!-- Subtle needle behind shoulder -->
      <path d="M62 12 L64 12 L46 86 L44 85 Z" fill="rgba(215,220,232,0.45)"/>
      <circle cx="63.5" cy="10" r="4.5" stroke="rgba(225,228,236,0.52)" stroke-width="1.6"/>
      <!-- Shaded Hornet cloak -->
      <path d="M40 43 C24 45 14 62 11 88 L27 83 L33 90 L40 84 L47 90 L53 83 L69 88 C66 62 56 45 40 43 Z" fill="url(#cloak_${uid})" stroke="rgba(255,245,238,0.2)" stroke-width="1.1"/>
      <path d="M40 45 L30 84 M40 45 L49 85 M27 52 L19 84" stroke="rgba(0,0,0,0.34)" stroke-width="1.2"/>
      <!-- White horned mask -->
      <path d="M40 45 C30 45 24 37 24 26 C24 15 29 6 33 3 C33 12 36 17 40 17 C44 17 47 12 47 3 C51 6 56 15 56 26 C56 37 50 45 40 45 Z" fill="#f6f1eb"/>
      <ellipse cx="34.5" cy="32" rx="2.7" ry="4.2" transform="rotate(-12 34.5 32)" fill="#070505"/>
      <ellipse cx="45.5" cy="32" rx="2.7" ry="4.2" transform="rotate(12 45.5 32)" fill="#070505"/>
    </svg>`;
  }

  const state = {
    snapshot: null,
    tab: "home", // home | versions | coop | settings
    noteVersionIndex: 0,
    draftName: "",
    draftDress: 0,
    draftRepo: "Dahshan228/silkbound",
    draftToken: "",
    savedNotice: false,
    modal: null
  };

  const els = {
    railNav: document.getElementById("rail-nav"),
    railVersion: document.getElementById("rail-version"),
    content: document.getElementById("content-scroll"),
    editionTabs: document.getElementById("edition-tabs"),
    dockStatus: document.getElementById("dock-status"),
    btnVanilla: document.getElementById("btn-vanilla"),
    btnPlayInstalled: document.getElementById("btn-play-installed"),
    btnPlay: document.getElementById("btn-play"),
    progressWrap: document.getElementById("progress-wrap"),
    progressLabel: document.getElementById("progress-label"),
    progressPct: document.getElementById("progress-pct"),
    progressFill: document.getElementById("progress-fill"),
    modalBackdrop: document.getElementById("modal-backdrop"),
    modalTitle: document.getElementById("modal-title"),
    modalBody: document.getElementById("modal-body"),
    modalActions: document.getElementById("modal-actions"),
    dropOverlay: document.getElementById("drop-overlay"),
    toast: document.getElementById("toast")
  };

  function post(type, payload = {}) {
    if (window.chrome?.webview) window.chrome.webview.postMessage({ type, ...payload });
  }

  function selectedInstall() {
    const snap = state.snapshot;
    if (!snap?.installs?.length) return null;
    return snap.installs.find(i => i.id === snap.selectedInstallId) || snap.installs[0];
  }

  let toastTimer = null;
  function showToast(level, msg) {
    if (!msg) return;
    els.toast.textContent = msg;
    els.toast.className = `toast ${level === "error" ? "error" : ""}`;
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => els.toast.classList.add("hidden"), 4200);
  }

  // the store whose own launches stay vanilla: the selected copy's, not always Steam
  const storeName = inst => ({ steam: "Steam", gamePass: "Xbox" })[inst?.edition] || "Normal";

  function updateProgress(stage, message, percent) {
    const active = stage && stage !== "idle" && stage !== "done";
    els.progressWrap.classList.toggle("hidden", !active);
    if (!active) return;
    els.progressLabel.textContent = message || "Working...";
    if (percent == null) {
      els.progressPct.textContent = "";
      els.progressFill.classList.add("indeterminate");
      els.progressFill.style.width = "";
    } else {
      els.progressPct.textContent = `${Math.round(percent)}%`;
      els.progressFill.classList.remove("indeterminate");
      els.progressFill.style.width = `${Math.max(4, Math.min(100, percent)).toFixed(0)}%`;
    }
  }

  function renderRail() {
    const snap = state.snapshot;
    const tabs = [
      { id: "home", label: "Home" },
      { id: "versions", label: "Versions", badge: !!snap?.updateAvailable },
      { id: "coop", label: "Co-op" },
      { id: "settings", label: "Settings" }
    ];
    els.railNav.innerHTML = "";
    for (const t of tabs) {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = `rail-item${state.tab === t.id ? " active" : ""}`;
      btn.dataset.tab = t.id;
      btn.innerHTML = `${CURSOR_LEFT}<span>${t.label}${t.badge ? `<span class="rail-badge"></span>` : ""}</span>${CURSOR_RIGHT}`;
      btn.addEventListener("mouseenter", () => { if (state.tab !== t.id) window.SilkAudio.hover(); });
      btn.addEventListener("click", () => {
        if (state.tab === t.id) return;
        window.SilkAudio.pane();
        state.tab = t.id;
        render();
      });
      els.railNav.appendChild(btn);
    }
    els.railVersion.textContent = `Launcher v${snap?.launcherVersion || "0.3.29"}`;
  }

  function renderDock() {
    const snap = state.snapshot;
    const installs = snap?.installs || [];
    const inst = selectedInstall();
    const latest = snap?.latestRelease;
    const isInstalled = inst && (inst.installKind === "isolated" || inst.installKind === "testMode");
    const updateReady = !!snap?.updateAvailable && latest;

    els.editionTabs.innerHTML = "";
    if (installs.length === 0) {
      const b = document.createElement("button");
      b.className = "edition-tab active";
      b.textContent = "Browse Folder";
      b.addEventListener("click", () => {
        window.SilkAudio.confirm();
        post("browseGameFolder");
      });
      els.editionTabs.appendChild(b);
    } else {
      for (const item of installs) {
        const b = document.createElement("button");
        b.type = "button";
        b.className = `edition-tab${item.id === inst?.id ? " active" : ""}`;
        b.textContent = item.displayName;
        b.addEventListener("click", () => {
          window.SilkAudio.cycle();
          post("selectInstall", { id: item.id });
        });
        els.editionTabs.appendChild(b);
      }
    }

    if (!inst) {
      els.dockStatus.textContent = "No Silksong install detected — click Browse Folder.";
    } else if (inst.isRunning) {
      els.dockStatus.textContent = `${inst.displayName} · Silksong is currently running`;
    } else if (inst.installKind === "isolated") {
      els.dockStatus.textContent = `Silkbound ${inst.installedVersion || ""} ready · ${storeName(inst)} launches stay vanilla`;
    } else if (inst.installKind === "testMode") {
      els.dockStatus.textContent = `Test Mode (${inst.installedVersion || "Local build"}) · CoopProbe active`;
    } else if (inst.installKind === "legacy") {
      els.dockStatus.textContent = `Legacy BepInEx ${inst.installedVersion || ""} · Migrate to keep ${storeName(inst)} vanilla`;
    } else {
      els.dockStatus.textContent = `${inst.displayName} · Vanilla (Silkbound not installed yet)`;
    }

    els.btnVanilla.disabled = !inst || !!inst.isRunning;

    // an older version stays playable: friends who play together all need the same one
    els.btnPlayInstalled.classList.toggle("hidden", !(isInstalled && updateReady));
    els.btnPlayInstalled.disabled = !!inst?.isRunning;
    els.btnPlayInstalled.textContent = `Play ${inst?.installedVersion || "Silkbound"}`;

    let playText = "Play Silkbound";
    if (!inst) playText = "Locate Game";
    else if (inst.isRunning) playText = "Game Running";
    else if (inst.installKind === "legacy") playText = "Migrate & Play";
    else if (!isInstalled) playText = latest ? `Install ${latest.version}` : "Install Silkbound";
    else if (updateReady) playText = `Update to ${latest.version}`;

    els.btnPlay.disabled = !!(inst && inst.isRunning);
    els.btnPlay.innerHTML = `${CURSOR_LEFT}<span>${escapeHtml(playText)}</span>${CURSOR_RIGHT}`;
    els.btnPlay.onclick = () => {
      if (inst?.isRunning) return;
      if (!inst) {
        window.SilkAudio.confirm();
        return post("browseGameFolder");
      }
      if (inst.installKind === "legacy" || !isInstalled) {
        window.SilkAudio.confirm();
        if (latest) return post("installRelease", { tagName: latest.tagName, allowOverwriteTestMode: false });
        if (snap?.localZips?.length) return post("installLocalZip", { zipPath: snap.localZips[0].path, allowOverwriteTestMode: false });
        state.tab = "versions";
        return render();
      }
      if (updateReady) {
        window.SilkAudio.confirm();
        if (inst.isTestMode) {
          return openModal("Test Mode Active", "This install uses a Local build / CoopProbe. Overwrite it with this release?", [
            { label: "Update Anyway", onConfirm: () => post("installRelease", { tagName: latest.tagName, allowOverwriteTestMode: true }) },
            { label: "Cancel", onConfirm: () => {} }
          ]);
        }
        return post("installRelease", { tagName: latest.tagName, allowOverwriteTestMode: false });
      }
      window.SilkAudio.startGame();
      post("launch", { modded: true });
    };
  }

  function renderContent() {
    const snap = state.snapshot;
    const inst = selectedInstall();

    if (state.tab === "home") {
      const notes = snap?.patchNotes || [];
      state.noteVersionIndex = Math.max(0, Math.min(state.noteVersionIndex, Math.max(0, notes.length - 1)));
      const activeNote = notes[state.noteVersionIndex];
      const colors = snap?.dressColors || [];
      const curColor = colors[state.draftDress] || { name: "Red", hexPreview: "#c93b44" };

      const statusPill = !inst
        ? `<span class="pill pill-warn">No Game Located</span>`
        : inst.installKind === "isolated"
        ? `<span class="pill pill-ok">Silkbound ${escapeHtml(inst.installedVersion || "")}</span>`
        : inst.installKind === "testMode"
        ? `<span class="pill pill-warn">Test Mode · ${escapeHtml(inst.installedVersion || "Local")}</span>`
        : inst.installKind === "legacy"
        ? `<span class="pill pill-warn">Legacy BepInEx</span>`
        : `<span class="pill">Vanilla Ready</span>`;

      const heroWatermark = `<svg class="hero-watermark" viewBox="0 0 120 120" fill="none" aria-hidden="true">
        <circle cx="60" cy="60" r="36" stroke="#f5f0ea" stroke-width="1.3"/>
        <ellipse cx="60" cy="60" rx="40" ry="33" transform="rotate(14 60 60)" stroke="#f5f0ea" stroke-width="1"/>
        <ellipse cx="60" cy="60" rx="40" ry="33" transform="rotate(-14 60 60)" stroke="#f5f0ea" stroke-width="1"/>
        <path d="M18 18 L102 102 M102 18 L18 102" stroke="#f5f0ea" stroke-width="2.2" stroke-linecap="round"/>
        <circle cx="16" cy="16" r="4.2" stroke="#f5f0ea" stroke-width="1.6"/>
        <circle cx="104" cy="16" r="4.2" stroke="#f5f0ea" stroke-width="1.6"/>
        <path d="M60 91 C44 91 34 76 34 56 C34 36 42 19 49 14 C49 29 54 40 60 40 C66 40 71 29 71 14 C78 19 86 36 86 56 C86 76 76 91 60 91 Z" fill="#f5f0ea"/>
      </svg>`;

      els.content.innerHTML = `<div class="view-fade">
        <section class="hero-banner">
          ${CORNERS_SVG}
          ${heroWatermark}
          <div class="hero-eyebrow">Hollow Knight : Silksong — Co-op Experience</div>
          <div class="hero-headline-row">
            <h1 class="hero-title">Silkbound</h1>
            <div class="hero-pills">
              ${statusPill}
              ${inst?.installKind === "isolated" ? `<span class="pill pill-ember">${storeName(inst)} Launches Vanilla</span>` : ""}
              ${snap?.updateAvailable ? `<span class="pill pill-warn">Update Ready: ${escapeHtml(snap.latestRelease.version)}</span>` : ""}
            </div>
          </div>
          <div class="hero-footer">
            <p class="hero-copy">Play Pharloom together from the opening to the credits — shared world progress, shared wallet and cocoons, scaled bosses, and synchronized Act 3 fights.</p>
            <button type="button" class="hero-support-btn" id="hero-support" title="Support on Ko-fi">
              <svg viewBox="0 0 16 16" width="13" height="13" fill="none" aria-hidden="true">
                <path d="M8 13.6C8 13.6 2.2 9.8 2.2 5.6C2.2 3.7 3.7 2.4 5.4 2.4C6.5 2.4 7.5 3 8 3.9C8.5 3 9.5 2.4 10.6 2.4C12.3 2.4 13.8 3.7 13.8 5.6C13.8 9.8 8 13.6 8 13.6Z" stroke="currentColor" stroke-width="1.35" stroke-linejoin="round"/>
              </svg>
              <span>Support on Ko-fi</span>
            </button>
          </div>
        </section>

        <div class="home-grid">
          <section class="silk-card">
            ${CORNERS_SVG}
            <div class="card-header">
              <h2 class="card-title">Patch Notes</h2>
              <button type="button" class="card-action" id="go-versions">All Releases &rarr;</button>
            </div>
            <div class="ver-chips" id="ver-chips"></div>
            ${activeNote ? `
              <div class="notes-heading">${escapeHtml(activeNote.version)} — ${escapeHtml(activeNote.title)}</div>
              <div class="notes-date">${escapeHtml(activeNote.summary)} · ${escapeHtml(activeNote.source || "Built-in")}</div>
              <ul class="notes-list">${activeNote.highlights.map(h => `<li>${escapeHtml(h)}</li>`).join("")}</ul>
            ` : `<div class="notes-date">Connect to GitHub or drop a release archive in Versions.</div>`}
          </section>

          <section class="silk-card">
            ${CORNERS_SVG}
            <div class="card-header">
              <h2 class="card-title">Co-op Identity</h2>
              <div style="display:flex;align-items:center;gap:10px;">
                <span class="saved-badge ${state.savedNotice ? "visible" : ""}" id="saved-badge">Saved</span>
                <button type="button" class="card-action" id="go-coop">Customize &rarr;</button>
              </div>
            </div>
            <div class="hornet-preview-row">
              ${hornetSvg(curColor.hexPreview)}
              <div class="identity-meta">
                <label class="field-label" for="home-name-input">Player Name</label>
                <input id="home-name-input" class="silk-input" maxlength="32" value="${escapeHtml(state.draftName)}" placeholder="Hornet" />
              </div>
            </div>
            <div class="field-label">Dress Colour · ${escapeHtml(curColor.name)}</div>
            <div class="swatches-row" id="home-swatches"></div>
            <div class="coop-tip">Game Pass joins Steam hosts using an Invite Code (Host &rarr; Invite Code &rarr; Private).</div>
          </section>
        </div>
      </div>`;

      document.getElementById("go-versions")?.addEventListener("click", () => { window.SilkAudio.pane(); state.tab = "versions"; render(); });
      document.getElementById("go-coop")?.addEventListener("click", () => { window.SilkAudio.pane(); state.tab = "coop"; render(); });
      document.getElementById("hero-support")?.addEventListener("click", () => { window.SilkAudio.confirm(); post("openDonation"); });

      const chipsEl = document.getElementById("ver-chips");
      notes.forEach((n, idx) => {
        const chip = document.createElement("button");
        chip.type = "button";
        chip.className = `ver-chip${idx === state.noteVersionIndex ? " active" : ""}`;
        chip.textContent = `v${n.version}`;
        chip.addEventListener("click", () => {
          window.SilkAudio.cycle();
          state.noteVersionIndex = idx;
          renderContent();
        });
        chipsEl.appendChild(chip);
      });

      const nameInput = document.getElementById("home-name-input");
      nameInput.addEventListener("input", () => {
        state.draftName = nameInput.value.replace(/[^a-zA-Z0-9]/g, "").slice(0, 32);
        if (state.draftName !== nameInput.value) nameInput.value = state.draftName;
      });
      nameInput.addEventListener("blur", () => {
        flashSavedBadge();
        post("saveProfile", { username: state.draftName, dressColor: state.draftDress, settingsPath: snap?.profile?.settingsPath || null });
      });

      const swatchesEl = document.getElementById("home-swatches");
      colors.forEach(c => {
        const sw = document.createElement("button");
        sw.type = "button";
        sw.title = c.name;
        sw.className = `swatch-btn${c.index === state.draftDress ? " active" : ""}`;
        sw.style.background = c.hexPreview;
        sw.style.color = c.hexPreview;
        sw.addEventListener("click", () => {
          state.draftDress = c.index;
          window.SilkAudio.cycle();
          flashSavedBadge();
          post("saveProfile", { username: state.draftName, dressColor: state.draftDress, settingsPath: snap?.profile?.settingsPath || null });
        });
        swatchesEl.appendChild(sw);
      });
    } else if (state.tab === "versions") {
      const releases = snap?.releases || [];
      const localZips = snap?.localZips || [];
      els.content.innerHTML = `<div class="view-fade">
        <div class="view-header">
          <h2 class="view-title">Versions &amp; Updates</h2>
          ${WINGED_DIVIDER}
        </div>

        <div class="drop-zone">
          <div class="drop-zone-text">${document.documentElement.classList.contains("browser-mode")
            ? "Choose a <strong>SilksongCoop-*.zip</strong> with Install .Zip, or install a release below."
            : "Drag &amp; drop a <strong>SilksongCoop-*.zip</strong> anywhere here, or select an archive manually."}</div>
          <div style="display:flex;gap:10px;">
            <button type="button" class="btn-outline" id="btn-check-updates">Check GitHub</button>
            <button type="button" class="btn-outline" id="btn-pick-zip">Install .Zip</button>
          </div>
        </div>

        <div class="silk-card" style="margin-bottom:16px;">
          ${CORNERS_SVG}
          <div class="card-header">
            <h3 class="card-title">GitHub Releases (${escapeHtml(state.draftRepo)})</h3>
            <span class="notes-date" style="margin:0;">${snap?.authRequired ? "Private repo · add token below" : `${releases.length} found`}</span>
          </div>
          <div class="release-list" id="gh-release-list"></div>
          ${localZips.length > 0 ? `<div class="field-label" style="margin-top:8px;">Local Release Zips Found</div><div class="release-list" id="local-zip-list"></div>` : ""}
        </div>

        <div class="silk-card">
          ${CORNERS_SVG}
          <div class="card-header">
            <h3 class="card-title">${snap?.authRequired || snap?.settings?.hasToken ? "Private Repo Access &amp; Maintenance" : "Maintenance"}</h3>
          </div>
          <div style="display:flex;gap:10px;align-items:center;flex-wrap:wrap;">
            ${snap?.authRequired || snap?.settings?.hasToken ? `<input id="ver-token-input" class="silk-input" type="password" style="flex:1;min-width:220px;" value="${escapeHtml(state.draftToken)}" placeholder="${snap?.settings?.hasToken ? "Token saved (DPAPI encrypted) — leave empty & click Clear to remove" : "Optional GitHub PAT for private Dahshan228/silkbound"}" />
            <button type="button" class="btn-outline" id="btn-save-token">${snap?.settings?.hasToken ? "Update / Clear Token" : "Save Token"}</button>` : ""}
            ${inst && inst.installKind !== "vanilla" && !inst.isTestMode ? `<button type="button" class="btn-outline danger" id="btn-uninstall">Uninstall Silkbound</button>` : ""}
          </div>
        </div>
      </div>`;

      document.getElementById("btn-check-updates").onclick = () => { window.SilkAudio.confirm(); post("checkUpdates"); };
      document.getElementById("btn-pick-zip").onclick = () => { window.SilkAudio.confirm(); installZipWithGuard(null); };

      const ghList = document.getElementById("gh-release-list");
      if (releases.length === 0) {
        ghList.innerHTML = `<div class="release-sub">${escapeHtml(snap?.updateError || "No releases loaded yet.")}</div>`;
      } else {
        releases.forEach(r => {
          const row = document.createElement("div");
          row.className = "release-item";
          const isCurrent = inst?.installedVersion === r.version;
          row.innerHTML = `<div class="release-meta">
            <div class="release-ver">${escapeHtml(r.version)} — ${escapeHtml(r.name)}</div>
            <div class="release-sub">${escapeHtml(r.zipAsset.name)} · ${(r.zipAsset.sizeBytes / (1024 * 1024)).toFixed(1)} MB</div>
          </div>`;
          const btn = document.createElement("button");
          btn.type = "button";
          btn.className = "btn-outline";
          btn.textContent = isCurrent ? "Reinstall" : "Install";
          btn.onclick = () => {
            window.SilkAudio.confirm();
            if (inst?.isTestMode) {
              return openModal("Overwrite Test Mode?", "This copy has Local build / CoopProbe active. Replace it with this release?", [
                { label: "Overwrite", onConfirm: () => post("installRelease", { tagName: r.tagName, allowOverwriteTestMode: true }) },
                { label: "Cancel", onConfirm: () => {} }
              ]);
            }
            post("installRelease", { tagName: r.tagName, allowOverwriteTestMode: false });
          };
          row.appendChild(btn);
          ghList.appendChild(row);
        });
      }

      const localList = document.getElementById("local-zip-list");
      if (localList) {
        localZips.slice(0, 4).forEach(z => {
          const row = document.createElement("div");
          row.className = "release-item";
          row.innerHTML = `<div class="release-meta"><div class="release-zip-name">${escapeHtml(z.name)}</div><div class="release-sub">${escapeHtml(z.path)}</div></div>`;
          const btn = document.createElement("button");
          btn.type = "button";
          btn.className = "btn-outline";
          btn.textContent = "Install";
          btn.onclick = () => { window.SilkAudio.confirm(); installZipWithGuard(z.path); };
          row.appendChild(btn);
          localList.appendChild(row);
        });
      }

      // the token row shows only when GitHub refuses the releases (a private repo) or one is saved
      const tokInput = document.getElementById("ver-token-input");
      tokInput?.addEventListener("input", () => { state.draftToken = tokInput.value; });
      const saveToken = document.getElementById("btn-save-token");
      if (saveToken) saveToken.onclick = () => {
        window.SilkAudio.confirm();
        const clearing = !state.draftToken && snap?.settings?.hasToken;
        post("saveSettings", { gitHubToken: state.draftToken, clearToken: clearing, refreshReleases: true });
        state.draftToken = "";
      };

      document.getElementById("btn-uninstall")?.addEventListener("click", () => {
        window.SilkAudio.confirm();
        openModal("Uninstall Silkbound?", `Remove Silkbound from ${inst.displayName}? Your saves are never touched.`, [
          { label: "Uninstall", onConfirm: () => post("uninstall") },
          { label: "Cancel", onConfirm: () => {} }
        ]);
      });
    } else if (state.tab === "coop") {
      const colors = snap?.dressColors || [];
      const curColor = colors[state.draftDress] || { name: "Red", hexPreview: "#c93b44" };
      els.content.innerHTML = `<div class="view-fade">
        <div class="view-header">
          <h2 class="view-title">Co-op Profile</h2>
          ${WINGED_DIVIDER}
        </div>
        <div class="silk-card" style="max-width:680px;margin:0 auto;">
          ${CORNERS_SVG}
          <div class="hornet-preview-row" style="gap:24px;margin-bottom:18px;">
            ${hornetSvg(curColor.hexPreview, true)}
            <div style="flex:1;">
              <label class="field-label" for="coop-name-input">Player Name (Letters &amp; Digits)</label>
              <input id="coop-name-input" class="silk-input" maxlength="32" value="${escapeHtml(state.draftName)}" placeholder="Hornet" />
              <div class="field-label" style="margin-top:14px;">Dress Hue: ${escapeHtml(curColor.name)}</div>
              <div class="swatches-row" id="coop-swatches"></div>
            </div>
          </div>
          <div class="menu-row static-row">
            <span></span>
            <span class="row-label">Config Path:</span>
            <span class="row-value">${escapeHtml(shortPath(snap?.profile?.settingsPath || "Created on save"))}</span>
            <span></span>
          </div>
          <div style="display:flex;justify-content:center;margin-top:16px;">
            <button type="button" class="btn-outline" id="btn-save-coop">Save Co-op Profile</button>
          </div>
        </div>
      </div>`;

      const coopName = document.getElementById("coop-name-input");
      coopName.addEventListener("input", () => {
        state.draftName = coopName.value.replace(/[^a-zA-Z0-9]/g, "").slice(0, 32);
        if (state.draftName !== coopName.value) coopName.value = state.draftName;
      });
      const swatchesEl = document.getElementById("coop-swatches");
      colors.forEach(c => {
        const sw = document.createElement("button");
        sw.type = "button";
        sw.title = c.name;
        sw.className = `swatch-btn${c.index === state.draftDress ? " active" : ""}`;
        sw.style.background = c.hexPreview;
        sw.style.color = c.hexPreview;
        sw.addEventListener("click", () => {
          state.draftDress = c.index;
          window.SilkAudio.cycle();
          renderContent();
        });
        swatchesEl.appendChild(sw);
      });
      document.getElementById("btn-save-coop").onclick = () => {
        window.SilkAudio.confirm();
        post("saveProfile", { username: state.draftName, dressColor: state.draftDress, settingsPath: snap?.profile?.settingsPath || null });
      };
    } else if (state.tab === "settings") {
      const installs = snap?.installs || [];
      const curIdx = Math.max(0, installs.findIndex(i => i.id === inst?.id));
      els.content.innerHTML = `<div class="view-fade">
        <div class="view-header">
          <h2 class="view-title">Settings</h2>
          ${WINGED_DIVIDER}
        </div>
        <div class="settings-rows" id="settings-rows"></div>
        <div class="settings-actions-grid">
          <button type="button" class="btn-outline" id="set-browse">Browse Game Folder</button>
          <button type="button" class="btn-outline" id="set-backup">Backup Saves</button>
          <button type="button" class="btn-outline" id="set-repair">Verify Vanilla Config</button>
          <button type="button" class="btn-outline" id="set-open-game">Open Game Folder</button>
          <button type="button" class="btn-outline" id="set-open-log">Open Log</button>
          <button type="button" class="btn-outline" id="set-open-marks">Open Bug Marks</button>
        </div>
      </div>`;

      const rows = document.getElementById("settings-rows");
      addSettingChoice(rows, "Edition", inst ? `${inst.displayName}${inst.buildId ? ` (${inst.buildId})` : ""}` : "None", dir => {
        if (installs.length <= 1) return;
        const next = installs[(curIdx + dir + installs.length) % installs.length];
        window.SilkAudio.cycle();
        post("selectInstall", { id: next.id });
      });
      addSettingStatic(rows, "Game Folder", inst ? shortPath(inst.rootPath) : "Not selected");
      addSettingStatic(rows, "Latest Backup", snap?.latestBackup ? formatDateShort(snap.latestBackup.createdAt) : "None yet");
      addSettingChoice(rows, "Menu Audio", snap?.settings?.soundEnabled !== false ? "On" : "Off", () => {
        const next = !(snap?.settings?.soundEnabled !== false);
        window.SilkAudio.setEnabled(next);
        if (next) window.SilkAudio.cycle();
        post("saveSettings", { soundEnabled: next });
      });
      addSettingChoice(rows, "Sea Mist", snap?.settings?.embersEnabled !== false ? "On" : "Off", () => {
        const next = !(snap?.settings?.embersEnabled !== false);
        window.SilkEmbers.setEnabled(next);
        window.SilkAudio.cycle();
        post("saveSettings", { embersEnabled: next });
      });

      const repoRow = document.createElement("div");
      repoRow.className = "menu-row";
      repoRow.innerHTML = `${CURSOR_LEFT}<span class="row-label">GitHub Repo:</span><span class="row-value-wrap"><input id="set-repo-input" class="silk-input" style="width:240px;text-align:right;" value="${escapeHtml(state.draftRepo)}" /></span>${CURSOR_RIGHT}`;
      rows.appendChild(repoRow);
      const repoInput = document.getElementById("set-repo-input");
      repoInput.addEventListener("input", () => { state.draftRepo = repoInput.value; });
      repoInput.addEventListener("blur", () => post("saveSettings", { gitHubRepo: state.draftRepo, refreshReleases: true }));

      document.getElementById("set-browse").onclick = () => { window.SilkAudio.confirm(); post("browseGameFolder"); };
      document.getElementById("set-backup").onclick = () => { window.SilkAudio.confirm(); post("backupSaves"); };
      document.getElementById("set-repair").onclick = () => { window.SilkAudio.confirm(); post("repairVanilla"); };
      document.getElementById("set-open-game").onclick = () => { window.SilkAudio.confirm(); post("openPath", { kind: "game" }); };
      document.getElementById("set-open-log").onclick = () => { window.SilkAudio.confirm(); post("openPath", { kind: "log" }); };
      document.getElementById("set-open-marks").onclick = () => { window.SilkAudio.confirm(); post("openPath", { kind: "marks" }); };
    }
  }

  function addSettingStatic(parent, label, val) {
    const row = document.createElement("div");
    row.className = "menu-row static-row";
    row.innerHTML = `<span></span><span class="row-label">${escapeHtml(label)}:</span><span class="row-value">${escapeHtml(val)}</span><span></span>`;
    parent.appendChild(row);
  }

  function addSettingChoice(parent, label, val, onStep) {
    const row = document.createElement("div");
    row.className = "menu-row";
    row.innerHTML = `${CURSOR_LEFT}<span class="row-label">${escapeHtml(label)}:</span><span class="row-value-wrap"><span class="choice-arrow" data-dir="-1">&#9664;</span><span class="row-value">${escapeHtml(val)}</span><span class="choice-arrow" data-dir="1">&#9654;</span></span>${CURSOR_RIGHT}`;
    row.querySelector('[data-dir="-1"]').onclick = e => { e.stopPropagation(); onStep(-1); };
    row.querySelector('[data-dir="1"]').onclick = e => { e.stopPropagation(); onStep(1); };
    row.onclick = () => onStep(1);
    parent.appendChild(row);
  }

  function installZipWithGuard(zipPath) {
    const inst = selectedInstall();
    if (inst?.isTestMode) {
      return openModal("Overwrite Test Mode?", "This copy has Local build / CoopProbe active. Install this .zip over it?", [
        { label: "Overwrite", onConfirm: () => post("installLocalZip", { zipPath, allowOverwriteTestMode: true }) },
        { label: "Cancel", onConfirm: () => {} }
      ]);
    }
    post("installLocalZip", { zipPath, allowOverwriteTestMode: false });
  }

  function openModal(title, body, actions) {
    state.modal = { title, body, actions };
    els.modalTitle.textContent = title;
    els.modalBody.textContent = body;
    els.modalActions.innerHTML = "";
    actions.forEach(act => {
      const btn = document.createElement("button");
      btn.type = "button";
      btn.className = "btn-outline";
      btn.textContent = act.label;
      btn.onclick = () => {
        if (act.label === "Cancel") window.SilkAudio.back();
        else window.SilkAudio.confirm();
        els.modalBackdrop.classList.add("hidden");
        state.modal = null;
        act.onConfirm();
      };
      els.modalActions.appendChild(btn);
    });
    els.modalBackdrop.classList.remove("hidden");
  }

  function render() {
    renderRail();
    renderDock();
    renderContent();
  }

  // Quick rail buttons
  document.getElementById("btn-backup-saves")?.addEventListener("click", () => {
    window.SilkAudio.confirm();
    post("backupSaves");
  });

  document.querySelectorAll(".rail-link[data-open]").forEach(btn => {
    btn.addEventListener("click", () => {
      window.SilkAudio.confirm();
      post("openPath", { kind: btn.dataset.open });
    });
  });

  document.getElementById("btn-support")?.addEventListener("click", () => {
    window.SilkAudio.confirm();
    post("openDonation");
  });

    els.btnVanilla.addEventListener("click", () => {
    window.SilkAudio.startGame();
    post("launch", { modded: false });
  });

  els.btnPlayInstalled.addEventListener("click", () => {
    window.SilkAudio.startGame();
    post("launch", { modded: true });
  });

  // Delegated hover sound on interactive controls (matching Silksong MenuSelectable.OnSelect)
  let lastHoverTarget = null;
  document.addEventListener("mouseover", e => {
    const target = e.target.closest(".rail-link, .ver-chip, .swatch-btn, .edition-tab, .btn-outline, .btn-vanilla, .btn-play, .menu-row:not(.static-row), .card-action, .hero-support-btn");
    if (!target || target.disabled) {
      lastHoverTarget = null;
      return;
    }
    if (target !== lastHoverTarget) {
      lastHoverTarget = target;
      window.SilkAudio.hover();
    }
  });

  // Drag & window controls
  const MAXIMIZE_ICON = `<svg viewBox="0 0 12 12"><rect x="2.2" y="2.2" width="7.6" height="7.6" fill="none" stroke="currentColor" stroke-width="1.1"/></svg>`;
  const RESTORE_ICON = `<svg viewBox="0 0 12 12"><path d="M3.8 3.6V2h6.2v6.2H8.4" fill="none" stroke="currentColor" stroke-width="1.1"/><rect x="2" y="3.8" width="6.4" height="6.4" fill="none" stroke="currentColor" stroke-width="1.1"/></svg>`;
  const btnMax = document.getElementById("btn-max");
  const dragHandle = document.getElementById("drag-handle");
  let dragOrigin = null;

  function updateMaximizeButton(maximized) {
    const label = maximized ? "Restore" : "Maximize";
    btnMax.title = label;
    btnMax.setAttribute("aria-label", label);
    btnMax.innerHTML = maximized ? RESTORE_ICON : MAXIMIZE_ICON;
  }

  dragHandle.addEventListener("mousedown", e => {
    if (e.button === 0 && !e.target.closest("button") && e.detail <= 1) {
      dragOrigin = { x: e.screenX, y: e.screenY };
    }
  });
  window.addEventListener("mousemove", e => {
    if (!dragOrigin) return;
    if ((e.buttons & 1) === 0) {
      dragOrigin = null;
      return;
    }
    if (Math.hypot(e.screenX - dragOrigin.x, e.screenY - dragOrigin.y) >= 4) {
      dragOrigin = null;
      post("windowControl", { action: "drag" });
    }
  });
  window.addEventListener("mouseup", () => { dragOrigin = null; });
  dragHandle.addEventListener("dblclick", e => {
    if (e.button === 0 && !e.target.closest("button")) {
      dragOrigin = null;
      post("windowControl", { action: "maximize" });
    }
  });
  document.getElementById("btn-min").addEventListener("click", () => post("windowControl", { action: "minimize" }));
  btnMax.addEventListener("click", () => post("windowControl", { action: "maximize" }));
  document.getElementById("btn-close").addEventListener("click", () => post("windowControl", { action: "close" }));

  // WebView2 bridge
  window.chrome?.webview?.addEventListener("message", event => {
    const msg = event.data;
    if (!msg?.type) return;
    switch (msg.type) {
      case "snapshot":
        state.snapshot = msg.payload;
        if (msg.payload.profile) {
          state.draftName = msg.payload.profile.username || "";
          state.draftDress = msg.payload.profile.dressColor || 0;
        }
        if (msg.payload.settings) {
          state.draftRepo = msg.payload.settings.gitHubRepo || "Dahshan228/silkbound";
          window.SilkAudio.setEnabled(msg.payload.settings.soundEnabled);
          window.SilkEmbers.setEnabled(msg.payload.settings.embersEnabled);
        }
        render();
        break;
      case "progress":
        updateProgress(msg.payload.stage, msg.payload.message, msg.payload.percent);
        break;
      case "toast":
        showToast(msg.payload.level, msg.payload.message);
        break;
      case "dragOverlay":
        els.dropOverlay.classList.toggle("hidden", !msg.payload.visible);
        break;
      case "windowState":
        updateMaximizeButton(!!msg.payload.maximized);
        break;
      case "droppedZip": {
        const inst = selectedInstall();
        const { zipPath, fileName } = msg.payload;
        const body = inst?.isTestMode
          ? `Install ${fileName} over your Test-mode copy (${inst.displayName})?`
          : `Install or update Silkbound using ${fileName}? ${storeName(inst)} launches stay vanilla.`;
        openModal("Install Archive", body, [
          { label: "Install", onConfirm: () => post("installLocalZip", { zipPath, allowOverwriteTestMode: !!inst?.isTestMode }) },
          { label: "Cancel", onConfirm: () => {} }
        ]);
        break;
      }
    }
  });

  let savedTimer = null;
  function flashSavedBadge() {
    state.savedNotice = true;
    clearTimeout(savedTimer);
    savedTimer = setTimeout(() => {
      state.savedNotice = false;
      document.getElementById("saved-badge")?.classList.remove("visible");
    }, 1800);
  }

  function formatDateShort(iso) {
    if (!iso) return "";
    const d = new Date(iso);
    return isNaN(d.getTime()) ? String(iso) : d.toLocaleString([], { month: "short", day: "numeric", hour: "2-digit", minute: "2-digit" });
  }

  function escapeHtml(s) {
    return String(s ?? "").replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;");
  }

  function shortPath(p) {
    if (!p || p.length <= 36) return p || "";
    const parts = p.split(/[\\/]/).filter(Boolean);
    return parts.length >= 3 ? `...\\${parts.slice(-3).join("\\")}` : "..." + p.slice(-33);
  }

  const TABS = ["home", "versions", "coop", "settings"];

  document.addEventListener("keydown", e => {
    if (e.key === "F11") {
      e.preventDefault();
      post("windowControl", { action: "maximize" });
      return;
    }
    const activeTag = document.activeElement?.tagName;
    if (activeTag === "INPUT" || activeTag === "TEXTAREA") {
      if (e.key === "Escape" || e.key === "Enter") document.activeElement.blur();
      return;
    }
    if (state.modal && e.key === "Escape") {
      window.SilkAudio.back();
      els.modalBackdrop.classList.add("hidden");
      state.modal = null;
      return;
    }
    if (e.key === "Escape" && state.tab !== "home") {
      window.SilkAudio.back();
      state.tab = "home";
      render();
    } else if (e.key === "PageDown" || (e.ctrlKey && e.key === "Tab")) {
      e.preventDefault();
      state.tab = TABS[(TABS.indexOf(state.tab) + 1) % TABS.length];
      window.SilkAudio.pane();
      render();
    } else if (e.key === "PageUp") {
      e.preventDefault();
      state.tab = TABS[(TABS.indexOf(state.tab) - 1 + TABS.length) % TABS.length];
      window.SilkAudio.pane();
      render();
    }
  });

  // Controller navigation (LB/RB or Up/Down switches tabs; B returns Home)
  let prevPad = { up: false, down: false, lb: false, rb: false, b: false };
  function pollGamepad() {
    const pads = navigator.getGamepads ? navigator.getGamepads() : [];
    const pad = Array.from(pads).find(p => p && p.connected);
    if (pad) {
      const cur = {
        up: !!pad.buttons[12]?.pressed,
        down: !!pad.buttons[13]?.pressed,
        lb: !!pad.buttons[4]?.pressed,
        rb: !!pad.buttons[5]?.pressed,
        b: !!pad.buttons[1]?.pressed
      };
      if ((cur.up && !prevPad.up) || (cur.lb && !prevPad.lb)) {
        state.tab = TABS[(TABS.indexOf(state.tab) - 1 + TABS.length) % TABS.length];
        window.SilkAudio.pane();
        render();
      } else if ((cur.down && !prevPad.down) || (cur.rb && !prevPad.rb)) {
        state.tab = TABS[(TABS.indexOf(state.tab) + 1) % TABS.length];
        window.SilkAudio.pane();
        render();
      } else if (cur.b && !prevPad.b && state.tab !== "home") {
        window.SilkAudio.back();
        state.tab = "home";
        render();
      }
      prevPad = cur;
    }
    requestAnimationFrame(pollGamepad);
  }
  requestAnimationFrame(pollGamepad);

  render();
  post("init");
})();
