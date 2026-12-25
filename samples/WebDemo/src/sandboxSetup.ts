import {
  MAX_SANDBOX_ITEMS,
  MAX_SANDBOX_TYPES,
  PALLET_PRESETS,
  buildManualSandboxRequest,
  formatVolumeM3,
  generateRandomSandbox,
  palletCapacityMm3,
  resolveSandboxPallets,
  typeFitsAnyPallet,
  type SandboxBuildResult,
} from './sandbox';
import {
  formatTypeName,
  formatWeight,
  typeColorHex,
  type ItemType,
  type RequestData,
} from './types';

export interface SandboxSetupController {
  open(): void;
  close(): void;
  isOpen(): boolean;
}

export interface SandboxStartInfo {
  mode: 'random' | 'manual';
  regenerate: () => RequestData;
}

interface ProductRow {
  type: ItemType;
  row: HTMLDivElement;
  checkbox: HTMLInputElement;
  minus: HTMLButtonElement;
  plus: HTMLButtonElement;
  count: HTMLInputElement;
}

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

export function createSandboxSetup(
  base: RequestData,
  onStart: (request: RequestData, info: SandboxStartInfo) => void,
): SandboxSetupController {
  const overlay = byId<HTMLDivElement>('sandbox-overlay');
  const closeButton = byId<HTMLButtonElement>('sandbox-close-btn');
  const menuButton = byId<HTMLButtonElement>('sandbox-btn');
  const pallet1Select = byId<HTMLSelectElement>('sandbox-pallet-1');
  const pallet2Wrap = byId<HTMLLabelElement>('sandbox-pallet-2-wrap');
  const pallet2Select = byId<HTMLSelectElement>('sandbox-pallet-2');
  const addPalletButton = byId<HTMLButtonElement>('sandbox-add-pallet-btn');
  const removePalletButton = byId<HTMLButtonElement>('sandbox-remove-pallet-btn');
  const palletSummary = byId<HTMLDivElement>('sandbox-pallet-summary');
  const tabList = byId<HTMLDivElement>('sandbox-tabs');
  const randomTab = byId<HTMLButtonElement>('sandbox-tab-random');
  const manualTab = byId<HTMLButtonElement>('sandbox-tab-manual');
  const randomPanel = byId<HTMLDivElement>('sandbox-panel-random');
  const manualPanel = byId<HTMLDivElement>('sandbox-panel-manual');
  const typeCountInput = byId<HTMLInputElement>('sandbox-type-count');
  const typeCountValue = byId<HTMLOutputElement>('sandbox-type-count-value');
  const dispersionInput = byId<HTMLInputElement>('sandbox-size-dispersion');
  const dispersionValue = byId<HTMLOutputElement>('sandbox-size-dispersion-value');
  const randomHint = byId<HTMLDivElement>('sandbox-random-hint');
  const generateButton = byId<HTMLButtonElement>('sandbox-generate-btn');
  const searchInput = byId<HTMLInputElement>('sandbox-product-search');
  const selectionSummary = byId<HTMLDivElement>('sandbox-selection-summary');
  const productList = byId<HTMLDivElement>('sandbox-product-list');
  const manualStatus = byId<HTMLDivElement>('sandbox-manual-status');
  const clearButton = byId<HTMLButtonElement>('sandbox-clear-btn');
  const startManualButton = byId<HTMLButtonElement>('sandbox-start-manual-btn');

  const productRows: ProductRow[] = [];
  const manualCounts = new Map<string, number>();
  let hasSecondPallet = false;
  let activeTab: 'random' | 'manual' = 'random';
  let searchQuery = '';
  let previousFocus: HTMLElement | null = null;
  let openState = false;

  function populatePalletSelect(select: HTMLSelectElement): void {
    select.replaceChildren();
    for (const preset of PALLET_PRESETS) {
      const option = document.createElement('option');
      option.value = preset.id;
      option.textContent = `${preset.title} · ${preset.width}×${preset.depth}×${preset.maxHeight} мм`;
      select.append(option);
    }
  }

  populatePalletSelect(pallet1Select);
  populatePalletSelect(pallet2Select);
  pallet1Select.value = PALLET_PRESETS[0].id;
  pallet2Select.value = PALLET_PRESETS[1].id;

  function activePalletIds(): string[] {
    return hasSecondPallet
      ? [pallet1Select.value, pallet2Select.value]
      : [pallet1Select.value];
  }

  function updateRandomHint(): void {
    const pallets = resolveSandboxPallets(activePalletIds());
    const capacity = palletCapacityMm3(pallets);
    randomHint.textContent =
      `Количество товаров подберём автоматически под выбранные паллеты (${formatVolumeM3(capacity)}): ` +
      `не меньше числа типов и не больше ${MAX_SANDBOX_ITEMS}, чтобы набор поместился. ` +
      'Точное количество зависит от разброса размеров.';
  }

  function updatePalletUi(): void {
    pallet2Wrap.classList.toggle('hidden', !hasSecondPallet);
    addPalletButton.classList.toggle('hidden', hasSecondPallet);
    const pallets = resolveSandboxPallets(activePalletIds());
    const capacity = palletCapacityMm3(pallets);
    palletSummary.textContent = [
      `${pallets.length} ${pluralRu(pallets.length, ['палета', 'палеты', 'палет'])}`,
      pallets
        .map((pallet) => `${pallet.width}×${pallet.depth}×${pallet.maxHeight} мм`)
        .join(' + '),
      formatVolumeM3(capacity),
    ].join(' · ');
    for (const entry of productRows) {
      entry.row.classList.toggle('incompatible', !typeFitsAnyPallet(entry.type, pallets));
    }
    updateRandomHint();
    updateManualUi();
  }

  function applyFilter(): void {
    const query = searchQuery.trim().toLowerCase();
    for (const entry of productRows) {
      const name = formatTypeName(entry.type.id).toLowerCase();
      const matches =
        query.length === 0 ||
        name.includes(query) ||
        entry.type.id.toLowerCase().includes(query);
      entry.row.classList.toggle('hidden', !matches);
    }
  }

  function updateManualUi(): void {
    const pallets = resolveSandboxPallets(activePalletIds());
    const capacity = palletCapacityMm3(pallets);
    let totalCount = 0;
    let selectedTypes = 0;
    let totalVolume = 0;
    const incompatible: string[] = [];
    for (const type of base.itemTypes) {
      const count = manualCounts.get(type.id) ?? 0;
      if (count <= 0) {
        continue;
      }
      selectedTypes += 1;
      totalCount += count;
      totalVolume += count * type.size.width * type.size.depth * type.size.height;
      if (!typeFitsAnyPallet(type, pallets)) {
        incompatible.push(formatTypeName(type.id));
      }
    }

    selectionSummary.textContent =
      `Выбрано: ${totalCount} ${pluralRu(totalCount, ['товар', 'товара', 'товаров'])} · ` +
      `${selectedTypes} ${pluralRu(selectedTypes, ['тип', 'типа', 'типов'])} · ` +
      `${formatVolumeM3(totalVolume)} из ${formatVolumeM3(capacity)}`;
    let error = '';
    if (totalCount === 0) {
      error = 'Выберите хотя бы один товар из списка.';
    } else if (totalCount > MAX_SANDBOX_ITEMS) {
      error = `Максимум ${MAX_SANDBOX_ITEMS} товаров.`;
    } else if (totalVolume > capacity) {
      error = 'Объём выбранных товаров больше вместимости паллет — уменьшите количество.';
    } else if (incompatible.length > 0) {
      const preview = incompatible.slice(0, 3).join(', ');
      const suffix = incompatible.length > 3 ? '…' : '';
      error = `Не помещается на выбранные паллеты: ${preview}${suffix}`;
    }
    manualStatus.textContent = error;
    manualStatus.classList.toggle('hidden', error.length === 0);
    startManualButton.disabled = error.length > 0;
    clearButton.disabled = totalCount === 0;

    for (const entry of productRows) {
      const count = manualCounts.get(entry.type.id) ?? 0;
      entry.checkbox.checked = count > 0;
      entry.count.value = String(count);
      entry.minus.disabled = count <= 0;
      entry.plus.disabled = totalCount >= MAX_SANDBOX_ITEMS;
    }
  }

  function setCount(typeId: string, count: number): void {
    const clamped = Math.max(0, Math.min(MAX_SANDBOX_ITEMS, count));
    if (clamped === 0) {
      manualCounts.delete(typeId);
    } else {
      let totalOthers = 0;
      for (const [key, value] of manualCounts) {
        if (key !== typeId) {
          totalOthers += value;
        }
      }
      manualCounts.set(typeId, Math.min(clamped, MAX_SANDBOX_ITEMS - totalOthers));
    }
    updateManualUi();
  }

  function buildProductRow(type: ItemType): ProductRow {
    const row = document.createElement('div');
    row.className = 'sandbox-product';
    const main = document.createElement('label');
    main.className = 'sandbox-product-main';
    const checkbox = document.createElement('input');
    checkbox.type = 'checkbox';
    checkbox.className = 'sandbox-product-check';
    const nameText = formatTypeName(type.id);
    checkbox.setAttribute('aria-label', `Выбрать: ${nameText}`);
    const swatch = document.createElement('span');
    swatch.className = 'sandbox-product-swatch';
    swatch.setAttribute('aria-hidden', 'true');
    swatch.style.backgroundColor = `#${typeColorHex(base, type.id)
      .toString(16)
      .padStart(6, '0')}`;
    const text = document.createElement('span');
    text.className = 'sandbox-product-text';
    const name = document.createElement('span');
    name.className = 'sandbox-product-name';
    name.textContent = nameText;
    const meta = document.createElement('span');
    meta.className = 'sandbox-product-meta';
    const weight = formatWeight(type.weightGrams);
    meta.textContent = [
      `${type.size.width}×${type.size.depth}×${type.size.height} мм`,
      weight,
      type.tags?.length ? type.tags.join(', ') : '',
    ]
      .filter(Boolean)
      .join(' · ');
    text.append(name, meta);
    main.append(checkbox, swatch, text);

    const stepper = document.createElement('div');
    stepper.className = 'sandbox-stepper';
    const minus = document.createElement('button');
    minus.type = 'button';
    minus.className = 'sandbox-step-btn';
    minus.textContent = '−';
    minus.setAttribute('aria-label', `Уменьшить количество: ${nameText}`);
    const count = document.createElement('input');
    count.type = 'number';
    count.min = '0';
    count.max = String(MAX_SANDBOX_ITEMS);
    count.step = '1';
    count.value = '0';
    count.className = 'sandbox-step-input';
    count.setAttribute('inputmode', 'numeric');
    count.setAttribute('aria-label', `Количество: ${nameText}`);
    const plus = document.createElement('button');
    plus.type = 'button';
    plus.className = 'sandbox-step-btn';
    plus.textContent = '+';
    plus.setAttribute('aria-label', `Увеличить количество: ${nameText}`);
    stepper.append(minus, count, plus);
    row.append(main, stepper);

    checkbox.addEventListener('change', () => {
      setCount(type.id, checkbox.checked ? Math.max(1, manualCounts.get(type.id) ?? 0) : 0);
    });
    minus.addEventListener('click', () => {
      setCount(type.id, (manualCounts.get(type.id) ?? 0) - 1);
    });
    plus.addEventListener('click', () => {
      setCount(type.id, (manualCounts.get(type.id) ?? 0) + 1);
    });
    count.addEventListener('change', () => {
      const parsed = Number.parseInt(count.value, 10);
      setCount(type.id, Number.isFinite(parsed) ? parsed : 0);
    });

    const entry: ProductRow = { type, row, checkbox, minus, plus, count };
    productRows.push(entry);
    return entry;
  }

  for (const type of base.itemTypes) {
    productList.append(buildProductRow(type).row);
  }

  function setTab(tab: 'random' | 'manual'): void {
    activeTab = tab;
    const randomActive = tab === 'random';
    randomTab.classList.toggle('active', randomActive);
    manualTab.classList.toggle('active', !randomActive);
    randomTab.setAttribute('aria-selected', String(randomActive));
    manualTab.setAttribute('aria-selected', String(!randomActive));
    randomTab.tabIndex = randomActive ? 0 : -1;
    manualTab.tabIndex = randomActive ? -1 : 0;
    randomPanel.classList.toggle('hidden', !randomActive);
    manualPanel.classList.toggle('hidden', randomActive);
  }

  function updateRandomValues(): void {
    const typeCount = Number(typeCountInput.value);
    typeCountValue.textContent = `${typeCount} ${pluralRu(typeCount, ['тип', 'типа', 'типов'])}`;
    dispersionValue.textContent = `${Number(dispersionInput.value)}%`;
  }

  function finish(result: SandboxBuildResult, info: SandboxStartInfo): void {
    if (result.request.items.length === 0) {
      return;
    }
    close();
    onStart(result.request, info);
  }

  function open(): void {
    if (openState) {
      return;
    }
    openState = true;
    previousFocus = document.activeElement instanceof HTMLElement ? document.activeElement : null;
    updateRandomValues();
    updatePalletUi();
    applyFilter();
    setTab(activeTab);
    overlay.classList.add('visible');
    window.setTimeout(() => {
      if (openState) {
        pallet1Select.focus();
      }
    }, 0);
  }

  function close(): void {
    if (!openState) {
      return;
    }
    openState = false;
    overlay.classList.remove('visible');
    searchInput.value = '';
    searchQuery = '';
    applyFilter();
    previousFocus?.focus();
  }

  menuButton.disabled = false;
  menuButton.title = 'Свободная укладка: выберите паллеты и товары';
  menuButton.textContent = 'Песочница';
  menuButton.addEventListener('click', () => open());
  closeButton.addEventListener('click', () => close());
  overlay.addEventListener('click', (event) => {
    if (event.target === overlay) {
      close();
    }
  });
  pallet1Select.addEventListener('change', () => updatePalletUi());
  pallet2Select.addEventListener('change', () => updatePalletUi());
  addPalletButton.addEventListener('click', () => {
    hasSecondPallet = true;
    updatePalletUi();
    pallet2Select.focus();
  });
  removePalletButton.addEventListener('click', () => {
    hasSecondPallet = false;
    updatePalletUi();
    pallet1Select.focus();
  });
  randomTab.addEventListener('click', () => setTab('random'));
  manualTab.addEventListener('click', () => setTab('manual'));
  tabList.addEventListener('keydown', (event) => {
    if (!openState) {
      return;
    }
    let nextTab: 'random' | 'manual' | null = null;
    if (event.key === 'ArrowRight' || event.key === 'ArrowDown') {
      nextTab = activeTab === 'random' ? 'manual' : 'random';
    } else if (event.key === 'ArrowLeft' || event.key === 'ArrowUp') {
      nextTab = activeTab === 'random' ? 'manual' : 'random';
    } else if (event.key === 'Home') {
      nextTab = 'random';
    } else if (event.key === 'End') {
      nextTab = 'manual';
    }
    if (!nextTab) {
      return;
    }
    event.preventDefault();
    setTab(nextTab);
    (nextTab === 'random' ? randomTab : manualTab).focus();
  });
  typeCountInput.min = '1';
  typeCountInput.max = String(MAX_SANDBOX_TYPES);
  typeCountInput.addEventListener('input', () => updateRandomValues());
  dispersionInput.addEventListener('input', () => updateRandomValues());
  generateButton.addEventListener('click', () => {
    const palletIds = activePalletIds();
    const typeCount = Number(typeCountInput.value);
    const dispersion = Number(dispersionInput.value);
    const result = generateRandomSandbox(base, palletIds, typeCount, dispersion);
    finish(result, {
      mode: 'random',
      regenerate: () => generateRandomSandbox(base, palletIds, typeCount, dispersion).request,
    });
  });
  searchInput.addEventListener('input', () => {
    searchQuery = searchInput.value;
    applyFilter();
  });
  clearButton.addEventListener('click', () => {
    manualCounts.clear();
    updateManualUi();
  });
  startManualButton.addEventListener('click', () => {
    if (startManualButton.disabled) {
      return;
    }
    const palletIds = activePalletIds();
    const counts = new Map(manualCounts);
    const result = buildManualSandboxRequest(base, palletIds, counts);
    finish(result, {
      mode: 'manual',
      regenerate: () => buildManualSandboxRequest(base, palletIds, counts).request,
    });
  });

  document.addEventListener('keydown', (event) => {
    if (openState && event.key === 'Escape') {
      event.preventDefault();
      event.stopPropagation();
      close();
    }
  });

  updateRandomValues();
  updatePalletUi();
  setTab(activeTab);

  return {
    open,
    close,
    isOpen: () => openState,
  };
}
