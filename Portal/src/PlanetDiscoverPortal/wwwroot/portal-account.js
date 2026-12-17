/* ============================================================================
   PORTAL ÉTER PARTIDO — SISTEMA DE LOGIN, CONTA & PAINEL DO EXPLORADOR (AAA)
   Autenticação real na VPS (/api/account/*), trava de compra na Loja (/api/store/*)
   e Dashboard completo com histórico de compras + moedas, cristais, itens e naves do jogo.
   ============================================================================ */
(function (global) {
  'use strict';

  const isWebView = !!(global.chrome && global.chrome.webview);
  const BROWSER_TOKEN_KEY = 'pd_portal_browser_token_v1';
  const DEFAULT_VPS_API = 'https://167-172-205-195.sslip.io';

  const $ = (id) => document.getElementById(id);

  function esc(val) {
    return String(val ?? '')
      .replace(/&/g, '&amp;')
      .replace(/</g, '&lt;')
      .replace(/>/g, '&gt;')
      .replace(/"/g, '&quot;')
      .replace(/'/g, '&#39;');
  }

  function fmtNum(n) {
    return Number(n || 0).toLocaleString('pt-BR');
  }

  function fmtDateTime(iso) {
    if (!iso) return '—';
    const d = new Date(iso);
    if (Number.isNaN(d.getTime())) return String(iso);
    return d.toLocaleString('pt-BR', {
      day: '2-digit',
      month: '2-digit',
      year: 'numeric',
      hour: '2-digit',
      minute: '2-digit',
    });
  }

  function fmtBytesShort(b) {
    const n = Number(b || 0);
    if (n < 1024) return `${n} B`;
    if (n < 1024 * 1024) return `${(n / 1024).toFixed(1)} KB`;
    return `${(n / (1024 * 1024)).toFixed(2)} MB`;
  }

  function resolveBrowserApiBase() {
    try {
      const qs = new URLSearchParams(global.location.search);
      const custom = qs.get('api');
      if (custom) return custom.replace(/\/+$/, '');
    } catch { /* ignore */ }
    const loc = global.location;
    if (loc && (loc.hostname === '127.0.0.1' || loc.hostname === 'localhost')) {
      return `${loc.protocol}//${loc.host}`;
    }
    return DEFAULT_VPS_API;
  }

  function getBrowserToken() {
    try { return localStorage.getItem(BROWSER_TOKEN_KEY) || ''; } catch { return ''; }
  }

  function setBrowserToken(tok) {
    try {
      if (tok) localStorage.setItem(BROWSER_TOKEN_KEY, tok);
      else localStorage.removeItem(BROWSER_TOKEN_KEY);
    } catch { /* ignore */ }
  }

  // =========================================================================
  // ESTADO CENTRAL DA CONTA & DASHBOARD
  // =========================================================================
  const state = {
    authenticated: false,
    apiBaseUrl: resolveBrowserApiBase(),
    dashboard: null,
    activeAuthMode: 'login',
    activeDashTab: 'overview',
    invFilter: 'all',
    invQuery: '',
    orderFilter: 'all',
    pendingAfterAuth: null,
    busy: false,
  };

  const listeners = new Set();
  const pendingWebViewRequests = new Map();
  let reqSeq = 0;

  let externalHooks = {
    showToast: (msg) => {
      const el = $('portalToast');
      if (!el) return;
      el.textContent = msg;
      el.classList.remove('hidden');
      clearTimeout(el._t);
      el._t = setTimeout(() => el.classList.add('hidden'), 3400);
    },
    playSfx: () => {},
    openStoreModal: () => {},
    getDisplayCurrency: () => 'USD',
  };

  function emitStateChange() {
    listeners.forEach((fn) => {
      try { fn(state); } catch { /* ignore */ }
    });
  }

  // =========================================================================
  // TRANSPORTE DUAL: WEBVIEW2 C# BRIDGE OU HTTP FETCH DIRETO (BROWSER)
  // =========================================================================
  function callBridge(action, payload = {}) {
    if (isWebView) {
      return new Promise((resolve) => {
        const requestId = `req_${Date.now()}_${++reqSeq}`;
        const timer = setTimeout(() => {
          pendingWebViewRequests.delete(requestId);
          resolve({ status: 0, ok: false, data: { ok: false, error: 'Tempo limite na comunicação com o Portal.' } });
        }, 25000);
        pendingWebViewRequests.set(requestId, (resp) => {
          clearTimeout(timer);
          resolve(resp);
        });
        global.chrome.webview.postMessage({ action, requestId, ...payload });
      });
    }
    return callBrowserHttp(action, payload);
  }

  async function callBrowserHttp(action, payload = {}) {
    const base = state.apiBaseUrl;
    const tok = getBrowserToken();
    const headers = { 'Content-Type': 'application/json' };
    let method = 'POST';
    let path = '';
    let bodyObj = null;
    let useAuth = false;

    switch (action) {
      case 'authLogin':
        path = '/api/account/login';
        bodyObj = { login: payload.login, username: payload.login, password: payload.password, remember30d: !!payload.remember30d };
        break;
      case 'authRegister':
        path = '/api/account/register';
        bodyObj = {
          email: payload.email,
          username: payload.username,
          displayName: payload.displayName || payload.username,
          password: payload.password,
          remember30d: !!payload.remember30d,
        };
        break;
      case 'authLogout':
        path = '/api/account/logout';
        bodyObj = { all: !!payload.all };
        useAuth = true;
        break;
      case 'authForgotPassword':
        path = '/api/account/forgot-password';
        bodyObj = { login: payload.login, email: String(payload.login || '').includes('@') ? payload.login : '' };
        break;
      case 'authResetPassword':
        path = '/api/account/reset-password';
        bodyObj = {
          login: payload.login,
          email: String(payload.login || '').includes('@') ? payload.login : '',
          code: payload.code,
          newPassword: payload.newPassword,
        };
        break;
      case 'authSetEmail':
        path = '/api/account/email';
        bodyObj = { email: payload.email };
        useAuth = true;
        break;
      case 'authChangePassword':
        path = '/api/account/change-password';
        bodyObj = { currentPassword: payload.currentPassword, newPassword: payload.newPassword, remember30d: true };
        useAuth = true;
        break;
      case 'dashboardRefresh':
        method = 'GET';
        path = '/api/account/dashboard';
        useAuth = true;
        break;
      case 'storeCheckout':
        path = '/api/store/checkout';
        bodyObj = {
          sku: payload.sku,
          quantity: payload.quantity,
          paymentMethod: payload.paymentMethod,
          currency: payload.currency,
        };
        useAuth = true;
        break;
      default:
        return { status: 400, ok: false, data: { ok: false, error: 'Ação desconhecida.' } };
    }

    if (useAuth && tok) headers.Authorization = `Bearer ${tok}`;

    try {
      const res = await fetch(`${base}${path}`, {
        method,
        headers,
        body: bodyObj !== null ? JSON.stringify(bodyObj) : undefined,
      });
      let data = {};
      try { data = await res.json(); } catch { data = { ok: res.ok }; }

      if (res.status === 401 && useAuth) {
        setBrowserToken('');
        applyAccountState({ authenticated: false, dashboard: null });
      }
      if (res.ok && data?.token) {
        setBrowserToken(data.token);
      }
      if (action === 'authLogout') {
        setBrowserToken('');
        applyAccountState({ authenticated: false, dashboard: null });
      }
      if (action === 'dashboardRefresh' && res.ok && data?.ok) {
        applyAccountState({ authenticated: true, dashboard: data });
      }
      return { status: res.status, ok: res.ok && data?.ok !== false, data };
    } catch {
      return {
        status: 0,
        ok: false,
        data: { ok: false, code: 'network_error', error: 'Sem conexão com o servidor Planets Discover.' },
      };
    }
  }

  function handleWebViewMessage(msg) {
    if (!msg || !msg.type) return false;
    if (msg.type === 'apiResponse' && msg.payload?.requestId) {
      const cb = pendingWebViewRequests.get(msg.payload.requestId);
      if (cb) {
        pendingWebViewRequests.delete(msg.payload.requestId);
        cb(msg.payload);
      }
      return true;
    }
    if (msg.type === 'accountState' && msg.payload) {
      applyAccountState(msg.payload);
      return true;
    }
    return false;
  }

  function applyAccountState(payload) {
    if (payload.apiBaseUrl) state.apiBaseUrl = payload.apiBaseUrl;
    state.authenticated = Boolean(payload.authenticated && payload.dashboard);
    state.dashboard = payload.dashboard || null;
    renderTopbarAccount();
    renderStoreAuthStrip();
    if ($('dashboardModalBackdrop') && !$('dashboardModalBackdrop').classList.contains('hidden')) {
      renderDashboardAll();
    }
    emitStateChange();
  }

  async function refreshDashboard({ silent = true } = {}) {
    if (!isWebView && !getBrowserToken()) {
      applyAccountState({ authenticated: false, dashboard: null });
      return false;
    }
    const btn = $('dashRefreshBtn');
    if (btn) btn.classList.add('is-spinning');
    const res = await callBridge('dashboardRefresh');
    if (btn) btn.classList.remove('is-spinning');
    if (res.ok && res.data?.ok) {
      applyAccountState({ authenticated: true, dashboard: res.data });
      if (!silent) externalHooks.showToast('Dados da conta e do jogo sincronizados!');
      return true;
    }
    if (!silent) {
      externalHooks.showToast(res.data?.error || 'Não foi possível sincronizar agora.');
    }
    return false;
  }

  // =========================================================================
  // SINCRONIZAÇÃO DA TOPBAR E DA FAIXA DA LOJA
  // =========================================================================
  function getEffectiveWallet() {
    const t = state.dashboard?.wallet?.total;
    if (state.authenticated && t) {
      return {
        sovereigns: Number(t.sovereigns || 0),
        minerals: Number(t.minerals || 0),
        organic: Number(t.organic || 0),
        metals: Number(t.metals || 0),
        crystalDust: Number(t.crystalDust || 0),
        destinyCrystals: Number(t.destinyCrystals || 0),
        pendingOrders: Number(state.dashboard?.wallet?.pendingPortal?.pendingOrders || 0),
      };
    }
    return { sovereigns: 0, minerals: 0, organic: 0, metals: 0, crystalDust: 0, destinyCrystals: 0, pendingOrders: 0 };
  }

  function renderTopbarAccount() {
    const loginBtn = $('topLoginBtn');
    const profileBtn = $('profileBtn');
    if (!loginBtn || !profileBtn) return;

    if (!state.authenticated || !state.dashboard?.account) {
      loginBtn.classList.remove('hidden');
      profileBtn.classList.add('hidden');
      return;
    }

    const acc = state.dashboard.account;
    const gp = state.dashboard.gameProfile || {};
    const pending = state.dashboard.wallet?.pendingPortal?.pendingOrders || 0;

    loginBtn.classList.add('hidden');
    profileBtn.classList.remove('hidden');

    if ($('profileDisplayName')) $('profileDisplayName').textContent = acc.displayName || acc.username;
    if ($('profileLevelBadge')) $('profileLevelBadge').textContent = String(gp.heroLevel || 1);
    if ($('profileSubLabel')) {
      $('profileSubLabel').textContent = pending > 0
        ? `${pending} pedido(s) pendente(s)`
        : (gp.hasSynced && gp.heroName ? `${gp.heroName} · Painel` : 'Painel da Conta');
    }
    if ($('profilePendingDot')) {
      $('profilePendingDot').classList.toggle('hidden', pending <= 0);
    }
  }

  function renderStoreAuthStrip() {
    const strip = $('storeAuthStrip');
    const txt = $('storeAuthStripText');
    const loginBtn = $('storeAuthLoginBtn');
    const dashBtn = $('storeAuthDashboardBtn');
    if (!strip || !txt) return;

    if (state.authenticated && state.dashboard?.account) {
      const acc = state.dashboard.account;
      const pending = state.dashboard.wallet?.pendingPortal?.pendingOrders || 0;
      strip.classList.remove('is-guest');
      strip.classList.add('is-authed');
      txt.innerHTML = `Comprando como <strong>${esc(acc.displayName || acc.username)}</strong> <span class="muted-handle">(@${esc(acc.username)})</span> · ${
        pending > 0
          ? `<span class="store-pending-inline">${pending} pedido(s) aguardando entrada no jogo</span>`
          : 'Entrega automática vinculada à sua conta.'
      }`;
      if (loginBtn) loginBtn.classList.add('hidden');
      if (dashBtn) dashBtn.classList.remove('hidden');
    } else {
      strip.classList.add('is-guest');
      strip.classList.remove('is-authed');
      txt.textContent = 'Faça login na sua conta Planets Discover para finalizar compras e receber seus Soberanos e recursos no jogo.';
      if (loginBtn) loginBtn.classList.remove('hidden');
      if (dashBtn) dashBtn.classList.add('hidden');
    }
  }

  // =========================================================================
  // MODAL DE LOGIN / CRIAR CONTA / RECUPERAR SENHA
  // =========================================================================
  function setAuthFeedback(message, kind = 'error') {
    const el = $('authFeedback');
    if (!el) return;
    if (!message) {
      el.classList.add('hidden');
      el.textContent = '';
      el.className = 'auth-feedback hidden';
      return;
    }
    el.textContent = message;
    el.className = `auth-feedback is-${kind}`;
  }

  function setAuthMode(mode) {
    state.activeAuthMode = mode;
    setAuthFeedback('');
    document.querySelectorAll('[data-auth-mode]').forEach((b) => {
      const active = b.dataset.authMode === mode;
      b.classList.toggle('active', active);
      b.setAttribute('aria-selected', active ? 'true' : 'false');
    });
    if ($('authLoginForm')) $('authLoginForm').classList.toggle('hidden', mode !== 'login');
    if ($('authRegisterForm')) $('authRegisterForm').classList.toggle('hidden', mode !== 'register');
    if ($('authRecoverWrap')) $('authRecoverWrap').classList.toggle('hidden', mode !== 'recover');

    const titles = {
      login: 'ENTRAR NO PORTAL',
      register: 'CRIAR CONTA OFICIAL',
      recover: 'RECUPERAR SENHA',
    };
    if ($('authModalTitle')) $('authModalTitle').textContent = titles[mode] || 'ENTRAR NO PORTAL';
  }

  function openAuthModal({ mode = 'login', contextMessage = '', onSuccess = null } = {}) {
    state.pendingAfterAuth = typeof onSuccess === 'function' ? onSuccess : null;
    setAuthMode(mode);

    const ctxBanner = $('authContextBanner');
    if (ctxBanner) {
      if (contextMessage) {
        ctxBanner.textContent = contextMessage;
        ctxBanner.classList.remove('hidden');
      } else {
        ctxBanner.classList.add('hidden');
      }
    }

    const backdrop = $('authModalBackdrop');
    if (backdrop) {
      backdrop.classList.remove('hidden');
      externalHooks.playSfx('hover');
      setTimeout(() => {
        const firstInput = mode === 'register'
          ? $('regEmailInput')
          : (mode === 'recover' ? $('recoverIdentifierInput') : $('loginIdentifierInput'));
        if (firstInput) firstInput.focus();
      }, 40);
    }
  }

  function closeAuthModal() {
    if ($('authModalBackdrop')) $('authModalBackdrop').classList.add('hidden');
    setAuthFeedback('');
  }

  async function completePostAuth(welcomeText) {
    if (!isWebView) {
      await refreshDashboard({ silent: true });
    }
    closeAuthModal();
    externalHooks.playSfx('notify');
    externalHooks.showToast(welcomeText);

    const cb = state.pendingAfterAuth;
    state.pendingAfterAuth = null;
    if (typeof cb === 'function') {
      setTimeout(() => cb(), 120);
    }
  }

  // =========================================================================
  // CHECKOUT AUTENTICADO DA LOJA
  // =========================================================================
  async function submitAuthenticatedCheckout(orderPayload, { onCompleted } = {}) {
    if (!state.authenticated) {
      const label = `${orderPayload.quantity || 1}× ${orderPayload.packName || 'Pacote'}`;
      externalHooks.showToast('Entre na sua conta Planets Discover para concluir a compra.');
      openAuthModal({
        mode: 'login',
        contextMessage: `Entre ou crie sua conta oficial para finalizar a compra de ${label} e vincular os recursos diretamente ao seu jogo.`,
        onSuccess: () => {
          submitAuthenticatedCheckout(orderPayload, { onCompleted });
        },
      });
      return { requiresAuth: true };
    }

    const confirmBtn = $('checkoutConfirmBtn');
    const prevTxt = confirmBtn?.querySelector('.store-op-btn-txt')?.textContent || 'FINALIZAR COMPRA';
    if (confirmBtn) {
      confirmBtn.disabled = true;
      const sp = confirmBtn.querySelector('.store-op-btn-txt');
      if (sp) sp.textContent = 'PROCESSANDO...';
    }

    const res = await callBridge('storeCheckout', {
      sku: orderPayload.sku,
      quantity: orderPayload.quantity || 1,
      paymentMethod: orderPayload.paymentMethod || 'card',
      currency: orderPayload.currency || externalHooks.getDisplayCurrency(),
    });

    if (confirmBtn) {
      confirmBtn.disabled = false;
      const sp = confirmBtn.querySelector('.store-op-btn-txt');
      if (sp) sp.textContent = prevTxt;
    }

    if (res.status === 401) {
      openAuthModal({
        mode: 'login',
        contextMessage: 'Sua sessão expirou. Entre novamente para concluir a compra.',
        onSuccess: () => submitAuthenticatedCheckout(orderPayload, { onCompleted }),
      });
      return { ok: false, requiresAuth: true };
    }

    if (!res.ok || !res.data?.ok) {
      externalHooks.showToast(res.data?.error || 'Não foi possível concluir o pedido.');
      return { ok: false };
    }

    if (!isWebView) {
      await refreshDashboard({ silent: true });
    }

    const order = res.data.order;
    externalHooks.playSfx('play');
    externalHooks.showToast(
      `✓ Compra confirmada (${order?.receiptCode || 'OK'})! +${fmtNum(order?.grants?.sovereigns || 0)} SOB · Veja no seu Painel.`
    );

    if (typeof onCompleted === 'function') onCompleted(order);
    return { ok: true, order };
  }

  // =========================================================================
  // PAINEL DO EXPLORADOR — USER CONTROL DASHBOARD
  // =========================================================================
  function openDashboard(tabName = 'overview') {
    if (!state.authenticated) {
      openAuthModal({
        mode: 'login',
        contextMessage: 'Entre na sua conta Planets Discover para acessar seu Painel, Histórico de Compras, Soberanos, Cristais e Itens do Jogo.',
        onSuccess: () => openDashboard(tabName),
      });
      return;
    }

    const backdrop = $('dashboardModalBackdrop');
    if (!backdrop) return;
    if ($('storeModalBackdrop')) $('storeModalBackdrop').classList.add('hidden');
    backdrop.classList.remove('hidden');
    setDashboardTab(tabName);
    renderDashboardAll();
    refreshDashboard({ silent: true });
    externalHooks.playSfx('hover');
  }

  function closeDashboard() {
    if ($('dashboardModalBackdrop')) $('dashboardModalBackdrop').classList.add('hidden');
  }

  function setDashboardTab(tabName) {
    state.activeDashTab = tabName;
    document.querySelectorAll('[data-dash-tab]').forEach((b) => {
      const active = b.dataset.dashTab === tabName;
      b.classList.toggle('active', active);
      b.setAttribute('aria-selected', active ? 'true' : 'false');
    });
    document.querySelectorAll('[data-dash-panel]').forEach((p) => {
      p.classList.toggle('hidden', p.dataset.dashPanel !== tabName);
    });
  }

  function renderDashboardAll() {
    const d = state.dashboard;
    if (!d || !d.account) return;

    const acc = d.account;
    const gp = d.gameProfile || {};
    const wallet = d.wallet || { inGame: {}, pendingPortal: {}, total: {}, purchasedLifetime: {} };
    const orders = Array.isArray(d.orders) ? d.orders : [];
    const saves = Array.isArray(d.saves) ? d.saves : [];

    // Header de Identidade
    if ($('dashDisplayName')) $('dashDisplayName').textContent = acc.displayName || acc.username;
    if ($('dashUsernameHandle')) $('dashUsernameHandle').textContent = `@${acc.username}`;
    if ($('dashEmailLabel')) $('dashEmailLabel').textContent = acc.email || 'Sem e-mail vinculado';
    if ($('dashHeroLvBadge')) $('dashHeroLvBadge').textContent = `Nv. ${gp.heroLevel || 1}`;
    if ($('dashPremiumChip')) $('dashPremiumChip').classList.toggle('hidden', !acc.isPremium);
    if ($('dashHeroSummary')) {
      $('dashHeroSummary').textContent = gp.hasSynced
        ? `${gp.heroName || 'Herói'}${gp.heroClass ? ` · ${gp.heroClass}` : ''} · Poder ${fmtNum(gp.combatPower || 0)}${gp.locationLabel ? ` · ${gp.locationLabel}` : ''}`
        : 'Abra o jogo e salve para espelhar seu progresso aqui';
    }
    if ($('dashSyncStamp')) {
      $('dashSyncStamp').textContent = gp.hasSynced && gp.syncedAt
        ? `Jogo sincronizado: ${fmtDateTime(gp.syncedAt)}`
        : 'Aguardando 1º save na nuvem';
    }

    const totalInventoryEntities =
      (gp.items?.length || 0) + (gp.equipped?.length || 0) + (gp.ships?.length || 0);
    if ($('dashTabItemsCount')) $('dashTabItemsCount').textContent = String(totalInventoryEntities);
    if ($('dashTabOrdersCount')) $('dashTabOrdersCount').textContent = String(orders.length);
    if ($('dashTabSavesCount')) $('dashTabSavesCount').textContent = String(saves.length);

    renderDashboardOverview(d);
    renderDashboardInventory(d);
    renderDashboardOrders(d);
    renderDashboardAccount(d);
  }

  function renderDashboardOverview(d) {
    const gp = d.gameProfile || {};
    const wallet = d.wallet || { inGame: {}, pendingPortal: {}, total: {}, purchasedLifetime: {} };
    const pending = wallet.pendingPortal || {};
    const inGame = wallet.inGame || {};
    const total = wallet.total || {};
    const life = wallet.purchasedLifetime || {};

    // Banner de compras pendentes de entrega no jogo
    const pendBanner = $('dashPendingBanner');
    if (pendBanner) {
      const hasPending = (pending.pendingOrders || 0) > 0;
      pendBanner.classList.toggle('hidden', !hasPending);
      if (hasPending && $('dashPendingBannerDesc')) {
        const parts = [];
        if (pending.sovereigns > 0) parts.push(`+${fmtNum(pending.sovereigns)} Soberanos`);
        if (pending.minerals > 0) parts.push(`+${fmtNum(pending.minerals)} Minerais`);
        if (pending.organic > 0) parts.push(`+${fmtNum(pending.organic)} Mat. Orgânica`);
        $('dashPendingBannerDesc').textContent = `${pending.pendingOrders} pedido(s) confirmado(s) (${parts.join(' · ')}) prontos para resgate automático ao entrar no jogo.`;
      }
    }

    // Grade de 6 Moedas, Cristais & Recursos do Jogo
    const treasuryCards = [
      {
        key: 'sovereigns',
        label: 'Soberanos',
        tag: 'SOB',
        icon: 'assets/store/icon_sovereign.png',
        value: total.sovereigns || 0,
        inGame: inGame.sovereigns || 0,
        pending: pending.sovereigns || 0,
        accent: 'gold',
        sub: 'Moeda imperial do jogo e da loja',
      },
      {
        key: 'crystalDust',
        label: 'Pó de Estrela · Cristais',
        tag: 'CRISTAL',
        icon: 'assets/icon_crystal_dust.png',
        value: total.crystalDust || 0,
        inGame: inGame.crystalDust || 0,
        pending: 0,
        accent: 'cyan',
        sub: 'Essência cristalina para forja e upgrades',
      },
      {
        key: 'minerals',
        label: 'Minerais Cósmicos',
        tag: 'MIN',
        icon: 'assets/store/icon_minerals.png',
        value: total.minerals || 0,
        inGame: inGame.minerals || 0,
        pending: pending.minerals || 0,
        accent: 'blue',
        sub: 'Construções, módulos orbitais e naves',
      },
      {
        key: 'organic',
        label: 'Matéria Orgânica',
        tag: 'ORG',
        icon: 'assets/store/icon_organic.png',
        value: total.organic || 0,
        inGame: inGame.organic || 0,
        pending: pending.organic || 0,
        accent: 'emerald',
        sub: 'Biodomo, alquimia e receitas da colônia',
      },
      {
        key: 'metals',
        label: 'Metais Planetários',
        tag: 'MET',
        icon: null,
        svg: '<svg width="24" height="24" viewBox="0 0 24 24" fill="none"><path d="M12 2L20 7V17L12 22L4 17V7L12 2Z" stroke="currentColor" stroke-width="1.6"/><path d="M12 22V12M20 7L12 12L4 7" stroke="currentColor" stroke-width="1.4" opacity="0.7"/></svg>',
        value: total.metals || 0,
        inGame: inGame.metals || 0,
        pending: 0,
        accent: 'slate',
        sub: 'Ligas estruturais de mineração e reparo',
      },
      {
        key: 'destinyCrystals',
        label: 'Cristais & Gemas',
        tag: 'GEMAS',
        icon: null,
        svg: '<svg width="24" height="24" viewBox="0 0 24 24" fill="none"><path d="M12 2L18.5 9L12 22L5.5 9L12 2Z" stroke="currentColor" stroke-width="1.6" fill="currentColor" fill-opacity="0.16"/><path d="M5.5 9H18.5" stroke="currentColor" stroke-width="1.3"/></svg>',
        value: total.destinyCrystals || 0,
        inGame: inGame.destinyCrystals || 0,
        pending: 0,
        accent: 'amber',
        sub: 'Cristais do Destino e gemas engastadas/bolsa',
      },
    ];

    if ($('dashTreasuryGrid')) {
      $('dashTreasuryGrid').innerHTML = treasuryCards.map((c) => `
        <article class="treasury-card treasury-card--${c.accent}">
          <div class="treasury-card-top">
            <div class="treasury-icon-wrap">
              ${c.icon ? `<img src="${c.icon}" alt="${esc(c.label)}" />` : c.svg}
            </div>
            <span class="treasury-tag">${c.tag}</span>
          </div>
          <div class="treasury-val">${fmtNum(c.value)}</div>
          <div class="treasury-label">${esc(c.label)}</div>
          <div class="treasury-foot">
            <span>No jogo: <strong>${fmtNum(c.inGame)}</strong></span>
            ${c.pending > 0 ? `<span class="treasury-pending-pill">+${fmtNum(c.pending)} Portal</span>` : `<span class="treasury-sub-muted">${esc(c.sub)}</span>`}
          </div>
        </article>
      `).join('');
    }

    // KPIs Rápidos
    const kpis = [
      { label: 'Compras no Portal', val: fmtNum(life.totalOrders || 0) },
      { label: 'Itens na Mochila', val: fmtNum((gp.items || []).reduce((acc, it) => acc + (it.quantity || 1), 0)) },
      { label: 'Itens Equipados', val: fmtNum((gp.equipped || []).length) },
      { label: 'Naves no Hangar', val: fmtNum((gp.ships || []).length) },
      { label: 'Planetas Conquistados', val: fmtNum(gp.conqueredPlanetsCount || 0) },
      { label: 'Saves na Nuvem', val: fmtNum((d.saves || []).length) },
    ];
    if ($('dashKpiStrip')) {
      $('dashKpiStrip').innerHTML = kpis.map((k) => `
        <div class="dash-kpi-box">
          <strong>${k.val}</strong>
          <span>${esc(k.label)}</span>
        </div>
      `).join('');
    }

    // Esquadrão Ativo
    const squad = [...(gp.squad || []), ...(gp.reserveSquad || [])];
    const totalPower = (gp.squad || []).reduce((acc, h) => acc + (h.combatPower || 0), 0);
    if ($('dashSquadPowerBadge')) $('dashSquadPowerBadge').textContent = `Poder do Esquadrão: ${fmtNum(totalPower)}`;
    if ($('dashSquadList')) {
      if (!squad.length) {
        $('dashSquadList').innerHTML = `
          <div class="dash-empty-mini">
            <strong>Nenhum herói sincronizado ainda</strong>
            <p>Entre no Planets Discover com esta conta e salve o progresso para exibir seu esquadrão, nível e poder de combate em tempo real.</p>
          </div>`;
      } else {
        $('dashSquadList').innerHTML = squad.map((h) => {
          const hpPct = Math.max(0, Math.min(100, Math.round(((h.hp || 0) / Math.max(1, h.maxHp || 1)) * 100)));
          const mpPct = h.maxMp > 0 ? Math.max(0, Math.min(100, Math.round(((h.mp || 0) / h.maxMp) * 100))) : 0;
          return `
            <div class="dash-hero-row${h.isReserve ? ' is-reserve' : ''}">
              <div class="dash-hero-main">
                <div class="dash-hero-name-line">
                  <strong>${esc(h.name)}</strong>
                  <span class="dash-hero-lv">Nv. ${h.level || 1}</span>
                  ${h.isReserve ? '<span class="dash-reserve-pill">RESERVA</span>' : ''}
                </div>
                <small>${esc(h.className || 'Explorador')} · Poder <strong>${fmtNum(h.combatPower || 0)}</strong></small>
              </div>
              <div class="dash-hero-bars">
                <div class="mini-vital"><span>HP ${fmtNum(h.hp)}/${fmtNum(h.maxHp)}</span><div class="mini-bar"><i class="hp" style="width:${hpPct}%"></i></div></div>
                <div class="mini-vital"><span>MP ${fmtNum(h.mp)}/${fmtNum(h.maxMp)}</span><div class="mini-bar"><i class="mp" style="width:${mpPct}%"></i></div></div>
              </div>
            </div>`;
        }).join('');
      }
    }

    // Clã, Planetas & Títulos
    if ($('dashClanAndTitles')) {
      const blocks = [];
      if (d.clan) {
        blocks.push(`
          <div class="dash-info-block">
            <span class="dash-block-eyebrow">CLÃ ATIVO</span>
            <div class="dash-clan-line">
              <strong>[${esc(d.clan.tag)}] ${esc(d.clan.name)}</strong>
              <span class="dash-mini-badge">Nv. ${d.clan.level || 1} · ${esc(d.clan.role)}</span>
            </div>
          </div>`);
      } else {
        blocks.push(`
          <div class="dash-info-block">
            <span class="dash-block-eyebrow">CLÃ ATIVO</span>
            <p class="dash-muted-copy">Você ainda não faz parte de um Clã online. Entre ou crie um dentro do jogo na aba Clã.</p>
          </div>`);
      }

      const titles = Array.isArray(d.titles) ? d.titles : [];
      blocks.push(`
        <div class="dash-info-block">
          <span class="dash-block-eyebrow">TÍTULOS &amp; HONRARIAS DA CONTA</span>
          ${titles.length
            ? `<div class="dash-chip-row">${titles.map((t) => `<span class="dash-title-badge">👑 ${esc(t.label)}</span>`).join('')}</div>`
            : '<p class="dash-muted-copy">Nenhum título exclusivo desbloqueado ainda.</p>'}
        </div>`);

      const planets = Array.isArray(gp.planets) ? gp.planets : [];
      blocks.push(`
        <div class="dash-info-block">
          <span class="dash-block-eyebrow">COLÔNIAS &amp; PLANETAS CONQUISTADOS</span>
          ${planets.length
            ? `<div class="dash-chip-row">${planets.map((p) => `<span class="dash-planet-badge">✦ ${esc(p.name)} · Base Nv.${p.colonyLevel || 1}${p.isFirstBase ? ' (QG)' : ''}</span>`).join('')}</div>`
            : '<p class="dash-muted-copy">Nenhum planeta colonizado sincronizado ainda.</p>'}
        </div>`);

      $('dashClanAndTitles').innerHTML = blocks.join('');
    }
  }

  function classifyRaritySlug(rarity, isHistorical) {
    if (isHistorical) return 'mythic';
    const r = String(rarity || '').toLowerCase();
    if (r.includes('mític') || r.includes('mythic') || r.includes('único') || r.includes('unico') || r.includes('hist')) return 'mythic';
    if (r.includes('lend') || r.includes('legend')) return 'legendary';
    if (r.includes('épic') || r.includes('epic')) return 'epic';
    if (r.includes('raro') || r.includes('rare') || r.includes('incom')) return 'rare';
    return 'common';
  }

  function renderDashboardInventory(d) {
    const gp = d.gameProfile || {};
    const grid = $('dashInventoryGrid');
    const summaryLine = $('dashInvSummaryLine');
    if (!grid) return;

    const filter = state.invFilter || 'all';
    const query = (state.invQuery || '').trim().toLowerCase();

    // Unifica equipamentos vestidos, itens da mochila e naves em uma lista filtrável limpa
    const entries = [];

    for (const eq of (gp.equipped || [])) {
      const catLow = String(eq.category || '').toLowerCase();
      let bucket = 'armor';
      if (catLow.includes('weapon') || String(eq.slot || '').toLowerCase().includes('arma') || String(eq.slot || '').toLowerCase().includes('mão')) bucket = 'weapons';
      else if (catLow.includes('pet') || String(eq.slot || '').toLowerCase().includes('pet')) bucket = 'pets';

      entries.push({
        kind: 'equipped',
        bucket,
        name: eq.name || eq.itemId,
        sub: `${eq.slot || 'Equipado'} · ${eq.heroName || 'Herói'}`,
        rarity: eq.rarity || (eq.isHistorical ? 'Histórico' : 'Normal'),
        raritySlug: classifyRaritySlug(eq.rarity, eq.isHistorical),
        qty: 1,
        equipped: true,
        isGem: false,
        stats: [
          eq.bonusAtk > 0 ? `+${eq.bonusAtk} ATK` : '',
          eq.bonusMag > 0 ? `+${eq.bonusMag} MAG` : '',
          eq.bonusDef > 0 ? `+${eq.bonusDef} DEF` : '',
        ].filter(Boolean),
        extra: (eq.socketedGems || []).length ? `Gemas: ${eq.socketedGems.join(', ')}` : '',
      });
    }

    for (const it of (gp.items || [])) {
      const catLow = String(it.category || '').toLowerCase();
      let bucket = 'resources';
      if (it.isGem || catLow === 'gem') bucket = 'gems';
      else if (catLow.includes('weapon')) bucket = 'weapons';
      else if (catLow.includes('armor') || catLow.includes('equip')) bucket = 'armor';
      else if (catLow.includes('pet')) bucket = 'pets';
      else if (catLow.includes('consum') || catLow.includes('potion') || catLow.includes('food') || catLow.includes('drink') || catLow.includes('med')) bucket = 'consumables';

      entries.push({
        kind: 'item',
        bucket,
        name: it.name || it.itemId,
        sub: it.category || 'Item',
        rarity: it.rarity || (it.isHistorical ? 'Histórico' : 'Normal'),
        raritySlug: classifyRaritySlug(it.rarity, it.isHistorical),
        qty: it.quantity || 1,
        equipped: false,
        isGem: Boolean(it.isGem || bucket === 'gems'),
        stats: [
          it.bonusAtk > 0 ? `+${it.bonusAtk} ATK` : '',
          it.bonusMag > 0 ? `+${it.bonusMag} MAG` : '',
          it.bonusDef > 0 ? `+${it.bonusDef} DEF` : '',
          it.requiredLevel > 1 ? `Nv. ${it.requiredLevel}` : '',
        ].filter(Boolean),
        extra: it.description || '',
      });
    }

    for (const sh of (gp.ships || [])) {
      entries.push({
        kind: 'ship',
        bucket: 'ships',
        name: sh.name || sh.shipId,
        sub: `Ala ${sh.wingRole || 'Escolta'} · ${sh.shipId || 'Hangar'}`,
        rarity: sh.shipClass || 'Frota ANU',
        raritySlug: sh.deployed ? 'legendary' : 'rare',
        qty: 1,
        equipped: Boolean(sh.deployed),
        isGem: false,
        stats: [
          `Upgrade Nv. ${sh.upgradeLevel || 1}`,
          sh.kills > 0 ? `${fmtNum(sh.kills)} abates` : '',
        ].filter(Boolean),
        extra: sh.deployed ? 'Decola junto com a Nave-Mãe no Espaço 3D' : 'Estacionada no Hangar da Base',
      });
    }

    const filtered = entries.filter((e) => {
      if (filter === 'equipped' && !e.equipped) return false;
      else if (filter !== 'all' && filter !== 'equipped' && e.bucket !== filter) return false;

      if (query) {
        const hay = `${e.name} ${e.sub} ${e.rarity} ${e.extra} ${e.stats.join(' ')}`.toLowerCase();
        if (!hay.includes(query)) return false;
      }
      return true;
    });

    if (summaryLine) {
      summaryLine.textContent = gp.hasSynced
        ? `Exibindo ${filtered.length} de ${entries.length} registros sincronizados do jogo (${(gp.equipped || []).length} equipados · ${(gp.items || []).length} pilhas na mochila · ${(gp.ships || []).length} naves)`
        : 'Aguardando primeira sincronização do jogo para exibir sua mochila completa.';
    }

    if (!entries.length) {
      grid.innerHTML = `
        <div class="dash-empty-state">
          <div class="dash-empty-glyph">✦</div>
          <h4>Seu Inventário do Jogo aparecerá aqui</h4>
          <p>Faça login dentro do jogo <strong>Planets Discover</strong> com esta mesma conta e salve seu progresso. Todos os seus Soberanos, Cristais, Gemas, Armas, Armaduras, Pets e Naves serão espelhados automaticamente neste painel.</p>
        </div>`;
      return;
    }

    if (!filtered.length) {
      grid.innerHTML = `
        <div class="dash-empty-state">
          <h4>Nenhum item encontrado com este filtro</h4>
          <p>Limpe a busca ou troque a categoria acima para visualizar seus itens.</p>
        </div>`;
      return;
    }

    grid.innerHTML = filtered.map((e) => `
      <article class="inv-item-card inv-item-card--${e.raritySlug}">
        <div class="inv-item-head">
          <span class="inv-rarity-pill inv-rarity--${e.raritySlug}">${esc(e.rarity)}</span>
          <div class="inv-item-badges">
            ${e.equipped ? `<span class="inv-equipped-tag">${e.kind === 'ship' ? 'EM FROTA' : 'EQUIPADO'}</span>` : ''}
            ${e.qty > 1 ? `<span class="inv-qty-tag">×${fmtNum(e.qty)}</span>` : ''}
          </div>
        </div>
        <h5 class="inv-item-name">${esc(e.name)}</h5>
        <div class="inv-item-sub">${esc(e.sub)}</div>
        ${e.stats.length ? `<div class="inv-stats-row">${e.stats.map((s) => `<span>${esc(s)}</span>`).join('')}</div>` : ''}
        ${e.extra ? `<p class="inv-item-extra">${esc(e.extra)}</p>` : ''}
      </article>
    `).join('');
  }

  function renderDashboardOrders(d) {
    const orders = Array.isArray(d.orders) ? d.orders : [];
    const life = d.wallet?.purchasedLifetime || {};
    const pending = d.wallet?.pendingPortal || {};
    const displayCur = externalHooks.getDisplayCurrency();
    const rate = global.PD_STORE_CATALOG?.usdToBrlEstimate || 5.65;

    const fmtMoney = (usdCents) => {
      const usd = (Number(usdCents || 0) / 100);
      if (displayCur === 'BRL') return `R$ ${(usd * rate).toFixed(2).replace('.', ',')}`;
      return `US$ ${usd.toFixed(2)}`;
    };

    if ($('dashOrdersStats')) {
      $('dashOrdersStats').innerHTML = `
        <div class="orders-stat-chip"><span>Total de Pedidos</span><strong>${fmtNum(life.totalOrders || 0)}</strong></div>
        <div class="orders-stat-chip"><span>Total Investido</span><strong class="gold-txt">${fmtMoney(life.totalUsdCents || 0)}</strong></div>
        <div class="orders-stat-chip"><span>Soberanos Adquiridos</span><strong>${fmtNum(life.sovereigns || 0)}</strong></div>
        <div class="orders-stat-chip"><span>Aguardando Jogo</span><strong class="${(pending.pendingOrders || 0) > 0 ? 'cyan-txt' : ''}">${fmtNum(pending.pendingOrders || 0)}</strong></div>
      `;
    }

    const listEl = $('dashOrdersList');
    if (!listEl) return;

    const filtered = orders.filter((o) => {
      if (state.orderFilter === 'pending') return !o.deliveredToGame;
      if (state.orderFilter === 'delivered') return o.deliveredToGame;
      return true;
    });

    if (!orders.length) {
      listEl.innerHTML = `
        <div class="dash-empty-state">
          <div class="dash-empty-glyph">❖</div>
          <h4>Nenhuma compra realizada ainda</h4>
          <p>Quando você adquirir pacotes de Soberanos, Minerais, Matéria Orgânica ou Combos na Loja Cósmica, todos os recibos e status de entrega aparecerão aqui.</p>
          <button type="button" class="dash-gold-btn" id="dashOrdersGoStoreBtn">Explorar Loja Cósmica →</button>
        </div>`;
      const goBtn = $('dashOrdersGoStoreBtn');
      if (goBtn) goBtn.onclick = () => { closeDashboard(); externalHooks.openStoreModal('all'); };
      return;
    }

    if (!filtered.length) {
      listEl.innerHTML = `<div class="dash-empty-state"><h4>Nenhum pedido neste filtro</h4><p>Alterne entre Todas, Aguardando Entrega e Entregues no Jogo.</p></div>`;
      return;
    }

    const payNames = { card: 'Cartão', pix: 'PIX', paypal: 'PayPal' };

    listEl.innerHTML = filtered.map((o) => {
      const grants = [];
      if (o.grants?.sovereigns > 0) grants.push(`<span class="order-grant-chip is-gold">+${fmtNum(o.grants.sovereigns)} SOB</span>`);
      if (o.grants?.minerals > 0) grants.push(`<span class="order-grant-chip is-blue">+${fmtNum(o.grants.minerals)} MIN</span>`);
      if (o.grants?.organic > 0) grants.push(`<span class="order-grant-chip is-green">+${fmtNum(o.grants.organic)} ORG</span>`);
      (o.perks || []).forEach((pk) => grants.push(`<span class="order-grant-chip is-perk">✦ ${esc(pk)}</span>`));

      return `
        <article class="order-receipt-card">
          <img src="${esc(o.image || 'assets/store/pack_sob_03_chest.jpg')}" alt="${esc(o.packName)}" class="order-pack-thumb" />
          <div class="order-receipt-main">
            <div class="order-receipt-top">
              <span class="tier-pill tier-pill--${esc(o.tier || 'rare')}">${esc(String(o.tier || 'rare').toUpperCase())}</span>
              <strong>${esc(o.packName)}</strong>
              ${o.quantity > 1 ? `<span class="order-qty-pill">×${o.quantity}</span>` : ''}
            </div>
            <div class="order-receipt-meta">
              <span class="order-code">${esc(o.receiptCode)}</span>
              <span>·</span>
              <span>${fmtDateTime(o.createdAt)}</span>
              <span>·</span>
              <span>${esc(payNames[o.paymentMethod] || o.paymentMethod || 'Cartão')}</span>
            </div>
            <div class="order-grants-row">${grants.join('')}</div>
          </div>
          <div class="order-receipt-right">
            <strong class="order-price">${fmtMoney(o.totalUsdCents)}</strong>
            <span class="order-delivery-pill ${o.deliveredToGame ? 'is-delivered' : 'is-pending'}">
              ${o.deliveredToGame ? '✓ Entregue no Jogo' : '⏳ Aguardando entrar no jogo'}
            </span>
          </div>
        </article>
      `;
    }).join('');
  }

  function renderDashboardAccount(d) {
    const acc = d.account || {};
    const saves = Array.isArray(d.saves) ? d.saves : [];

    if ($('dashCheckpointsBadge')) {
      $('dashCheckpointsBadge').textContent = `${fmtNum(saves.length)} save(s) · ${fmtNum(d.checkpointsCount || 0)} checkpoints`;
    }

    if ($('dashSavesList')) {
      if (!saves.length) {
        $('dashSavesList').innerHTML = `
          <div class="dash-empty-mini">
            <strong>Nenhum save na nuvem encontrado</strong>
            <p>Seus slots de save sincronizam automaticamente com a VPS ao salvar dentro do jogo Planets Discover.</p>
          </div>`;
      } else {
        $('dashSavesList').innerHTML = saves.map((s) => `
          <div class="dash-save-row">
            <div>
              <strong>${esc(s.heroName || s.slot)}</strong>
              <small>${esc(s.slot)} · Nv. ${s.heroLevel || 1}${s.locationLabel ? ` · ${esc(s.locationLabel)}` : ''}</small>
            </div>
            <div class="dash-save-right">
              <span class="dash-mini-badge">v${s.version || 1} · ${fmtBytesShort(s.sizeBytes)}</span>
              <small>${fmtDateTime(s.updatedAt)}</small>
            </div>
          </div>
        `).join('');
      }
    }

    if ($('dashAccountDetails')) {
      $('dashAccountDetails').innerHTML = `
        <div class="acc-detail-row"><span>ID da Conta</span><code>${esc(acc.accountId || '—')}</code></div>
        <div class="acc-detail-row"><span>Usuário</span><strong>@${esc(acc.username || '—')}</strong></div>
        <div class="acc-detail-row"><span>E-mail</span><strong>${esc(acc.email || 'Não vinculado')}</strong></div>
        <div class="acc-detail-row"><span>Membro desde</span><strong>${fmtDateTime(acc.createdAt)}</strong></div>
        <div class="acc-detail-row"><span>Status Premium</span><strong class="${acc.isPremium ? 'gold-txt' : ''}">${acc.isPremium ? 'Ativo' : 'Padrão'}</strong></div>
      `;
    }

    if ($('dashBindEmailForm')) {
      $('dashBindEmailForm').classList.toggle('hidden', Boolean(acc.email));
    }
  }

  // =========================================================================
  // BINDING DE EVENTOS DO DOM (LOGIN, CADASTRO, RECUPERAÇÃO, DASHBOARD)
  // =========================================================================
  function bindDomEvents() {
    // Topbar Entrar / Perfil / Carteira
    if ($('topLoginBtn')) $('topLoginBtn').onclick = () => openAuthModal({ mode: 'login' });
    if ($('profileBtn')) $('profileBtn').onclick = () => openDashboard('overview');
    if ($('walletWidget')) {
      $('walletWidget').addEventListener('click', (e) => {
        if (e.target.closest('#walletTopUpBtn')) return;
        openDashboard('overview');
      });
    }

    // Faixa da Loja
    if ($('storeAuthLoginBtn')) {
      $('storeAuthLoginBtn').onclick = () => openAuthModal({
        mode: 'login',
        contextMessage: 'Entre na sua conta para comprar pacotes e receber os recursos automaticamente no jogo.',
      });
    }
    if ($('storeAuthDashboardBtn')) {
      $('storeAuthDashboardBtn').onclick = () => openDashboard('orders');
    }

    // Abas do Modal Auth
    document.querySelectorAll('[data-auth-mode]').forEach((btn) => {
      btn.onclick = () => {
        setAuthMode(btn.dataset.authMode);
        externalHooks.playSfx('hover');
      };
    });

    // Mostrar/Ocultar senha
    document.querySelectorAll('[data-toggle-pw]').forEach((btn) => {
      btn.onclick = () => {
        const input = $(btn.dataset.togglePw);
        if (!input) return;
        input.type = input.type === 'password' ? 'text' : 'password';
      };
    });

    // Submit Login
    if ($('authLoginForm')) {
      $('authLoginForm').onsubmit = async (e) => {
        e.preventDefault();
        const login = ($('loginIdentifierInput')?.value || '').trim();
        const password = $('loginPasswordInput')?.value || '';
        const remember30d = !!$('loginRememberCheck')?.checked;
        if (!login || !password) {
          setAuthFeedback('Informe seu e-mail ou usuário e sua senha.');
          return;
        }
        const btn = $('loginSubmitBtn');
        if (btn) btn.disabled = true;
        setAuthFeedback('');

        const res = await callBridge('authLogin', { login, password, remember30d });
        if (btn) btn.disabled = false;

        if (!res.ok || !res.data?.ok) {
          setAuthFeedback(res.data?.error || 'E-mail/usuário ou senha incorretos.');
          return;
        }
        const userName = res.data?.account?.displayName || res.data?.account?.username || login;
        $('loginPasswordInput').value = '';
        await completePostAuth(`Bem-vindo de volta, ${userName}!`);
      };
    }

    // Submit Cadastro
    if ($('authRegisterForm')) {
      $('authRegisterForm').onsubmit = async (e) => {
        e.preventDefault();
        const email = ($('regEmailInput')?.value || '').trim();
        const username = ($('regUsernameInput')?.value || '').trim();
        const displayName = ($('regDisplayNameInput')?.value || '').trim() || username;
        const password = $('regPasswordInput')?.value || '';
        const confirm = $('regConfirmInput')?.value || '';
        const remember30d = !!$('regRememberCheck')?.checked;

        if (password !== confirm) {
          setAuthFeedback('As senhas não conferem. Verifique a confirmação.');
          return;
        }
        const btn = $('registerSubmitBtn');
        if (btn) btn.disabled = true;
        setAuthFeedback('');

        const res = await callBridge('authRegister', { email, username, displayName, password, remember30d });
        if (btn) btn.disabled = false;

        if (!res.ok || !res.data?.ok) {
          setAuthFeedback(res.data?.error || 'Não foi possível criar a conta.');
          return;
        }
        $('regPasswordInput').value = '';
        $('regConfirmInput').value = '';
        await completePostAuth(`Conta oficial criada! Bem-vindo, ${displayName}!`);
      };
    }

    // Submit Recuperar Senha (Passo 1: Enviar código)
    if ($('authForgotForm')) {
      $('authForgotForm').onsubmit = async (e) => {
        e.preventDefault();
        const login = ($('recoverIdentifierInput')?.value || '').trim();
        if (!login) return;
        const btn = $('forgotSubmitBtn');
        if (btn) btn.disabled = true;
        const res = await callBridge('authForgotPassword', { login });
        if (btn) btn.disabled = false;
        if (res.ok && res.data?.ok) {
          setAuthFeedback(res.data.message || 'Código enviado! Verifique seu e-mail.', 'success');
        } else {
          setAuthFeedback(res.data?.error || 'Não foi possível enviar o código.', 'error');
        }
      };
    }

    // Submit Recuperar Senha (Passo 2: Confirmar código)
    if ($('authResetForm')) {
      $('authResetForm').onsubmit = async (e) => {
        e.preventDefault();
        const login = ($('recoverIdentifierInput')?.value || '').trim();
        const code = ($('recoverCodeInput')?.value || '').trim();
        const newPassword = $('recoverNewPwInput')?.value || '';
        if (!login) {
          setAuthFeedback('Informe primeiro seu e-mail ou usuário acima.');
          return;
        }
        const btn = $('resetSubmitBtn');
        if (btn) btn.disabled = true;
        const res = await callBridge('authResetPassword', { login, code, newPassword });
        if (btn) btn.disabled = false;
        if (res.ok && res.data?.ok) {
          setAuthMode('login');
          if ($('loginIdentifierInput')) $('loginIdentifierInput').value = login;
          setAuthFeedback(res.data.message || 'Senha redefinida! Já pode entrar.', 'success');
        } else {
          setAuthFeedback(res.data?.error || 'Código inválido ou expirado.', 'error');
        }
      };
    }

    // Dashboard Abas & Controles
    document.querySelectorAll('[data-dash-tab]').forEach((btn) => {
      btn.onclick = () => {
        setDashboardTab(btn.dataset.dashTab);
        externalHooks.playSfx('hover');
      };
    });

    if ($('dashRefreshBtn')) $('dashRefreshBtn').onclick = () => refreshDashboard({ silent: false });
    if ($('dashOpenStoreBtn')) {
      $('dashOpenStoreBtn').onclick = () => {
        closeDashboard();
        externalHooks.openStoreModal('all');
      };
    }
    if ($('dashViewPendingOrdersBtn')) {
      $('dashViewPendingOrdersBtn').onclick = () => {
        state.orderFilter = 'pending';
        document.querySelectorAll('[data-order-filter]').forEach((b) => b.classList.toggle('active', b.dataset.orderFilter === 'pending'));
        setDashboardTab('orders');
        renderDashboardOrders(state.dashboard || {});
      };
    }

    // Inventário: Busca & Filtros
    if ($('dashInvSearch')) {
      $('dashInvSearch').addEventListener('input', (e) => {
        state.invQuery = e.target.value || '';
        if (state.dashboard) renderDashboardInventory(state.dashboard);
      });
    }
    document.querySelectorAll('[data-inv-filter]').forEach((btn) => {
      btn.onclick = () => {
        state.invFilter = btn.dataset.invFilter || 'all';
        document.querySelectorAll('[data-inv-filter]').forEach((b) => b.classList.toggle('active', b === btn));
        if (state.dashboard) renderDashboardInventory(state.dashboard);
        externalHooks.playSfx('hover');
      };
    });

    // Compras: Filtros
    document.querySelectorAll('[data-order-filter]').forEach((btn) => {
      btn.onclick = () => {
        state.orderFilter = btn.dataset.orderFilter || 'all';
        document.querySelectorAll('[data-order-filter]').forEach((b) => b.classList.toggle('active', b === btn));
        if (state.dashboard) renderDashboardOrders(state.dashboard);
        externalHooks.playSfx('hover');
      };
    });

    // Vincular E-mail
    if ($('dashBindEmailForm')) {
      $('dashBindEmailForm').onsubmit = async (e) => {
        e.preventDefault();
        const email = ($('dashBindEmailInput')?.value || '').trim();
        if (!email) return;
        const res = await callBridge('authSetEmail', { email });
        if (res.ok && res.data?.ok) {
          externalHooks.showToast('E-mail vinculado com sucesso!');
          await refreshDashboard({ silent: true });
        } else {
          externalHooks.showToast(res.data?.error || 'Não foi possível salvar o e-mail.');
        }
      };
    }

    // Alterar Senha
    if ($('dashChangePwForm')) {
      $('dashChangePwForm').onsubmit = async (e) => {
        e.preventDefault();
        const cur = $('dashCurPwInput')?.value || '';
        const nw = $('dashNewPwInput')?.value || '';
        const cf = $('dashConfirmPwInput')?.value || '';
        const msg = $('dashSecurityMsg');
        const showSec = (text, kind) => {
          if (!msg) return;
          msg.textContent = text;
          msg.className = `auth-feedback is-${kind}`;
        };
        if (nw !== cf) {
          showSec('As novas senhas não conferem.', 'error');
          return;
        }
        const res = await callBridge('authChangePassword', { currentPassword: cur, newPassword: nw, remember30d: true });
        if (res.ok && res.data?.ok) {
          $('dashCurPwInput').value = '';
          $('dashNewPwInput').value = '';
          $('dashConfirmPwInput').value = '';
          showSec('Senha atualizada! Sessões antigas foram encerradas.', 'success');
        } else {
          showSec(res.data?.error || 'Não foi possível alterar a senha.', 'error');
        }
      };
    }

    // Logout
    const doLogout = async (all) => {
      await callBridge('authLogout', { all });
      applyAccountState({ authenticated: false, dashboard: null });
      closeDashboard();
      externalHooks.showToast(all ? 'Todas as sessões foram encerradas.' : 'Você saiu da sua conta.');
    };
    if ($('dashLogoutTopBtn')) $('dashLogoutTopBtn').onclick = () => doLogout(false);
    if ($('dashLogoutBtn')) $('dashLogoutBtn').onclick = () => doLogout(false);
    if ($('dashLogoutAllBtn')) $('dashLogoutAllBtn').onclick = () => doLogout(true);
  }

  function init(hooks = {}) {
    externalHooks = { ...externalHooks, ...hooks };
    bindDomEvents();
    renderTopbarAccount();
    renderStoreAuthStrip();
    if (!isWebView && getBrowserToken()) {
      refreshDashboard({ silent: true });
    }
  }

  global.PDPortalAccount = {
    init,
    isAuthenticated: () => state.authenticated,
    getDashboard: () => state.dashboard,
    getEffectiveWallet,
    openAuthModal,
    closeAuthModal,
    openDashboard,
    closeDashboard,
    refreshDashboard,
    submitAuthenticatedCheckout,
    handleWebViewMessage,
    onStateChange: (fn) => { listeners.add(fn); return () => listeners.delete(fn); },
  };
})(window);
