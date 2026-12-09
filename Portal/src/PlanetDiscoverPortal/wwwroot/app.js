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

    // Botão principal + caixa de progresso (1º Atualizar Portal; 2º Atualizar/Instalar/Jogar o Game)
    const btn = $('primaryActionBtn');
    const progBox = $('deltaProgressBox');
    const cancelBtn = $('cancelBtn');
    btn.classList.remove('update-mode', 'portal-update-mode');
    btn.disabled = false;
    progBox.classList.add('hidden');
    cancelBtn.classList.add('hidden');

    const pu = snapshot?.portalUpdate || null;
    const portalUpdateNeeded = Boolean(
      pu?.available ||
      snapshot?.remotePortalUpdateUrl ||
      pu?.state === 'downloading' ||
      pu?.state === 'installing'
    );

    if (portalUpdateNeeded) {
      const puState = pu?.state || 'available';
      const puVer = pu?.remoteVersion || snapshot?.remotePortalUpdateVersion || '';
      const puTotal = pu?.totalBytes || 0;
      const puDown = pu?.downloadedBytes || 0;
      const puPct = Math.round(pu?.progressPercent || 0);

      btn.classList.add('portal-update-mode');

      if (puState === 'downloading') {
        btn.textContent = `ATUALIZANDO PORTAL ${puPct}%`;
        btn.disabled = true;
        progBox.classList.remove('hidden');
        cancelBtn.classList.remove('hidden');
        cancelBtn.textContent = 'Cancelar';
        cancelBtn.onclick = () => post('cancelPortalUpdate');
      } else if (puState === 'installing') {
        btn.textContent = 'INSTALANDO PORTAL...';
        btn.disabled = true;
        progBox.classList.remove('hidden');
      } else {
        btn.textContent = puTotal > 0
          ? `⬆ ATUALIZAR PORTAL (${fmtBytes(puTotal)})`
          : '⬆ ATUALIZAR PORTAL';
        btn.onclick = () => post('updatePortal');
      }

      $('statusText').textContent = pu?.statusText || 'Baixando atualização do Portal...';
      $('progressFill').style.width = `${Math.max(0, Math.min(100, pu?.progressPercent || 0))}%`;
      if (pu?.speedBytesPerSec > 0) {
        $('speedText').textContent = `${fmtBytes(pu.speedBytesPerSec)}/s · ${fmtEta(pu.etaSeconds)} · ${puPct}%`;
      } else if (puState === 'downloading') {
        $('speedText').textContent = `calculando tempo... · ${puPct}%`;
      } else {
        $('speedText').textContent = `${puPct}%`;
      }
      $('deltaHintText').textContent = puTotal > 0
        ? `Portal: ${fmtBytes(puDown)} / ${fmtBytes(puTotal)}`
        : 'Atualização oficial do Portal Planet Discover';

      if (puState === 'downloading' || puState === 'installing') {
        $('inlineStatusHint').textContent = '';
      } else if (st.state === 'update_available' && st.remoteVersion) {
        $('inlineStatusHint').textContent =
          `1º Atualize o Portal${puVer ? ` (${puVer})` : ''} — depois a atualização do jogo v${st.remoteVersion} será liberada aqui.`;
      } else {
        $('inlineStatusHint').textContent =
          pu?.statusText || `1º Atualize o Portal${puVer ? ` (${puVer})` : ''} para continuar.`;
      }

      if (pu?.errorMessage) {
        $('errorText').textContent = pu.errorMessage;
        $('errorText').classList.remove('hidden');
      } else {
        $('errorText').classList.add('hidden');
      }
    } else {
      cancelBtn.textContent = 'Pausar';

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
      } else if (msg.type === 'portalUpdate' && snapshot) {
        snapshot.portalUpdate = msg.payload;
        if (!msg.payload?.available) {
          snapshot.remotePortalUpdateUrl = null;
          snapshot.remotePortalUpdateVersion = null;
        }
        renderSelectedGame();
      } else if (msg.type === 'gameState' && snapshot) {
        snapshot.states = snapshot.states || {};
        snapshot.states[msg.payload.gameId] = msg.payload;
        renderFavoritesDock();
        if (msg.payload.gameId === selectedGameId) renderSelectedGame();
      }
    });
  }

  post('ready');
})();
