(() => {
  'use strict';

  const PRODUCT_EMOJIS = {
    1: '💧',
    2: '🍋',
    3: '🍿',
    4: '🍫',
    5: '🧻',
    6: '🔋'
  };

  const TYPE_LABELS = {
    initialCapital: 'Стартовый капитал',
    purchase: 'Закупка',
    sale: 'Продажа',
    rent: 'Аренда',
    marketing: 'Маркетинг',
    withdrawal: 'Вывод игроку'
  };

  const SOURCE_LABELS = {
    initial: 'Старт',
    manual: 'Вручную',
    automation: 'Автозакупка',
    system: 'Система'
  };

  const moneyFormatter = new Intl.NumberFormat('ru-RU', {
    style: 'currency',
    currency: 'RUB',
    minimumFractionDigits: 2,
    maximumFractionDigits: 2
  });
  const twoDigitFormatter = new Intl.NumberFormat('ru-RU', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2
  });
  const integerFormatter = new Intl.NumberFormat('ru-RU', {
    maximumFractionDigits: 0
  });

  const client = {
    state: null,
    report: null,
    operations: null,
    selectedStoreId: null,
    pnlPeriod: 'all',
    productFilters: {
      search: '',
      category: 'all',
      stock: 'all'
    },
    operationFilters: {
      q: '',
      type: '',
      storeId: '',
      productId: '',
      day: '',
      source: ''
    },
    operationPage: 1,
    daySummary: null,
    busy: false,
    reportRequestId: 0,
    operationsRequestId: 0
  };

  class ApiError extends Error {
    constructor(message, status = 0, code = null, details = null) {
      super(message);
      this.name = 'ApiError';
      this.status = status;
      this.code = code;
      this.details = details;
    }
  }

  const $ = (id) => document.getElementById(id);

  function asNumber(value) {
    if (value === null || value === undefined || value === '') {
      return null;
    }
    const number = Number(value);
    return Number.isFinite(number) ? number : null;
  }

  function roundMoney(value) {
    return Math.round((Number(value) + Number.EPSILON) * 100) / 100;
  }

  function formatMoney(value) {
    const number = asNumber(value);
    return number === null ? '—' : moneyFormatter.format(number);
  }

  function format2(value) {
    const number = asNumber(value);
    return number === null ? '—' : twoDigitFormatter.format(number);
  }

  function formatSignedMoney(value) {
    const number = asNumber(value);
    if (number === null) {
      return '—';
    }
    if (number === 0) {
      return formatMoney(0);
    }
    return `${number > 0 ? '+' : '−'}${formatMoney(Math.abs(number))}`;
  }

  function formatQuantity(value) {
    const number = asNumber(value);
    return number === null ? '—' : `${integerFormatter.format(number)} шт.`;
  }

  function formatSignedStock(value) {
    const number = asNumber(value);
    if (number === null) {
      return '—';
    }
    if (number === 0) {
      return '0 шт.';
    }
    return `${number > 0 ? '+' : '−'}${integerFormatter.format(Math.abs(number))} шт.`;
  }

  function formatCount(value) {
    const number = asNumber(value);
    return number === null ? '—' : integerFormatter.format(number);
  }

  function formatDay(day) {
    const number = asNumber(day);
    if (number === 0) {
      return 'Старт';
    }
    return `День ${number}`;
  }

  function formatSignal(signal) {
    if (!signal) {
      return 'Сигналов пока нет.';
    }
    const day = asNumber(signal.day);
    const rawText = typeof signal.text === 'string' ? signal.text : '';
    const prefix = day === null ? null : `День ${day}: `;
    const text = prefix && rawText.startsWith(prefix) ? rawText.slice(prefix.length) : rawText;
    return day === null ? (text || '—') : `День ${day}: ${text || '—'}`;
  }

  function escapeHtml(value) {
    return String(value)
      .replaceAll('&', '&amp;')
      .replaceAll('<', '&lt;')
      .replaceAll('>', '&gt;')
      .replaceAll('"', '&quot;')
      .replaceAll("'", '&#039;');
  }

  function setText(id, value) {
    const element = $(id);
    if (element) {
      element.textContent = value;
    }
  }

  function readNumberValue(input) {
    if (!input) {
      return null;
    }
    const raw = input.value;
    if (raw === null || raw === undefined) {
      return null;
    }
    const normalized = String(raw).trim().replace(',', '.');
    if (normalized === '') {
      return null;
    }
    const number = Number(normalized);
    return Number.isFinite(number) ? number : null;
  }

  function readNumber(id) {
    return readNumberValue($(id));
  }

  function selectedStore() {
    if (!client.state) {
      return null;
    }
    return client.state.stores.find((store) => store.id === client.selectedStoreId) || null;
  }

  function selectedStoreStock(product) {
    return product.stockByStore.find((stock) => stock.storeId === client.selectedStoreId)
      || { quantity: 0, expectedUnits: 0, thresholdUnits: 0, targetUnits: 0 };
  }

  function errorMessage(error) {
    if (error instanceof ApiError && error.message) {
      return error.message;
    }
    return 'Не удалось связаться с сервером.';
  }

  async function requestJson(url, options = {}) {
    const headers = {
      Accept: 'application/json',
      ...(options.headers || {})
    };
    let response;
    try {
      response = await fetch(url, {
        cache: 'no-store',
        ...options,
        headers
      });
    } catch {
      throw new ApiError('Не удалось связаться с сервером.');
    }

    const raw = await response.text();
    let payload = null;
    if (raw) {
      try {
        payload = JSON.parse(raw);
      } catch {
        payload = null;
      }
    }

    if (!response.ok) {
      const apiError = payload && payload.error;
      throw new ApiError(
        apiError && apiError.message ? apiError.message : 'Ошибка сервера. Попробуйте ещё раз.',
        response.status,
        apiError ? apiError.code : null,
        apiError ? apiError.details : null
      );
    }

    return payload;
  }

  function apiJson(method, url, body) {
    const options = { method };
    if (body !== undefined) {
      options.headers = { 'Content-Type': 'application/json' };
      options.body = JSON.stringify(body);
    }
    return requestJson(url, options);
  }

  function showToast(message, type = 'info') {
    const container = $('toast-container');
    if (!container) {
      return;
    }

    const toast = document.createElement('div');
    toast.className = `toast toast-new toast-${type}`;
    toast.setAttribute('role', type === 'error' ? 'alert' : 'status');

    const text = document.createElement('span');
    text.className = 'toast-text';
    text.textContent = message;

    const close = document.createElement('button');
    close.type = 'button';
    close.className = 'toast-close';
    close.setAttribute('aria-label', 'Закрыть уведомление');
    close.textContent = '×';

    const remove = () => {
      if (!toast.isConnected) {
        return;
      }
      toast.classList.add('toast-new');
      window.setTimeout(() => toast.remove(), 160);
    };

    close.addEventListener('click', remove);
    toast.append(text, close);
    while (container.children.length >= 3) {
      const removable = Array.from(container.children)
        .find((child) => !child.classList.contains('toast-error'));
      if (!removable) {
        break;
      }
      removable.remove();
    }
    container.append(toast);
    requestAnimationFrame(() => toast.classList.remove('toast-new'));
    window.setTimeout(remove, type === 'error' || type === 'warning' ? 8000 : 4500);
  }

  function showLoadingOverlay(message) {
    const overlay = $('loading-overlay');
    if (!overlay) {
      return;
    }
    overlay.hidden = false;
    setText('loading-text', message);
    $('btn-retry-load').hidden = true;
  }

  function hideLoadingOverlay() {
    const overlay = $('loading-overlay');
    if (overlay) {
      overlay.hidden = true;
    }
  }

  function showLoadingError(message) {
    const overlay = $('loading-overlay');
    if (!overlay) {
      return;
    }
    overlay.hidden = false;
    setText('loading-text', message);
    $('btn-retry-load').hidden = false;
  }

  function syncBusyState() {
    document.querySelectorAll('[data-mutating]').forEach((button) => {
      button.disabled = client.busy;
    });
    document.body.classList.toggle('is-busy', client.busy);
    const main = $('app-main');
    if (main) {
      main.setAttribute('aria-busy', client.busy ? 'true' : 'false');
    }
  }

  function setBusy(busy) {
    client.busy = busy;
    syncBusyState();
  }

  async function runMutation(action) {
    if (client.busy) {
      return;
    }
    setBusy(true);
    try {
      await action();
    } catch (error) {
      showToast(errorMessage(error), 'error');
    } finally {
      setBusy(false);
    }
  }

  function normalizeSelections() {
    if (!client.state) {
      return;
    }

    const stores = client.state.stores || [];
    if (!stores.some((store) => store.id === client.selectedStoreId)) {
      client.selectedStoreId = stores.length ? stores[0].id : null;
    }

    const currentDay = asNumber(client.state.game.day) || 0;
    if (client.pnlPeriod !== 'all') {
      const day = asNumber(client.pnlPeriod);
      if (day === null || !Number.isInteger(day) || day < 1 || day > currentDay) {
        client.pnlPeriod = 'all';
      }
    }

    const filters = client.operationFilters;
    if (filters.type && !TYPE_LABELS[filters.type]) {
      filters.type = '';
    }
    if (filters.source && !SOURCE_LABELS[filters.source]) {
      filters.source = '';
    }
    if (filters.storeId !== '' && filters.storeId !== '0'
      && !stores.some((store) => String(store.id) === filters.storeId)) {
      filters.storeId = '';
    }
    if (filters.productId !== ''
      && !client.state.products.some((product) => String(product.id) === filters.productId)) {
      filters.productId = '';
    }
    if (filters.day !== '') {
      const day = asNumber(filters.day);
      if (day === null || !Number.isInteger(day) || day < 0 || day > currentDay) {
        filters.day = '';
      }
    }

    if (client.productFilters.category !== 'all'
      && !client.state.products.some((product) => product.category === client.productFilters.category)) {
      client.productFilters.category = 'all';
    }
    if (!['all', 'in', 'out'].includes(client.productFilters.stock)) {
      client.productFilters.stock = 'all';
    }
  }

  async function refreshGameState() {
    const state = await requestJson('/api/state');
    applyState(state);
  }

  function applyState(state) {
    client.state = state;
    normalizeSelections();
    renderAll();
  }

  async function loadReport() {
    const requestId = ++client.reportRequestId;
    const url = client.pnlPeriod === 'all'
      ? '/api/report'
      : `/api/report?day=${encodeURIComponent(client.pnlPeriod)}`;

    try {
      const report = await requestJson(url);
      if (requestId !== client.reportRequestId) {
        return;
      }
      client.report = report;
      renderReport();
    } catch (error) {
      if (requestId !== client.reportRequestId) {
        return;
      }
      showToast(errorMessage(error), 'error');
    }
  }

  function buildOperationQuery(page) {
    const params = new URLSearchParams();
    params.set('page', String(page));
    params.set('pageSize', '25');

    const filters = client.operationFilters;
    for (const key of ['type', 'storeId', 'productId', 'day', 'source', 'q']) {
      const value = filters[key];
      if (value !== null && value !== undefined && value !== '') {
        params.set(key, String(value));
      }
    }

    return params;
  }

  async function loadOperations(page = 1) {
    const requestId = ++client.operationsRequestId;
    const params = buildOperationQuery(page);

    try {
      const operations = await requestJson(`/api/operations?${params.toString()}`);
      if (requestId !== client.operationsRequestId) {
        return;
      }
      client.operations = operations;
      client.operationPage = operations.page;
      renderOperations();
    } catch (error) {
      if (requestId !== client.operationsRequestId) {
        return;
      }
      showToast(errorMessage(error), 'error');
    }
  }

  async function refreshJournalAndReport() {
    client.operationPage = 1;
    await Promise.all([loadReport(), loadOperations(1)]);
  }

  function renderHeader() {
    const game = client.state.game;
    setText('stage-badge', game.stage.name);
    setText('day-counter', `День ${game.day}`);
  }

  function setProgress(id, current, required) {
    const progress = $(id);
    if (!progress) {
      return;
    }
    const max = Math.max(0, asNumber(required) || 0);
    progress.max = max > 0 ? max : 1;
    progress.value = Math.min(Math.max(asNumber(current) || 0, 0), progress.max);
  }

  function renderStage() {
    const game = client.state.game;
    const stage = game.stage;
    const nextStage = game.nextStage;

    setText('stage-current-name', stage.name);
    setText('stage-rent', formatMoney(stage.rentPerDay));
    setText('stage-store-count', String(client.state.stores.length));
    setText('stage-traffic', `×${format2(stage.trafficMultiplier)}`);

    const progressGrid = $('stage-progress-grid');
    const nextBlock = $('stage-next-block');
    const finalLabel = $('stage-final-label');
    const advanceButton = $('btn-advance-stage');

    if (!nextStage) {
      progressGrid.hidden = true;
      nextBlock.hidden = true;
      finalLabel.hidden = false;
      advanceButton.hidden = true;
      return;
    }

    progressGrid.hidden = false;
    nextBlock.hidden = false;
    finalLabel.hidden = true;

    setText('stage-revenue-current', formatMoney(game.stageRevenue));
    setText('stage-revenue-required', formatMoney(nextStage.requirements.stageRevenue));
    setText('stage-cash-current', formatMoney(client.state.metrics.cash));
    setText('stage-cash-required', formatMoney(nextStage.requirements.cash));
    setProgress('stage-revenue-progress', game.stageRevenue, nextStage.requirements.stageRevenue);
    setProgress('stage-cash-progress', client.state.metrics.cash, nextStage.requirements.cash);

    setText('stage-next-name', nextStage.name);
    $('stage-next-unlocks').innerHTML = (nextStage.unlocks || [])
      .map((unlock) => `<li>${escapeHtml(unlock)}</li>`)
      .join('');

    advanceButton.hidden = !nextStage.ready;
    advanceButton.textContent = `Открыть этап «${nextStage.name}»`;
  }

  function renderStoreSelector() {
    const select = $('select-store');
    const stores = client.state.stores;
    select.innerHTML = stores
      .map((store) => `<option value="${store.id}">${escapeHtml(store.name)}</option>`)
      .join('');
    select.value = client.selectedStoreId === null ? '' : String(client.selectedStoreId);
    select.disabled = stores.length <= 1;
  }

  function renderScene() {
    const state = client.state;
    const store = selectedStore();
    const storeId = client.selectedStoreId;
    const scene = $('shop-scene');
    scene.dataset.stage = state.game.stage.code;
    setText('scene-store-name', store ? store.name : '—');

    let expectedTotal = 0;
    const shelf = [];

    for (const product of state.products) {
      const stock = product.stockByStore.find((item) => item.storeId === storeId)
        || { quantity: 0, expectedUnits: 0 };
      expectedTotal += stock.expectedUnits || 0;

      const emoji = PRODUCT_EMOJIS[product.id] || '📦';
      shelf.push(
        `<div class="shelf-item ${stock.quantity > 0 ? '' : 'is-empty'}" title="${escapeHtml(product.name)}">`
        + `<span class="shelf-emoji" aria-hidden="true">${emoji}</span>`
        + `<span class="shelf-name">${escapeHtml(product.name)}</span>`
        + `<span class="shelf-count">${formatQuantity(stock.quantity)}</span>`
        + '</div>'
      );
    }

    setText('scene-expected', String(expectedTotal));

    const customers = $('scene-customers');
    if (expectedTotal <= 0) {
      customers.innerHTML = '<span class="customer-empty">Покупателей пока нет.</span>';
    } else {
      const iconCount = Math.min(expectedTotal, 12);
      let html = '';
      for (let index = 0; index < iconCount; index += 1) {
        html += '<span class="customer-icon" aria-hidden="true">🧍</span>';
      }
      if (expectedTotal > 12) {
        html += `<span class="customer-more">и ещё ${expectedTotal - 12}</span>`;
      }
      customers.innerHTML = html;
    }

    $('scene-shelf').innerHTML = shelf.join('');
  }

  function renderMetrics() {
    const metrics = client.state.metrics;
    setText('metric-cash', formatMoney(metrics.cash));
    setText('metric-revenue', formatMoney(metrics.revenue));
    setText('metric-purchases', formatMoney(metrics.purchases));
    setText('metric-rent', formatMoney(metrics.rent));
    setText('metric-marketing', formatMoney(metrics.marketing));
    setText('metric-profit', formatMoney(metrics.profit));
    setText('metric-withdrawn', formatMoney(metrics.withdrawn));
    setText('metric-available', formatMoney(metrics.available));
  }

  function renderProductFilters() {
    const categories = new Map();
    for (const product of client.state.products) {
      if (!categories.has(product.category)) {
        categories.set(product.category, product.categoryName);
      }
    }

    if (client.productFilters.category !== 'all' && !categories.has(client.productFilters.category)) {
      client.productFilters.category = 'all';
    }

    const categorySelect = $('product-category-filter');
    categorySelect.innerHTML = '<option value="all">Все категории</option>'
      + Array.from(categories.entries())
        .map(([code, name]) => `<option value="${escapeHtml(code)}">${escapeHtml(name)}</option>`)
        .join('');
    categorySelect.value = client.productFilters.category;

    $('product-search').value = client.productFilters.search;
    $('product-stock-filter').value = client.productFilters.stock;
  }

  function renderProductRows() {
    const tbody = $('products-body');
    const state = client.state;
    if (!tbody || !state) {
      return;
    }

    const search = client.productFilters.search.trim().toLocaleLowerCase('ru');
    const category = client.productFilters.category;
    const stockFilter = client.productFilters.stock;
    const storeId = client.selectedStoreId;

    const products = state.products.filter((product) => {
      if (category !== 'all' && product.category !== category) {
        return false;
      }
      if (search && !`${product.name} ${product.categoryName}`.toLocaleLowerCase('ru').includes(search)) {
        return false;
      }
      const stock = product.stockByStore.find((item) => item.storeId === storeId);
      const quantity = stock ? stock.quantity : 0;
      if (stockFilter === 'in' && quantity <= 0) {
        return false;
      }
      if (stockFilter === 'out' && quantity !== 0) {
        return false;
      }
      return true;
    });

    if (products.length === 0) {
      tbody.innerHTML = '<tr><td colspan="7" class="empty-cell">Ничего не найдено</td></tr>';
      syncBusyState();
      return;
    }

    tbody.innerHTML = products.map((product) => {
      const stock = selectedStoreStock(product);
      const emoji = PRODUCT_EMOJIS[product.id] || '📦';
      return `<tr id="product-row-${product.id}">`
        + `<td><span class="product-name"><span class="product-emoji" aria-hidden="true">${emoji}</span>${escapeHtml(product.name)}</span></td>`
        + `<td>${escapeHtml(product.categoryName)}</td>`
        + `<td class="num">${formatMoney(product.purchasePrice)}</td>`
        + `<td class="num">${formatMoney(product.basePrice)}</td>`
        + '<td><div class="price-control">'
        + `<input id="price-input-${product.id}" class="price-input" type="number" step="0.01"`
        + ` min="${Number(product.minPrice).toFixed(2)}" max="${Number(product.maxPrice).toFixed(2)}"`
        + ` value="${Number(product.currentPrice).toFixed(2)}" inputmode="decimal"`
        + ` data-price-input="${product.id}" data-product-id="${product.id}"`
        + ` aria-label="Текущая цена: ${escapeHtml(product.name)}">`
        + `<button id="price-save-${product.id}" class="btn btn-secondary btn-small" type="button"`
        + ` data-save-price="${product.id}" data-mutating>Сохранить</button>`
        + '</div></td>'
        + `<td class="num"><span class="stock-quantity">${formatQuantity(stock.quantity)}</span></td>`
        + `<td class="num">${formatQuantity(stock.expectedUnits)}</td>`
        + '</tr>';
    }).join('');

    syncBusyState();
  }

  function updatePurchaseCost() {
    const state = client.state;
    if (!state) {
      return;
    }
    const select = $('purchase-product');
    const productId = asNumber(select.value);
    const product = state.products.find((item) => item.id === productId);
    const quantity = readNumber('purchase-quantity');

    if (!product || quantity === null || quantity <= 0) {
      setText('purchase-cost', '—');
      return;
    }

    setText('purchase-cost', formatMoney(product.purchasePrice * quantity));
  }

  function renderPurchaseOptions() {
    const select = $('purchase-product');
    const previous = select.value;
    const products = client.state.products;

    select.innerHTML = products
      .map((product) => `<option value="${product.id}">${escapeHtml(product.name)} — ${escapeHtml(formatMoney(product.purchasePrice))}</option>`)
      .join('');

    if (previous && products.some((product) => String(product.id) === previous)) {
      select.value = previous;
    } else if (products.length > 0) {
      select.value = String(products[0].id);
    }

    updatePurchaseCost();
  }

  function renderPurchaseStore() {
    const store = selectedStore();
    setText('purchase-store-name', store ? store.name : '—');
  }

  function renderWithdrawal() {
    setText('withdraw-available', formatMoney(client.state.metrics.available));
  }

  function renderDayControls() {
    const game = client.state.game;
    const marketing = $('marketing-budget');
    marketing.value = Number(game.marketingBudget).toFixed(2);
    marketing.max = String(game.marketingBudgetMax);
    $('generator-days').max = String(game.generatorMaxDays);
  }

  function renderAdaptation() {
    const adaptation = client.state.adaptation;
    const products = client.state.products;

    $('category-weights-body').innerHTML = adaptation.categoryWeights
      .map((weight) => `<tr>`
        + `<td>${escapeHtml(weight.name)}</td>`
        + `<td class="num">${format2(weight.weight)}</td>`
        + `<td class="num">${format2(weight.initial)}</td>`
        + `<td>${format2(weight.min)}–${format2(weight.max)}</td>`
        + '</tr>')
      .join('') || '<tr><td colspan="4" class="empty-cell">Нет данных.</td></tr>';

    setText('weights-signal', formatSignal(adaptation.weightsLastSignal));

    $('elasticity-body').innerHTML = products
      .map((product) => `<tr>`
        + `<td>${escapeHtml(product.name)}</td>`
        + `<td>${escapeHtml(product.categoryName)}</td>`
        + `<td class="num">${format2(product.elasticity)}</td>`
        + `<td class="signal-cell">${escapeHtml(formatSignal(product.lastElasticitySignal))}</td>`
        + '</tr>')
      .join('') || '<tr><td colspan="4" class="empty-cell">Нет данных.</td></tr>';

    setText(
      'elasticity-initial-range',
      `Начальное значение: ${format2(adaptation.elasticity.initial)}; диапазон: ${format2(adaptation.elasticity.min)}–${format2(adaptation.elasticity.max)}.`
    );

    setText('threshold-days', `${format2(adaptation.thresholdDays)} дн.`);
    setText(
      'threshold-initial',
      `Начальное значение: ${format2(adaptation.thresholdInitialDays)} дн.; диапазон: ${format2(adaptation.thresholdMinDays)}–${format2(adaptation.thresholdMaxDays)} дн.`
    );
    setText('threshold-signal', formatSignal(adaptation.thresholdLastSignal));

    renderThresholdUnits();
  }

  function renderThresholdUnits() {
    const state = client.state;
    const store = selectedStore();
    const body = $('threshold-units-body');

    setText(
      'threshold-store-note',
      store
        ? `Порог и цель показаны для магазина «${store.name}».`
        : 'Порог и цель показаны для выбранного магазина.'
    );

    body.innerHTML = state.products
      .map((product) => {
        const stock = selectedStoreStock(product);
        return `<tr>`
          + `<td>${escapeHtml(product.name)}</td>`
          + `<td class="num">${formatQuantity(stock.expectedUnits)}</td>`
          + `<td class="num">${formatQuantity(stock.thresholdUnits)}</td>`
          + `<td class="num">${formatQuantity(stock.targetUnits)}</td>`
          + '</tr>';
      })
      .join('') || '<tr><td colspan="4" class="empty-cell">Нет данных.</td></tr>';
  }

  function renderAutomation() {
    const automation = client.state.automation;
    const target = $('automation-target-days');

    $('automation-enabled').checked = Boolean(automation.enabled);
    target.value = Number(automation.targetStockDays).toFixed(2);
    target.min = String(automation.targetStockMinDays);
    target.max = String(automation.targetStockMaxDays);
    setText(
      'automation-target-hint',
      `Доступный диапазон: ${format2(automation.targetStockMinDays)}–${format2(automation.targetStockMaxDays)} дня.`
    );
    setText('automation-threshold-days', `${format2(client.state.adaptation.thresholdDays)} дн.`);

    if (automation.lastRun) {
      setText(
        'automation-last-run',
        `День ${automation.lastRun.day}: заказано ${formatCount(automation.lastRun.ordersPlaced)}, пропущено ${formatCount(automation.lastRun.ordersSkipped)}.`
      );
      setText('automation-message', automation.lastRun.message || 'Пропусков не было.');
    } else {
      setText('automation-last-run', 'Ещё не запускалась.');
      setText('automation-message', '—');
    }
  }

  function renderReconciliation() {
    const metrics = client.state.metrics;
    const cashCalculated = roundMoney(metrics.initialCapital + metrics.profit - metrics.withdrawn);
    const availableCalculated = roundMoney(Math.max(0, metrics.profit - metrics.withdrawn));
    const profitCalculated = roundMoney(metrics.revenue - metrics.purchases - metrics.rent - metrics.marketing);
    const stockTotal = client.state.products.reduce(
      (total, product) => total + product.stockByStore.reduce(
        (sum, stock) => sum + stock.quantity,
        0
      ),
      0
    );

    setText('recon-cash', formatMoney(metrics.cash));
    setText(
      'recon-cash-formula',
      `${formatMoney(metrics.initialCapital)} + ${formatMoney(metrics.profit)} − ${formatMoney(metrics.withdrawn)} = ${formatMoney(cashCalculated)}`
    );
    setText('recon-available', formatMoney(metrics.available));
    setText(
      'recon-available-formula',
      `max(0, ${formatMoney(metrics.profit)} − ${formatMoney(metrics.withdrawn)}) = ${formatMoney(availableCalculated)}`
    );
    setText('recon-profit', formatMoney(metrics.profit));
    setText(
      'recon-profit-formula',
      `${formatMoney(metrics.revenue)} − ${formatMoney(metrics.purchases)} − ${formatMoney(metrics.rent)} − ${formatMoney(metrics.marketing)} = ${formatMoney(profitCalculated)}`
    );
    setText('recon-stock', formatQuantity(stockTotal));
    setText('recon-stock-formula', 'Сумма остатков активных товаров по всем магазинам.');

    const status = $('reconciliation-status');
    const ok = Math.abs(cashCalculated - metrics.cash) < 0.005
      && Math.abs(availableCalculated - metrics.available) < 0.005
      && Math.abs(profitCalculated - metrics.profit) < 0.005;
    status.textContent = ok ? 'Сходится' : 'Есть расхождение';
    status.classList.toggle('is-ok', ok);
    status.classList.toggle('is-bad', !ok);
  }

  function renderPnlPeriodOptions() {
    const select = $('pnl-period');
    const currentDay = asNumber(client.state.game.day) || 0;

    if (client.pnlPeriod !== 'all') {
      const selected = asNumber(client.pnlPeriod);
      if (selected === null || !Number.isInteger(selected) || selected < 1 || selected > currentDay) {
        client.pnlPeriod = 'all';
      }
    }

    let html = '<option value="all">Всё время</option>';
    for (let day = 1; day <= currentDay; day += 1) {
      html += `<option value="${day}">День ${day}</option>`;
    }
    select.innerHTML = html;
    select.value = String(client.pnlPeriod);
  }

  function renderReport() {
    const report = client.report;
    if (!report) {
      setText('pnl-revenue', '—');
      setText('pnl-purchases', '—');
      setText('pnl-rent', '—');
      setText('pnl-marketing', '—');
      setText('pnl-profit', '—');
      setText('pnl-withdrawn', '—');
      setText('pnl-formula', '—');
      return;
    }

    setText('pnl-revenue', formatMoney(report.revenue));
    setText('pnl-purchases', formatMoney(report.purchases));
    setText('pnl-rent', formatMoney(report.rent));
    setText('pnl-marketing', formatMoney(report.marketing));
    setText('pnl-profit', formatMoney(report.profit));
    setText('pnl-withdrawn', formatMoney(report.withdrawn));
    setText(
      'pnl-formula',
      `Выручка ${formatMoney(report.revenue)} − закупки ${formatMoney(report.purchases)} − аренда ${formatMoney(report.rent)} − маркетинг ${formatMoney(report.marketing)} = прибыль ${formatMoney(report.profit)}`
    );
  }

  function renderOperationFilterOptions() {
    const state = client.state;
    const filters = client.operationFilters;
    const currentDay = asNumber(state.game.day) || 0;

    if (filters.storeId !== '' && filters.storeId !== '0'
      && !state.stores.some((store) => String(store.id) === filters.storeId)) {
      filters.storeId = '';
    }
    if (filters.productId !== ''
      && !state.products.some((product) => String(product.id) === filters.productId)) {
      filters.productId = '';
    }
    if (filters.day !== '') {
      const day = asNumber(filters.day);
      if (day === null || !Number.isInteger(day) || day < 0 || day > currentDay) {
        filters.day = '';
      }
    }

    $('operation-store-filter').innerHTML = '<option value="">Все магазины</option>'
      + '<option value="0">Весь бизнес</option>'
      + state.stores
        .map((store) => `<option value="${store.id}">${escapeHtml(store.name)}</option>`)
        .join('');
    $('operation-product-filter').innerHTML = '<option value="">Все товары</option>'
      + state.products
        .map((product) => `<option value="${product.id}">${escapeHtml(product.name)}</option>`)
        .join('');
    $('operation-day-filter').innerHTML = '<option value="">Все дни</option>'
      + '<option value="0">Старт (день 0)</option>'
      + Array.from({ length: currentDay }, (_, index) => `<option value="${index + 1}">День ${index + 1}</option>`)
        .join('');

    $('operation-search').value = filters.q;
    $('operation-type-filter').value = filters.type;
    $('operation-store-filter').value = filters.storeId;
    $('operation-product-filter').value = filters.productId;
    $('operation-day-filter').value = filters.day;
    $('operation-source-filter').value = filters.source;
  }

  function renderOperations() {
    const operations = client.operations;
    const prev = $('operations-prev');
    const next = $('operations-next');

    if (!operations) {
      prev.disabled = true;
      next.disabled = true;
      return;
    }

    const body = $('operations-body');
    if (!operations.items || operations.items.length === 0) {
      body.innerHTML = '<tr><td colspan="9" class="empty-cell">Операций не найдено</td></tr>';
    } else {
      body.innerHTML = operations.items.map((operation) => {
        const type = TYPE_LABELS[operation.type] || operation.type;
        const source = SOURCE_LABELS[operation.source] || operation.source;
        const store = operation.storeId === null
          ? 'Весь бизнес'
          : (operation.storeName || '—');
        const product = operation.productId === null
          ? '—'
          : (operation.productName || '—');
        const unitPrice = operation.unitPrice === null
          ? '—'
          : formatMoney(operation.unitPrice);

        return `<tr id="operation-row-${operation.id}">`
          + `<td>${escapeHtml(formatDay(operation.gameDay))}</td>`
          + `<td>${escapeHtml(type)}</td>`
          + `<td>${escapeHtml(store)}</td>`
          + `<td>${escapeHtml(product)}</td>`
          + `<td class="num">${escapeHtml(formatQuantity(operation.quantity))}</td>`
          + `<td class="num">${escapeHtml(unitPrice)}</td>`
          + `<td class="num">${escapeHtml(formatSignedMoney(operation.cashDelta))}</td>`
          + `<td class="num">${escapeHtml(formatSignedStock(operation.stockDelta))}</td>`
          + `<td>${escapeHtml(source)}</td>`
          + '</tr>';
      }).join('');
    }

    setText('operations-total', formatCount(operations.total));
    setText('operations-cash-total', formatSignedMoney(operations.totals.cashDelta));
    setText('operations-stock-total', formatSignedStock(operations.totals.stockDelta));
    setText('operations-page-info', `Страница ${operations.page} из ${operations.totalPages}`);
    prev.disabled = operations.page <= 1;
    next.disabled = operations.page >= operations.totalPages;
  }

  function summaryTitle(summary) {
    if (!summary || summary.daysProcessed <= 0) {
      return 'Итог прогона';
    }
    if (summary.fromDay !== null && summary.fromDay === summary.toDay) {
      return `Итог дня ${summary.fromDay}`;
    }
    if (summary.fromDay !== null && summary.toDay !== null) {
      return `Итог дней ${summary.fromDay}–${summary.toDay}`;
    }
    return 'Итог';
  }

  function renderDaySummary(summary) {
    const panel = $('day-summary-panel');
    if (!summary) {
      panel.hidden = true;
      return;
    }

    panel.hidden = false;
    setText('summary-title', summaryTitle(summary));
    setText('summary-processed', `Обработано дней: ${summary.daysProcessed} из ${summary.daysRequested}`);
    setText('summary-served', formatCount(summary.servedCustomers));
    setText('summary-lost', formatCount(summary.lostCustomers));
    setText('summary-auto-placed', formatCount(summary.autoOrdersPlaced));
    setText('summary-auto-skipped', formatCount(summary.autoOrdersSkipped));

    const autoMessage = $('summary-auto-message');
    if (summary.autoOrderMessage) {
      autoMessage.textContent = summary.autoOrderMessage;
      autoMessage.hidden = false;
    } else {
      autoMessage.hidden = true;
      autoMessage.textContent = '';
    }

    const stop = $('summary-stop');
    if (summary.stopped && summary.stopMessage) {
      stop.textContent = summary.stopMessage;
      stop.hidden = false;
    } else {
      stop.hidden = true;
      stop.textContent = '';
    }

    const lines = summary.lines || [];
    $('summary-lines-body').innerHTML = lines.length === 0
      ? '<tr><td colspan="6" class="empty-cell">Нет строк.</td></tr>'
      : lines.map((line) => `<tr>`
        + `<td>${escapeHtml(line.storeName)}</td>`
        + `<td>${escapeHtml(line.productName)}</td>`
        + `<td class="num">${formatCount(line.demandUnits)}</td>`
        + `<td class="num">${formatCount(line.soldUnits)}</td>`
        + `<td class="num">${formatCount(line.lostUnits)}</td>`
        + `<td class="num">${formatMoney(line.revenue)}</td>`
        + '</tr>').join('');
  }

  function renderAll() {
    if (!client.state) {
      return;
    }

    renderHeader();
    renderStage();
    renderStoreSelector();
    renderScene();
    renderMetrics();
    renderProductFilters();
    renderProductRows();
    renderPurchaseOptions();
    renderPurchaseStore();
    renderWithdrawal();
    renderDayControls();
    renderAdaptation();
    renderAutomation();
    renderReconciliation();
    renderPnlPeriodOptions();
    renderReport();
    renderOperationFilterOptions();
    renderOperations();
    syncBusyState();
  }

  function refreshStoreDependentViews() {
    renderScene();
    renderPurchaseStore();
    renderProductRows();
    renderThresholdUnits();
  }

  async function startInitialLoad() {
    showLoadingOverlay('Загружаем состояние игры…');
    let state;
    try {
      state = await requestJson('/api/state');
    } catch (error) {
      showLoadingError(errorMessage(error));
      return;
    }

    applyState(state);
    hideLoadingOverlay();
    await Promise.all([loadReport(), loadOperations(1)]);
  }

  function readOperationFilters() {
    return {
      q: $('operation-search').value.trim(),
      type: $('operation-type-filter').value,
      storeId: $('operation-store-filter').value,
      productId: $('operation-product-filter').value,
      day: $('operation-day-filter').value,
      source: $('operation-source-filter').value
    };
  }

  function bindEvents() {
    $('btn-retry-load').addEventListener('click', startInitialLoad);

    $('select-store').addEventListener('change', (event) => {
      client.selectedStoreId = asNumber(event.target.value);
      refreshStoreDependentViews();
    });

    $('product-search').addEventListener('input', (event) => {
      client.productFilters.search = event.target.value;
      renderProductRows();
    });
    $('product-category-filter').addEventListener('change', (event) => {
      client.productFilters.category = event.target.value;
      renderProductRows();
    });
    $('product-stock-filter').addEventListener('change', (event) => {
      client.productFilters.stock = event.target.value;
      renderProductRows();
    });

    $('products-body').addEventListener('click', async (event) => {
      const target = event.target instanceof Element ? event.target : null;
      const button = target ? target.closest('[data-save-price]') : null;
      if (!button || client.busy) {
        return;
      }
      const productId = asNumber(button.dataset.savePrice);
      if (productId === null) {
        return;
      }
      const price = readNumber(`price-input-${productId}`);

      await runMutation(async () => {
        await apiJson('PUT', `/api/products/${productId}/price`, { price });
        await refreshGameState();
        showToast('Цена сохранена.', 'success');
      });
    });

    $('products-body').addEventListener('keydown', (event) => {
      if (event.key !== 'Enter') {
        return;
      }
      const target = event.target instanceof Element ? event.target : null;
      const input = target ? target.closest('input[data-price-input]') : null;
      if (!input) {
        return;
      }
      event.preventDefault();
      const button = $(`price-save-${input.dataset.productId}`);
      if (button) {
        button.click();
      }
    });

    $('purchase-product').addEventListener('change', updatePurchaseCost);
    $('purchase-quantity').addEventListener('input', updatePurchaseCost);

    $('purchase-form').addEventListener('submit', async (event) => {
      event.preventDefault();
      if (client.busy) {
        return;
      }
      const store = selectedStore();
      const productId = asNumber($('purchase-product').value);
      if (!store || productId === null) {
        showToast('Выберите магазин и товар.', 'error');
        return;
      }
      const quantity = readNumber('purchase-quantity');

      await runMutation(async () => {
        await apiJson('POST', '/api/purchases', {
          storeId: store.id,
          productId,
          quantity
        });
        await refreshGameState();
        $('purchase-quantity').value = '';
        updatePurchaseCost();
        await refreshJournalAndReport();
        showToast('Закупка оформлена.', 'success');
      });
    });

    $('withdrawal-form').addEventListener('submit', async (event) => {
      event.preventDefault();
      if (client.busy) {
        return;
      }
      const amount = readNumber('withdraw-amount');

      await runMutation(async () => {
        await apiJson('POST', '/api/withdrawals', { amount });
        await refreshGameState();
        $('withdraw-amount').value = '';
        await refreshJournalAndReport();
        showToast('Средства выведены.', 'success');
      });
    });

    $('marketing-form').addEventListener('submit', async (event) => {
      event.preventDefault();
      if (client.busy) {
        return;
      }
      const amount = readNumber('marketing-budget');

      await runMutation(async () => {
        await apiJson('PUT', '/api/settings/marketing', { amount });
        await refreshGameState();
        showToast('Маркетинг сохранён.', 'success');
      });
    });

    $('automation-form').addEventListener('submit', async (event) => {
      event.preventDefault();
      if (client.busy) {
        return;
      }
      const enabled = $('automation-enabled').checked;
      const targetStockDays = readNumber('automation-target-days');

      await runMutation(async () => {
        await apiJson('PUT', '/api/settings/automation', { enabled, targetStockDays });
        await refreshGameState();
        showToast('Настройки автоматизации сохранены.', 'success');
      });
    });

    $('btn-end-day').addEventListener('click', async () => {
      if (client.busy) {
        return;
      }

      await runMutation(async () => {
        const response = await apiJson('POST', '/api/days/close');
        await refreshGameState();
        client.daySummary = response.summary;
        renderDaySummary(response.summary);
        await refreshJournalAndReport();
        showToast('День завершён.', 'success');
      });
    });

    $('generator-form').addEventListener('submit', async (event) => {
      event.preventDefault();
      if (client.busy) {
        return;
      }
      const days = readNumber('generator-days');

      await runMutation(async () => {
        const response = await apiJson('POST', '/api/days/generate', { days });
        await refreshGameState();
        client.daySummary = response.summary;
        renderDaySummary(response.summary);
        await refreshJournalAndReport();
        if (response.summary && response.summary.stopped) {
          showToast(response.summary.stopMessage || 'Прогон остановлен.', 'warning');
        } else {
          showToast('Прогон завершён.', 'success');
        }
      });
    });

    $('btn-advance-stage').addEventListener('click', async () => {
      if (client.busy) {
        return;
      }

      await runMutation(async () => {
        await apiJson('POST', '/api/stage/advance');
        await refreshGameState();
        showToast(`Этап открыт: ${client.state.game.stage.name}.`, 'success');
      });
    });

    $('btn-reset-adaptation').addEventListener('click', async () => {
      if (client.busy) {
        return;
      }

      await runMutation(async () => {
        await apiJson('POST', '/api/adaptation/reset');
        await refreshGameState();
        showToast('Адаптация сброшена', 'success');
      });
    });

    $('pnl-period').addEventListener('change', async (event) => {
      client.pnlPeriod = event.target.value === 'all'
        ? 'all'
        : event.target.value;
      await loadReport();
    });

    $('operation-filters-form').addEventListener('submit', async (event) => {
      event.preventDefault();
      client.operationFilters = readOperationFilters();
      client.operationPage = 1;
      await loadOperations(1);
    });

    $('btn-reset-operation-filters').addEventListener('click', async () => {
      client.operationFilters = {
        q: '',
        type: '',
        storeId: '',
        productId: '',
        day: '',
        source: ''
      };
      client.operationPage = 1;
      renderOperationFilterOptions();
      await loadOperations(1);
    });

    $('operations-prev').addEventListener('click', async () => {
      const operations = client.operations;
      if (operations && operations.page > 1) {
        await loadOperations(operations.page - 1);
      }
    });

    $('operations-next').addEventListener('click', async () => {
      const operations = client.operations;
      if (operations && operations.page < operations.totalPages) {
        await loadOperations(operations.page + 1);
      }
    });
  }

  function init() {
    bindEvents();
    startInitialLoad();
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
