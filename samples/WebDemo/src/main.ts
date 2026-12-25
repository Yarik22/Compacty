import './styles.css';
import {
  PackingScene,
  type GhostPlacement,
  type RenderHighlightStyle,
} from './scene';
import { loadCompactyWasm, type CompactyWasmApi } from './wasm';
import { registerServiceWorker } from './pwa';
import {
  findMagnetPlacement,
  isCandidateValid,
  placedBoxesForPallet,
  tagsForItem,
  type PlacedBoxInfo,
  type PickedSurfacePoint,
} from './placement';
import { createSandboxSetup } from './sandboxSetup';
import {
  autoDiffPlacements,
  computeLayoutDiff,
  manualDiffPlacements,
  type LayoutDiff,
} from './diff';
import {
  BASE_DATA_FILE,
  allowedOrientationsFor,
  applyOrientation,
  buildLookups,
  formatSeconds,
  formatTypeName,
  formatWeight,
  statusLabel,
  typeColorHex,
  type HostPickingChunk,
  type HostPickingStep,
  type HostResult,
  type Item,
  type ItemType,
  type Orientation,
  type Placement,
  type RenderPlacement,
  type RequestData,
} from './types';
import { LEVELS, buildLevelRequest, levelStats, type LevelDefinition } from './levels';
import { computeLayoutQuality, computeScore } from './scoring';
import {
  formatLevelRecord,
  isLevelCompleted,
  isLevelUnlocked,
  loadProgress,
  recordLevelResult,
  type ProgressState,
} from './progress';

interface HoverCandidate {
  key: string;
  placement: Placement;
  ghost: GhostPlacement;
  valid: boolean;
}

const DIFF_HIGHLIGHT_STYLE = {
  color: 0xf472d0,
  emissive: 0xf472d0,
  emissiveIntensity: 0.55,
  edgeColor: 0xffe3f8,
  edgeOpacity: 0.75,
} as const;
const PLAN_HIGHLIGHT_STYLE = {
  color: 0xfff1a8,
  emissive: 0xffb020,
  emissiveIntensity: 0.85,
  edgeColor: 0xffffff,
  edgeOpacity: 0.95,
} as const;

function byId<T extends HTMLElement>(id: string): T {
  const element = document.getElementById(id);
  if (!element) {
    throw new Error(`Missing DOM element #${id}`);
  }
  return element as T;
}

function pluralRu(value: number, forms: [one: string, few: string, many: string]): string {
  const mod100 = Math.abs(value) % 100;
  const mod10 = mod100 % 10;
  if (mod100 >= 11 && mod100 <= 14) {
    return forms[2];
  }
  if (mod10 === 1) {
    return forms[0];
  }
  if (mod10 >= 2 && mod10 <= 4) {
    return forms[1];
  }
  return forms[2];
}

const elements = {
  viewport: byId<HTMLDivElement>('viewport'),
  levelBadge: byId<HTMLSpanElement>('level-badge'),
  currentName: byId<HTMLDivElement>('current-name'),
  currentMeta: byId<HTMLDivElement>('current-meta'),
  itemSwatch: byId<HTMLSpanElement>('item-swatch'),
  timer: byId<HTMLSpanElement>('timer'),
  progress: byId<HTMLSpanElement>('progress'),
  progressBar: byId<HTMLDivElement>('progress-bar'),
  record: byId<HTMLSpanElement>('record'),
  message: byId<HTMLDivElement>('message'),
  upcomingSummary: byId<HTMLSpanElement>('upcoming-summary'),
  upcomingList: byId<HTMLOListElement>('upcoming-list'),
  upcomingEmpty: byId<HTMLDivElement>('upcoming-empty'),
  menuBtn: byId<HTMLButtonElement>('menu-btn'),
  undo: byId<HTMLButtonElement>('undo-btn'),
  finish: byId<HTMLButtonElement>('finish-btn'),
  restart: byId<HTMLButtonElement>('restart-btn'),
  menuOverlay: byId<HTMLDivElement>('menu-overlay'),
  levelsList: byId<HTMLDivElement>('levels-list'),
  menuSummary: byId<HTMLSpanElement>('menu-summary'),
  sandboxBtn: byId<HTMLButtonElement>('sandbox-btn'),
  loading: byId<HTMLDivElement>('loading'),
  loadingText: byId<HTMLDivElement>('loading-text'),
  algoLoading: byId<HTMLDivElement>('algo-loading'),
  finishOverlay: byId<HTMLDivElement>('finish-overlay'),
  finishKicker: byId<HTMLDivElement>('finish-kicker'),
  finishScore: byId<HTMLDivElement>('finish-score'),
  finishStatus: byId<HTMLDivElement>('finish-status'),
  finishDetails: byId<HTMLDivElement>('finish-details'),
  nextLevel: byId<HTMLButtonElement>('next-level-btn'),
  toggleLayout: byId<HTMLButtonElement>('toggle-layout-btn'),
  openPlan: byId<HTMLButtonElement>('open-plan-btn'),
  finishMenu: byId<HTMLButtonElement>('finish-menu-btn'),
  finishRestart: byId<HTMLButtonElement>('finish-restart-btn'),
  finishBar: byId<HTMLElement>('finish-bar'),
  barDiffWrap: byId<HTMLLabelElement>('bar-diff-wrap'),
  barDiffToggle: byId<HTMLInputElement>('bar-diff-toggle'),
  barToggle: byId<HTMLButtonElement>('bar-toggle-btn'),
  barPlan: byId<HTMLButtonElement>('bar-plan-btn'),
  barResult: byId<HTMLButtonElement>('bar-result-btn'),
  barRestart: byId<HTMLButtonElement>('bar-restart-btn'),
  planStepCounter: byId<HTMLSpanElement>('plan-step-counter'),
  planChunkLabel: byId<HTMLSpanElement>('plan-chunk-label'),
  planStepInfo: byId<HTMLDivElement>('plan-step-info'),
  planStepNotes: byId<HTMLDivElement>('plan-step-notes'),
  planProgress: byId<HTMLDivElement>('plan-progress'),
  planProgressFill: byId<HTMLDivElement>('plan-progress-fill'),
  planPrev: byId<HTMLButtonElement>('plan-prev-btn'),
  planPlay: byId<HTMLButtonElement>('plan-play-btn'),
  planNext: byId<HTMLButtonElement>('plan-next-btn'),
  planSpeedBtn: byId<HTMLButtonElement>('plan-speed-btn'),
  planResult: byId<HTMLButtonElement>('plan-result-btn'),
  restartOverlay: byId<HTMLDivElement>('restart-overlay'),
  restartTitle: byId<HTMLDivElement>('restart-title'),
  restartText: byId<HTMLDivElement>('restart-text'),
  restartCancel: byId<HTMLButtonElement>('restart-cancel-btn'),
  restartConfirm: byId<HTMLButtonElement>('restart-confirm-btn'),
};

let api: CompactyWasmApi;
let scene: PackingScene;
let baseRequest: RequestData | null = null;
let currentLevel: LevelDefinition | null = null;
let progress: ProgressState = { completed: [], records: {} };
let inMenu = true;
let pendingConfirmAction: 'restart' | 'menu' = 'restart';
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
let autoResult: HostResult | null = null;
let showAuto = false;
let layoutDiff: LayoutDiff | null = null;
let diffHighlightEnabled = true;
let planMode = false;
let planSteps: HostPickingStep[] = [];
let planChunks: HostPickingChunk[] = [];
let planStepChunkIndex: number[] = [];
let planStepIndex = 0;
let planPlaying = false;
let planSpeed = 1;
let planTimer: number | null = null;
let autoSolveToken = 0;
let autoSolveTimer: number | null = null;
let sandboxMode = false;
let sandboxSetup: ReturnType<typeof createSandboxSetup> | null = null;
let placementVersion = 0;
let placedBoxesCacheVersion = -1;
const placedBoxesCache = new Map<string, PlacedBoxInfo[]>();
let pointerDown: { x: number; y: number; pointerId: number; button: number } | null = null;
let pointerMoved = false;

function markPlacementsChanged(): void {
  placementVersion += 1;
}

function placedBoxesOnPalletCached(palletId: string): PlacedBoxInfo[] {
  if (!lookups) {
    return [];
  }
  if (placedBoxesCacheVersion !== placementVersion) {
    placedBoxesCacheVersion = placementVersion;
    placedBoxesCache.clear();
  }
  let boxes = placedBoxesCache.get(palletId);
  if (!boxes) {
    boxes = placedBoxesForPallet(lookups, placements, palletId);
    placedBoxesCache.set(palletId, boxes);
  }
  return boxes;
}

async function init(): Promise<void> {
  try {
    scene = new PackingScene(elements.viewport);
    progress = loadProgress();
    bindSceneInput();
    bindUi();
    api = await loadCompactyWasm();
    if (api.Ping() !== 'pong') {
      throw new Error('WebAssembly ядро не ответило на Ping.');
    }
    await loadBase();
    if (baseRequest) {
      sandboxSetup = createSandboxSetup(baseRequest, startSandbox);
    }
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
  elements.menuBtn.addEventListener('click', () => requestMenu());
  elements.undo.addEventListener('click', () => undo());
  elements.finish.addEventListener('click', () => finishGame());
  elements.restart.addEventListener('click', () => requestRestart());
  elements.finishMenu.addEventListener('click', () => showMenu());
  elements.finishRestart.addEventListener('click', () => requestRestart());
  elements.barRestart.addEventListener('click', () => requestRestart());
  elements.nextLevel.addEventListener('click', () => startNextLevel());
  elements.toggleLayout.addEventListener('click', () => toggleLayout());
  elements.barToggle.addEventListener('click', () => toggleLayout());
  elements.barResult.addEventListener('click', () => showResultCard());
  elements.openPlan.addEventListener('click', () => enterPlanMode());
  elements.barPlan.addEventListener('click', () => enterPlanMode());
  elements.barDiffToggle.addEventListener('change', () =>
    setDiffHighlight(elements.barDiffToggle.checked),
  );
  elements.planPrev.addEventListener('click', () => planStepManual(-1));
  elements.planNext.addEventListener('click', () => planStepManual(1));
  elements.planPlay.addEventListener('click', () => togglePlanPlayback());
  elements.planSpeedBtn.addEventListener('click', () => cyclePlanSpeed());
  elements.planResult.addEventListener('click', () => exitPlanMode());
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
    if (inMenu || !request) {
      return;
    }
    if (planMode) {
      if (event.key === 'ArrowLeft') {
        event.preventDefault();
        planStepManual(-1);
      } else if (event.key === 'ArrowRight') {
        event.preventDefault();
        planStepManual(1);
      } else if (event.key === ' ') {
        event.preventDefault();
        togglePlanPlayback();
      } else if (event.key === 'Escape') {
        event.preventDefault();
        exitPlanMode();
      }
      return;
    }
    const key = event.key.toLowerCase();
    const undoShortcut =
      (event.ctrlKey || event.metaKey) &&
      !event.altKey &&
      !event.shiftKey &&
      (event.code === 'KeyZ' || key === 'z' || key === 'я');
    if (undoShortcut) {
      if (!finished) {
        event.preventDefault();
        undo();
      }
      return;
    }
    if (finished || event.ctrlKey || event.metaKey || event.altKey) {
      return;
    }
    if (event.code === 'KeyR' || key === 'r' || key === 'к') {
      event.preventDefault();
      rotate(event.shiftKey ? -1 : 1);
    }
  });
}

function bindSceneInput(): void {
  const canvas = scene.canvas;

  canvas.addEventListener('pointerdown', (event) => {
    if (inMenu || !request || finished || confirmOpen) {
      return;
    }
    pointerDown = { x: event.clientX, y: event.clientY, pointerId: event.pointerId, button: event.button };
    pointerMoved = false;
  });

  canvas.addEventListener('pointermove', (event) => {
    if (pointerDown && pointerDown.pointerId === event.pointerId) {
      const dx = event.clientX - pointerDown.x;
      const dy = event.clientY - pointerDown.y;
      if (dx * dx + dy * dy > 36) {
        pointerMoved = true;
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
  });

  canvas.addEventListener('pointerleave', (event) => {
    if (pointerDown || event.pointerType === 'touch') {
      return;
    }
    lastPointer = null;
    hover = null;
    lastValidationKey = '';
    scene.updateGhost(null);
  });
}

async function loadBase(): Promise<void> {
  const response = await fetch(`${import.meta.env.BASE_URL}data/${BASE_DATA_FILE}`);
  if (!response.ok) {
    throw new Error(`Не удалось загрузить базу продуктов (${response.status}).`);
  }
  baseRequest = JSON.parse(await response.text()) as RequestData;
  showMenu();
}

function showMenu(): void {
  cancelAutoLayoutSolve();
  cleanupPlanMode();
  stopTimer();
  confirmOpen = false;
  pendingConfirmAction = 'restart';
  inMenu = true;
  currentLevel = null;
  request = null;
  requestText = '';
  lookups = null;
  placements = [];
  orientationIndex = 0;
  currentChoices = ['WDH'];
  finished = false;
  sandboxMode = false;
  startAt = null;
  elapsedMs = 0;
  hover = null;
  lastValidationKey = '';
  lastPointer = null;
  autoResult = null;
  showAuto = false;
  layoutDiff = null;
  diffHighlightEnabled = true;
  pointerDown = null;
  pointerMoved = false;
  markPlacementsChanged();
  sandboxSetup?.close();
  document.body.classList.remove('viewing-auto', 'viewing-plan', 'finished', 'sandbox-mode');
  document.body.classList.add('in-menu');
  elements.finishKicker.textContent = 'Сборка завершена';
  elements.finishScore.classList.remove('hidden');
  elements.restartOverlay.classList.remove('visible');
  elements.finishOverlay.classList.remove('visible');
  elements.finishBar.classList.remove('visible');
  elements.levelBadge.textContent = 'Выбор уровня';
  elements.timer.textContent = formatSeconds(0);
  scene.updateGhost(null);
  if (baseRequest) {
    scene.setRequest(baseRequest);
  }
  scene.renderPlacements([]);
  renderLevelMenu();
  elements.menuOverlay.classList.add('visible');
  updateUpcoming();
  updateFinishUi();
}

function renderLevelMenu(): void {
  if (!baseRequest) {
    return;
  }
  const completedCount = LEVELS.filter((level) => isLevelCompleted(progress, level.id)).length;
  elements.menuSummary.textContent =
    completedCount === LEVELS.length
      ? 'Все уровни пройдены — можно переиграть за рекордом.'
      : `Пройдено ${completedCount} из ${LEVELS.length}`;

  const cards = LEVELS.map((level, index) => {
    const stats = levelStats(baseRequest!, level);
    const completed = isLevelCompleted(progress, level.id);
    const unlocked = isLevelUnlocked(progress, LEVELS, index);
    const record = progress.records[level.id];

    const button = document.createElement('button');
    button.type = 'button';
    button.className = `level-card${completed ? ' completed' : ''}${unlocked && !completed ? ' available' : ''}`;
    button.disabled = !unlocked;
    button.dataset.levelId = level.id;
    button.setAttribute(
      'aria-label',
      `${level.title}: ${completed ? 'пройден' : unlocked ? 'доступен' : 'заблокирован'}`,
    );
    if (!unlocked) {
      button.title = 'Пройдите предыдущий уровень';
    }

    const indexEl = document.createElement('span');
    indexEl.className = 'level-index';
    indexEl.textContent = String(index + 1).padStart(2, '0');

    const main = document.createElement('span');
    main.className = 'level-main';
    const titleRow = document.createElement('span');
    titleRow.className = 'level-title-row';
    const title = document.createElement('span');
    title.className = 'level-title';
    title.textContent = level.title;
    const difficulty = document.createElement('span');
    difficulty.className = 'level-difficulty';
    difficulty.textContent = level.difficulty;
    titleRow.append(title, difficulty);
    const subtitle = document.createElement('span');
    subtitle.className = 'level-subtitle';
    subtitle.textContent = level.subtitle;
    const meta = document.createElement('span');
    meta.className = 'level-meta';
    meta.textContent = [
      `${stats.itemCount} ${pluralRu(stats.itemCount, ['товар', 'товара', 'товаров'])}`,
      `${stats.typeCount} ${pluralRu(stats.typeCount, ['тип', 'типа', 'типов'])}`,
      `${stats.palletCount} ${pluralRu(stats.palletCount, ['палета', 'палеты', 'палет'])}`,
      record ? `Рекорд: ${record.score}` : '',
    ]
      .filter(Boolean)
      .join(' · ');
    main.append(titleRow, subtitle, meta);

    const state = document.createElement('span');
    state.className = 'level-state';
    const icon = document.createElement('span');
    icon.setAttribute('aria-hidden', 'true');
    icon.textContent = completed ? '✓' : unlocked ? '▶' : '🔒';
    const label = document.createElement('span');
    label.textContent = completed ? 'Пройден' : unlocked ? 'Играть' : 'Закрыт';
    state.append(icon, label);

    button.append(indexEl, main, state);
    button.addEventListener('click', () => startLevel(level));
    return button;
  });
  elements.levelsList.replaceChildren(...cards);
}

function startLevel(level: LevelDefinition): void {
  if (!baseRequest) {
    return;
  }
  const levelRequest = buildLevelRequest(baseRequest, level);
  cancelAutoLayoutSolve();
  cleanupPlanMode();
  stopTimer();
  confirmOpen = false;
  pendingConfirmAction = 'restart';
  currentLevel = level;
  request = levelRequest;
  requestText = JSON.stringify(levelRequest);
  lookups = buildLookups(levelRequest);
  placements = [];
  orientationIndex = 0;
  currentChoices = ['WDH'];
  finished = false;
  sandboxMode = false;
  startAt = null;
  elapsedMs = 0;
  hover = null;
  lastValidationKey = '';
  lastPointer = null;
  autoResult = null;
  showAuto = false;
  layoutDiff = null;
  diffHighlightEnabled = true;
  pointerDown = null;
  pointerMoved = false;
  inMenu = false;
  markPlacementsChanged();
  document.body.classList.remove('in-menu', 'viewing-auto', 'viewing-plan', 'finished', 'sandbox-mode');
  elements.finishKicker.textContent = 'Сборка завершена';
  elements.finishScore.classList.remove('hidden');
  elements.menuOverlay.classList.remove('visible');
  elements.restartOverlay.classList.remove('visible');
  elements.finishOverlay.classList.remove('visible');
  elements.finishBar.classList.remove('visible');
  scene.setRequest(levelRequest);
  scene.updateGhost(null);
  scene.renderPlacements([]);
  const index = LEVELS.findIndex((candidate) => candidate.id === level.id);
  elements.levelBadge.textContent = index >= 0 ? `${index + 1}. ${level.title}` : level.title;
  clearMessage();
  updateTimerDisplay();
  updateFinishUi();
  updateHud();
}

function startNextLevel(): void {
  if (!currentLevel || !isLevelCompleted(progress, currentLevel.id)) {
    return;
  }
  const index = LEVELS.findIndex((candidate) => candidate.id === currentLevel?.id);
  const next = LEVELS[index + 1];
  if (next && isLevelUnlocked(progress, LEVELS, index + 1)) {
    startLevel(next);
  }
}

function startSandbox(sandboxRequest: RequestData): void {
  cancelAutoLayoutSolve();
  cleanupPlanMode();
  stopTimer();
  confirmOpen = false;
  pendingConfirmAction = 'restart';
  sandboxMode = true;
  currentLevel = null;
  request = sandboxRequest;
  requestText = JSON.stringify(sandboxRequest);
  lookups = buildLookups(sandboxRequest);
  placements = [];
  orientationIndex = 0;
  currentChoices = ['WDH'];
  finished = false;
  startAt = null;
  elapsedMs = 0;
  hover = null;
  lastValidationKey = '';
  lastPointer = null;
  autoResult = null;
  showAuto = false;
  layoutDiff = null;
  diffHighlightEnabled = true;
  pointerDown = null;
  pointerMoved = false;
  inMenu = false;
  markPlacementsChanged();
  document.body.classList.remove('in-menu', 'viewing-auto', 'viewing-plan', 'finished');
  document.body.classList.add('sandbox-mode');
  elements.menuOverlay.classList.remove('visible');
  elements.restartOverlay.classList.remove('visible');
  elements.finishOverlay.classList.remove('visible');
  elements.finishBar.classList.remove('visible');
  elements.finishKicker.textContent = 'Песочница';
  elements.finishScore.classList.add('hidden');
  elements.levelBadge.textContent = 'Песочница';
  scene.setRequest(sandboxRequest);
  scene.updateGhost(null);
  scene.renderPlacements([]);
  elements.timer.textContent = formatSeconds(0);
  clearMessage();
  updateFinishUi();
  updateHud();
}

function resetGame(): void {
  if (!request || !lookups) {
    return;
  }
  cancelAutoLayoutSolve();
  cleanupPlanMode();
  stopTimer();
  confirmOpen = false;
  pendingConfirmAction = 'restart';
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
  layoutDiff = null;
  diffHighlightEnabled = true;
  pointerDown = null;
  pointerMoved = false;
  markPlacementsChanged();
  scene.updateGhost(null);
  scene.renderPlacements([]);
  document.body.classList.remove('viewing-auto', 'finished');
  elements.restartOverlay.classList.remove('visible');
  elements.finishOverlay.classList.remove('visible');
  elements.finishBar.classList.remove('visible');
  updateFinishUi();
  clearMessage();
  updateTimerDisplay();
  updateHud();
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
    elements.currentMeta.textContent = sandboxMode
      ? 'Нажмите «Завершить», чтобы посмотреть автораскладку и план комплектации.'
      : 'Нажмите «Завершить», чтобы узнать счёт и сравнить с авторасчётом.';
    elements.itemSwatch.style.backgroundColor = '';
    elements.itemSwatch.classList.add('done');
    elements.itemSwatch.textContent = '✓';
  }

  elements.progress.textContent = `${placements.length} / ${request.items.length}`;
  const percent =
    request.items.length > 0 ? Math.round((placements.length / request.items.length) * 100) : 0;
  elements.progressBar.style.width = `${percent}%`;
  elements.record.textContent = currentLevel
    ? formatLevelRecord(progress, currentLevel.id)
    : '—';
  updateUpcoming();
  elements.undo.disabled = finished || placements.length === 0;
  const complete = allItemsPlaced();
  elements.finish.disabled = finished || !complete;
  elements.finish.title = complete
    ? sandboxMode
      ? 'Завершить сборку и посмотреть автораскладку'
      : 'Завершить сборку и узнать счёт'
    : 'Доступно после размещения всех товаров';
  elements.restart.disabled = false;
}

interface UpcomingGroup {
  typeId: string;
  count: number;
}

const UPCOMING_POSITIONS = 5;

function upcomingGroups(): UpcomingGroup[] {
  if (!request) {
    return [];
  }
  const placed = placedIds();
  const remaining = request.items.filter((item) => !placed.has(item.id));
  // The first remaining item is the current product shown in the HUD; preview the ones after it.
  const groups: UpcomingGroup[] = [];
  for (let index = 1; index < remaining.length; index++) {
    const typeId = remaining[index].typeId;
    const last = groups[groups.length - 1];
    if (last && last.typeId === typeId) {
      last.count += 1;
    } else {
      groups.push({ typeId, count: 1 });
    }
  }
  return groups.slice(0, UPCOMING_POSITIONS);
}

function updateUpcoming(): void {
  if (inMenu || !request) {
    elements.upcomingList.replaceChildren();
    elements.upcomingSummary.textContent = '';
    elements.upcomingEmpty.classList.add('hidden');
    return;
  }
  const groups = upcomingGroups();
  if (groups.length === 0) {
    elements.upcomingList.replaceChildren();
    elements.upcomingSummary.textContent = '';
    elements.upcomingEmpty.classList.remove('hidden');
    return;
  }
  const totalGoods = groups.reduce((sum, group) => sum + group.count, 0);
  elements.upcomingEmpty.classList.add('hidden');
  elements.upcomingSummary.textContent = [
    `${groups.length} ${pluralRu(groups.length, ['позиция', 'позиции', 'позиций'])}`,
    `${totalGoods} ${pluralRu(totalGoods, ['товар', 'товара', 'товаров'])}`,
  ].join(' · ');
  const rows = groups.map((group) => {
    const row = document.createElement('li');
    row.className = 'upcoming-row';
    const swatch = document.createElement('span');
    swatch.className = 'upcoming-swatch';
    swatch.style.backgroundColor = `#${typeColorHex(request!, group.typeId)
      .toString(16)
      .padStart(6, '0')}`;
    const name = document.createElement('span');
    name.className = 'upcoming-name';
    name.textContent = formatTypeName(group.typeId);
    const count = document.createElement('span');
    count.className = 'upcoming-count';
    count.textContent = `x${group.count}`;
    row.append(swatch, name, count);
    return row;
  });
  elements.upcomingList.replaceChildren(...rows);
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
  if (lastPointer) {
    scheduleHover(lastPointer.x, lastPointer.y);
  }
}

function scheduleHover(clientX: number, clientY: number): void {
  if (inMenu || !request || finished || confirmOpen) {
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
    return;
  }
  const picked = scene.pickOrPlane(clientX, clientY);
  if (!picked) {
    hover = null;
    lastValidationKey = '';
    scene.updateGhost(null);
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
  const placedOnPallet = placedBoxesOnPalletCached(pallet.id);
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
  const key = `${placement.itemId}|${placement.palletId}|${orientation}|${placement.origin.x}|${placement.origin.y}|${placement.origin.z}`;

  if (key !== lastValidationKey || !hover) {
    lastValidationKey = key;
    const valid = isCandidateValid(
      request,
      tagsForItem(info.item, info.type),
      pallet,
      oriented,
      placement,
      placedOnPallet,
    );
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
    };
  }

  if (hover) {
    scene.updateGhost(hover.ghost);
  } else {
    scene.updateGhost(null);
  }
}

function tryPlace(): void {
  if (finished || confirmOpen || !request || !lookups) {
    return;
  }
  if (!hover || !hover.valid) {
    return;
  }
  const placement = hover.placement;
  if (!sandboxMode && placements.length === 0 && startAt === null && elapsedMs === 0) {
    startAt = performance.now();
    startTimer();
  }
  placements.push(placement);
  markPlacementsChanged();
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
    return;
  }
  if (lastPointer) {
    scheduleHover(lastPointer.x, lastPointer.y);
  } else {
    scene.updateGhost(null);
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

function autoRenderPlacements(): RenderPlacement[] {
  if (!autoResult?.ok || !autoResult.finalLayout) {
    return [];
  }
  const result: RenderPlacement[] = [];
  for (const pallet of autoResult.finalLayout.pallets) {
    for (const placement of pallet.placements) {
      result.push({
        itemId: placement.itemId,
        typeId: placement.typeId,
        palletId: placement.palletId,
        orientation: placement.orientation,
        origin: placement.origin,
        size: placement.size,
      });
    }
  }
  return result;
}

function diffHighlightFor(side: 'manual' | 'auto'): RenderHighlightStyle | undefined {
  if (!finished || !diffHighlightEnabled || !layoutDiff) {
    return undefined;
  }
  return {
    ids: side === 'manual' ? layoutDiff.manualUnmatched : layoutDiff.autoUnmatched,
    ...DIFF_HIGHLIGHT_STYLE,
  };
}

function updatePlacementsScene(): void {
  scene.renderPlacements(manualRenderPlacements(), diffHighlightFor('manual'));
}

function renderFinishedView(): void {
  if (!finished) {
    return;
  }
  if (showAuto && autoResult?.ok && autoResult.finalLayout) {
    scene.renderPlacements(autoRenderPlacements(), diffHighlightFor('auto'));
  } else {
    updatePlacementsScene();
  }
}

function hasAutoLayout(): boolean {
  return finished && Boolean(autoResult?.ok && autoResult.finalLayout && layoutDiff);
}

interface PlanData {
  steps: HostPickingStep[];
  chunks: HostPickingChunk[];
  chunkIndexByStep: number[];
}

function buildPlanData(): PlanData | null {
  const plan = autoResult?.pickingPlan;
  if (!plan || !Array.isArray(plan.chunks)) {
    return null;
  }
  const chunks = plan.chunks.filter((chunk) => chunk && Array.isArray(chunk.steps) && chunk.steps.length > 0);
  if (chunks.length === 0) {
    return null;
  }
  const steps: HostPickingStep[] = [];
  const chunkIndexByStep: number[] = [];
  chunks.forEach((chunk, index) => {
    for (const step of chunk.steps) {
      steps.push(step);
      chunkIndexByStep.push(index);
    }
  });
  if (steps.length === 0) {
    return null;
  }
  return { steps, chunks, chunkIndexByStep };
}

function updateFinishUi(): void {
  const hasAuto = hasAutoLayout();
  const hasPlan = finished && Boolean(autoResult?.ok && buildPlanData());
  const label = showAuto && hasAuto ? 'Показать мою раскладку' : 'Показать авторасчёт';
  elements.toggleLayout.textContent = label;
  elements.barToggle.textContent = label;
  elements.toggleLayout.disabled = !hasAuto;
  elements.barToggle.disabled = !hasAuto;
  elements.openPlan.disabled = !hasPlan;
  elements.barPlan.disabled = !hasPlan;
  elements.barDiffWrap.classList.toggle('hidden', !hasAuto);
  elements.barDiffToggle.disabled = !hasAuto;
  elements.barDiffToggle.checked = diffHighlightEnabled;

  const levelIndex = currentLevel
    ? LEVELS.findIndex((candidate) => candidate.id === currentLevel?.id)
    : -1;
  const nextLevel = levelIndex >= 0 ? LEVELS[levelIndex + 1] : undefined;
  const canAdvance = Boolean(
    finished &&
      currentLevel &&
      nextLevel &&
      isLevelCompleted(progress, currentLevel.id) &&
      isLevelUnlocked(progress, LEVELS, levelIndex + 1),
  );
  elements.nextLevel.classList.toggle('hidden', !nextLevel);
  elements.nextLevel.disabled = !canAdvance;
  elements.nextLevel.title = nextLevel ? `Перейти к уровню «${nextLevel.title}»` : '';
}

function setDiffHighlight(enabled: boolean): void {
  diffHighlightEnabled = enabled;
  if (finished) {
    renderFinishedView();
  }
  updateFinishUi();
}

function stopPlanTimer(): void {
  if (planTimer !== null) {
    window.clearInterval(planTimer);
    planTimer = null;
  }
}

function updatePlanUi(): void {
  if (!planMode || planSteps.length === 0) {
    return;
  }
  const total = planSteps.length;
  const current = planSteps[planStepIndex];
  const chunkIndex = planStepChunkIndex[planStepIndex] ?? 0;
  const chunk = planChunks[chunkIndex];
  let chunkFirstStep = planStepIndex;
  while (chunkFirstStep > 0 && planStepChunkIndex[chunkFirstStep - 1] === chunkIndex) {
    chunkFirstStep -= 1;
  }
  const within = planStepIndex - chunkFirstStep + 1;
  elements.planStepCounter.textContent = `Шаг ${planStepIndex + 1} / ${total}`;
  elements.planChunkLabel.textContent = chunk
    ? `Чанк ${chunk.number} · ${within} / ${chunk.steps.length}`
    : '';
  const placement = current.placement;
  elements.planStepInfo.textContent = [
    formatTypeName(placement.typeId || '') || placement.typeId,
    `${placement.palletId} (${placement.origin.x}; ${placement.origin.y}; ${placement.origin.z}) мм`,
    `${placement.size.width}×${placement.size.depth}×${placement.size.height} мм`,
  ]
    .filter(Boolean)
    .join(' · ');
  const notes = (current.notes ?? []).map((note) => note.text || note.kind).filter(Boolean);
  elements.planStepNotes.textContent = notes.length > 0 ? `Заметки: ${notes.join(' · ')}` : '';
  const progressPercent = Math.round(((planStepIndex + 1) / total) * 100);
  elements.planProgressFill.style.width = `${progressPercent}%`;
  elements.planProgress.setAttribute('aria-valuenow', String(progressPercent));
  elements.planPrev.disabled = planStepIndex <= 0;
  elements.planNext.disabled = planStepIndex >= total - 1;
  elements.planSpeedBtn.textContent = `${planSpeed}×`;
  elements.planPlay.textContent = planPlaying
    ? '⏸ Пауза'
    : planStepIndex >= total - 1
      ? '↺ Повторить'
      : '▶ Авто';
}

function renderPlanScene(): void {
  if (!planMode || planSteps.length === 0) {
    return;
  }
  const visible: RenderPlacement[] = planSteps.slice(0, planStepIndex + 1).map((step) => {
    const placement = step.placement;
    return {
      itemId: placement.itemId,
      typeId: placement.typeId,
      palletId: placement.palletId,
      orientation: placement.orientation,
      origin: placement.origin,
      size: placement.size,
    };
  });
  const current = planSteps[planStepIndex];
  scene.renderPlacements(visible, {
    ids: new Set([current.placement.itemId]),
    ...PLAN_HIGHLIGHT_STYLE,
  });
}

function setPlanStep(index: number): void {
  if (!planMode || planSteps.length === 0) {
    return;
  }
  planStepIndex = Math.max(0, Math.min(planSteps.length - 1, index));
  renderPlanScene();
  updatePlanUi();
}

function schedulePlanTimer(): void {
  stopPlanTimer();
  if (!planPlaying) {
    return;
  }
  planTimer = window.setInterval(() => {
    if (!planMode || !planPlaying) {
      return;
    }
    if (planStepIndex >= planSteps.length - 1) {
      stopPlanPlayback();
      return;
    }
    planStepIndex += 1;
    renderPlanScene();
    if (planStepIndex >= planSteps.length - 1) {
      stopPlanPlayback();
    } else {
      updatePlanUi();
    }
  }, Math.round(1000 / planSpeed));
}

function startPlanPlayback(restartIfFinished = true): void {
  if (!planMode || planSteps.length === 0) {
    return;
  }
  if (planSteps.length <= 1) {
    planPlaying = false;
    updatePlanUi();
    return;
  }
  if (restartIfFinished && planStepIndex >= planSteps.length - 1) {
    planStepIndex = 0;
    renderPlanScene();
  }
  planPlaying = true;
  schedulePlanTimer();
  updatePlanUi();
}

function stopPlanPlayback(): void {
  stopPlanTimer();
  planPlaying = false;
  updatePlanUi();
}

function togglePlanPlayback(): void {
  if (!planMode) {
    return;
  }
  if (planPlaying) {
    stopPlanPlayback();
  } else {
    startPlanPlayback(true);
  }
}

function planStepManual(delta: number): void {
  if (!planMode) {
    return;
  }
  if (planPlaying) {
    stopPlanTimer();
    planPlaying = false;
  }
  setPlanStep(planStepIndex + delta);
}

function cyclePlanSpeed(): void {
  planSpeed = planSpeed === 1 ? 2 : planSpeed === 2 ? 4 : 1;
  if (planPlaying) {
    schedulePlanTimer();
  }
  updatePlanUi();
}

function enterPlanMode(): void {
  if (!finished) {
    return;
  }
  const plan = buildPlanData();
  if (!plan) {
    return;
  }
  stopPlanTimer();
  planPlaying = false;
  planMode = true;
  planSteps = plan.steps;
  planChunks = plan.chunks;
  planStepChunkIndex = plan.chunkIndexByStep;
  planStepIndex = 0;
  planSpeed = 1;
  document.body.classList.remove('viewing-auto');
  document.body.classList.add('viewing-plan');
  elements.finishOverlay.classList.remove('visible');
  elements.finishBar.classList.remove('visible');
  renderPlanScene();
  updatePlanUi();
  startPlanPlayback(false);
}

function cleanupPlanMode(): void {
  stopPlanTimer();
  planMode = false;
  planPlaying = false;
  planSteps = [];
  planChunks = [];
  planStepChunkIndex = [];
  planStepIndex = 0;
  planSpeed = 1;
  document.body.classList.remove('viewing-plan');
  elements.planStepCounter.textContent = 'Шаг 1 / 1';
  elements.planChunkLabel.textContent = '';
  elements.planStepInfo.textContent = '';
  elements.planStepNotes.textContent = '';
  elements.planProgressFill.style.width = '0%';
  elements.planProgress.setAttribute('aria-valuenow', '0');
  elements.planPrev.disabled = true;
  elements.planNext.disabled = true;
  elements.planPlay.textContent = '▶ Авто';
  elements.planSpeedBtn.textContent = '1×';
}

function exitPlanMode(): void {
  if (!planMode) {
    return;
  }
  cleanupPlanMode();
  showResultCard();
}

function resumeTimerIfNeeded(): void {
  if (!sandboxMode && !finished && startAt === null && placements.length > 0) {
    startAt = performance.now() - elapsedMs;
    startTimer();
  }
}

function refreshAfterRemoval(): void {
  orientationIndex = 0;
  hover = null;
  lastValidationKey = '';
  clearMessage();
  if (placements.length === 0) {
    if (!sandboxMode) {
      stopTimer();
      startAt = null;
      elapsedMs = 0;
      updateTimerDisplay();
    }
  } else {
    resumeTimerIfNeeded();
  }
  updatePlacementsScene();
  updateHud();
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
  markPlacementsChanged();
  refreshAfterRemoval();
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

function cancelAutoLayoutSolve(): void {
  autoSolveToken += 1;
  if (autoSolveTimer !== null) {
    window.clearTimeout(autoSolveTimer);
    autoSolveTimer = null;
  }
  elements.algoLoading.classList.remove('visible');
}

function finishGame(): void {
  if (finished || confirmOpen || !request || !lookups) {
    return;
  }
  if (placements.length < request.items.length) {
    return;
  }
  cancelAutoLayoutSolve();
  finished = true;
  document.body.classList.add('finished');
  if (!sandboxMode) {
    if (startAt !== null) {
      elapsedMs = performance.now() - startAt;
      startAt = null;
    }
    stopTimer();
    updateTimerDisplay();
  } else {
    stopTimer();
  }
  hover = null;
  lastValidationKey = '';
  scene.updateGhost(null);
  updateHud();
  layoutDiff = null;
  diffHighlightEnabled = true;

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

  if (!sandboxMode) {
    const score = computeScore(evaluation, status);
    const quality = computeLayoutQuality(evaluation);
    const qualityPercent = Math.round(quality.quality * 100);
    const gapsPercent = Math.round(quality.lateralGapRatio * 100);
    const solved = status === 'Solved' || status === 'SolvedBelowTolerance';
    if (currentLevel) {
      progress = recordLevelResult(
        progress,
        currentLevel.id,
        {
          score,
          status: status ?? '',
          placedCount: placed,
          totalItemCount: total,
          elapsedMs,
          date: new Date().toISOString(),
        },
        solved,
      );
      elements.record.textContent = formatLevelRecord(progress, currentLevel.id);
    }

    elements.finishKicker.textContent = 'Сборка завершена';
    elements.finishScore.classList.remove('hidden');
    elements.finishScore.textContent = `Очки: ${score}`;
    elements.finishStatus.textContent = statusLabel(status);
    elements.finishDetails.textContent = [
      `Размещено: ${placed} / ${total}`,
      `Качество укладки: ${qualityPercent}%`,
      `Промежутки между товарами: ${gapsPercent}%`,
      `Время: ${formatSeconds(elapsedMs)}`,
    ].join('\n');
    if (currentLevel && solved) {
      const levelIndex = LEVELS.findIndex((candidate) => candidate.id === currentLevel?.id);
      const next = LEVELS[levelIndex + 1];
      if (next) {
        elements.finishStatus.textContent = `${statusLabel(status)} · открыт уровень «${next.title}»`;
      }
    }
  } else {
    const usedPalletCount = evaluation?.aggregate?.usedPalletCount ?? 0;
    elements.finishKicker.textContent = 'Песочница';
    elements.finishScore.classList.add('hidden');
    elements.finishStatus.textContent = statusLabel(status);
    elements.finishDetails.textContent = [
      `Размещено: ${placed} / ${total}`,
      `Использовано палет: ${usedPalletCount} из ${request.pallets.length}`,
    ].join('\n');
  }
  elements.finishBar.classList.remove('visible');
  autoResult = null;
  showAuto = false;
  updateFinishUi();
  elements.finishOverlay.classList.add('visible');

  const solveToken = ++autoSolveToken;
  elements.algoLoading.classList.add('visible');
  autoSolveTimer = window.setTimeout(() => {
    autoSolveTimer = null;
    if (!finished || solveToken !== autoSolveToken) {
      if (solveToken === autoSolveToken) {
        elements.algoLoading.classList.remove('visible');
      }
      return;
    }

    try {
      const result = JSON.parse(api.SolveDefault(requestText)) as HostResult;
      if (!finished || solveToken !== autoSolveToken) {
        return;
      }
      autoResult = result;
      if (result.ok && result.evaluation && result.finalLayout) {
        layoutDiff = computeLayoutDiff(
          manualDiffPlacements(manualRenderPlacements()),
          autoDiffPlacements(result.finalLayout),
        );
      } else {
        layoutDiff = null;
      }
      updateFinishUi();
    } catch {
      if (finished && solveToken === autoSolveToken) {
        layoutDiff = null;
        updateFinishUi();
      }
    } finally {
      if (solveToken === autoSolveToken) {
        elements.algoLoading.classList.remove('visible');
      }
    }
  }, 60);
}

function toggleLayout(): void {
  if (!finished || !autoResult?.ok || !autoResult.finalLayout) {
    return;
  }
  showAuto = !showAuto;
  renderFinishedView();
  document.body.classList.add('viewing-auto');
  elements.finishOverlay.classList.remove('visible');
  elements.finishBar.classList.add('visible');
  updateFinishUi();
}

function showResultCard(): void {
  if (!finished) {
    return;
  }
  showAuto = false;
  document.body.classList.remove('viewing-auto');
  elements.finishBar.classList.remove('visible');
  elements.finishOverlay.classList.add('visible');
  updatePlacementsScene();
  updateFinishUi();
}

function requestRestart(): void {
  if (confirmOpen || inMenu) {
    return;
  }
  pendingConfirmAction = 'restart';
  confirmOpen = true;
  if (startAt !== null) {
    elapsedMs = performance.now() - startAt;
    startAt = null;
    stopTimer();
    updateTimerDisplay();
  }
  elements.restartTitle.textContent = 'Начать заново?';
  elements.restartText.textContent = 'Текущая сборка и прогресс будут сброшены.';
  elements.restartConfirm.textContent = 'Сбросить';
  elements.restartOverlay.classList.add('visible');
  elements.restartCancel.focus();
}

function requestMenu(): void {
  if (inMenu || confirmOpen) {
    return;
  }
  if (!request || finished || placements.length === 0) {
    showMenu();
    return;
  }
  pendingConfirmAction = 'menu';
  confirmOpen = true;
  if (startAt !== null) {
    elapsedMs = performance.now() - startAt;
    startAt = null;
    stopTimer();
    updateTimerDisplay();
  }
  elements.restartTitle.textContent = 'Выйти к уровням?';
  elements.restartText.textContent = 'Текущая сборка будет потеряна.';
  elements.restartConfirm.textContent = 'Выйти';
  elements.restartOverlay.classList.add('visible');
  elements.restartCancel.focus();
}

function closeRestartConfirm(): void {
  if (!confirmOpen) {
    return;
  }
  confirmOpen = false;
  pendingConfirmAction = 'restart';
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
  const action = pendingConfirmAction;
  confirmOpen = false;
  pendingConfirmAction = 'restart';
  elements.restartOverlay.classList.remove('visible');
  if (action === 'menu') {
    showMenu();
  } else {
    resetGame();
  }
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
