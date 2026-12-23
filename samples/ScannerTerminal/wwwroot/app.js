(() => {
  'use strict';

  const SESSION_KEY = 'compacty.sessionId';
  const els = {
    sessionInfo: document.getElementById('session-info'),
    connection: document.getElementById('connection'),
    resetBtn: document.getElementById('reset-btn'),
    scanForm: document.getElementById('scan-form'),
    scanInput: document.getElementById('scan-input'),
    scanSubmit: document.getElementById('scan-submit'),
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
  let busy = false;
  let draining = false;
  let messageTimer = null;
  const scanQueue = [];

  function setConnection() {
    const online = navigator.onLine;
    els.connection.textContent = online ? 'онлайн' : 'нет сети';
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
      setConnection();
      throw new Error('Нет связи с сервером. Проверьте Wi-Fi и адрес терминала.');
    }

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
      throw new Error(message);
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

  function saveSessionId(id) {
    try {
      localStorage.setItem(SESSION_KEY, id);
    } catch (_) {
      // localStorage may be unavailable in private mode; session still works in memory.
    }
  }

  async function ensureSession() {
    let stored = null;
    try {
      stored = localStorage.getItem(SESSION_KEY);
    } catch (_) {
      stored = null;
    }

    if (stored) {
      try {
        state = await api(`/api/sessions/${encodeURIComponent(stored)}`);
        sessionId = stored;
        return;
      } catch (_) {
        // Session is gone after server restart — create a fresh one below.
      }
    }

    const created = await api('/api/sessions', { method: 'POST' });
    state = created;
    sessionId = created.id;
    saveSessionId(sessionId);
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

  function renderControls() {
    const finished = state ? state.finished : false;
    const hasItems = state ? state.items.length > 0 : false;
    const lastItem = state && state.items.length > 0 ? state.items[state.items.length - 1] : null;

    els.scanInput.disabled = finished;
    els.scanSubmit.disabled = finished;
    els.resetBtn.disabled = busy;
    els.undoBtn.disabled = busy || !hasItems || finished || (lastItem ? lastItem.confirmed : false);
    els.finishBtn.disabled = busy || !state || finished || !hasItems || state.unplacedCount > 0 ||
      state.stepCount === 0 || state.confirmedCount !== state.stepCount;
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
        button.disabled = busy || state.finished;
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
    scanQueue.push(code);
    drainQueue();
  }

  async function drainQueue() {
    if (draining) {
      return;
    }

    draining = true;
    busy = true;
    renderControls();

    while (scanQueue.length > 0) {
      const code = scanQueue.shift();
      const before = state;
      try {
        state = await api(`/api/sessions/${encodeURIComponent(sessionId)}/scan`, {
          method: 'POST',
          body: JSON.stringify({ code }),
        });

        const hadLabels = before ? before.palletLabels.length : 0;
        const hadItems = before ? before.items.length : 0;
        if (state.palletLabels.length > hadLabels) {
          const label = state.palletLabels[state.palletLabels.length - 1];
          showMessage(`Метка паллеты принята: ${label.display}`, 'success', 2500);
        } else if (state.items.length > hadItems) {
          const item = state.items[state.items.length - 1];
          showMessage(`Добавлено: ${item.name} (${item.itemId})`, 'success', 2500);
        } else {
          hideMessage();
        }
      } catch (error) {
        showMessage(error.message || 'Ошибка сканирования', 'error');
      }

      render();
    }

    draining = false;
    busy = false;
    renderControls();
    focusScan();
  }

  async function toggleStep(itemId, confirmed) {
    if (busy) {
      return;
    }
    busy = true;
    renderControls();
    try {
      state = await api(`/api/sessions/${encodeURIComponent(sessionId)}/confirm`, {
        method: 'POST',
        body: JSON.stringify({ itemId, confirmed }),
      });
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
    busy = true;
    renderControls();
    try {
      state = await api(`/api/sessions/${encodeURIComponent(sessionId)}/undo`, { method: 'POST' });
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
    busy = true;
    renderControls();
    try {
      state = await api(`/api/sessions/${encodeURIComponent(sessionId)}/finish`, { method: 'POST' });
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
    if (!window.confirm('Начать сборку заново? Все сканы и подтверждения будут очищены.')) {
      focusScan();
      return;
    }
    busy = true;
    scanQueue.length = 0;
    renderControls();
    try {
      state = await api(`/api/sessions/${encodeURIComponent(sessionId)}/reset`, { method: 'POST' });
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
    setConnection();
    window.addEventListener('online', setConnection);
    window.addEventListener('offline', setConnection);

    els.scanForm.addEventListener('submit', (event) => {
      event.preventDefault();
      const code = els.scanInput.value;
      els.scanInput.value = '';
      enqueueScan(code);
    });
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
    focusScan();
  }

  if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', init);
  } else {
    init();
  }
})();
