(() => {
  const post = (action, extra = {}) => {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage({ action, ...extra });
    }
  };

  const GAME_ART = {
    'planet-discover': { bg: 'assets/bg_planet_discover.png', logo: 'assets/logo_planet_discover.png' },
    'chronicles-vael-mora': { bg: 'assets/bg_vael_mora.png', logo: null },
    'cosmos-fleet-command': { bg: 'assets/bg_cosmos_fleet.png', logo: null }
  };

  const NEWS_SLIDES = [
    {
      img: 'assets/news_cosmos_ships.png',
      title: 'Espaço 3D & 26 Planetas no Cosmos',
      desc: 'Pilote a Nave Base, enfrente esquadrões inimigos orbitais e colonize mundos com a Nave Gota.'
    },
    {
      img: 'assets/news_khardun_phase2.png',
      title: 'Khar-Dûn Fase 2: Decals & Terreno Orgânico',
      desc: 'Novas texturas em degradê suave, sulcos de impacto da nave, pegadas e 420+ props em clusters.'
    },
    {
      img: 'assets/bg_vael_mora.png',
      title: 'Atualizações Delta SHA-256 no Portal',
      desc: 'Baixe apenas os blocos modificados em cada patch — rápido, seguro e automático.'
    }
  ];

  let snapshot = null;
  let selectedGameId = null;
  let newsIndex = 0;

  const $ = id => document.getElementById(id);

  function fmtBytes(b) {
    if (!b || b <= 0) return '—';
    if (b >= 1073741824) return (b / 1073741824).toFixed(2) + ' GB';
    if (b >= 1048576) return (b / 1048576).toFixed(1) + ' MB';
    if (b >= 1024) return (b / 1024).toFixed(0) + ' KB';
    return b + ' B';
  }

  function fmtEta(sec) {
    if (sec === undefined || sec === null || sec < 0 || !isFinite(sec)) return 'calculando tempo...';
    const s = Math.max(1, Math.round(sec));
    if (s < 60) return `~${s}s restantes`;
    const m = Math.floor(s / 60);
    const remS = s % 60;
    if (m < 60) return `~${m}m ${remS < 10 ? '0' : ''}${remS}s restantes`;
    const h = Math.floor(m / 60);
    const remM = m % 60;
    return `~${h}h ${remM < 10 ? '0' : ''}${remM}m restantes`;
  }

  function renderFavoritesDock() {
    const list = $('favoritesList');
    list.innerHTML = '';
    const games = snapshot?.catalog?.games || [];
    for (const g of games) {
      const st = snapshot.states?.[g.id] || {};
      const btn = document.createElement('button');
      btn.className = 'dock-game-btn' + (g.id === selectedGameId ? ' active' : '');
      btn.title = g.title;
      btn.style.background = `linear-gradient(135deg, ${g.accentColor || '#28E0FF'}, ${g.secondaryColor || '#FFB830'})`;
      btn.onclick = () => { selectedGameId = g.id; renderAll(); };

      const initials = (g.title || 'PD').split(' ').map(w => w[0]).join('').slice(0, 2).toUpperCase();
      let markHtml = '';
      if (g.status === 'available') {
        if (st.state === 'ready' || st.state === 'playing') {
          markHtml = '<span class="dock-dl-mark ready">✓</span>';
        } else if (st.state === 'update_available') {
          markHtml = '<span class="dock-dl-mark update">⬆</span>';
        } else {
          markHtml = '<span class="dock-dl-mark">⬇</span>';
        }
      } else {
        markHtml = '<span class="dock-dl-mark">◷</span>';
      }

      btn.innerHTML = `<span>${initials}</span>${markHtml}`;
      list.appendChild(btn);
    }
  }

  function renderSelectedGame() {
    const games = snapshot?.catalog?.games || [];
    const game = games.find(g => g.id === selectedGameId) || games[0];
    if (!game) return;
    selectedGameId = game.id;

    const st = snapshot.states?.[game.id] || {};
    const art = GAME_ART[game.id] || GAME_ART['planet-discover'];

    document.documentElement.style.setProperty('--accent', game.accentColor || '#38F2D6');
    document.documentElement.style.setProperty('--accent-2', game.secondaryColor || '#FFB830');
    $('stageBg').style.backgroundImage = `url('${art.bg}')`;

    if (art.logo) {
      $('gameLogoImg').src = art.logo;
      $('gameLogoImg').classList.remove('hidden');
      $('gameLogoFallback').classList.add('hidden');
    } else {
      $('gameLogoImg').classList.add('hidden');
      $('gameLogoFallback').textContent = game.title;
      $('gameLogoFallback').classList.remove('hidden');
    }
    $('gameSubtitleLine').textContent = (game.subtitle || game.genre || '').toUpperCase();

    const verTxt = st.installedVersion
      ? `${game.title} v${st.installedVersion}`
      : (st.remoteVersion ? `${game.title} v${st.remoteVersion}` : game.title);
    $('versionBadge').textContent = `${verTxt} ▾`;

    // Botão principal + caixa de progresso delta
    const btn = $('primaryActionBtn');
    const progBox = $('deltaProgressBox');
    const cancelBtn = $('cancelBtn');
    btn.classList.remove('update-mode');
    btn.disabled = false;
    progBox.classList.add('hidden');
    cancelBtn.classList.add('hidden');

    if (game.status !== 'available' || st.state === 'coming_soon') {
      btn.textContent = 'EM BREVE';
      btn.disabled = true;
    } else if (st.state === 'ready') {
      btn.textContent = 'JOGAR';
      btn.onclick = () => post('play', { gameId: game.id });
    } else if (st.state === 'playing') {
      btn.textContent = 'EM EXECUÇÃO...';
      btn.disabled = true;
    } else if (st.state === 'update_available') {
      const remaining = Math.max(0, (st.deltaDownloadBytes || 0) - (st.resumedBytes || 0));
      btn.textContent = st.hasResumeData
        ? `CONTINUAR (${fmtBytes(remaining)})`
        : `ATUALIZAR (${fmtBytes(st.deltaDownloadBytes)})`;
      btn.classList.add('update-mode');
      btn.onclick = () => post('installOrUpdate', { gameId: game.id });
    } else if (st.state === 'downloading' || st.state === 'verifying') {
      btn.textContent = st.state === 'verifying' ? 'VERIFICANDO...' : `ATUALIZANDO ${Math.round(st.progressPercent || 0)}%`;
      btn.disabled = true;
      progBox.classList.remove('hidden');
      cancelBtn.classList.remove('hidden');
      cancelBtn.onclick = () => post('cancel', { gameId: game.id });
    } else {
      const remaining = Math.max(0, (st.deltaDownloadBytes || 0) - (st.resumedBytes || 0));
      btn.textContent = st.hasResumeData
        ? `CONTINUAR (${fmtBytes(remaining)})`
        : (st.remoteVersion ? `INSTALAR (${fmtBytes(st.deltaDownloadBytes)})` : 'INSTALAR');
      if (st.hasResumeData) btn.classList.add('update-mode');
      btn.onclick = () => post('installOrUpdate', { gameId: game.id });
    }

    $('statusText').textContent = st.statusText || '';
    $('progressFill').style.width = `${Math.max(0, Math.min(100, st.progressPercent || 0))}%`;
    const pctRounded = Math.round(st.progressPercent || 0);
    if (st.speedBytesPerSec > 0) {
      const etaLabel = fmtEta(st.etaSeconds);
      $('speedText').textContent = `${fmtBytes(st.speedBytesPerSec)}/s · ${etaLabel} · ${pctRounded}%`;
    } else if (st.state === 'downloading') {
      $('speedText').textContent = `calculando tempo... · ${pctRounded}%`;
    } else {
      $('speedText').textContent = `${pctRounded}%`;
    }
    $('deltaHintText').textContent = st.deltaDownloadBytes > 0
      ? `Delta: ${fmtBytes(st.downloadedBytes)} / ${fmtBytes(st.deltaDownloadBytes)}`
      : 'Atualização Delta SHA-256';

    $('inlineStatusHint').textContent = (st.state === 'downloading' || st.state === 'verifying') ? '' : (st.statusText || '');

    if (st.errorMessage) {
      $('errorText').textContent = st.errorMessage;
      $('errorText').classList.remove('hidden');
    } else {
      $('errorText').classList.add('hidden');
    }

    // Drawer de detalhes
    $('changelogVersion').textContent = st.remoteVersion ? `Patch Notes — v${st.remoteVersion}` : 'Patch Notes';
    $('changelogDate').textContent = st.releasedAt ? new Date(st.releasedAt).toLocaleString('pt-BR') : '';
    $('changelogBody').textContent = st.changelog || 'As notas da atualização aparecerão aqui assim que o build for publicado no GitHub Releases.';
    $('installPathBox').textContent = st.installDir || '—';
    $('drawerInstalledVer').textContent = st.installedVersion ? `v${st.installedVersion}` : 'Não instalado';
    $('drawerRemoteVer').textContent = st.remoteVersion ? `v${st.remoteVersion}` : '—';
    $('drawerTotalSize').textContent = fmtBytes(st.totalGameBytes);
    $('drawerDeltaSize').textContent = st.state === 'ready' ? '0 MB (Atualizado)' : fmtBytes(st.deltaDownloadBytes);

    const req = game.minRequirements || {};
    $('reqList').innerHTML = `
      <li><strong>Sistema:</strong> ${req.os || 'Windows 10/11 64-bit'}</li>
      <li><strong>Processador:</strong> ${req.cpu || '—'}</li>
      <li><strong>Memória:</strong> ${req.ram || '—'}</li>
      <li><strong>Placa de Vídeo:</strong> ${req.gpu || '—'}</li>
      <li><strong>Armazenamento:</strong> ${req.storage || '—'}</li>
    `;
  }

  function renderPortalUpdate() {
    const pill = $('portalUpdatePill');
    const banner = $('portalUpdateBanner');
    const upd = snapshot?.portalUpdate || null;
    const state = upd?.state || 'idle';
    const remoteVer = upd?.remoteVersion || snapshot?.remotePortalUpdateVersion || '';
    const dlUrl = upd?.downloadUrl || snapshot?.remotePortalUpdateUrl || '';

    if (state === 'downloading' || state === 'installing' || state === 'error') {
      pill.classList.add('hidden');
      banner.classList.remove('hidden');
      banner.classList.toggle('is-error', state === 'error');

      const pct = Math.max(0, Math.min(100, Math.round(upd.progressPercent || 0)));
      $('portalUpdTitle').textContent = upd.statusText || (remoteVer ? `Atualizando Portal para v${remoteVer}...` : 'Atualizando Portal...');
      $('portalUpdFill').style.width = `${pct}%`;

      if (state === 'downloading') {
        $('portalUpdSub').textContent = 'Seus jogos baixados e configurações serão mantidos intactos.';
        const spd = upd.speedBytesPerSec > 0 ? `${fmtBytes(upd.speedBytesPerSec)}/s · ` : '';
        $('portalUpdStats').textContent = `${spd}${pct}%`;
        $('portalUpdRetryBtn').classList.add('hidden');
        $('portalUpdManualBtn').classList.add('hidden');
        $('portalUpdCancelBtn').classList.remove('hidden');
        $('portalUpdCancelBtn').onclick = () => post('cancelPortalUpdate');
      } else if (state === 'installing') {
        $('portalUpdSub').textContent = 'Aplicando nova versão do Portal e reabrindo automaticamente (jogos preservados)...';
        $('portalUpdStats').textContent = 'Reiniciando...';
        $('portalUpdRetryBtn').classList.add('hidden');
        $('portalUpdManualBtn').classList.add('hidden');
        $('portalUpdCancelBtn').classList.add('hidden');
      } else {
        $('portalUpdSub').textContent = upd.errorMessage || 'Tente novamente ou baixe o instalador manualmente.';
        $('portalUpdStats').textContent = 'Erro';
        $('portalUpdRetryBtn').classList.remove('hidden');
        $('portalUpdRetryBtn').onclick = () => post('updatePortal');
        if (dlUrl) {
          $('portalUpdManualBtn').classList.remove('hidden');
          $('portalUpdManualBtn').onclick = () => post('openUrl', { url: dlUrl });
        } else {
          $('portalUpdManualBtn').classList.add('hidden');
        }
        $('portalUpdCancelBtn').classList.remove('hidden');
        $('portalUpdCancelBtn').onclick = () => banner.classList.add('hidden');
      }
      return;
    }

    banner.classList.add('hidden');
    if (state === 'available' || dlUrl) {
      pill.textContent = remoteVer ? `⬆ Atualizar Portal v${remoteVer}` : '⬆ Atualizar Portal';
      pill.classList.remove('hidden');
      pill.onclick = () => post('updatePortal');
    } else {
      pill.classList.add('hidden');
    }
  }

  function renderNewsCarousel() {
    const slide = NEWS_SLIDES[newsIndex % NEWS_SLIDES.length];
    $('newsImg').src = slide.img;
    $('newsTitle').textContent = slide.title;
    $('newsDesc').textContent = slide.desc;

    const dots = $('newsDots');
    dots.innerHTML = '';
    NEWS_SLIDES.forEach((_, idx) => {
      const d = document.createElement('div');
      d.className = 'news-dot' + (idx === newsIndex ? ' active' : '');
      d.onclick = () => { newsIndex = idx; renderNewsCarousel(); };
      dots.appendChild(d);
    });
  }

  function openDrawerTab(tabName) {
    $('detailsDrawer').classList.remove('hidden');
    document.querySelectorAll('.dtab').forEach(b => b.classList.toggle('active', b.dataset.dtab === tabName));
    document.querySelectorAll('.dpanel').forEach(p => p.classList.toggle('active', p.id === 'dtab-' + tabName));
  }

  function renderAll() {
    if (!snapshot) return;
    renderPortalUpdate();
    renderFavoritesDock();
    renderSelectedGame();
  }

  // Eventos UI
  $('refreshTopBtn').onclick = () => post('refresh');
  $('patchNotesBtn').onclick = () => openDrawerTab('changelog');
  $('settingsTopBtn').onclick = () => openDrawerTab('requirements');
  $('openDrawerFromSub').onclick = () => openDrawerTab('requirements');
  $('toggleDetailsBtn').onclick = () => $('detailsDrawer').classList.toggle('hidden');
  $('closeDrawerBtn').onclick = () => $('detailsDrawer').classList.add('hidden');
  $('newsCard').onclick = () => openDrawerTab('changelog');
  $('storeBtn').onclick = () => openDrawerTab('delta');
  $('promoCard1').onclick = () => openDrawerTab('delta');
  $('promoCard2').onclick = () => openDrawerTab('changelog');

  $('gameGearBtn').onclick = e => {
    e.stopPropagation();
    $('gameGearMenu').classList.toggle('hidden');
  };
  document.addEventListener('click', () => $('gameGearMenu').classList.add('hidden'));

  const bindGameAction = (id, action) => {
    const el = $(id);
    if (el) el.onclick = () => post(action, { gameId: selectedGameId });
  };
  bindGameAction('menuRepairBtn', 'repair');
  bindGameAction('menuOpenFolderBtn', 'openFolder');
  bindGameAction('menuChangeFolderBtn', 'changeFolder');
  bindGameAction('menuUninstallBtn', 'uninstall');
  bindGameAction('drawerRepairBtn', 'repair');
  bindGameAction('drawerOpenFolderBtn', 'openFolder');
  bindGameAction('drawerChangeFolderBtn', 'changeFolder');
  bindGameAction('drawerUninstallBtn', 'uninstall');

  document.querySelectorAll('.dtab').forEach(b => {
    b.onclick = () => openDrawerTab(b.dataset.dtab);
  });

  renderNewsCarousel();
  setInterval(() => {
    newsIndex = (newsIndex + 1) % NEWS_SLIDES.length;
    renderNewsCarousel();
  }, 6500);

  if (window.chrome && window.chrome.webview) {
    window.chrome.webview.addEventListener('message', evt => {
      const msg = evt.data;
      if (!msg) return;
      if (msg.type === 'snapshot') {
        snapshot = msg.payload;
        if (!selectedGameId && snapshot.catalog?.games?.length) {
          selectedGameId = snapshot.catalog.games[0].id;
        }
        renderAll();
      } else if (msg.type === 'gameState' && snapshot) {
        snapshot.states = snapshot.states || {};
        snapshot.states[msg.payload.gameId] = msg.payload;
        renderFavoritesDock();
        if (msg.payload.gameId === selectedGameId) renderSelectedGame();
      } else if (msg.type === 'portalUpdate') {
        snapshot = snapshot || {};
        snapshot.portalUpdate = msg.payload;
        if (msg.payload?.remoteVersion) snapshot.remotePortalUpdateVersion = msg.payload.remoteVersion;
        if (msg.payload?.downloadUrl) snapshot.remotePortalUpdateUrl = msg.payload.downloadUrl;
        renderPortalUpdate();
      }
    });
  }

  post('ready');
})();
