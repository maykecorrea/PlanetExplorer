(() => {
  const isWebView = !!(window.chrome && window.chrome.webview);
  const post = (action, extra = {}) => {
    if (isWebView) {
      window.chrome.webview.postMessage({ action, ...extra });
    }
  };

  const $ = id => document.getElementById(id);

  // =========================================================================
  // PREFERÊNCIAS LOCAIS DO PORTAL & MICRO-ÁUDIO OPCIONAL (-18 dB, < 120ms)
  // =========================================================================
  const PREFS_KEY = 'pd_portal_prefs_v2';
  const defaultPrefs = {
    language: 'pt-BR',
    bandwidth: '0',
    bgVideo: true,
    uiAudio: true,
    minimizeOnPlay: true,
    autoStart: false,
    sovereigns: 0,
    minerals: 0,
    organic: 0,
    currency: 'USD',
    universe: 'Selecionar um Universo'
  };
  let prefs = { ...defaultPrefs };
  try {
    const raw = localStorage.getItem(PREFS_KEY);
    if (raw) prefs = { ...defaultPrefs, ...JSON.parse(raw) };
  } catch { }
  const savePrefs = () => {
    try { localStorage.setItem(PREFS_KEY, JSON.stringify(prefs)); } catch { }
  };

  let audioCtx = null;
  function getAudioCtx() {
    if (!prefs.uiAudio) return null;
    if (!audioCtx) {
      const Ctx = window.AudioContext || window.webkitAudioContext;
      if (Ctx) audioCtx = new Ctx();
    }
    if (audioCtx && audioCtx.state === 'suspended') audioCtx.resume().catch(() => {});
    return audioCtx;
  }

  function playUiSfx(kind) {
    const ctx = getAudioCtx();
    if (!ctx) return;
    const now = ctx.currentTime;
    try {
      if (kind === 'hover') {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = 'triangle';
        osc.frequency.setValueAtTime(1480, now);
        osc.frequency.exponentialRampToValueAtTime(1920, now + 0.045);
        gain.gain.setValueAtTime(0.025, now);
        gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.055);
        osc.connect(gain).connect(ctx.destination);
        osc.start(now);
        osc.stop(now + 0.06);
      } else if (kind === 'play') {
        // Acorde grave ressonante com cauda curta de cristal
        [146.83, 220.0, 587.33].forEach((freq, i) => {
          const osc = ctx.createOscillator();
          const gain = ctx.createGain();
          osc.type = i === 2 ? 'sine' : 'triangle';
          osc.frequency.setValueAtTime(freq, now);
          gain.gain.setValueAtTime(i === 2 ? 0.04 : 0.055, now);
          gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.24);
          osc.connect(gain).connect(ctx.destination);
          osc.start(now);
          osc.stop(now + 0.26);
        });
      } else if (kind === 'notify') {
        const osc = ctx.createOscillator();
        const gain = ctx.createGain();
        osc.type = 'sine';
        osc.frequency.setValueAtTime(1046.5, now);
        osc.frequency.exponentialRampToValueAtTime(1567.98, now + 0.09);
        gain.gain.setValueAtTime(0.04, now);
        gain.gain.exponentialRampToValueAtTime(0.0001, now + 0.14);
        osc.connect(gain).connect(ctx.destination);
        osc.start(now);
        osc.stop(now + 0.15);
      }
    } catch { }
  }

  let toastTimer = null;
  function showToast(msg) {
    const el = $('portalToast');
    if (!el) return;
    el.textContent = msg;
    el.classList.remove('hidden');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => el.classList.add('hidden'), 3200);
  }

  // =========================================================================
  // ARTES, SLIDES EDITORIAIS & CONTEÚDO DO UNIVERSO
  // =========================================================================
  const GAME_ART = {
    'planet-discover': {
      bg: 'assets/bg_planet_discover.png',
      logo: 'assets/logo_planet_discover.png',
      thumb: 'assets/icon_game_pd.png',
      slotClass: ''
    },
    'chronicles-vael-mora': {
      bg: 'assets/art_vael_mora.jpg',
      logo: null,
      thumb: 'assets/icon_game_vael.jpg',
      slotClass: 'slot-violet'
    },
    'cosmos-fleet-command': {
      bg: 'assets/art_khardun.jpg',
      logo: null,
      thumb: 'assets/icon_game_fire.jpg',
      slotClass: 'slot-amber'
    }
  };

  const EDITORIAL_SLIDES = [
    {
      img: 'assets/art_vael_mora.jpg',
      title: 'FASE 2: COSMOS — O DESPERTAR DE VAEL-MORA',
      desc: 'Explore os 26 planetas e enfrente os guardiões do tempo.',
      cta: 'Acessar Codex',
      action: () => openTopTab('codex')
    },
    {
      img: 'assets/art_cosmic_map.jpg',
      title: 'ESPAÇO 3D — PILOTE A NAVE PRINCIPAL',
      desc: 'Enfrente esquadrões orbitais e colonize mundos com a Nave Gota.',
      cta: 'Ver Trailer',
      action: () => openTopTab('videos')
    },
    {
      img: 'assets/art_khardun.jpg',
      title: 'KHAR-DÛN — A QUEDA DOS CRISTAIS DO TEMPO',
      desc: 'Domine as 22 Classes Arcanas e forje armas lendárias +11 com o Anão de Koor.',
      cta: 'Ler Notas',
      action: () => expandBelowFold(true)
    }
  ];

  // Fallback snapshot caso aberto fora do WebView2 (preview em navegador)
  const PREVIEW_SNAPSHOT = {
    portalVersion: '1.0.0',
    remotePortalUpdateUrl: null,
    catalog: {
      portalName: 'Portal Éter Partido — Planets Discover',
      games: [
        {
          id: 'planet-discover',
          title: 'Planets Discover',
          subtitle: 'Crônicas do Éter Partido',
          status: 'available',
          genre: 'RPG de Ação · Sci-Fi · Aventura',
          minRequirements: {
            os: 'Windows 10 / 11 (64-bit)',
            cpu: 'Intel Core i5 / Ryzen 5',
            ram: '8 GB RAM',
            gpu: 'DirectX 11 / 12 (4 GB VRAM)',
            storage: '6 GB disponíveis'
          }
        },
        {
          id: 'chronicles-vael-mora',
          title: 'Cristais do Éter',
          subtitle: 'Crônicas de Vael-Mora',
          status: 'coming_soon',
          genre: 'Aventura · Sobrevivência'
        },
        {
          id: 'cosmos-fleet-command',
          title: 'Crônicas de Fogo',
          subtitle: 'Cosmos Fleet Command',
          status: 'coming_soon',
          genre: 'Estratégia Espacial · Sci-Fi'
        }
      ]
    },
    states: {
      'planet-discover': {
        gameId: 'planet-discover',
        state: 'ready',
        installedVersion: '0.1.39',
        remoteVersion: '0.1.39',
        progressPercent: 100,
        totalGameBytes: 1850000000,
        deltaDownloadBytes: 0,
        installDir: 'C:\\Users\\Jogador\\AppData\\Local\\PlanetDiscoverPortal\\Games\\PlanetDiscover',
        statusText: 'Pronto para jogar',
        changelog: '• Nave Principal 3D reconstruída com malha limpa e orientação Unity corrigida\n• Espaço 3D com 26 planetas PBR 2K e combate orbital\n• Fase 2 Vael-Mora com Boss Vael — O Mestre do Tempo\n• Portal Éter Partido redesenhado sem moldura nativa'
      },
      'chronicles-vael-mora': { gameId: 'chronicles-vael-mora', state: 'coming_soon', statusText: 'Em breve no Portal Éter Partido' },
      'cosmos-fleet-command': { gameId: 'cosmos-fleet-command', state: 'coming_soon', statusText: 'Em breve no Portal Éter Partido' }
    }
  };

  let snapshot = isWebView ? null : PREVIEW_SNAPSHOT;
  const pendingGameStates = {};
  let selectedGameId = 'planet-discover';
  let activeTopView = 'home';
  let activeSubFilter = 'all';
  let viewHistory = ['home'];
  let historyCursor = 0;
  let isGameRunning = false;

  // =========================================================================
  // FORMATADORES
  // =========================================================================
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
    if (s < 60) return `~${s}s`;
    const m = Math.floor(s / 60);
    const remS = s % 60;
    if (m < 60) return `~${m}m ${remS < 10 ? '0' : ''}${remS}s`;
    const h = Math.floor(m / 60);
    const remM = m % 60;
    return `~${h}h ${remM < 10 ? '0' : ''}${remM}m`;
  }

  function fmtNumber(n) {
    return (Number(n) || 0).toLocaleString('pt-BR');
  }

  function normalizeTitle(rawTitle) {
    if (!rawTitle) return 'Planets Discover';
    return rawTitle.replace(/\bPlanet Discover\b/g, 'Planets Discover');
  }

  // =========================================================================
  // CARTEIRA TRIPLA (SOBERANOS · MINERAIS · MATÉRIA ORGÂNICA) & LOJA AAA
  // =========================================================================
  const STORE_SECTION_META = {
    sovereigns: {
      title: 'SOBERANOS IMPERIAIS',
      sub: 'Moeda oficial do Império · Pacotes a partir de US$ 1.00 com bônus até +60%',
      icon: 'assets/store/icon_sovereign.png',
    },
    minerals: {
      title: 'MINERAIS CÓSMICOS',
      sub: 'Cristais prismáticos para construções em Terra Nova, naves e forja · A partir de US$ 1.00',
      icon: 'assets/store/icon_minerals.png',
    },
    organic: {
      title: 'MATÉRIA ORGÂNICA',
      sub: 'Biomassa bioluminescente para Biodomo, alquimia e receitas · A partir de US$ 1.00',
      icon: 'assets/store/icon_organic.png',
    },
    bundles: {
      title: 'COMBOS SUPREMOS',
      sub: 'Soberanos + Minerais + Matéria Orgânica juntos com até 54% de economia real',
      icon: 'assets/store/icon_sovereign.png',
    },
  };

  let activeStoreCategory = 'all';
  let selectedStoreSku = null;
  let selectedStoreQty = 1;
  let selectedPayMethod = 'card';

  function getStoreCatalog() {
    return window.PD_STORE_CATALOG || { usdToBrlEstimate: 5.65, resources: {}, tiers: {}, categories: [], packages: [] };
  }

  function formatUsd(amount) {
    return `US$ ${Number(amount || 0).toFixed(2)}`;
  }

  function formatBrl(usdAmount) {
    const rate = getStoreCatalog().usdToBrlEstimate || 5.65;
    const brl = Number(usdAmount || 0) * rate;
    return `R$ ${brl.toFixed(2).replace('.', ',')}`;
  }

  function formatStorePricePrimary(usdAmount) {
    return prefs.currency === 'BRL' ? formatBrl(usdAmount) : formatUsd(usdAmount);
  }

  function formatStorePriceSecondary(usdAmount) {
    return prefs.currency === 'BRL' ? formatUsd(usdAmount) : `≈ ${formatBrl(usdAmount)}`;
  }

  function syncWalletUi() {
    const live = window.PDPortalAccount?.getEffectiveWallet ? window.PDPortalAccount.getEffectiveWallet() : null;
    const sob = live ? live.sovereigns : prefs.sovereigns;
    const min = live ? live.minerals : prefs.minerals;
    const org = live ? live.organic : prefs.organic;
    if ($('sovereignsBalance')) $('sovereignsBalance').textContent = fmtNumber(sob);
    if ($('modalWalletBalance')) $('modalWalletBalance').textContent = fmtNumber(sob);
    if ($('modalMineralsBalance')) $('modalMineralsBalance').textContent = fmtNumber(min);
    if ($('modalOrganicBalance')) $('modalOrganicBalance').textContent = fmtNumber(org);
  }

  function syncCurrencyButtons() {
    document.querySelectorAll('.currency-opt').forEach(btn => {
      btn.classList.toggle('active', btn.dataset.currency === prefs.currency);
    });
  }

  function buildGrantsHtml(grants, multiplier = 1) {
    const resMeta = getStoreCatalog().resources || {};
    const parts = [];
    for (const key of ['sovereigns', 'minerals', 'organic']) {
      const qty = Math.round((grants?.[key] || 0) * multiplier);
      if (qty <= 0) continue;
      const meta = resMeta[key] || { label: key, icon: '' };
      parts.push(`
        <span class="grant-chip grant-chip--${key}">
          <img src="${meta.icon}" alt="${meta.label}" />
          <span>+${fmtNumber(qty)} ${meta.label}</span>
        </span>
      `);
    }
    return parts.join('');
  }

  function buildPackCardHtml(pack) {
    const cat = getStoreCatalog();
    const tierInfo = cat.tiers[pack.tier] || cat.tiers.rare;
    const isSel = selectedStoreSku === pack.sku;
    const ribbonHtml = pack.ribbon
      ? `<span class="pack-ribbon pack-ribbon--${pack.ribbonStyle || 'gold'}">${pack.ribbon}</span>`
      : '';
    const compareHtml = pack.compareUsd
      ? `<span class="store-compare-price">${formatStorePricePrimary(pack.compareUsd)}</span>`
      : '';
    const bonusMicro = pack.bonusLabel
      ? `<span class="pack-bonus-micro">${pack.bonusLabel}</span>`
      : `<span class="pack-bonus-micro">${pack.breakdown || ''}</span>`;

    return `
      <article class="store-pack-card store-pack-card--${pack.tier}${isSel ? ' is-selected' : ''}" data-sku="${pack.sku}" tabindex="0">
        ${ribbonHtml}
        <div class="pack-art-stage pack-art-stage--${pack.tier}">
          <div class="pack-art-window">
            <img src="${pack.image}" alt="${pack.name}" class="pack-art-img" loading="lazy" />
            <div class="pack-art-sheen" aria-hidden="true"></div>
          </div>
          <img src="${tierInfo.frame}" alt="" class="pack-frame-overlay" aria-hidden="true" />
        </div>
        <div class="pack-card-body">
          <div class="pack-meta-row">
            <span class="tier-pill tier-pill--${pack.tier}">${tierInfo.label}</span>
            ${bonusMicro}
          </div>
          <h4 class="pack-title">${pack.name}</h4>
          <p class="pack-desc">${pack.subtitle}</p>
          <div class="pack-grants-list">${buildGrantsHtml(pack.grants, 1)}</div>
          <div class="pack-card-foot">
            <div class="pack-price-meta">
              ${compareHtml}
              <span class="pack-price-usd-small">${formatStorePriceSecondary(pack.priceUsd)}</span>
            </div>
            <button type="button" class="store-op-btn" data-buy-sku="${pack.sku}">
              <span class="store-op-btn-txt">${formatStorePricePrimary(pack.priceUsd)}</span>
            </button>
          </div>
        </div>
      </article>
    `;
  }

  function renderStoreTabs() {
    const host = $('storeCategoryTabs');
    if (!host) return;
    const cat = getStoreCatalog();
    const counts = { all: cat.packages.length };
    for (const p of cat.packages) counts[p.category] = (counts[p.category] || 0) + 1;

    host.innerHTML = cat.categories.map(c => {
      const ico = c.iconImg
        ? `<img src="${c.iconImg}" alt="" class="store-cat-tab-ico" />`
        : `<span>${c.icon || '✦'}</span>`;
      const active = activeStoreCategory === c.id ? ' active' : '';
      return `
        <button type="button" class="store-cat-tab${active}" data-store-tab="${c.id}">
          ${ico}
          <span>${c.label}</span>
          <span class="store-cat-count">${counts[c.id] || 0}</span>
        </button>
      `;
    }).join('');

    host.querySelectorAll('[data-store-tab]').forEach(btn => {
      btn.onclick = () => {
        activeStoreCategory = btn.dataset.storeTab;
        renderStoreTabs();
        renderStoreCatalog();
        if ($('storeScrollArea')) $('storeScrollArea').scrollTop = 0;
        playUiSfx('hover');
      };
    });
  }

  function renderStoreHeroSpotlight() {
    const host = $('storeHeroSpotlight');
    if (!host) return;
    const cat = getStoreCatalog();
    const showHero = activeStoreCategory === 'all' || activeStoreCategory === 'bundles';
    const featured = cat.packages.find(p => p.featured);
    if (!showHero || !featured) {
      host.innerHTML = '';
      return;
    }
    const tierInfo = cat.tiers[featured.tier] || cat.tiers.mythic;
    const isSel = selectedStoreSku === featured.sku;
    const perksHtml = (featured.perks || []).map(pk => `<span class="store-perk-tag">✦ ${pk}</span>`).join('');

    host.innerHTML = `
      <article class="store-hero-card${isSel ? ' is-selected' : ''}" data-sku="${featured.sku}" tabindex="0">
        <div class="pack-art-stage pack-art-stage--${featured.tier}">
          <div class="pack-art-window">
            <img src="${featured.image}" alt="${featured.name}" class="pack-art-img" />
            <div class="pack-art-sheen" aria-hidden="true"></div>
          </div>
          <img src="${tierInfo.frame}" alt="" class="pack-frame-overlay" aria-hidden="true" />
        </div>
        <div class="store-hero-info">
          <div class="store-hero-badges">
            <span class="pack-ribbon pack-ribbon--mythic" style="position:static;">${featured.ribbon}</span>
            <span class="tier-pill tier-pill--mythic">${tierInfo.label}</span>
          </div>
          <h3>${featured.name}</h3>
          <p>${featured.subtitle}</p>
          <div class="pack-grants-list">${buildGrantsHtml(featured.grants, 1)}</div>
          <div class="store-hero-perks">${perksHtml}</div>
          <div class="store-hero-footer">
            <div class="store-hero-price-stack">
              <span class="store-compare-price">Valor avulso ${formatStorePricePrimary(featured.compareUsd)}</span>
              <span class="store-hero-price-main">${formatStorePricePrimary(featured.priceUsd)}</span>
              <span class="store-price-sub-brl">${formatStorePriceSecondary(featured.priceUsd)} · Economia de 54%</span>
            </div>
            <button type="button" class="store-op-btn store-op-btn--lg" data-buy-sku="${featured.sku}">
              <span class="store-op-btn-txt">SELECIONAR EDIÇÃO SUPREMA</span>
            </button>
          </div>
        </div>
      </article>
    `;

    host.querySelectorAll('[data-sku]').forEach(el => {
      el.onclick = () => selectStorePack(el.dataset.sku);
    });
    host.querySelectorAll('[data-buy-sku]').forEach(btn => {
      btn.onclick = e => { e.stopPropagation(); selectStorePack(btn.dataset.buySku); };
    });
  }

  function renderStoreCatalog() {
    renderStoreHeroSpotlight();
    const root = $('storeCatalogRoot');
    if (!root) return;
    const cat = getStoreCatalog();
    const order = activeStoreCategory === 'all'
      ? ['sovereigns', 'minerals', 'organic', 'bundles']
      : [activeStoreCategory];

    root.innerHTML = order.map(catId => {
      const items = cat.packages.filter(p => p.category === catId);
      if (!items.length) return '';
      const meta = STORE_SECTION_META[catId] || { title: catId, sub: '', icon: '' };
      return `
        <section class="store-section" data-section="${catId}">
          <div class="store-section-head">
            <div class="store-section-title-wrap">
              ${meta.icon ? `<img src="${meta.icon}" alt="" class="store-section-icon" />` : ''}
              <div>
                <h3>${meta.title}</h3>
                <div class="store-section-sub">${meta.sub}</div>
              </div>
            </div>
          </div>
          <div class="store-packs-grid">
            ${items.map(buildPackCardHtml).join('')}
          </div>
        </section>
      `;
    }).join('');

    root.querySelectorAll('.store-pack-card').forEach(card => {
      card.onclick = () => selectStorePack(card.dataset.sku);
      card.onkeydown = e => {
        if (e.key === 'Enter' || e.key === ' ') {
          e.preventDefault();
          selectStorePack(card.dataset.sku);
        }
      };
    });
    root.querySelectorAll('[data-buy-sku]').forEach(btn => {
      btn.onclick = e => {
        e.stopPropagation();
        selectStorePack(btn.dataset.buySku);
      };
    });
  }

  function renderCheckoutDrawer() {
    const drawer = $('storeCheckoutDrawer');
    if (!drawer) return;
    const cat = getStoreCatalog();
    const pack = cat.packages.find(p => p.sku === selectedStoreSku);
    if (!pack) {
      drawer.classList.add('hidden');
      return;
    }
    const tierInfo = cat.tiers[pack.tier] || cat.tiers.rare;
    const totalUsd = pack.priceUsd * selectedStoreQty;

    $('checkoutPackImg').src = pack.image;
    $('checkoutPackImg').alt = pack.name;
    const tierEl = $('checkoutPackTier');
    tierEl.className = `tier-pill tier-pill--${pack.tier}`;
    tierEl.textContent = tierInfo.label;
    $('checkoutPackName').textContent = pack.name;
    $('checkoutPackGrants').innerHTML = buildGrantsHtml(pack.grants, selectedStoreQty);
    $('checkoutQtyVal').textContent = String(selectedStoreQty);
    $('checkoutTotalPrimary').textContent = formatStorePricePrimary(totalUsd);
    $('checkoutTotalSecondary').textContent = formatStorePriceSecondary(totalUsd);

    document.querySelectorAll('[data-pay-method]').forEach(btn => {
      btn.classList.toggle('active', btn.dataset.payMethod === selectedPayMethod);
    });

    drawer.classList.remove('hidden');
  }

  function selectStorePack(sku) {
    const cat = getStoreCatalog();
    const pack = cat.packages.find(p => p.sku === sku);
    if (!pack) return;
    if (selectedStoreSku !== sku) {
      selectedStoreSku = sku;
      selectedStoreQty = 1;
    }
    renderStoreCatalog();
    renderCheckoutDrawer();
    playUiSfx('hover');
  }

  function clearSelectedStorePack() {
    selectedStoreSku = null;
    selectedStoreQty = 1;
    renderStoreCatalog();
    renderCheckoutDrawer();
  }

  function submitStoreCheckout() {
    const cat = getStoreCatalog();
    const pack = cat.packages.find(p => p.sku === selectedStoreSku);
    if (!pack) return;
    const totalUsdCents = Math.round(pack.priceUsdCents * selectedStoreQty);
    const grants = {
      sovereigns: (pack.grants.sovereigns || 0) * selectedStoreQty,
      minerals: (pack.grants.minerals || 0) * selectedStoreQty,
      organic: (pack.grants.organic || 0) * selectedStoreQty,
    };

    if (window.PDPortalAccount?.submitAuthenticatedCheckout) {
      window.PDPortalAccount.submitAuthenticatedCheckout(
        {
          sku: pack.sku,
          packName: pack.name,
          quantity: selectedStoreQty,
          paymentMethod: selectedPayMethod,
          currency: prefs.currency,
          totalUsdCents,
          grants,
        },
        {
          onCompleted: () => {
            clearSelectedStorePack();
            syncWalletUi();
          },
        }
      );
      return;
    }

    post('storeCheckout', {
      sku: pack.sku,
      packName: pack.name,
      quantity: selectedStoreQty,
      paymentMethod: selectedPayMethod,
      currency: prefs.currency,
      totalUsdCents,
      grants,
    });
    playUiSfx('play');
  }

  function openStoreModal(initialCategory = 'all', preselectSku = null) {
    const validCats = new Set(['all', 'sovereigns', 'minerals', 'organic', 'bundles']);
    activeStoreCategory = validCats.has(initialCategory) ? initialCategory : 'all';
    selectedStoreSku = preselectSku || null;
    selectedStoreQty = 1;
    syncWalletUi();
    syncCurrencyButtons();
    renderStoreTabs();
    renderStoreCatalog();
    renderCheckoutDrawer();
    $('storeModalBackdrop').classList.remove('hidden');
    if ($('storeScrollArea')) $('storeScrollArea').scrollTop = 0;
    playUiSfx('hover');
  }

  // =========================================================================
  // RENDERIZAÇÃO: SIDEBAR FAVORITOS + HERO + MATRIZ 5 ESTADOS DO JOGAR
  // =========================================================================
  function renderFavoritesDock() {
    const list = $('favoritesList');
    list.innerHTML = '';
    const games = snapshot?.catalog?.games || [];
    for (const g of games) {
      if (activeSubFilter === 'favorites' && g.status !== 'available' && g.id !== selectedGameId) continue;
      const st = snapshot.states?.[g.id] || {};
      const art = GAME_ART[g.id] || GAME_ART['planet-discover'];

      const btn = document.createElement('button');
      btn.className = `dock-game-btn ${art.slotClass || ''}` + (g.id === selectedGameId ? ' active' : '');
      btn.title = normalizeTitle(g.title);
      btn.onclick = () => {
        selectedGameId = g.id;
        openTopTab('home', false);
        renderAll();
        playUiSfx('hover');
      };

      let markHtml = '';
      if (g.status === 'available') {
        if (st.state === 'ready' || st.state === 'playing') {
          markHtml = '<span class="dock-status-badge ready">✓</span>';
        } else if (st.state === 'update_available') {
          markHtml = '<span class="dock-status-badge update">⬆</span>';
        } else {
          markHtml = '<span class="dock-status-badge">⬇</span>';
        }
      } else {
        markHtml = '<span class="dock-status-badge">◷</span>';
      }

      btn.innerHTML = `<img src="${art.thumb}" alt="${normalizeTitle(g.title)}" class="dock-game-thumb" />${markHtml}`;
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
    const displayTitle = normalizeTitle(game.title);

    $('stageBgLayer').style.backgroundImage = `url('${art.bg}')`;

    const taglineEl = document.querySelector('.hero-tagline');
    if (art.logo) {
      $('gameLogoImg').src = art.logo;
      $('gameLogoImg').alt = displayTitle;
      $('gameLogoImg').classList.remove('hidden');
      $('gameLogoFallback').classList.add('hidden');
      if (taglineEl) taglineEl.classList.add('hidden');
    } else {
      $('gameLogoImg').classList.add('hidden');
      $('gameLogoFallback').textContent = displayTitle.toUpperCase();
      $('gameLogoFallback').classList.remove('hidden');
      if (taglineEl) taglineEl.classList.remove('hidden');
    }
    $('gameSubtitleLine').textContent = (game.subtitle || game.genre || '').toUpperCase();

    const verNum = st.installedVersion || st.remoteVersion;
    $('versionBadge').textContent = verNum ? `${displayTitle} v${verNum}` : displayTitle;

    // Matriz de Estados do Botão Principal (ready, updating, verifying, running, offline/coming_soon)
    const btn = $('primaryActionBtn');
    const lbl = $('primaryActionLabel');
    const cancelBtn = $('cancelInlineBtn');
    const progBox = $('deltaProgressBox');
    const shieldRow = $('readyShieldRow');
    const statusHint = $('inlineStatusHint');
    const srvDot = $('serverStatusDot');
    const srvLabel = $('serverStatusLabel');

    btn.className = 'hero-play-btn';
    btn.disabled = false;
    cancelBtn.classList.add('hidden');
    progBox.classList.add('hidden');
    shieldRow.classList.remove('hidden', 'is-checking', 'is-warning');
    isGameRunning = false;

    const refreshBtnEl = $('refreshTopBtn');
    if (refreshBtnEl) refreshBtnEl.classList.toggle('spinning', !!st.isCheckingUpdate);

    const isOffline = st.state === 'offline' || (st.statusText && st.statusText.toLowerCase().includes('manutenção'));
    srvDot.className = 'dot-status ' + (isOffline ? 'offline' : 'online');
    srvLabel.textContent = isOffline ? 'Servidores: Manutenção' : 'Servidores: Online';

    const portalUpd = snapshot?.portalUpdate || null;
    const pState = portalUpd?.state || 'idle';
    const pRemoteVer = portalUpd?.remoteVersion || snapshot?.remotePortalUpdateVersion || '';
    // Nunca trava o botão principal de JOGAR / ATUALIZAR JOGO caso o auto-update do Portal falhe (pState === 'error').
    // Quando há erro no auto-update, ele fica restrito ao banner superior (com Tentar novamente / Fechar) e o jogador continua livre para jogar.
    const portalNeedsUpdate = (pState === 'available' || pState === 'downloading' || pState === 'installing');

    if (portalNeedsUpdate) {
      if (pState === 'downloading') {
        btn.classList.add('state-updating');
        lbl.textContent = 'ATUALIZANDO PORTAL...';
        btn.disabled = true;
        cancelBtn.classList.remove('hidden');
        cancelBtn.onclick = () => post('cancelPortalUpdate');
        progBox.classList.remove('hidden');
        shieldRow.classList.add('hidden');
        const pct = Math.max(0, Math.min(100, Math.round(portalUpd?.progressPercent || 0)));
        const spd = portalUpd?.speedBytesPerSec > 0 ? `${fmtBytes(portalUpd.speedBytesPerSec)}/s · ${pct}%` : `${pct}%`;
        $('statusText').textContent = portalUpd?.statusText || `Baixando Portal v${pRemoteVer}...`;
        $('speedText').textContent = spd;
        $('progressFill').style.width = `${Math.max(2, pct)}%`;
      } else if (pState === 'installing') {
        btn.classList.add('state-verifying');
        lbl.textContent = 'REINICIANDO PORTAL...';
        btn.disabled = true;
        progBox.classList.remove('hidden');
        shieldRow.classList.add('hidden');
        $('statusText').textContent = 'Aplicando nova versão do Portal e reabrindo...';
        $('speedText').textContent = '100%';
        $('progressFill').style.width = '100%';
      } else {
        btn.classList.add('state-update');
        lbl.textContent = pRemoteVer ? `ATUALIZAR PORTAL v${pRemoteVer}` : 'ATUALIZAR PORTAL';
        btn.onclick = () => {
          playUiSfx('play');
          post('updatePortal');
        };
        statusHint.textContent = '1º Atualize o Portal aqui · Depois a atualização do jogo será liberada';
      }
    } else if (isOffline) {
      btn.classList.add('state-offline');
      lbl.textContent = 'SERVIDORES EM MANUTENÇÃO';
      btn.disabled = true;
      statusHint.textContent = 'Você pode continuar navegando no Codex, Vídeos e Loja.';
    } else if (game.status !== 'available' || st.state === 'coming_soon') {
      btn.classList.add('state-offline');
      lbl.textContent = 'EM BREVE';
      btn.disabled = true;
      statusHint.textContent = 'Expansão do universo Éter Partido em desenvolvimento';
    } else if (st.state === 'ready') {
      btn.classList.add('state-ready');
      lbl.textContent = 'JOGAR';
      btn.onclick = () => {
        playUiSfx('play');
        post('play', { gameId: game.id, minimizeOnPlay: !!prefs.minimizeOnPlay });
      };
      if (st.isCheckingUpdate) {
        shieldRow.classList.add('is-checking');
        statusHint.textContent = 'Verificando atualizações...';
        shieldRow.title = 'Consultando servidor oficial de atualizações...';
      } else if (st.updateCheckFailed) {
        shieldRow.classList.add('is-warning');
        statusHint.textContent = st.statusText || 'Sem conexão para verificar atualizações — clique em ↻';
        shieldRow.title = st.statusText || 'Falha ao consultar atualizações no GitHub Releases';
      } else {
        statusHint.textContent = 'Pronto para jogar';
        shieldRow.title = `Versão ${st.installedVersion || 'atual'} validada com integridade Delta SHA-256`;
      }
    } else if (st.state === 'playing') {
      isGameRunning = true;
      btn.classList.add('state-running');
      lbl.textContent = 'JOGANDO';
      btn.disabled = true;
      statusHint.textContent = `${displayTitle} está em execução`;
    } else if (st.state === 'verifying') {
      btn.classList.add('state-verifying');
      lbl.textContent = 'VERIFICANDO...';
      btn.disabled = true;
      cancelBtn.classList.remove('hidden');
      cancelBtn.onclick = () => post('cancel', { gameId: game.id });
      progBox.classList.remove('hidden');
      shieldRow.classList.add('hidden');
      const pct = Math.max(0, Math.min(100, Math.round(st.progressPercent || 0)));
      $('statusText').textContent = st.statusText || `Validando integridade dos arquivos (${pct}%)`;
      $('speedText').textContent = `${pct}%`;
      $('progressFill').style.width = `${Math.max(2, Math.min(100, pct))}%`;
    } else if (st.state === 'downloading') {
      btn.classList.add('state-updating');
      lbl.textContent = 'PAUSAR';
      btn.onclick = () => post('cancel', { gameId: game.id });
      cancelBtn.classList.remove('hidden');
      cancelBtn.onclick = () => post('cancel', { gameId: game.id });
      progBox.classList.remove('hidden');
      shieldRow.classList.add('hidden');
      const pct = Math.round(st.progressPercent || 0);
      const rawStatus = st.statusText || 'Baixando atualização';
      $('statusText').textContent = rawStatus.includes('%') ? rawStatus : `${rawStatus} · ${pct}%`;
      let spd;
      if (st.speedBytesPerSec > 0) {
        spd = `${fmtBytes(st.speedBytesPerSec)}/s · ${fmtEta(st.etaSeconds)}`;
      } else if (pct >= 90 || rawStatus.includes('Aplicando')) {
        spd = 'Aplicando arquivos...';
      } else if (rawStatus.includes('Validando') || rawStatus.includes('Reparando')) {
        spd = `${pct}%`;
      } else {
        spd = 'calculando velocidade...';
      }
      $('speedText').textContent = spd;
      $('progressFill').style.width = `${Math.max(1, Math.min(100, st.progressPercent || 0))}%`;
    } else if (st.state === 'update_available') {
      const remaining = Math.max(0, (st.deltaDownloadBytes || 0) - (st.resumedBytes || 0));
      btn.classList.add('state-update');
      lbl.textContent = st.hasResumeData
        ? (remaining > 0 ? `CONTINUAR (${fmtBytes(remaining)})` : 'APLICAR ATUALIZAÇÃO')
        : `ATUALIZAR (${fmtBytes(st.deltaDownloadBytes)})`;
      btn.onclick = () => {
        playUiSfx('play');
        post('installOrUpdate', { gameId: game.id });
      };
      statusHint.textContent = st.hasResumeData
        ? `${fmtBytes(st.resumedBytes)} já salvos — retoma de onde parou`
        : `Atualização v${st.remoteVersion || ''} pronta para baixar`;
    } else {
      const remaining = Math.max(0, (st.deltaDownloadBytes || 0) - (st.resumedBytes || 0));
      btn.classList.add('state-ready');
      if (st.hasResumeData) {
        lbl.textContent = remaining > 0 ? `CONTINUAR (${fmtBytes(remaining)})` : 'CONTINUAR';
      } else if (st.state === 'error' && st.installedVersion) {
        lbl.textContent = 'TENTAR NOVAMENTE';
      } else {
        lbl.textContent = st.remoteVersion ? `INSTALAR (${fmtBytes(st.deltaDownloadBytes)})` : 'INSTALAR';
      }
      btn.onclick = () => {
        playUiSfx('play');
        post('installOrUpdate', { gameId: game.id });
      };
      statusHint.textContent = st.statusText || 'Pronto para instalar';
    }

    if (st.errorMessage) {
      $('errorText').textContent = st.errorMessage;
      $('errorText').classList.remove('hidden');
    } else {
      $('errorText').classList.add('hidden');
    }

    // Abaixo da Dobra & Configurações
    $('changelogVersion').textContent = st.remoteVersion ? `Notas da Atualização — v${st.remoteVersion}` : 'Notas da Atualização';
    $('changelogDate').textContent = st.releasedAt ? new Date(st.releasedAt).toLocaleDateString('pt-BR') : '';
    $('changelogBody').textContent = st.changelog || 'As notas oficiais da versão aparecerão aqui assim que o build for publicado.';
    $('installPathBox').textContent = st.installDir || '—';
    $('settingsInstallPath').textContent = st.installDir || '—';
    $('drawerInstalledVer').textContent = st.installedVersion ? `v${st.installedVersion}` : 'Não instalado';
    $('drawerRemoteVer').textContent = st.remoteVersion ? `v${st.remoteVersion}` : '—';
    $('drawerTotalSize').textContent = fmtBytes(st.totalGameBytes);
    $('drawerDeltaSize').textContent = st.state === 'ready' ? '0 MB (Atualizado)' : fmtBytes(st.deltaDownloadBytes);
    const pVerText = `Portal v${snapshot?.portalVersion || '1.0.0'}`;
    $('portalVersionFoot').textContent = `Portal Éter Partido v${snapshot?.portalVersion || '1.0.0'}`;
    if ($('portalVerChip')) $('portalVerChip').textContent = pVerText;

    const req = game.minRequirements || {};
    $('reqList').innerHTML = `
      <li><strong>Sistema:</strong> ${req.os || 'Windows 10 / 11 (64-bit)'}</li>
      <li><strong>Processador:</strong> ${req.cpu || 'Intel Core i5 / Ryzen 5'}</li>
      <li><strong>Memória:</strong> ${req.ram || '8 GB RAM'} · <strong>GPU:</strong> ${req.gpu || 'DX11/12 (4 GB)'}</li>
    `;

    syncBigPlay();
    syncTheaterProgress();
    syncBackgroundVideo();
  }

  function renderPortalUpdate() {
    const pill = $('portalUpdatePill');
    const banner = $('portalUpdateBanner');
    const upd = snapshot?.portalUpdate || null;
    const state = upd?.state || 'idle';
    const remoteVer = upd?.remoteVersion || snapshot?.remotePortalUpdateVersion || '';
    const dlUrl = upd?.downloadUrl || snapshot?.remotePortalUpdateUrl || '';

    // Atualização do Portal agora aparece diretamente no botão principal do jogo (1º Portal -> 2º Jogo)
    pill.classList.add('hidden');

    if (state === 'checking' || state === 'downloading' || state === 'installing' || state === 'error') {
      banner.classList.remove('hidden');
      banner.classList.toggle('is-error', state === 'error');

      const pct = Math.max(0, Math.min(100, Math.round(upd.progressPercent || 0)));
      $('portalUpdTitle').textContent = upd.statusText || (remoteVer ? `Atualizando Portal para v${remoteVer}...` : 'Atualizando Portal...');
      $('portalUpdFill').style.width = state === 'checking' ? '18%' : `${pct}%`;

      if (state === 'checking') {
        $('portalUpdSub').textContent = 'Validando integridade dos servidores de atualização...';
        $('portalUpdStats').textContent = 'Verificando...';
        $('portalUpdRetryBtn').classList.add('hidden');
        $('portalUpdManualBtn').classList.add('hidden');
        $('portalUpdCancelBtn').classList.add('hidden');
      } else if (state === 'downloading') {
        $('portalUpdSub').textContent = 'Seus jogos baixados e configurações serão mantidos intactos.';
        const spd = upd.speedBytesPerSec > 0 ? `${fmtBytes(upd.speedBytesPerSec)}/s · ` : '';
        $('portalUpdStats').textContent = `${spd}${pct}%`;
        $('portalUpdRetryBtn').classList.add('hidden');
        $('portalUpdManualBtn').classList.add('hidden');
        $('portalUpdCancelBtn').textContent = 'Cancelar';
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
        $('portalUpdCancelBtn').textContent = 'Fechar';
        $('portalUpdCancelBtn').classList.remove('hidden');
        $('portalUpdCancelBtn').onclick = () => {
          banner.classList.add('hidden');
          post('dismissPortalUpdate');
        };
      }
      return;
    }

    banner.classList.add('hidden');
  }

  function renderAll() {
    if (!snapshot) return;
    renderPortalUpdate();
    renderFavoritesDock();
    renderSelectedGame();
  }

  // =========================================================================
  // CARROSSEL EDITORIAL COM TIMER 7s QUE PAUSA NO HOVER
  // =========================================================================
  let slideIdx = 0;
  let slideElapsed = 0;
  let slidePaused = false;
  const SLIDE_DURATION = 7000;
  let lastTick = performance.now();

  function renderEditorialSlide() {
    const s = EDITORIAL_SLIDES[slideIdx % EDITORIAL_SLIDES.length];
    $('newsImg').src = s.img;
    $('newsTitle').textContent = s.title;
    $('newsDesc').textContent = s.desc;
    $('newsCtaPill').textContent = `${s.cta} →`;
    $('newsCtaPill').onclick = e => { e.stopPropagation(); s.action(); };
    $('newsCard').onclick = () => s.action();

    const dots = $('newsDots');
    dots.innerHTML = '';
    EDITORIAL_SLIDES.forEach((_, i) => {
      const dot = document.createElement('div');
      dot.className = 'news-dot' + (i === slideIdx ? ' active' : '');
      dot.innerHTML = '<div class="news-dot-fill"></div>';
      dot.onclick = () => {
        slideIdx = i;
        slideElapsed = 0;
        renderEditorialSlide();
      };
      dots.appendChild(dot);
    });
  }

  function tickCarousel(now) {
    const dt = Math.min(100, now - lastTick);
    lastTick = now;
    if (!slidePaused && !document.hidden && activeTopView === 'home') {
      slideElapsed += dt;
      if (slideElapsed >= SLIDE_DURATION) {
        slideElapsed = 0;
        slideIdx = (slideIdx + 1) % EDITORIAL_SLIDES.length;
        renderEditorialSlide();
      }
      const activeFill = document.querySelector('.news-dot.active .news-dot-fill');
      if (activeFill) {
        activeFill.style.width = `${Math.min(100, (slideElapsed / SLIDE_DURATION) * 100)}%`;
      }
    }
    requestAnimationFrame(tickCarousel);
  }

  $('newsCarousel').addEventListener('mouseenter', () => { slidePaused = true; });
  $('newsCarousel').addEventListener('mouseleave', () => { slidePaused = false; });

  // =========================================================================
  // NAVEGAÇÃO SUPERIOR (INÍCIO / JOGOS / CODEX / VÍDEOS / BÔNUS) + HISTÓRICO
  // =========================================================================
  function openTopTab(view, pushHistory = true) {
    activeTopView = view;
    if (pushHistory && viewHistory[historyCursor] !== view) {
      viewHistory = viewHistory.slice(0, historyCursor + 1);
      viewHistory.push(view);
      historyCursor = viewHistory.length - 1;
    }
    $('forwardBtn').disabled = historyCursor >= viewHistory.length - 1;

    document.querySelectorAll('.nav-link').forEach(b => b.classList.toggle('active', b.dataset.view === view));

    const overlay = $('tabOverlayView');
    if (view === 'home') {
      overlay.classList.add('hidden');
      return;
    }

    const body = $('tabOverlayBody');
    const eyebrow = $('tabOverlayEyebrow');
    const title = $('tabOverlayTitle');
    overlay.classList.remove('hidden');

    if (view === 'games') {
      eyebrow.textContent = 'BIBLIOTECA DO UNIVERSO';
      title.textContent = 'JOGOS DO ÉTER PARTIDO';
      const games = snapshot?.catalog?.games || [];
      body.innerHTML = `<div class="tab-cards-grid">${games.map(g => {
        const art = GAME_ART[g.id] || GAME_ART['planet-discover'];
        const disp = normalizeTitle(g.title);
        return `
          <div class="overlay-item-card">
            <img src="${art.bg}" alt="${disp}" />
            <div class="overlay-item-body">
              <span class="bf-chip ${g.status === 'available' ? 'cyan' : 'gold'}">${g.status === 'available' ? 'DISPONÍVEL' : 'EM BREVE'}</span>
              <h3>${disp}</h3>
              <p>${g.tagline || g.subtitle || ''}</p>
              <button class="bf-action-btn" data-pick-game="${g.id}">Selecionar no Portal →</button>
            </div>
          </div>`;
      }).join('')}</div>`;
      body.querySelectorAll('[data-pick-game]').forEach(btn => {
        btn.onclick = () => {
          selectedGameId = btn.dataset.pickGame;
          openTopTab('home');
          renderAll();
        };
      });
    } else if (view === 'codex') {
      eyebrow.textContent = 'ARQUIVO GALÁCTICO · 26 PLANETAS';
      title.textContent = 'CODEX DO UNIVERSO';
      body.innerHTML = `
        <div class="tab-cards-grid">
          <div class="overlay-item-card">
            <img src="assets/news_khardun_phase2.png" alt="Khar-Dûn" />
            <div class="overlay-item-body">
              <span class="bf-chip cyan">ATO I · CONCLUÍDO</span>
              <h3>Khar-Dûn &amp; Cidade de Koor</h3>
              <p>O local da queda da Nave de Anu, o encontro com Valerius Korr, o puzzle dos 4 Pilares e o Colosso Caranguejo Cósmico.</p>
            </div>
          </div>
          <div class="overlay-item-card">
            <img src="assets/bg_vael_mora.png" alt="Vael-Mora" />
            <div class="overlay-item-body">
              <span class="bf-chip gold">ATO II · FASE 2 ATIVA</span>
              <h3>Vael-Mora — O Mestre do Tempo</h3>
              <p>Superfície temporal, Abismo Aquático e 4 chefes colossais culminando no confronto contra Vael.</p>
            </div>
          </div>
          <div class="overlay-item-card">
            <img src="assets/news_cosmos_ships.png" alt="Cosmos 3D" />
            <div class="overlay-item-body">
              <span class="bf-chip violet">26 MUNDOS · ESPAÇO 3D</span>
              <h3>Nave Principal &amp; Colonização</h3>
              <p>Voo espacial 6-DOF, combates orbitais contra esquadrões inimigos e colonização de mundos com a Nave Gota.</p>
            </div>
          </div>
        </div>`;
    } else if (view === 'videos') {
      eyebrow.textContent = 'CINEMÁTICAS & TRAILERS';
      title.textContent = 'VÍDEOS OFICIAIS';
      body.innerHTML = `
        <div class="tab-cards-grid">
          <div class="overlay-item-card">
            <img src="assets/bg_planet_discover.png" alt="Abertura" />
            <div class="overlay-item-body">
              <span class="bf-chip cyan">CINEMÁTICA 1080P</span>
              <h3>A Queda dos Cristais do Tempo</h3>
              <p>Prólogo cinematográfico oficial disponível em PT-BR e EN dentro do cliente Planets Discover.</p>
            </div>
          </div>
          <div class="overlay-item-card">
            <img src="assets/news_cosmos_ships.png" alt="Espaço 3D" />
            <div class="overlay-item-body">
              <span class="bf-chip gold">GAMEPLAY · FASE 2</span>
              <h3>Combate Orbital &amp; Nave Principal</h3>
              <p>Prévia do voo em 6 graus de liberdade pelo sistema solar com 26 mundos PBR 2K.</p>
            </div>
          </div>
        </div>`;
    } else if (view === 'bonus') {
      eyebrow.textContent = 'EVENTO ATIVO · FASE 2 COSMOS';
      title.textContent = 'BÔNUS & RECOMPENSAS DO PORTAL';
      body.innerHTML = `
        <div class="tab-cards-grid">
          <div class="overlay-item-card">
            <img src="assets/store/pack_combo_04_sovereign.jpg" alt="Domínio Supremo — Herdeiro de Anu" />
            <div class="overlay-item-body">
              <span class="bf-chip gold">👑 EDIÇÃO SUPREMA</span>
              <h3>Domínio Supremo — Herdeiro de Anu</h3>
              <p>Combo completo com Soberanos, Minerais Cósmicos, Matéria Orgânica e Título Fundador exclusivo.</p>
              <button class="bf-action-btn" id="bonusOpenStoreBtn">Abrir na Loja →</button>
            </div>
          </div>
          <div class="overlay-item-card">
            <img src="assets/store/pack_sob_05_sovereignty.jpg" alt="Soberanos & Recursos" />
            <div class="overlay-item-body">
              <span class="bf-chip cyan">A PARTIR DE US$ 1.00</span>
              <h3>Soberanos, Minerais &amp; Matéria Orgânica</h3>
              <p>Pacotes justos e progressivos com até +60% de bônus para evoluir sua frota e base em Terra Nova.</p>
              <button class="bf-action-btn" id="bonusOpenSovereignsBtn">Ver Pacotes →</button>
            </div>
          </div>
        </div>`;
      const bStore = $('bonusOpenStoreBtn');
      if (bStore) bStore.onclick = () => openStoreModal('bundles', 'combo_sovereign_80');
      const bSob = $('bonusOpenSovereignsBtn');
      if (bSob) bSob.onclick = () => openStoreModal('all');
    }
  }

  function expandBelowFold(forceOpen = null) {
    const bf = $('belowFoldSection');
    const btn = $('toggleDetailsBtn');
    const willOpen = forceOpen === null ? bf.classList.contains('hidden') : forceOpen;
    bf.classList.toggle('hidden', !willOpen);
    btn.setAttribute('aria-expanded', willOpen ? 'true' : 'false');
    if (willOpen) {
      openTopTab('home', false);
      setTimeout(() => bf.scrollIntoView({ behavior: 'smooth', block: 'start' }), 40);
    } else {
      $('homeMainArea').scrollTo({ top: 0, behavior: 'smooth' });
    }
  }

  // =========================================================================
  // VÍDEO DE ABERTURA 1080P EM 2º PLANO (PAUSA EM BACKGROUND / JOGANDO)
  // =========================================================================
  let theaterOpen = false; // modo teatro (vídeo em primeiro plano)
  const bgVideoEl = $('stageBgVideo');
  let bgVideoReady = false;

  function syncBackgroundVideo() {
    if (!bgVideoEl) return;
    const shouldShow = !!prefs.bgVideo && selectedGameId === 'planet-discover';
    const shouldPlay = shouldShow && !document.hidden && !isGameRunning && !theaterOpen;

    if (!shouldShow) {
      bgVideoEl.classList.remove('is-visible');
      if (!bgVideoEl.paused) bgVideoEl.pause();
      return;
    }

    if (bgVideoReady) {
      bgVideoEl.classList.add('is-visible');
    }

    if (shouldPlay) {
      if (bgVideoEl.paused) {
        const p = bgVideoEl.play();
        if (p && typeof p.catch === 'function') p.catch(() => {});
      }
    } else if (!bgVideoEl.paused) {
      bgVideoEl.pause();
    }
  }

  if (bgVideoEl) {
    bgVideoEl.muted = true;
    bgVideoEl.loop = true;
    bgVideoEl.playsInline = true;
    const markReady = () => {
      bgVideoReady = true;
      syncBackgroundVideo();
    };
    bgVideoEl.addEventListener('canplay', markReady);
    bgVideoEl.addEventListener('playing', markReady);
    bgVideoEl.addEventListener('error', () => {
      bgVideoReady = false;
      bgVideoEl.classList.remove('is-visible');
    });
    if (bgVideoEl.readyState >= 2) markReady();
  }

  document.addEventListener('visibilitychange', syncBackgroundVideo);

  // =========================================================================
  // MODO TEATRO: BOTÃO PLAY GRANDE → VÍDEO EM PRIMEIRO PLANO, COM SOM
  // (o download/verificação continua e aparece numa barra compacta no teatro)
  // =========================================================================
  const theaterEl = $('videoTheater');
  const tVid = $('theaterVideo');
  const bigPlayBtn = $('bigPlayBtn');
  // Abertura cinematográfica COM ÁUDIO (AAC), 720p — o fundo continua usando o loop silencioso
  const THEATER_SRC = 'assets/abertura_planet_discover_PTBR_720p.mp4';
  let theaterCloseTimer = 0;
  let tUserPaused = false;
  if (typeof prefs.theaterVolume !== 'number') prefs.theaterVolume = 0.8;
  prefs.theaterMuted = !!prefs.theaterMuted;

  const fmtClock = s => {
    if (!isFinite(s) || s < 0) s = 0;
    const m = Math.floor(s / 60);
    const sec = Math.floor(s % 60);
    return m + ':' + String(sec).padStart(2, '0');
  };
  const setRangeFill = (el, pct) => el.style.setProperty('--p', pct + '%');

  function syncBigPlay() {
    if (!bigPlayBtn) return;
    bigPlayBtn.classList.toggle('hidden', selectedGameId !== 'planet-discover' || theaterOpen);
  }

  function updateVolumeUi() {
    if (!tVid) return;
    const muted = prefs.theaterMuted || prefs.theaterVolume === 0;
    const vol = $('vtVol');
    vol.value = String(Math.round((muted ? 0 : prefs.theaterVolume) * 100));
    setRangeFill(vol, vol.value);
    const wave = muted
      ? '<path d="M10.5 6l4 4M14.5 6l-4 4" stroke="currentColor" stroke-width="1.5" stroke-linecap="round"/>'
      : '<path d="M10.6 5.6a3.6 3.6 0 0 1 0 4.8M12.3 3.9a6 6 0 0 1 0 8.2" stroke="currentColor" stroke-width="1.4" stroke-linecap="round"/>';
    $('vtMuteIcon').innerHTML = '<path d="M2 6v4h2.8L8.4 13V3L4.8 6H2Z" fill="currentColor"/>' + wave;
    $('vtMute').title = muted ? 'Ativar som (M)' : 'Mudo (M)';
    tVid.volume = prefs.theaterVolume;
    tVid.muted = prefs.theaterMuted;
  }

  function updatePlayUi() {
    const paused = tVid.paused;
    $('vtPlayIcon').innerHTML = paused
      ? '<path d="M4.5 2.8v10.4L13 8 4.5 2.8Z"/>'
      : '<rect x="3" y="2.5" width="3.2" height="11" rx="1"/><rect x="9.8" y="2.5" width="3.2" height="11" rx="1"/>';
    $('vtFrame').classList.toggle('is-paused', paused);
  }

  function syncTheaterProgress() {
    if (!theaterEl) return;
    if (isGameRunning && theaterOpen) { closeTheater(); return; }
    if (!theaterOpen) return;
    const busy = !$('deltaProgressBox').classList.contains('hidden');
    const dock = $('vtDock');
    const action = $('vtDockAction');
    const primary = $('primaryActionBtn');
    dock.classList.toggle('is-ready', !busy);
    if (busy) {
      const label = $('primaryActionLabel').textContent.trim();
      $('vtDockState').textContent = /VERIFIC/i.test(label) ? 'VERIFICANDO' : 'ATUALIZANDO';
      $('vtDockFill').style.width = $('progressFill').style.width || '0%';
      $('vtDockStatus').textContent = $('statusText').textContent;
      $('vtDockSpeed').textContent = $('speedText').textContent;
      action.classList.add('hidden');
    } else {
      $('vtDockState').textContent = 'PRONTO';
      $('vtDockFill').style.width = '100%';
      $('vtDockStatus').textContent = $('inlineStatusHint').textContent;
      $('vtDockSpeed').textContent = '';
      const usable = primary && !primary.disabled;
      action.textContent = primary ? primary.textContent.trim() : 'JOGAR';
      action.classList.toggle('hidden', !usable);
    }
  }

  function openTheater() {
    if (!theaterEl || theaterOpen || isGameRunning) return;
    playUiSfx('play');
    theaterOpen = true;
    tUserPaused = false;
    clearTimeout(theaterCloseTimer);
    theaterEl.classList.remove('hidden', 'is-mini');
    if (!tVid.getAttribute('src')) tVid.src = THEATER_SRC;
    try { tVid.currentTime = 0; } catch { } // sempre começa do início
    updateVolumeUi();
    const p = tVid.play();
    if (p && typeof p.catch === 'function') {
      p.catch(() => {
        // Política de autoplay recusou o som: toca mudo e deixa o jogador ativar no volume
        prefs.theaterMuted = true;
        updateVolumeUi();
        tVid.play().catch(() => {});
        showToast('Clique no ícone de volume para ativar o som.');
      });
    }
    requestAnimationFrame(() => theaterEl.classList.add('is-open'));
    syncBigPlay();
    syncBackgroundVideo();
    syncTheaterProgress();
    updatePlayUi();
    $('vtMiniIcon').setAttribute('d', 'M2.5 9.5h9');
    $('vtClose').focus({ preventScroll: true });
  }

  function closeTheater() {
    if (!theaterEl || !theaterOpen) return;
    theaterOpen = false;
    theaterEl.classList.remove('is-open');
    tVid.pause();
    theaterCloseTimer = setTimeout(() => {
      theaterEl.classList.add('hidden');
      theaterEl.classList.remove('is-mini');
      tVid.removeAttribute('src');
      tVid.load();
    }, 300);
    syncBigPlay();
    syncBackgroundVideo();
  }

  function toggleMini() {
    const mini = theaterEl.classList.toggle('is-mini');
    $('vtMini').title = mini ? 'Expandir vídeo' : 'Minimizar vídeo';
    $('vtMiniIcon').setAttribute('d', mini ? 'M3 3h8v8H3z' : 'M2.5 9.5h9');
  }

  function toggleTheaterPlay() {
    if (tVid.paused) { tUserPaused = false; tVid.play().catch(() => {}); }
    else { tUserPaused = true; tVid.pause(); }
  }

  if (theaterEl && tVid && bigPlayBtn) {
    bigPlayBtn.onclick = openTheater;
    $('vtClose').onclick = closeTheater;
    $('vtBackdrop').onclick = closeTheater;
    $('vtMini').onclick = toggleMini;
    $('vtPlay').onclick = toggleTheaterPlay;
    tVid.addEventListener('click', toggleTheaterPlay);
    tVid.addEventListener('play', updatePlayUi);
    tVid.addEventListener('pause', updatePlayUi);
    tVid.addEventListener('error', () => {
      if (!theaterOpen) return;
      showToast('Não foi possível carregar o vídeo.');
      closeTheater();
    });
    tVid.addEventListener('timeupdate', () => {
      const d = tVid.duration;
      const seek = $('vtSeek');
      if (isFinite(d) && d > 0 && document.activeElement !== seek) {
        seek.value = String(Math.round((tVid.currentTime / d) * 1000));
        setRangeFill(seek, (tVid.currentTime / d) * 100);
      }
      $('vtTime').textContent = fmtClock(tVid.currentTime);
    });
    $('vtSeek').addEventListener('input', e => {
      const d = tVid.duration;
      setRangeFill(e.target, e.target.value / 10);
      if (isFinite(d) && d > 0) tVid.currentTime = (e.target.value / 1000) * d;
    });
    $('vtVol').addEventListener('input', e => {
      prefs.theaterVolume = e.target.value / 100;
      prefs.theaterMuted = prefs.theaterVolume === 0;
      savePrefs();
      updateVolumeUi();
    });
    $('vtMute').onclick = () => {
      if (prefs.theaterMuted && prefs.theaterVolume === 0) prefs.theaterVolume = 0.6;
      prefs.theaterMuted = !prefs.theaterMuted;
      savePrefs();
      updateVolumeUi();
    };
    $('vtDockAction').onclick = () => {
      const primary = $('primaryActionBtn');
      closeTheater();
      if (primary && !primary.disabled) primary.click();
    };

    // Teclado (fase de captura: tem prioridade sobre o handler global de Esc/Enter)
    document.addEventListener('keydown', e => {
      if (!theaterOpen) return;
      const tag = (document.activeElement && document.activeElement.tagName) || '';
      const onControl = tag === 'INPUT' || tag === 'BUTTON';
      if (e.key === 'Escape') {
        e.preventDefault(); e.stopImmediatePropagation(); closeTheater();
      } else if (e.key === 'Enter' && !onControl) {
        e.preventDefault(); e.stopImmediatePropagation();
      } else if ((e.key === ' ' || e.key === 'k') && tag !== 'BUTTON') {
        e.preventDefault(); toggleTheaterPlay();
      } else if (e.key.toLowerCase() === 'm' && tag !== 'INPUT') {
        $('vtMute').click();
      } else if ((e.key === 'ArrowLeft' || e.key === 'ArrowRight') && tag !== 'INPUT' && isFinite(tVid.duration)) {
        tVid.currentTime = Math.max(0, Math.min(tVid.duration, tVid.currentTime + (e.key === 'ArrowRight' ? 5 : -5)));
      }
    }, true);

    document.addEventListener('visibilitychange', () => {
      if (!theaterOpen) return;
      if (document.hidden) tVid.pause();
      else if (!tUserPaused) tVid.play().catch(() => {});
    });
    updateVolumeUi();
  }
  syncBigPlay();



  // =========================================================================
  // PARALAXE SUTIL DO FUNDO (±8px) & PARTÍCULAS DE ÉTER LEVES (<canvas>)
  // =========================================================================
  let targetPx = 0, targetPy = 0, curPx = 0, curPy = 0;
  window.addEventListener('mousemove', e => {
    const nx = (e.clientX / Math.max(1, window.innerWidth)) - 0.5;
    const ny = (e.clientY / Math.max(1, window.innerHeight)) - 0.5;
    targetPx = -nx * 14;
    targetPy = -ny * 10;
  }, { passive: true });

  const canvas = $('etherParticlesCanvas');
  const ctx2d = canvas.getContext('2d');
  const particles = Array.from({ length: 30 }, (_, i) => ({
    x: Math.random(),
    y: Math.random(),
    r: 0.9 + Math.random() * 1.8,
    vx: (Math.random() - 0.5) * 0.00018,
    vy: -0.00012 - Math.random() * 0.00024,
    alpha: 0.18 + Math.random() * 0.45,
    gold: i % 3 === 0
  }));

  function resizeCanvas() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    canvas.width = Math.floor(window.innerWidth * dpr);
    canvas.height = Math.floor(window.innerHeight * dpr);
    ctx2d.setTransform(dpr, 0, 0, dpr, 0, 0);
  }
  resizeCanvas();
  window.addEventListener('resize', resizeCanvas);

  function animateAmbient() {
    if (!document.hidden && !isGameRunning) {
      curPx += (targetPx - curPx) * 0.06;
      curPy += (targetPy - curPy) * 0.06;
      $('stageBgLayer').style.transform = `translate3d(${curPx.toFixed(2)}px, ${curPy.toFixed(2)}px, 0) scale(1.03)`;

      const w = window.innerWidth;
      const h = window.innerHeight;
      ctx2d.clearRect(0, 0, w, h);
      for (const p of particles) {
        p.x += p.vx;
        p.y += p.vy;
        if (p.y < -0.02) { p.y = 1.02; p.x = Math.random(); }
        if (p.x < -0.02) p.x = 1.02;
        if (p.x > 1.02) p.x = -0.02;
        ctx2d.beginPath();
        ctx2d.arc(p.x * w, p.y * h, p.r, 0, Math.PI * 2);
        ctx2d.fillStyle = p.gold
          ? `rgba(243, 198, 63, ${p.alpha})`
          : `rgba(28, 225, 181, ${p.alpha})`;
        ctx2d.fill();
      }
    }
    requestAnimationFrame(animateAmbient);
  }

  // =========================================================================
  // BINDINGS DE EVENTOS & SHELL FRAMELESS
  // =========================================================================
  // Arrastar janela frameless pela barra superior (exceto áreas interativas .no-drag)
  $('titlebarDrag').addEventListener('mousedown', e => {
    if (e.button !== 0) return;
    if (e.target.closest('.no-drag')) return;
    post('windowDrag');
  });
  $('titlebarDrag').addEventListener('dblclick', e => {
    if (e.target.closest('.no-drag')) return;
    post('windowToggleMaximize');
  });

  $('winMinBtn').onclick = () => post('windowMinimize');
  $('winMaxBtn').onclick = () => post('windowToggleMaximize');
  $('winCloseBtn').onclick = () => post('windowClose');

  // Fechar popovers ao clicar fora
  function closeAllPopovers() {
    $('universePopover').classList.add('hidden');
    $('universeBtn').setAttribute('aria-expanded', 'false');
    $('notifyPopover').classList.add('hidden');
    $('gameGearMenu').classList.add('hidden');
  }
  document.addEventListener('click', closeAllPopovers);

  $('universeBtn').onclick = e => {
    e.stopPropagation();
    const open = $('universePopover').classList.contains('hidden');
    closeAllPopovers();
    if (open) {
      $('universePopover').classList.remove('hidden');
      $('universeBtn').setAttribute('aria-expanded', 'true');
      playUiSfx('hover');
    }
  };

  document.querySelectorAll('.universe-option').forEach(opt => {
    opt.onclick = e => {
      e.stopPropagation();
      document.querySelectorAll('.universe-option').forEach(o => {
        o.classList.remove('active');
        const tag = o.querySelector('.u-tag');
        if (tag) tag.remove();
      });
      opt.classList.add('active');
      const tag = document.createElement('span');
      tag.className = 'u-tag';
      tag.textContent = 'ATIVO';
      opt.appendChild(tag);
      prefs.universe = opt.dataset.universe;
      savePrefs();
      $('activeUniverseLabel').textContent = prefs.universe;
      closeAllPopovers();
      showToast(`Universo selecionado: ${prefs.universe}`);
    };
  });

  $('notifyBtn').onclick = e => {
    e.stopPropagation();
    const open = $('notifyPopover').classList.contains('hidden');
    closeAllPopovers();
    if (open) {
      $('notifyPopover').classList.remove('hidden');
      playUiSfx('notify');
    }
  };
  $('clearNotifyBtn').onclick = e => {
    e.stopPropagation();
    $('notifyBadge').classList.add('hidden');
    closeAllPopovers();
    showToast('Notificações marcadas como lidas.');
  };

  $('gameGearBtn').onclick = e => {
    e.stopPropagation();
    const open = $('gameGearMenu').classList.contains('hidden');
    closeAllPopovers();
    if (open) {
      $('gameGearMenu').classList.remove('hidden');
      playUiSfx('hover');
    }
  };

  // Navegação principal e sub-barra
  document.querySelectorAll('.nav-link').forEach(btn => {
    btn.onclick = () => { openTopTab(btn.dataset.view); playUiSfx('hover'); };
  });
  $('closeTabOverlayBtn').onclick = () => openTopTab('home');
  $('backBtn').onclick = () => {
    if (historyCursor > 0) {
      historyCursor--;
      openTopTab(viewHistory[historyCursor], false);
    } else {
      openTopTab('home', false);
    }
  };
  $('forwardBtn').onclick = () => {
    if (historyCursor < viewHistory.length - 1) {
      historyCursor++;
      openTopTab(viewHistory[historyCursor], false);
    }
  };
  document.querySelectorAll('.sub-link').forEach(btn => {
    btn.onclick = () => {
      document.querySelectorAll('.sub-link').forEach(b => b.classList.remove('active'));
      btn.classList.add('active');
      activeSubFilter = btn.dataset.sub;
      renderFavoritesDock();
      playUiSfx('hover');
    };
  });

  $('addFavoriteBtn').onclick = () => openTopTab('games');
  $('refreshTopBtn').onclick = () => {
    const b = $('refreshTopBtn');
    b.classList.add('spinning');
    setTimeout(() => b.classList.remove('spinning'), 900);
    post('refresh');
    showToast('Verificando atualizações...');
  };

  // Loja Cósmica AAA & Carteira Tripla
  $('storeBtn').onclick = () => openStoreModal('all');
  $('walletTopUpBtn').onclick = () => openStoreModal('sovereigns');
  $('promoCard1').onclick = () => openStoreModal('sovereigns', 'sob_sovereignty_50');
  $('promoCard2').onclick = () => openStoreModal('bundles', 'combo_sovereign_80');

  document.querySelectorAll('.currency-opt').forEach(btn => {
    btn.onclick = () => {
      prefs.currency = btn.dataset.currency === 'BRL' ? 'BRL' : 'USD';
      savePrefs();
      syncCurrencyButtons();
      renderStoreCatalog();
      renderCheckoutDrawer();
      playUiSfx('hover');
    };
  });

  document.querySelectorAll('[data-pay-method]').forEach(btn => {
    btn.onclick = () => {
      selectedPayMethod = btn.dataset.payMethod || 'card';
      renderCheckoutDrawer();
      playUiSfx('hover');
    };
  });

  if ($('checkoutQtyMinus')) {
    $('checkoutQtyMinus').onclick = () => {
      selectedStoreQty = Math.max(1, selectedStoreQty - 1);
      renderCheckoutDrawer();
      playUiSfx('hover');
    };
  }
  if ($('checkoutQtyPlus')) {
    $('checkoutQtyPlus').onclick = () => {
      selectedStoreQty = Math.min(10, selectedStoreQty + 1);
      renderCheckoutDrawer();
      playUiSfx('hover');
    };
  }
  if ($('checkoutCancelBtn')) $('checkoutCancelBtn').onclick = clearSelectedStorePack;
  if ($('checkoutConfirmBtn')) $('checkoutConfirmBtn').onclick = submitStoreCheckout;

  // Configurações do Portal (Engrenagem do Topo Direito)
  $('portalSettingsBtn').onclick = () => {
    $('settingLanguage').value = prefs.language;
    $('settingBandwidth').value = prefs.bandwidth;
    if ($('settingBgVideo')) $('settingBgVideo').checked = !!prefs.bgVideo;
    $('settingUiAudio').checked = !!prefs.uiAudio;
    $('settingMinimizeOnPlay').checked = !!prefs.minimizeOnPlay;
    $('settingAutoStart').checked = !!prefs.autoStart;
    $('portalSettingsBackdrop').classList.remove('hidden');
    playUiSfx('hover');
  };
  $('settingLanguage').onchange = e => { prefs.language = e.target.value; savePrefs(); };
  $('settingBandwidth').onchange = e => { prefs.bandwidth = e.target.value; savePrefs(); };
  if ($('settingBgVideo')) {
    $('settingBgVideo').onchange = e => {
      prefs.bgVideo = e.target.checked;
      savePrefs();
      syncBackgroundVideo();
    };
  }
  $('settingUiAudio').onchange = e => { prefs.uiAudio = e.target.checked; savePrefs(); };
  $('settingMinimizeOnPlay').onchange = e => { prefs.minimizeOnPlay = e.target.checked; savePrefs(); };
  $('settingAutoStart').onchange = e => { prefs.autoStart = e.target.checked; savePrefs(); };
  $('settingsChangeFolderBtn').onclick = () => post('changeFolder', { gameId: selectedGameId });

  document.querySelectorAll('[data-close-modal]').forEach(btn => {
    btn.onclick = () => $(btn.dataset.closeModal).classList.add('hidden');
  });
  document.querySelectorAll('.modal-backdrop').forEach(bg => {
    bg.addEventListener('click', e => { if (e.target === bg) bg.classList.add('hidden'); });
  });

  // Progresso do Universo: tooltips + clique levando ao Codex
  document.querySelectorAll('#chapterChecks .chk').forEach(btn => {
    btn.addEventListener('mouseenter', () => {
      $('chapterTipLine').textContent = btn.dataset.tip || '';
      playUiSfx('hover');
    });
    btn.addEventListener('mouseleave', () => {
      $('chapterTipLine').textContent = 'Clique para abrir o Codex Galáctico';
    });
    btn.onclick = () => openTopTab('codex');
  });

  // Notas da atualização, abaixo da dobra e ações do jogo
  $('patchNotesBtn').onclick = () => expandBelowFold(true);
  $('toggleDetailsBtn').onclick = () => expandBelowFold();
  $('closeBelowFoldBtn').onclick = () => expandBelowFold(false);
  $('openFullCodexBtn').onclick = () => openTopTab('codex');
  $('openVideosFromFold').onclick = () => openTopTab('videos');
  document.querySelectorAll('.codex-thumb').forEach(el => {
    el.onclick = () => openTopTab('codex');
  });

  const bindGameAction = (id, action) => {
    const el = $(id);
    if (el) el.onclick = () => {
      closeAllPopovers();
      post(action, { gameId: selectedGameId });
    };
  };
  bindGameAction('menuRepairBtn', 'repair');
  bindGameAction('menuOpenFolderBtn', 'openFolder');
  bindGameAction('menuChangeFolderBtn', 'changeFolder');
  bindGameAction('menuShortcutBtn', 'createShortcut');
  bindGameAction('menuUninstallBtn', 'uninstall');
  bindGameAction('drawerRepairBtn', 'repair');
  bindGameAction('drawerOpenFolderBtn', 'openFolder');
  bindGameAction('drawerChangeFolderBtn', 'changeFolder');

  // Acessibilidade: Enter aciona JOGAR quando na Home sem modal aberto; Esc fecha modais
  document.addEventListener('keydown', e => {
    if (e.key === 'Escape') {
      closeAllPopovers();
      if ($('authModalBackdrop') && !$('authModalBackdrop').classList.contains('hidden')) {
        $('authModalBackdrop').classList.add('hidden');
        return;
      }
      if ($('dashboardModalBackdrop')) $('dashboardModalBackdrop').classList.add('hidden');
      $('storeModalBackdrop').classList.add('hidden');
      $('portalSettingsBackdrop').classList.add('hidden');
      if (activeTopView !== 'home') openTopTab('home');
    } else if (e.key === 'Enter' && activeTopView === 'home') {
      const anyModalOpen = !$('storeModalBackdrop').classList.contains('hidden') ||
                           !$('portalSettingsBackdrop').classList.contains('hidden') ||
                           ($('authModalBackdrop') && !$('authModalBackdrop').classList.contains('hidden')) ||
                           ($('dashboardModalBackdrop') && !$('dashboardModalBackdrop').classList.contains('hidden'));
      if (!anyModalOpen && document.activeElement === document.body) {
        const btn = $('primaryActionBtn');
        if (btn && !btn.disabled) btn.click();
      }
    }
  });

  // =========================================================================
  // MENSAGENS DO BACKEND C# (WEBVIEW2)
  // =========================================================================
  if (isWebView) {
    window.chrome.webview.addEventListener('message', evt => {
      const msg = evt.data;
      if (!msg) return;
      if (window.PDPortalAccount?.handleWebViewMessage && window.PDPortalAccount.handleWebViewMessage(msg)) {
        return;
      }
      if (msg.type === 'snapshot') {
        snapshot = msg.payload;
        snapshot.states = snapshot.states || {};
        for (const gid of Object.keys(pendingGameStates)) {
          if (!snapshot.states[gid]) snapshot.states[gid] = pendingGameStates[gid];
          delete pendingGameStates[gid];
        }
        if (!selectedGameId && snapshot.catalog?.games?.length) {
          selectedGameId = snapshot.catalog.games[0].id;
        }
        renderAll();
      } else if (msg.type === 'gameState' && msg.payload?.gameId) {
        if (!snapshot) {
          pendingGameStates[msg.payload.gameId] = msg.payload;
          return;
        }
        snapshot.states = snapshot.states || {};
        snapshot.states[msg.payload.gameId] = msg.payload;
        renderFavoritesDock();
        if (msg.payload.gameId === selectedGameId) renderSelectedGame();
      } else if (msg.type === 'windowState') {
        const maxIcon = $('winMaxIcon');
        if (maxIcon) {
          maxIcon.innerHTML = msg.payload?.maximized
            ? '<path d="M3.5 3.5V2h6.5v6.5H8.5M2 4h6v6H2V4Z" stroke="currentColor" stroke-width="1.2"/>'
            : '<rect x="2" y="2" width="8" height="8" rx="1" stroke="currentColor" stroke-width="1.3"/>';
        }
      } else if (msg.type === 'toast' && msg.payload?.text) {
        showToast(msg.payload.text);
      } else if (msg.type === 'storeCheckoutStatus' && msg.payload?.message) {
        showToast(msg.payload.message);
        playUiSfx('notify');
      } else if (msg.type === 'portalUpdate') {
        snapshot = snapshot || {};
        snapshot.portalUpdate = msg.payload;
        if (msg.payload?.remoteVersion) snapshot.remotePortalUpdateVersion = msg.payload.remoteVersion;
        if (msg.payload?.downloadUrl) snapshot.remotePortalUpdateUrl = msg.payload.downloadUrl;
        renderPortalUpdate();
        renderSelectedGame();
      }
    });
  }

  // Inicialização da Conta & Painel do Explorador
  if (window.PDPortalAccount?.init) {
    window.PDPortalAccount.init({
      showToast,
      playSfx: playUiSfx,
      openStoreModal,
      getDisplayCurrency: () => prefs.currency || 'USD',
    });
    window.PDPortalAccount.onStateChange(() => {
      syncWalletUi();
    });
  }

  // Inicialização
  syncWalletUi();
  if (prefs.universe) $('activeUniverseLabel').textContent = prefs.universe;
  renderEditorialSlide();
  if (snapshot) renderAll();
  syncBackgroundVideo();
  requestAnimationFrame(tickCarousel);
  requestAnimationFrame(animateAmbient);
  post('ready');
})();
