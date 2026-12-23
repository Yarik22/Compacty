(() => {
  'use strict';

  const SESSION_KEY = 'compacty.sessionId';
  const STATE_KEY = 'compacty.lastState';
  const PENDING_KEY = 'compacty.pendingScans';

  const els = {
    sessionInfo: document.getElementById('session-info'),
    connection: document.getElementById('connection'),
    resetBtn: document.getElementById('reset-btn'),
    scanForm: document.getElementById('scan-form'),
    scanInput: document.getElementById('scan-input'),
    scanSubmit: document.getElementById('scan-submit'),
    queueInfo: document.getElementById('queue-info'),
    queueText: document.getElementById('queue-text'),
    flushBtn: document.getElementById('flush-btn'),
    message: document.getElementById('message'),
    statusValue: document.getElementById('status-value'),
    placedValue: document.getElementById('placed-value'),
    confirmedValue: document.getElementById('confirmed-value'),
    itemsValue: document.getElementById('items-value'),
    progressBar: document.getElementById('progress-bar'),
    unplacedWarning: document.getElementById('unplaced-warning'),
    undoBtn: document.getElementById('undo-btn'),
    finishBtn: document.getElementById('finish-btn'),
    pallets: document.getElementById('pallets'),
    labelCount: document.getElementById('label-count'),
    validation: document.getElementById('validation'),
    plan: document.getElementById('plan'),
    planHint: document.getElementById('plan-hint'),
    emptyPlan: document.getElementById('empty-plan'),
  };

  let sessionId = null;
  let state = null;
  let pendingScans = [];
  let busy = false;
  let flushActive = false;
  let messageTimer = null;
  let serverOnline = true;

  class ApiError extends Error {
    constructor(message, status = 0, network = false) {
      super(message);
      this.name = 'ApiError';
      this.status = status;
      this.network = network;
    }
  }

  function readStorage(key) {
    try {
      return localStorage.getItem(key);
    } catch (_) {
      return null;
    }
  }

  function writeStorage(key, value) {
    try {
      if (value === null || value === undefined) {
        localStorage.removeItem(key);
      } else {
        localStorage.setItem(key, value);
      }
    } catch (_) {
      // localStorage may be unavailable in private mode; the page still works in memory.
    }
  }

  function readJsonStorage(key, fallback) {
    const raw = readStorage(key);
    if (!raw) {
      return fallback;
    }
    try {
      return JSON.parse(raw);
    } catch (_) {
      return fallback;
    }
  }

  function writeJsonStorage(key, value) {
    if (value === null || value === undefined) {
      writeStorage(key, null);
      return;
    }
    try {
      writeStorage(key, JSON.stringify(value));
    } catch (_) {
      // Ignore quota/private-mode errors.
    }
  }

  function loadPending() {
    const stored = readJsonStorage(PENDING_KEY, []);
    pendingScans = Array.isArray(stored)
      ? stored.filter((code) => typeof code === 'string' && code.trim().length > 0)
      : [];
  }

  function savePending() {
    writeJsonStorage(PENDING_KEY, pendingScans);
  }

  function saveCachedState() {
    writeJsonStorage(STATE_KEY, state);
  }

  function loadCachedState(id) {
    const cached = readJsonStorage(STATE_KEY, null);
    if (cached && typeof cached === 'object' && cached.id === id) {
      return cached;
    }
    return null;
  }

  function applyState(next) {
    state = next;
    saveCachedState();
  }

  function updateConnection() {
    const offline = !navigator.onLine;
    const online = !offline && serverOnline;
    if (offline) {
      els.connection.textContent = 'нет сети';
    } else if (!serverOnline) {
      els.connection.textContent = 'сервер недоступен';
    } else {
      els.connection.textContent = 'онлайн';
    }
    els.connection.className = `pill ${online ? 'pill-online' : 'pill-offline'}`;
  }

  async function api(path, options = {}) {
    let response;
    try {
      response = await fetch(path, {
        ...options,
        headers: { 'Content-Type': 'application/json', ...(options.headers || {}) },
      });
    } catch (_) {
      serverOnline = false;
      updateConnection();
      throw new ApiError('Нет связи с сервером. Сканы будут отправлены позже.', 0, true);
    }

    serverOnline = true;
    updateConnection();
    const text = await response.text();
    let payload = null;
    if (text) {
      try {
        payload = JSON.parse(text);
      } catch (_) {
        payload = null;
      }
    }

    if (!response.ok) {
      const message = payload && payload.error ? payload.error : `Ошибка сервера (HTTP ${response.status})`;
      throw new ApiError(message, response.status, false);
    }

    return payload;
  }

  function showMessage(text, kind = 'info', autoHideMs = 0) {
    if (messageTimer) {
      window.clearTimeout(messageTimer);
      messageTimer = null;
    }
    els.message.textContent = text;
    els.message.className = `message message-${kind}`;
    els.message.hidden = false;
    if (autoHideMs > 0) {
      messageTimer = window.setTimeout(() => hideMessage(), autoHideMs);
    }
  }

  function hideMessage() {
    if (messageTimer) {
      window.clearTimeout(messageTimer);
      messageTimer = null;
    }
    els.message.hidden = true;
    els.message.textContent = '';
  }

  function focusScan() {
    window.setTimeout(() => {
      if (els.scanInput && !els.scanInput.disabled) {
        try {
          els.scanInput.focus({ preventScroll: true });
          els.scanInput.select();
        } catch (_) {
          els.scanInput.focus();
        }
      }
    }, 0);
  }

  async function ensureSession() {
    const stored = readStorage(SESSION_KEY);
    if (!stored && pendingScans.length > 0) {
      pendingScans = [];
      savePending();
    }
    if (stored) {
      sessionId = stored;
      const cached = loadCachedState(stored);
      if (cached) {
        state = cached;
      }

      try {
        const fresh = await api(`/api/sessions/${encodeURIComponent(stored)}`);
        applyState(fresh);
        return;
      } catch (error) {
        if (cached && (error.network || error.status >= 500)) {
          showMessage(`Нет связи с сервером. Показана сохранённая сессия; в очереди: ${pendingScans.length}.`, 'info');
          return;
        }

        if (error.status === 404) {
          state = null;
          sessionId = null;
          pendingScans = [];
          savePending();
          saveCachedState();
          writeStorage(SESSION_KEY, null);
        } else {
          throw error;
        }
      }
    }

    const created = await api('/api/sessions', { method: 'POST' });
    sessionId = created.id;
    writeStorage(SESSION_KEY, sessionId);
    applyState(created);
  }

  function formatTime(value) {
    if (!value) {
      return '';
    }
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) {
      return '';
    }
    return date.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' });
  }

  function formatWeight(grams) {
    if (!Number.isFinite(grams) || grams <= 0) {
      return '';
    }
    if (grams >= 1000) {
      const kg = grams / 1000;
      const rounded = Math.abs(kg - Math.round(kg)) < 0.05 ? String(Math.round(kg)) : kg.toFixed(1);
      return `${rounded} кг`;
    }
    return `${grams} г`;
  }

  function render() {
    if (!state) {
      renderControls();
      return;
    }

    els.sessionInfo.textContent = `Сессия ${state.id} · ${formatTime(state.updatedAt)}${state.finished ? ' · завершена' : ''}`;
    els.statusValue.textContent = state.finished ? 'Завершена' : (state.status || 'Ожидание');
    els.placedValue.textContent = `${state.placedCount} / ${state.totalItemCount}`;
    els.confirmedValue.textContent = `${state.confirmedCount} / ${state.stepCount}`;
    els.itemsValue.textContent = `${state.items.length}`;

    const progress = state.stepCount > 0 ? Math.round((state.confirmedCount / state.stepCount) * 100) : 0;
    els.progressBar.style.width = `${state.finished ? 100 : progress}%`;

    if (state.unplacedCount > 0) {
      els.unplacedWarning.hidden = false;
      els.unplacedWarning.textContent = `Не размещено товаров: ${state.unplacedCount}. Уберите лишние сканы или начните заново.`;
    } else {
      els.unplacedWarning.hidden = true;
      els.unplacedWarning.textContent = '';
    }

    renderPallets();
    renderValidation();
    renderPlan();
    renderControls();
  }

  function renderQueueInfo() {
    if (pendingScans.length === 0) {
      els.queueInfo.hidden = true;
      els.queueText.textContent = '';
      els.flushBtn.disabled = true;
      return;
    }

    els.queueInfo.hidden = false;
    els.queueText.textContent = flushActive
      ? `Отправка очереди: ${pendingScans.length}`
      : `В очереди: ${pendingScans.length} скан(ов)`;
    els.flushBtn.disabled = flushActive || busy || !navigator.onLine || !sessionId;
  }

  function renderControls() {
    const hasState = Boolean(state);
    const finished = hasState ? state.finished : false;
    const hasItems = hasState && state.items.length > 0;
    const hasPending = pendingScans.length > 0;
    const lastItem = hasItems ? state.items[state.items.length - 1] : null;

    els.scanInput.disabled = !hasState || finished;
    els.scanSubmit.disabled = !hasState || finished;
    els.resetBtn.disabled = busy;
    els.undoBtn.disabled = busy || !hasItems || finished || hasPending || (lastItem ? lastItem.confirmed : false);
    els.finishBtn.disabled = busy || !hasState || finished || hasPending || !hasItems ||
      state.unplacedCount > 0 || state.stepCount === 0 || state.confirmedCount !== state.stepCount;
    renderQueueInfo();
  }

  function renderPallets() {
    els.pallets.replaceChildren();
    const palletIds = new Set();

    for (const pallet of state.pallets) {
      palletIds.add(pallet.id);
      const card = document.createElement('div');
      card.className = 'pallet-card';

      const title = document.createElement('div');
      title.className = 'pallet-title';
      const id = document.createElement('span');
      id.textContent = pallet.id;
      const dims = document.createElement('span');
      dims.className = 'pallet-dims';
      dims.textContent = `${pallet.width}×${pallet.depth}×${pallet.maxHeight} мм`;
      title.append(id, dims);

      const label = document.createElement('div');
      label.className = pallet.label ? 'pallet-label' : 'pallet-nolabel';
      label.textContent = pallet.label || 'Метка SSCC не отсканирована';

      card.append(title, label);
      els.pallets.append(card);
    }

    for (const extra of state.palletLabels || []) {
      if (extra.palletId && palletIds.has(extra.palletId)) {
        continue;
      }
      const card = document.createElement('div');
      card.className = 'pallet-card';
      const title = document.createElement('div');
      title.className = 'pallet-title';
      title.textContent = 'Метка паллеты';
      const label = document.createElement('div');
      label.className = 'pallet-label';
      label.textContent = `${extra.display} [${extra.typeId}]`;
      card.append(title, label);
      els.pallets.append(card);
    }

    els.labelCount.textContent = state.palletLabels && state.palletLabels.length > 0
      ? `Меток: ${state.palletLabels.length}`
      : 'Метки не отсканированы';
  }

  function renderValidation() {
    els.validation.replaceChildren();
    const validation = state.validation;
    if (!validation) {
      els.validation.hidden = true;
      els.validation.className = 'validation';
      return;
    }

    const violations = validation.violations || [];
    const ok = validation.hardConstraintsValid && validation.status === 'Solved' && violations.length === 0;
    els.validation.hidden = false;
    els.validation.className = `validation ${ok ? 'ok' : 'fail'}`;

    const title = document.createElement('strong');
    title.textContent = ok ? 'Проверка раскладки пройдена' : 'Проверка раскладки: есть замечания';
    const summary = document.createElement('div');
    summary.textContent = `Статус: ${validation.status || '—'} · размещено ${validation.placedCount} из ${validation.totalItemCount} · нарушения: ${violations.length}`;
    els.validation.append(title, summary);

    if (violations.length > 0) {
      const list = document.createElement('ul');
      for (const violation of violations) {
        const item = document.createElement('li');
        const parts = [];
        if (violation.code) parts.push(violation.code);
        if (violation.message) parts.push(violation.message);
        if (violation.itemId) parts.push(`[${violation.itemId}]`);
        item.textContent = parts.join(': ');
        list.append(item);
      }
      els.validation.append(list);
    }
  }

  function renderPlan() {
    els.plan.replaceChildren();
    const chunks = state.chunks || [];
    const steps = chunks.flatMap((chunk) => chunk.steps || []);

    if (steps.length === 0) {
      els.emptyPlan.hidden = false;
      els.planHint.textContent = '';
      return;
    }

    els.emptyPlan.hidden = true;
    els.planHint.textContent = `${state.confirmedCount} из ${steps.length} шагов подтверждено`;
    const itemsById = new Map((state.items || []).map((item) => [item.itemId, item]));
    const hasPending = pendingScans.length > 0;
    let nextMarked = false;

    for (const chunk of chunks) {
      const chunkEl = document.createElement('section');
      chunkEl.className = 'chunk';

      const chunkTitle = document.createElement('h3');
      chunkTitle.className = 'chunk-title';
      const liters = Number(chunk.totalVolumeMm3 || 0) / 1_000_000;
      chunkTitle.textContent = `Чанк ${chunk.number} · ${liters.toFixed(1)} л`;

      const stepsEl = document.createElement('div');
      stepsEl.className = 'chunk-steps';

      for (const step of chunk.steps || []) {
        const isNext = !step.confirmed && !nextMarked;
        if (isNext) {
          nextMarked = true;
        }

        const card = document.createElement('article');
        card.className = `step-card${step.confirmed ? ' confirmed' : ''}${isNext ? ' next' : ''}`;

        const top = document.createElement('div');
        top.className = 'step-top';

        const number = document.createElement('span');
        number.className = 'step-number';
        number.textContent = `#${step.stepNumber}`;

        const title = document.createElement('div');
        title.className = 'step-title';
        const name = document.createElement('div');
        name.className = 'step-name';
        name.textContent = step.name || step.typeId;
        const id = document.createElement('div');
        id.className = 'step-id';
        id.textContent = `${step.itemId} · ${step.typeId}`;
        title.append(name, id);

        const badge = document.createElement('span');
        badge.className = 'step-badge';
        badge.textContent = step.palletId;

        top.append(number, title, badge);

        const meta = document.createElement('div');
        meta.className = 'step-meta';
        const metaItems = [
          `Ориентация ${step.orientation}`,
          `Позиция (${step.origin.x}, ${step.origin.y}, ${step.origin.z}) мм`,
          `Габариты ${step.size.width}×${step.size.depth}×${step.size.height} мм`,
        ];
        const scanned = itemsById.get(step.itemId);
        if (scanned) {
          const weight = formatWeight(scanned.weightGrams);
          if (weight) {
            metaItems.push(`Вес ${weight}`);
          }
        }
        for (const text of metaItems) {
          const span = document.createElement('span');
          span.textContent = text;
          meta.append(span);
        }

        card.append(top, meta);

        if (step.notes && step.notes.length > 0) {
          const notes = document.createElement('p');
          notes.className = 'step-notes';
          notes.textContent = `Заметки: ${step.notes.join('; ')}`;
          card.append(notes);
        }

        const actions = document.createElement('div');
        actions.className = 'step-actions';
        const button = document.createElement('button');
        button.type = 'button';
        button.className = `btn btn-small ${step.confirmed ? 'btn-ghost' : 'btn-primary'}`;
        button.textContent = step.confirmed ? '✓ Подтверждено — снять' : 'Подтвердить шаг';
        button.disabled = busy || state.finished || hasPending;
        button.addEventListener('click', () => toggleStep(step.itemId, !step.confirmed));
        actions.append(button);
        card.append(actions);

        stepsEl.append(card);
      }

      chunkEl.append(chunkTitle, stepsEl);
      els.plan.append(chunkEl);
    }
  }

  function enqueueScan(rawCode) {
    const code = (rawCode || '').trim();
    if (!code) {
      return;
    }
    pendingScans.push(code);
    savePending();
    render();
    flushPendingScans();
  }

  async function flushPendingScans() {
    if (flushActive || pendingScans.length === 0 || !sessionId) {
      return;
    }

    if (!navigator.onLine) {
      serverOnline = false;
      updateConnection();
      showMessage(`Нет сети — ${pendingScans.length} скан(ов) в очереди. Отправим автоматически.`, 'info');
      render();
      return;
    }

    flushActive = true;
    busy = true;
    renderControls();

    try {
      while (pendingScans.length > 0) {
        if (!navigator.onLine) {
          serverOnline = false;
          updateConnection();
          showMessage(`Нет сети — ${pendingScans.length} скан(ов) в очереди. Отправим автоматически.`, 'info');
          break;
        }

        const code = pendingScans[0];
        const before = state;
        try {
          const next = await api(`/api/sessions/${encodeURIComponent(sessionId)}/scan`, {
            method: 'POST',
            body: JSON.stringify({ code }),
          });
          pendingScans.shift();
          savePending();
          applyState(next);

          if (before) {
            if (next.palletLabels.length > before.palletLabels.length) {
              const label = next.palletLabels[next.palletLabels.length - 1];
              showMessage(`Метка паллеты принята: ${label.display}`, 'success', 2500);
            } else if (next.items.length > before.items.length) {
              const item = next.items[next.items.length - 1];
              showMessage(`Добавлено: ${item.name} (${item.itemId})`, 'success', 2500);
            } else {
              hideMessage();
            }
          } else {
            hideMessage();
          }

          render();
        } catch (error) {
          if (error instanceof ApiError && error.network) {
            showMessage(`Нет связи — ${pendingScans.length} скан(ов) в очереди. Отправим автоматически.`, 'info');
            break;
          }

          if (error instanceof ApiError && error.status >= 400 && error.status < 500) {
            pendingScans.shift();
            savePending();
            showMessage(error.message || 'Скан отклонён', 'error');
            render();
            continue;
          }

          showMessage(error.message || 'Ошибка сервера; скан остаётся в очереди.', 'error');
          break;
        }
      }
    } finally {
      flushActive = false;
      busy = false;
      render();
      focusScan();
    }
  }

  async function toggleStep(itemId, confirmed) {
    if (busy) {
      return;
    }
    if (pendingScans.length > 0) {
      showMessage('Сначала дождитесь отправки очереди сканов.', 'info');
      focusScan();
      return;
    }

    busy = true;
    renderControls();
    try {
      const next = await api(`/api/sessions/${encodeURIComponent(sessionId)}/confirm`, {
        method: 'POST',
        body: JSON.stringify({ itemId, confirmed }),
      });
      applyState(next);
      showMessage(confirmed ? 'Шаг подтверждён' : 'Подтверждение снято', 'success', 1800);
    } catch (error) {
      showMessage(error.message || 'Ошибка подтверждения', 'error');
    } finally {
      busy = false;
      render();
      focusScan();
    }
  }

  async function undoLast() {
    if (busy) {
      return;
    }
    if (pendingScans.length > 0) {
      showMessage('Сначала дождитесь отправки очереди сканов.', 'info');
      focusScan();
      return;
    }

    busy = true;
    renderControls();
    try {
      const next = await api(`/api/sessions/${encodeURIComponent(sessionId)}/undo`, { method: 'POST' });
      applyState(next);
      showMessage('Последний скан убран', 'success', 1800);
    } catch (error) {
      showMessage(error.message || 'Ошибка отмены', 'error');
    } finally {
      busy = false;
      render();
      focusScan();
    }
  }

  async function finishSession() {
    if (busy) {
      return;
    }
    if (pendingScans.length > 0) {
      showMessage('Сначала дождитесь отправки очереди сканов.', 'info');
      focusScan();
      return;
    }

    busy = true;
    renderControls();
    try {
      const next = await api(`/api/sessions/${encodeURIComponent(sessionId)}/finish`, { method: 'POST' });
      applyState(next);
      const validation = state.validation;
      if (validation) {
        const ok = validation.hardConstraintsValid && validation.status === 'Solved' && validation.violations.length === 0;
        showMessage(ok ? 'Сборка завершена: проверка пройдена' : 'Сборка завершена, но есть замечания проверки', ok ? 'success' : 'error');
      } else {
        showMessage('Сборка завершена', 'success');
      }
    } catch (error) {
      showMessage(error.message || 'Ошибка завершения', 'error');
    } finally {
      busy = false;
      render();
      focusScan();
    }
  }

  async function resetSession() {
    if (busy) {
      return;
    }

    const queueNote = pendingScans.length > 0 ? ` (включая очередь сканов: ${pendingScans.length})` : '';
    if (!window.confirm(`Начать сборку заново? Все сканы${queueNote} и подтверждения будут очищены.`)) {
      focusScan();
      return;
    }

    busy = true;
    renderControls();
    try {
      const next = await api(`/api/sessions/${encodeURIComponent(sessionId)}/reset`, { method: 'POST' });
      pendingScans = [];
      savePending();
      applyState(next);
      hideMessage();
      showMessage('Сессия очищена', 'info', 1800);
    } catch (error) {
      showMessage(error.message || 'Ошибка сброса', 'error');
    } finally {
      busy = false;
      render();
      focusScan();
    }
  }

  async function init() {
    loadPending();
    updateConnection();
    window.addEventListener('online', () => {
      serverOnline = true;
      updateConnection();
      flushPendingScans();
    });
    window.addEventListener('offline', () => {
      serverOnline = false;
      updateConnection();
      render();
    });

    els.scanForm.addEventListener('submit', (event) => {
      event.preventDefault();
      const code = els.scanInput.value;
      els.scanInput.value = '';
      enqueueScan(code);
    });
    els.flushBtn.addEventListener('click', () => flushPendingScans());
    els.undoBtn.addEventListener('click', undoLast);
    els.finishBtn.addEventListener('click', finishSession);
    els.resetBtn.addEventListener('click', resetSession);
    els.scanInput.addEventListener('blur', () => {
      if (!busy && state && !state.finished) {
        window.setTimeout(() => {
          if (document.activeElement !== els.scanInput && !els.scanInput.disabled) {
            focusScan();
          }
        }, 120);
      }
    });

    if ('serviceWorker' in navigator && window.isSecureContext) {
      navigator.serviceWorker.register('sw.js').catch(() => {});
    }

    try {
      await ensureSession();
    } catch (error) {
      showMessage(error.message || 'Не удалось создать сессию', 'error');
    }

    render();
    if (state && pendingScans.length > 0 && navigator.onLine) {
      flushPendingScans();
    }
    focusScan();

    window.setInterval(() => {
      if (pendingScans.length > 0 && !flushActive && !busy && navigator.onLine) {
        flushPendingScans();
      }
    }, 4000);
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
