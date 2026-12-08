(() => {
  const post = (action, extra = {}) => {
    if (window.chrome && window.chrome.webview) {
      window.chrome.webview.postMessage({ action, ...extra });
    }
  };

  let snapshot = null;
  let selectedGameId = null;

  const $ = id => document.getElementById(id);

  function fmtBytes(b) {
    if (!b || b <= 0) return '—';
    if (b >= 1073741824) return (b / 1073741824).toFixed(2) + ' GB';
    if (b >= 1048576) return (b / 1048576).toFixed(1) + ' MB';
    if (b >= 1024) return (b / 1024).toFixed(0) + ' KB';
    return b + ' B';
  }

  function renderSidebar() {
    const list = $('gameList');
    list.innerHTML = '';
    const games = snapshot?.catalog?.games || [];
    for (const g of games) {
      const st = snapshot.states?.[g.id] || {};
      const item = document.createElement('div');
      item.className = 'game-item' + (g.id === selectedGameId ? ' active' : '');
      item.onclick = () => { selectedGameId = g.id; renderAll(); };

      const initials = (g.title || 'PD').split(' ').map(w => w[0]).join('').slice(0, 2).toUpperCase();
      let statusLabel = 'Em breve';
      let statusClass = '';
      if (g.status === 'available') {
        switch (st.state) {
          case 'ready': statusLabel = `Pronto · v${st.installedVersion || ''}`; statusClass = 'ready'; break;
          case 'update_available': statusLabel = `Atualizar · ${fmtBytes(st.deltaDownloadBytes)}`; statusClass = 'update'; break;
          case 'downloading': statusLabel = `Baixando ${Math.round(st.progressPercent || 0)}%`; statusClass = 'update'; break;
          case 'verifying': statusLabel = 'Verificando...'; statusClass = 'update'; break;
          case 'playing': statusLabel = 'Jogando agora'; statusClass = 'ready'; break;
          default: statusLabel = 'Disponível para instalar';
        }
      }

      item.innerHTML = `
        <div class="game-icon" style="background:linear-gradient(135deg,${g.accentColor || '#28E0FF'},${g.secondaryColor || '#FFB830'})">${initials}</div>
        <div class="game-item-info">
          <div class="game-item-title">${g.title}</div>
          <div class="game-item-status ${statusClass}">${statusLabel}</div>
        </div>
      `;
      list.appendChild(item);
    }
  }

  function renderSelectedGame() {
    const games = snapshot?.catalog?.games || [];
    const game = games.find(g => g.id === selectedGameId) || games[0];
    if (!game) return;
    selectedGameId = game.id;

    const st = snapshot.states?.[game.id] || {};
    document.documentElement.style.setProperty('--accent', game.accentColor || '#28E0FF');
    document.documentElement.style.setProperty('--accent-2', game.secondaryColor || '#FFB830');

    $('heroBadge').textContent = game.badge || (game.status === 'available' ? 'DISPONÍVEL' : 'EM BREVE');
    $('heroGenre').textContent = game.genre || '';
    $('heroTitle').textContent = game.title || '';
    $('heroSubtitle').textContent = game.subtitle || '';
    $('heroTagline').textContent = game.tagline || '';

    $('installedVer').textContent = st.installedVersion ? `v${st.installedVersion}` : 'Não instalado';
    $('remoteVer').textContent = st.remoteVersion ? `v${st.remoteVersion}` : (game.status === 'available' ? 'Aguardando build' : 'Em breve');
    $('totalSize').textContent = fmtBytes(st.totalGameBytes);
    $('deltaSize').textContent = st.state === 'ready' ? '0 MB (Atualizado)' : fmtBytes(st.deltaDownloadBytes);

    $('changelogVersion').textContent = st.remoteVersion ? `Notas da Versão v${st.remoteVersion}` : 'Notas da Atualização';
    $('changelogDate').textContent = st.releasedAt ? new Date(st.releasedAt).toLocaleString('pt-BR') : '';
    $('changelogBody').textContent = st.changelog || 'As notas da versão aparecerão automaticamente assim que um build for publicado no GitHub Releases.';

    const req = game.minRequirements || {};
    $('reqList').innerHTML = `
      <li><strong>Sistema:</strong> ${req.os || 'Windows 10/11 64-bit'}</li>
      <li><strong>Processador:</strong> ${req.cpu || '—'}</li>
      <li><strong>Memória:</strong> ${req.ram || '—'}</li>
      <li><strong>Placa de Vídeo:</strong> ${req.gpu || '—'}</li>
      <li><strong>Armazenamento:</strong> ${req.storage || '—'}</li>
    `;

    $('installPathBox').textContent = st.installDir || '—';

    // Barra de progresso & status
    $('statusText').textContent = st.statusText || '';
    $('progressFill').style.width = `${Math.max(0, Math.min(100, st.progressPercent || 0))}%`;
    $('speedText').textContent = st.speedBytesPerSec > 0
      ? `${fmtBytes(st.speedBytesPerSec)}/s · ${Math.round(st.progressPercent || 0)}%`
      : (st.state === 'downloading' || st.state === 'verifying' ? `${Math.round(st.progressPercent || 0)}%` : '');

    if (st.errorMessage) {
      $('errorText').textContent = st.errorMessage;
      $('errorText').classList.remove('hidden');
    } else {
      $('errorText').classList.add('hidden');
    }

    // Botão principal + pausar
    const btn = $('primaryActionBtn');
    const cancelBtn = $('cancelBtn');
    btn.classList.remove('update-mode');
    btn.disabled = false;
    cancelBtn.classList.add('hidden');

    if (game.status !== 'available' || st.state === 'coming_soon') {
      btn.textContent = 'EM BREVE';
      btn.disabled = true;
    } else if (st.state === 'ready') {
      btn.textContent = '▶  JOGAR';
      btn.onclick = () => post('play', { gameId: game.id });
    } else if (st.state === 'playing') {
      btn.textContent = 'EM EXECUÇÃO...';
      btn.disabled = true;
    } else if (st.state === 'update_available') {
      btn.textContent = `ATUALIZAR (${fmtBytes(st.deltaDownloadBytes)})`;
      btn.classList.add('update-mode');
      btn.onclick = () => post('installOrUpdate', { gameId: game.id });
    } else if (st.state === 'downloading' || st.state === 'verifying') {
      btn.textContent = st.state === 'verifying' ? 'VERIFICANDO...' : 'ATUALIZANDO...';
      btn.disabled = true;
      cancelBtn.classList.remove('hidden');
      cancelBtn.onclick = () => post('cancel', { gameId: game.id });
    } else {
      btn.textContent = 'INSTALAR';
      btn.onclick = () => post('installOrUpdate', { gameId: game.id });
    }

    const isAvailable = game.status === 'available';
    $('changeFolderBtn').disabled = !isAvailable;
    $('openFolderBtn').disabled = !isAvailable;
    $('repairBtn').disabled = !isAvailable;
    $('uninstallBtn').disabled = !isAvailable;
  }

  function renderPortalHeader() {
    $('portalVersionLabel').textContent = `Portal v${snapshot?.portalVersion || '1.0.0'} · Delta SHA-256`;
    if (snapshot?.remotePortalUpdateUrl) {
      $('portalUpdateText').textContent = `Nova versão do Portal disponível (${snapshot.remotePortalUpdateVersion})!`;
      $('portalUpdateBanner').classList.remove('hidden');
      $('portalUpdateBtn').onclick = () => post('openUrl', { url: snapshot.remotePortalUpdateUrl });
    } else {
      $('portalUpdateBanner').classList.add('hidden');
    }
  }

  function renderAll() {
    if (!snapshot) return;
    renderPortalHeader();
    renderSidebar();
    renderSelectedGame();
  }

  // Abas
  document.querySelectorAll('.tab-btn').forEach(btn => {
    btn.addEventListener('click', () => {
      document.querySelectorAll('.tab-btn').forEach(b => b.classList.remove('active'));
      document.querySelectorAll('.tab-panel').forEach(p => p.classList.remove('active'));
      btn.classList.add('active');
      $('tab-' + btn.dataset.tab).classList.add('active');
    });
  });

  $('refreshBtn').onclick = () => post('refresh');
  $('openFolderBtn').onclick = () => post('openFolder', { gameId: selectedGameId });
  $('changeFolderBtn').onclick = () => post('changeFolder', { gameId: selectedGameId });
  $('repairBtn').onclick = () => post('repair', { gameId: selectedGameId });
  $('uninstallBtn').onclick = () => post('uninstall', { gameId: selectedGameId });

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
        renderSidebar();
        if (msg.payload.gameId === selectedGameId) renderSelectedGame();
      }
    });
  }

  post('ready');
})();
