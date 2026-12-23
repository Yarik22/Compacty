import './styles.css';
import { PackingScene, type GhostPlacement } from './scene';
import { loadCompactyWasm, type CompactyWasmApi } from './wasm';
import { registerServiceWorker } from './pwa';
import {
  findMagnetPlacement,
  placedBoxesForPallet,
  type PickedSurfacePoint,
} from './placement';
import {
  BASE_DATA_FILE,
  BASE_RECORD_KEY,
  allowedOrientationsFor,
  applyOrientation,
  buildLookups,
  formatSeconds,
  formatTypeName,
  formatWeight,
  statusLabel,
  typeColorHex,
  type HostEvaluation,
  type HostResult,
  type Item,
  type ItemType,
  type Orientation,
  type Placement,
  type RenderPlacement,
  type RequestData,
} from './types';

interface HoverCandidate {
  key: string;
  placement: Placement;
  ghost: GhostPlacement;
  valid: boolean;
  reason: string;
  violationCode: string;
  magnetX: boolean;
  magnetY: boolean;
  levelFallback: boolean;
  autoAdjusted: boolean;
  clampedToEdge: boolean;
}

interface RecordEntry {
  score: number;
  status: string;
  placedCount: number;
  totalItemCount: number;
  elapsedMs: number;
  date: string;
}

const RECORDS_KEY = 'compacty-web-records-v1';
const FEEDBACK_IDLE = 'Наведите на палету — коробка примагнитится к краям';
const FEEDBACK_COMPLETE = 'Все товары размещены — нажмите «Завершить»';

function byId<T extends HTMLElement>(id: string): T {
  const element = document.getElementById(id);
  if (!element) {
    throw new Error(`Missing DOM element #${id}`);
  }
  return element as T;
}

const elements = {
  viewport: byId<HTMLDivElement>('viewport'),
  currentName: byId<HTMLDivElement>('current-name'),
  currentMeta: byId<HTMLDivElement>('current-meta'),
  itemSwatch: byId<HTMLSpanElement>('item-swatch'),
  timer: byId<HTMLSpanElement>('timer'),
  progress: byId<HTMLSpanElement>('progress'),
  progressBar: byId<HTMLDivElement>('progress-bar'),
  record: byId<HTMLSpanElement>('record'),
  message: byId<HTMLDivElement>('message'),
  feedback: byId<HTMLDivElement>('placement-feedback'),
  feedbackText: byId<HTMLSpanElement>('feedback-text'),
  undo: byId<HTMLButtonElement>('undo-btn'),
  finish: byId<HTMLButtonElement>('finish-btn'),
  restart: byId<HTMLButtonElement>('restart-btn'),
  loading: byId<HTMLDivElement>('loading'),
  loadingText: byId<HTMLDivElement>('loading-text'),
  finishOverlay: byId<HTMLDivElement>('finish-overlay'),
  finishScore: byId<HTMLDivElement>('finish-score'),
  finishStatus: byId<HTMLDivElement>('finish-status'),
  finishDetails: byId<HTMLDivElement>('finish-details'),
  finishCompare: byId<HTMLDivElement>('finish-compare'),
  toggleLayout: byId<HTMLButtonElement>('toggle-layout-btn'),
  finishRestart: byId<HTMLButtonElement>('finish-restart-btn'),
  finishBar: byId<HTMLElement>('finish-bar'),
  barToggle: byId<HTMLButtonElement>('bar-toggle-btn'),
  barResult: byId<HTMLButtonElement>('bar-result-btn'),
  barRestart: byId<HTMLButtonElement>('bar-restart-btn'),
  restartOverlay: byId<HTMLDivElement>('restart-overlay'),
  restartCancel: byId<HTMLButtonElement>('restart-cancel-btn'),
  restartConfirm: byId<HTMLButtonElement>('restart-confirm-btn'),
};

let api: CompactyWasmApi;
let scene: PackingScene;
let request: RequestData | null = null;
let requestText = '';
let lookups: ReturnType<typeof buildLookups> | null = null;
let placements: Placement[] = [];
let orientationIndex = 0;
let currentChoices: Orientation[] = ['WDH'];
let finished = false;
let confirmOpen = false;
let startAt: number | null = null;
let elapsedMs = 0;
let timerHandle: number | null = null;
let hover: HoverCandidate | null = null;
let lastValidationKey = '';
let lastPointer: { x: number; y: number } | null = null;
let hoverRaf: number | null = null;
let records: Record<string, RecordEntry> = {};
let autoResult: HostResult | null = null;
let showAuto = false;
let pointerDown: { x: number; y: number; pointerId: number; button: number } | null = null;
let pointerMoved = false;
let highlightedRemovalId: string | null = null;

async function init(): Promise<void> {
  try {
    scene = new PackingScene(elements.viewport);
    records = loadRecords();
    bindSceneInput();
    bindUi();
    api = await loadCompactyWasm();
    if (api.Ping() !== 'pong') {
      throw new Error('WebAssembly ядро не ответило на Ping.');
    }
    await loadBase();
    elements.loading.classList.remove('visible');
  } catch (error) {
    console.error(error);
    showFatalError(error);
  }
}

function showFatalError(error: unknown): void {
  elements.loading.classList.add('visible');
  elements.loadingText.textContent = `Не удалось запустить приложение: ${
    error instanceof Error ? error.message : String(error)
  }`;
}

function bindUi(): void {
  elements.undo.addEventListener('click', () => undo());
  elements.finish.addEventListener('click', () => finishGame());
  elements.restart.addEventListener('click', () => requestRestart());
  elements.finishRestart.addEventListener('click', () => requestRestart());
  elements.barRestart.addEventListener('click', () => requestRestart());
  elements.toggleLayout.addEventListener('click', () => toggleLayout());
  elements.barToggle.addEventListener('click', () => toggleLayout());
  elements.barResult.addEventListener('click', () => showResultCard());
  elements.restartCancel.addEventListener('click', () => closeRestartConfirm());
  elements.restartConfirm.addEventListener('click', () => confirmRestart());
  elements.restartOverlay.addEventListener('click', (event) => {
    if (event.target === elements.restartOverlay) {
      closeRestartConfirm();
    }
  });

  window.addEventListener('keydown', (event) => {
    const target = event.target as HTMLElement | null;
    if (target && ['INPUT', 'SELECT', 'TEXTAREA'].includes(target.tagName)) {
      return;
    }
    if (confirmOpen) {
      if (event.key === 'Escape') {
        event.preventDefault();
        closeRestartConfirm();
      }
      return;
    }
    if (finished || event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }
    const key = event.key.toLowerCase();
    if (event.code === 'KeyR' || key === 'r' || key === 'к') {
      event.preventDefault();
      rotate(event.shiftKey ? -1 : 1);
    }
  });
}

function updateRemovalHighlight(clientX: number, clientY: number): void {
  if (finished || confirmOpen) {
    return;
  }
  const target = scene.pickBox(clientX, clientY);
  const id = target?.itemId ?? null;
  if (id !== highlightedRemovalId) {
    highlightedRemovalId = id;
    scene.setHighlightedItem(id);
  }
}

function clearRemovalHighlight(): void {
  highlightedRemovalId = null;
  if (scene) {
    scene.setHighlightedItem(null);
  }
}

function bindSceneInput(): void {
  const canvas = scene.canvas;

  canvas.addEventListener('pointerdown', (event) => {
    if (finished || confirmOpen) {
      return;
    }
    pointerDown = { x: event.clientX, y: event.clientY, pointerId: event.pointerId, button: event.button };
    pointerMoved = false;
    if (event.button === 2) {
      updateRemovalHighlight(event.clientX, event.clientY);
    }
  });

  canvas.addEventListener('pointermove', (event) => {
    if (pointerDown && pointerDown.pointerId === event.pointerId) {
      const dx = event.clientX - pointerDown.x;
      const dy = event.clientY - pointerDown.y;
      if (dx * dx + dy * dy > 36) {
        pointerMoved = true;
      }
      if (pointerDown.button === 2) {
        if (pointerMoved) {
          clearRemovalHighlight();
        } else {
          updateRemovalHighlight(event.clientX, event.clientY);
        }
        return;
      }
      if (pointerMoved) {
        return;
      }
    }
    if (event.pointerType === 'mouse' || !pointerDown) {
      scheduleHover(event.clientX, event.clientY);
    }
  });

  canvas.addEventListener('pointerup', (event) => {
    const down = pointerDown;
    pointerDown = null;
    if (!down || down.pointerId !== event.pointerId) {
      return;
    }
    const moved = pointerMoved;
    pointerMoved = false;

    if (down.button === 2) {
      const target =
        !moved && !finished && !confirmOpen
          ? scene.pickBox(event.clientX, event.clientY)
          : null;
      clearRemovalHighlight();
      if (target) {
        removePlacedItem(target.itemId);
      }
      return;
    }

    if (!moved && down.button === 0 && !finished && !confirmOpen) {
      lastPointer = { x: event.clientX, y: event.clientY };
      updateHover(event.clientX, event.clientY);
      tryPlace();
      if (!finished) {
        scheduleHover(event.clientX, event.clientY);
      }
    } else if (event.pointerType === 'mouse' && !confirmOpen) {
      scheduleHover(event.clientX, event.clientY);
    }
  });

  canvas.addEventListener('pointercancel', () => {
    pointerDown = null;
    pointerMoved = false;
    clearRemovalHighlight();
  });

  canvas.addEventListener('pointerleave', (event) => {
    clearRemovalHighlight();
    if (pointerDown || event.pointerType === 'touch') {
      return;
    }
    lastPointer = null;
    hover = null;
    lastValidationKey = '';
    scene.updateGhost(null);
    setFeedback('neutral', FEEDBACK_IDLE);
  });
}

async function loadBase(): Promise<void> {
  const response = await fetch(`${import.meta.env.BASE_URL}data/${BASE_DATA_FILE}`);
  if (!response.ok) {
    throw new Error(`Не удалось загрузить базу продуктов (${response.status}).`);
  }
  requestText = await response.text();
  request = JSON.parse(requestText) as RequestData;
  lookups = buildLookups(request);
  scene.setRequest(request);
  resetGame();
}

function resetGame(): void {
  stopTimer();
  confirmOpen = false;
  placements = [];
  orientationIndex = 0;
  finished = false;
  startAt = null;
  elapsedMs = 0;
  hover = null;
  lastValidationKey = '';
  lastPointer = null;
  autoResult = null;
  showAuto = false;
  pointerDown = null;
  pointerMoved = false;
  highlightedRemovalId = null;
  scene.updateGhost(null);
  scene.renderPlacements([]);
  document.body.classList.remove('viewing-auto', 'finished');
  elements.restartOverlay.classList.remove('visible');
  elements.finishOverlay.classList.remove('visible');
  elements.finishBar.classList.remove('visible');
  elements.finishCompare.textContent = '';
  elements.toggleLayout.disabled = true;
  elements.toggleLayout.textContent = 'Показать авторасчёт';
  elements.barToggle.disabled = true;
  elements.barToggle.textContent = 'Показать авторасчёт';
  clearMessage();
  updateTimerDisplay();
  updateHud();
  setFeedback('neutral', FEEDBACK_IDLE);
}

function placedIds(): Set<string> {
  return new Set(placements.map((placement) => placement.itemId));
}

function unplacedIds(extra?: Placement): string[] {
  if (!request) {
    return [];
  }
  const placed = placedIds();
  if (extra) {
    placed.add(extra.itemId);
  }
  return request.items.filter((item) => !placed.has(item.id)).map((item) => item.id);
}

function allItemsPlaced(): boolean {
  return request !== null && placements.length >= request.items.length;
}

function currentItemInfo(): { item: Item; type: ItemType } | null {
  if (!request || !lookups) {
    return null;
  }
  const placed = placedIds();
  const item = request.items.find((candidate) => !placed.has(candidate.id));
  if (!item) {
    return null;
  }
  const type = lookups.typesById.get(item.typeId);
  if (!type) {
    return null;
  }
  return { item, type };
}

function currentOrientation(): Orientation {
  const info = currentItemInfo();
  if (!info || !request || !lookups) {
    currentChoices = ['WDH'];
    orientationIndex = 0;
    return 'WDH';
  }
  currentChoices = allowedOrientationsFor(info.item, lookups.typesById);
  if (currentChoices.length === 0) {
    currentChoices = ['WDH'];
  }
  if (orientationIndex >= currentChoices.length) {
    orientationIndex = 0;
  }
  return currentChoices[orientationIndex];
}

function updateHud(): void {
  if (!request) {
    return;
  }
  const info = currentItemInfo();
  const orientation = info ? currentOrientation() : 'WDH';
  if (info) {
    const oriented = applyOrientation(orientation, info.type.size);
    const weight = formatWeight(info.type.weightGrams);
    elements.currentName.textContent = formatTypeName(info.type.id);
    elements.currentMeta.textContent = [
      `${oriented.width}×${oriented.depth}×${oriented.height} мм`,
      weight,
    ]
      .filter(Boolean)
      .join(' · ');
    const hex = typeColorHex(request, info.type.id).toString(16).padStart(6, '0');
    elements.itemSwatch.style.backgroundColor = `#${hex}`;
    elements.itemSwatch.classList.remove('done');
    elements.itemSwatch.textContent = '';
  } else {
    elements.currentName.textContent = 'Все товары размещены';
    elements.currentMeta.textContent = 'Нажмите «Завершить», чтобы узнать счёт и сравнить с авторасчётом.';
    elements.itemSwatch.style.backgroundColor = '';
    elements.itemSwatch.classList.add('done');
    elements.itemSwatch.textContent = '✓';
  }

  elements.progress.textContent = `${placements.length} / ${request.items.length}`;
  const percent =
    request.items.length > 0 ? Math.round((placements.length / request.items.length) * 100) : 0;
  elements.progressBar.style.width = `${percent}%`;
  elements.record.textContent = formatRecord(BASE_RECORD_KEY);
  elements.undo.disabled = finished || placements.length === 0;
  const complete = allItemsPlaced();
  elements.finish.disabled = finished || !complete;
  elements.finish.title = complete
    ? 'Завершить сборку и узнать счёт'
    : 'Доступно после размещения всех товаров';
  elements.restart.disabled = false;
}

function formatRecord(recordKey: string): string {
  const record = records[recordKey];
  return record ? `${record.score} очков` : '—';
}

function rotate(direction: 1 | -1): void {
  if (finished || confirmOpen || !request || !lookups) {
    return;
  }
  const info = currentItemInfo();
  if (!info) {
    return;
  }
  const choices = allowedOrientationsFor(info.item, lookups.typesById);
  if (choices.length <= 1) {
    return;
  }
  currentChoices = choices;
  orientationIndex = (orientationIndex + direction + choices.length) % choices.length;
  clearMessage();
  updateHud();
  const orientation = choices[orientationIndex];
  const oriented = applyOrientation(orientation, info.type.size);
  if (lastPointer) {
    scheduleHover(lastPointer.x, lastPointer.y);
  } else {
    setFeedback(
      'neutral',
      `Поворот · ${oriented.width}×${oriented.depth}×${oriented.height} мм`,
    );
  }
}

function scheduleHover(clientX: number, clientY: number): void {
  if (finished || confirmOpen) {
    return;
  }
  lastPointer = { x: clientX, y: clientY };
  if (hoverRaf !== null) {
    return;
  }
  hoverRaf = requestAnimationFrame(() => {
    hoverRaf = null;
    if (lastPointer) {
      updateHover(lastPointer.x, lastPointer.y);
    }
  });
}

function friendlyViolation(code: string, message: string): string {
  const haystack = `${code} ${message}`.toLowerCase();
  if (haystack.includes('overlap')) {
    return 'пересечение с другой коробкой';
  }
  if (haystack.includes('support')) {
    return 'недостаточно опоры';
  }
  if (haystack.includes('height')) {
    return 'превышена высота палеты';
  }
  if (haystack.includes('bounds') || haystack.includes('overhang')) {
    return 'выход за границы палеты';
  }
  if (haystack.includes('belowpalletbase')) {
    return 'ниже основания палеты';
  }
  if (haystack.includes('water')) {
    return 'воду нельзя ставить на воду';
  }
  if (haystack.includes('food') || haystack.includes('stackontagged')) {
    return 'на этот товар нельзя ставить сверху';
  }
  if (haystack.includes('fragile') || haystack.includes('upright') || haystack.includes('orientation')) {
    return 'недопустимая ориентация';
  }
  return message || 'нарушение правил размещения';
}

function magnetLabel(candidate: HoverCandidate): string {
  if (candidate.levelFallback) {
    return 'автопоиск: другой уровень';
  }
  if (candidate.clampedToEdge) {
    return candidate.autoAdjusted
      ? 'прижат к краю · автопоиск'
      : 'прижат к краю палеты';
  }
  if (candidate.magnetX && candidate.magnetY) {
    return 'примагничено к граням';
  }
  if (candidate.magnetX || candidate.magnetY) {
    return 'примагничено к грани';
  }
  if (candidate.autoAdjusted) {
    return 'автопоиск: ближайшее свободное место';
  }
  return 'сетка 10 мм';
}

function updateHover(clientX: number, clientY: number): void {
  if (!request || !lookups || finished || confirmOpen) {
    hover = null;
    scene.updateGhost(null);
    return;
  }
  const info = currentItemInfo();
  if (!info) {
    hover = null;
    scene.updateGhost(null);
    setFeedback('neutral', FEEDBACK_COMPLETE);
    return;
  }
  const picked = scene.pickOrPlane(clientX, clientY);
  if (!picked) {
    hover = null;
    lastValidationKey = '';
    scene.updateGhost(null);
    setFeedback('neutral', FEEDBACK_IDLE);
    return;
  }
  const pallet = lookups.palletsById.get(picked.palletId);
  if (!pallet) {
    hover = null;
    scene.updateGhost(null);
    return;
  }
  const pickedSurface: PickedSurfacePoint = picked;
  const orientation = currentOrientation();
  const placedOnPallet = placedBoxesForPallet(lookups, placements, pallet.id);
  const magnet = findMagnetPlacement({
    request,
    item: info.item,
    type: info.type,
    pallet,
    orientation,
    picked: pickedSurface,
    placedBoxesOnPallet: placedOnPallet,
    allowLevelFallback: true,
  });
  const placement = magnet.placement;
  const oriented = applyOrientation(orientation, info.type.size);
  const key = `${placement.itemId}|${placement.palletId}|${orientation}|${placement.origin.x}|${placement.origin.y}|${placement.origin.z}|${unplacedIds().join(',')}`;

  if (key !== lastValidationKey) {
    lastValidationKey = key;
    const layout = {
      placements: [...placements, placement],
      unplaced: unplacedIds(placement),
    };
    let valid = false;
    let reason = '';
    let violationCode = '';
    try {
      const response = JSON.parse(
        api.EvaluateLayout(requestText, JSON.stringify(layout)),
      ) as HostResult;
      if (response.ok && response.evaluation) {
        valid =
          response.evaluation.hardConstraintsValid &&
          response.evaluation.violations.length === 0;
        if (!valid) {
          const first = response.evaluation.violations[0];
          violationCode = first?.code ?? '';
          reason =
            first?.message ??
            response.evaluation.status ??
            'нарушение правил размещения';
        }
      } else {
        violationCode = response.error?.code ?? response.inputErrors?.[0]?.code ?? '';
        reason =
          response.error?.message ??
          response.inputErrors?.[0]?.message ??
          'ошибка проверки хода';
      }
    } catch (error) {
      reason = error instanceof Error ? error.message : String(error);
    }
    hover = {
      key,
      placement,
      ghost: {
        palletId: pallet.id,
        size: oriented,
        origin: placement.origin,
        valid,
        magnetized: magnet.magnetX || magnet.magnetY,
      },
      valid,
      reason,
      violationCode,
      magnetX: magnet.magnetX,
      magnetY: magnet.magnetY,
      levelFallback: magnet.levelFallback,
      autoAdjusted: magnet.autoAdjusted,
      clampedToEdge: magnet.clampedToEdge,
    };
  }

  if (hover) {
    scene.updateGhost(hover.ghost);
    if (hover.valid) {
      setFeedback('valid', `Можно ставить · ${magnetLabel(hover)}`);
    } else {
      setFeedback('invalid', `Нельзя: ${friendlyViolation(hover.violationCode, hover.reason)}`);
    }
  } else {
    scene.updateGhost(null);
  }
}

function tryPlace(): void {
  if (finished || confirmOpen || !request || !lookups) {
    return;
  }
  if (!hover) {
    setFeedback('invalid', 'Наведите коробку на палету');
    shakeFeedback();
    return;
  }
  if (!hover.valid) {
    setFeedback('invalid', `Нельзя: ${friendlyViolation(hover.violationCode, hover.reason)}`);
    shakeFeedback();
    return;
  }
  const placement = hover.placement;
  if (placements.length === 0 && startAt === null && elapsedMs === 0) {
    startAt = performance.now();
    startTimer();
  }
  placements.push(placement);
  orientationIndex = 0;
  hover = null;
  lastValidationKey = '';
  clearMessage();
  updatePlacementsScene();
  updateHud();
  if (placements.length >= request.items.length) {
    if (startAt !== null) {
      elapsedMs = performance.now() - startAt;
      startAt = null;
    }
    stopTimer();
    updateTimerDisplay();
    scene.updateGhost(null);
    setFeedback('neutral', FEEDBACK_COMPLETE);
    return;
  }
  if (lastPointer) {
    scheduleHover(lastPointer.x, lastPointer.y);
  } else {
    scene.updateGhost(null);
    setFeedback('neutral', FEEDBACK_IDLE);
  }
}

function manualRenderPlacements(): RenderPlacement[] {
  if (!request || !lookups) {
    return [];
  }
  const result: RenderPlacement[] = [];
  for (const placement of placements) {
    const item = lookups.itemsById.get(placement.itemId);
    const type = item ? lookups.typesById.get(item.typeId) : undefined;
    if (!item || !type) {
      continue;
    }
    result.push({
      ...placement,
      typeId: type.id,
      size: applyOrientation(placement.orientation, type.size),
    });
  }
  return result;
}

function updatePlacementsScene(): void {
  highlightedRemovalId = null;
  scene.renderPlacements(manualRenderPlacements());
}

function resumeTimerIfNeeded(): void {
  if (!finished && startAt === null && placements.length > 0) {
    startAt = performance.now() - elapsedMs;
    startTimer();
  }
}

function refreshAfterRemoval(feedbackText: string): void {
  orientationIndex = 0;
  hover = null;
  lastValidationKey = '';
  clearMessage();
  if (placements.length === 0) {
    stopTimer();
    startAt = null;
    elapsedMs = 0;
    updateTimerDisplay();
  } else {
    resumeTimerIfNeeded();
  }
  updatePlacementsScene();
  updateHud();
  setFeedback('neutral', feedbackText);
  if (lastPointer) {
    scheduleHover(lastPointer.x, lastPointer.y);
  } else {
    scene.updateGhost(null);
  }
}

function undo(): void {
  if (finished || confirmOpen || placements.length === 0) {
    return;
  }
  placements.pop();
  refreshAfterRemoval('Последний ход отменён');
}

function removePlacedItem(itemId: string): void {
  if (finished || confirmOpen) {
    return;
  }
  const index = placements.findIndex((placement) => placement.itemId === itemId);
  if (index < 0) {
    return;
  }
  placements.splice(index, 1);
  refreshAfterRemoval('Коробка убрана — верните её на палету');
}

function startTimer(): void {
  if (timerHandle !== null) {
    return;
  }
  timerHandle = window.setInterval(() => {
    if (startAt !== null && !finished) {
      elapsedMs = performance.now() - startAt;
      updateTimerDisplay();
    }
  }, 100);
}

function stopTimer(): void {
  if (timerHandle !== null) {
    window.clearInterval(timerHandle);
    timerHandle = null;
  }
}

function updateTimerDisplay(): void {
  elements.timer.textContent = formatSeconds(elapsedMs);
}

function computeScore(evaluation: HostEvaluation | null | undefined, status: string | null, timeMs: number): number {
  if (!evaluation) {
    return 0;
  }
  const placed = evaluation.placedCount;
  const gateBonus = evaluation.withinToleranceGates ? 25 * placed : 0;
  const solvedBonus = status === 'Solved' ? 500 : 0;
  const timePenalty = Math.max(0, Math.floor((timeMs - 2000) / 100));
  return Math.max(0, 100 * placed + gateBonus + solvedBonus - timePenalty);
}

function finishGame(): void {
  if (finished || confirmOpen || !request || !lookups) {
    return;
  }
  if (placements.length < request.items.length) {
    return;
  }
  finished = true;
  document.body.classList.add('finished');
  if (startAt !== null) {
    elapsedMs = performance.now() - startAt;
    startAt = null;
  }
  stopTimer();
  updateTimerDisplay();
  hover = null;
  lastValidationKey = '';
  clearRemovalHighlight();
  scene.updateGhost(null);
  updateHud();

  const layout = {
    placements,
    unplaced: unplacedIds(),
  };
  let manualResult: HostResult | null = null;
  try {
    manualResult = JSON.parse(api.EvaluateLayout(requestText, JSON.stringify(layout))) as HostResult;
  } catch (error) {
    setMessage(`Ошибка финальной оценки: ${error instanceof Error ? error.message : String(error)}`, true);
  }

  const evaluation = manualResult?.evaluation ?? null;
  const status = manualResult?.status ?? null;
  const placed = evaluation?.placedCount ?? placements.length;
  const total = evaluation?.totalItemCount ?? request.items.length;
  const score = computeScore(evaluation, status, elapsedMs);
  saveRecord(BASE_RECORD_KEY, {
    score,
    status: status ?? '',
    placedCount: placed,
    totalItemCount: total,
    elapsedMs,
    date: new Date().toISOString(),
  });
  elements.record.textContent = formatRecord(BASE_RECORD_KEY);

  elements.finishScore.textContent = `Очки: ${score}`;
  elements.finishStatus.textContent = statusLabel(status);
  const details = [
    `Размещено: ${placed} / ${total}`,
    `Ворота: ${evaluation?.withinToleranceGates ? 'пройдены' : 'не пройдены'} · Нарушений: ${evaluation?.violations.length ?? 0}`,
    `Время: ${formatSeconds(elapsedMs)}`,
  ];
  if (evaluation?.violations.length) {
    details.push(
      `Первое нарушение: ${friendlyViolation(
        evaluation.violations[0].code,
        evaluation.violations[0].message,
      )}`,
    );
  }
  elements.finishDetails.textContent = details.join('\n');
  elements.finishCompare.textContent = 'Считаем авторасчёт…';
  elements.finishBar.classList.remove('visible');
  elements.toggleLayout.disabled = true;
  elements.toggleLayout.textContent = 'Показать авторасчёт';
  elements.barToggle.disabled = true;
  elements.barToggle.textContent = 'Показать авторасчёт';
  autoResult = null;
  showAuto = false;
  elements.finishOverlay.classList.add('visible');

  window.setTimeout(() => {
    if (!finished) {
      return;
    }
    try {
      const result = JSON.parse(api.Solve(requestText, 'beam:4', 'ems')) as HostResult;
      if (!finished) {
        return;
      }
      autoResult = result;
      const autoEval = result.evaluation;
      if (result.ok && autoEval && result.finalLayout) {
        elements.finishCompare.textContent =
          `Авторасчёт (Beam-4 + EMS): ${autoEval.placedCount}/${autoEval.totalItemCount}, ` +
          `статус «${statusLabel(result.status)}», нарушений ${autoEval.violations.length}. ` +
          'Нажмите «Показать авторасчёт», чтобы осмотреть раскладку.';
        elements.toggleLayout.disabled = false;
        elements.barToggle.disabled = false;
      } else {
        elements.finishCompare.textContent =
          `Авторасчёт недоступен: ${result.error?.message ?? 'неизвестная ошибка'}.`;
      }
    } catch (error) {
      if (finished) {
        elements.finishCompare.textContent =
          `Авторасчёт недоступен: ${error instanceof Error ? error.message : String(error)}.`;
      }
    }
  }, 60);
}

function toggleLayout(): void {
  if (!finished || !autoResult?.ok || !autoResult.finalLayout) {
    return;
  }
  showAuto = !showAuto;
  const label = showAuto ? 'Показать мою раскладку' : 'Показать авторасчёт';
  elements.toggleLayout.textContent = label;
  elements.barToggle.textContent = label;
  if (showAuto) {
    const autoPlacements: RenderPlacement[] = [];
    for (const pallet of autoResult.finalLayout.pallets) {
      for (const placement of pallet.placements) {
        autoPlacements.push({
          itemId: placement.itemId,
          typeId: placement.typeId,
          palletId: placement.palletId,
          orientation: placement.orientation,
          origin: placement.origin,
          size: placement.size,
        });
      }
    }
    scene.renderPlacements(autoPlacements);
    document.body.classList.add('viewing-auto');
    elements.finishOverlay.classList.remove('visible');
    elements.finishBar.classList.add('visible');
  } else {
    document.body.classList.remove('viewing-auto');
    updatePlacementsScene();
  }
}

function showResultCard(): void {
  if (!finished) {
    return;
  }
  document.body.classList.remove('viewing-auto');
  elements.finishBar.classList.remove('visible');
  elements.finishOverlay.classList.add('visible');
}

function requestRestart(): void {
  if (confirmOpen) {
    return;
  }
  confirmOpen = true;
  if (startAt !== null) {
    elapsedMs = performance.now() - startAt;
    startAt = null;
    stopTimer();
    updateTimerDisplay();
  }
  elements.restartOverlay.classList.add('visible');
  elements.restartCancel.focus();
}

function closeRestartConfirm(): void {
  if (!confirmOpen) {
    return;
  }
  confirmOpen = false;
  elements.restartOverlay.classList.remove('visible');
  if (!finished) {
    resumeTimerIfNeeded();
    if (lastPointer) {
      scheduleHover(lastPointer.x, lastPointer.y);
    }
  }
}

function confirmRestart(): void {
  if (!confirmOpen) {
    return;
  }
  confirmOpen = false;
  elements.restartOverlay.classList.remove('visible');
  resetGame();
}

function loadRecords(): Record<string, RecordEntry> {
  try {
    const raw = window.localStorage.getItem(RECORDS_KEY);
    if (!raw) {
      return {};
    }
    const parsed = JSON.parse(raw) as Record<string, RecordEntry>;
    return parsed && typeof parsed === 'object' ? parsed : {};
  } catch {
    return {};
  }
}

function saveRecord(key: string, entry: RecordEntry): void {
  const previous = records[key];
  if (previous && previous.score >= entry.score) {
    return;
  }
  records[key] = entry;
  try {
    window.localStorage.setItem(RECORDS_KEY, JSON.stringify(records));
  } catch {
    // Ignore unavailable storage (private mode / quota).
  }
}

function setFeedback(state: 'neutral' | 'valid' | 'invalid', text: string): void {
  elements.feedback.classList.remove('neutral', 'valid', 'invalid');
  elements.feedback.classList.add(state);
  elements.feedbackText.textContent = text;
}

function shakeFeedback(): void {
  elements.feedback.classList.remove('shake');
  void elements.feedback.offsetWidth;
  elements.feedback.classList.add('shake');
}

function setMessage(text: string, error = false): void {
  elements.message.textContent = text;
  elements.message.classList.toggle('error', error);
}

function clearMessage(): void {
  setMessage('');
}

registerServiceWorker();
void init();
