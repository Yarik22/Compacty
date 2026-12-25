import {
  ORIENTATION_ORDER,
  applyOrientation,
  type Item,
  type ItemType,
  type Orientation,
  type Pallet,
  type RequestData,
  type Size3,
} from './types';

export interface PalletPreset {
  id: string;
  title: string;
  description: string;
  width: number;
  depth: number;
  maxHeight: number;
}

export const PALLET_PRESETS: readonly PalletPreset[] = [
  {
    id: 'eur',
    title: 'Европаллета',
    description: 'EUR · 1200 × 800 × 1800 мм',
    width: 1200,
    depth: 800,
    maxHeight: 1800,
  },
  {
    id: 'eur2',
    title: 'Индустриальная',
    description: 'EUR 2 · 1200 × 1000 × 1800 мм',
    width: 1200,
    depth: 1000,
    maxHeight: 1800,
  },
  {
    id: 'compact',
    title: 'Половина Европаллеты',
    description: 'Компактная · 600 × 800 × 1500 мм',
    width: 600,
    depth: 800,
    maxHeight: 1500,
  },
];

export const MAX_SANDBOX_ITEMS = 200;
export const MAX_SANDBOX_TYPES = 30;

export interface SandboxBuildResult {
  request: RequestData;
  totalCount: number;
  totalVolumeMm3: number;
  capacityMm3: number;
}

export function getPalletPreset(id: string): PalletPreset {
  return PALLET_PRESETS.find((preset) => preset.id === id) ?? PALLET_PRESETS[0];
}

export function resolveSandboxPallets(presetIds: readonly string[]): Pallet[] {
  return presetIds.slice(0, 2).map((presetId, index) => {
    const preset = getPalletPreset(presetId);
    return {
      id: index === 0 ? 'pallet-a' : 'pallet-b',
      width: preset.width,
      depth: preset.depth,
      maxHeight: preset.maxHeight,
    };
  });
}

export function palletCapacityMm3(pallets: readonly Pallet[]): number {
  return pallets.reduce((sum, pallet) => sum + pallet.width * pallet.depth * pallet.maxHeight, 0);
}

export function formatVolumeM3(valueMm3: number): string {
  return `${(valueMm3 / 1_000_000_000).toFixed(2).replace('.', ',')} м³`;
}

export function cloneSettings(base: RequestData): RequestData['settings'] {
  return {
    support: { ...base.settings.support },
    boundaries: { ...base.settings.boundaries },
    gates: { ...base.settings.gates },
    chunk: { ...base.settings.chunk },
  };
}

function allowedOrientationList(type: ItemType): Orientation[] {
  const raw = type.allowedOrientations;
  if (!raw || raw.length === 0) {
    return [...ORIENTATION_ORDER];
  }
  const normalized = new Set(raw.map((orientation) => String(orientation).toUpperCase()));
  return ORIENTATION_ORDER.filter((orientation) => normalized.has(orientation));
}

export function typeFitsPallet(type: ItemType, pallet: Pallet): boolean {
  for (const orientation of allowedOrientationList(type)) {
    const oriented = applyOrientation(orientation, type.size);
    if (
      oriented.width <= pallet.width &&
      oriented.depth <= pallet.depth &&
      oriented.height <= pallet.maxHeight
    ) {
      return true;
    }
  }
  return false;
}

export function typeFitsAnyPallet(type: ItemType, pallets: readonly Pallet[]): boolean {
  return pallets.some((pallet) => typeFitsPallet(type, pallet));
}

export function manualVolumeMm3(
  base: RequestData,
  counts: ReadonlyMap<string, number>,
): number {
  let volume = 0;
  for (const type of base.itemTypes) {
    const count = counts.get(type.id) ?? 0;
    if (count > 0) {
      volume += count * type.size.width * type.size.depth * type.size.height;
    }
  }
  return volume;
}

function cloneBaseTypes(base: RequestData): ItemType[] {
  return base.itemTypes.map((type) => ({
    ...type,
    size: { ...type.size },
    ...(type.allowedOrientations ? { allowedOrientations: [...type.allowedOrientations] } : {}),
    ...(type.tags ? { tags: [...type.tags] } : {}),
  }));
}

export function buildManualSandboxRequest(
  base: RequestData,
  palletPresetIds: readonly string[],
  counts: ReadonlyMap<string, number>,
): SandboxBuildResult {
  const pallets = resolveSandboxPallets(palletPresetIds);
  const itemTypes = cloneBaseTypes(base);
  const items: Item[] = [];
  for (const type of base.itemTypes) {
    const count = Math.min(MAX_SANDBOX_ITEMS, Math.max(0, Math.floor(counts.get(type.id) ?? 0)));
    for (let index = 0; index < count; index += 1) {
      items.push({
        id: `${type.id}-${String(index + 1).padStart(2, '0')}`,
        typeId: type.id,
      });
    }
    if (items.length >= MAX_SANDBOX_ITEMS) {
      break;
    }
  }

  const totalVolumeMm3 = manualVolumeMm3(base, counts);
  return {
    request: {
      pallets,
      itemTypes,
      items,
      settings: cloneSettings(base),
    },
    totalCount: items.length,
    totalVolumeMm3,
    capacityMm3: palletCapacityMm3(pallets),
  };
}

function clampInt(value: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, Math.floor(value)));
}

function roundTo50(value: number, min: number, max: number): number {
  const rounded = Math.round(value / 50) * 50;
  return Math.max(min, Math.min(max, rounded));
}

function pickInt(maxExclusive: number, random: () => number): number {
  return Math.min(maxExclusive - 1, Math.floor(random() * maxExclusive));
}

/**
 * Generates a random sandbox set sized to the selected pallet count/capacity:
 * typeCount controls how many distinct products exist, sizeDispersion (0..100)
 * controls the spread of product dimensions, and the number of items is chosen
 * from the pallet volume so it fits comfortably (never above MAX_SANDBOX_ITEMS).
 */
export function generateRandomSandbox(
  base: RequestData,
  palletPresetIds: readonly string[],
  typeCountInput: number,
  sizeDispersionPercent: number,
  random: () => number = Math.random,
): SandboxBuildResult {
  const pallets = resolveSandboxPallets(palletPresetIds);
  const capacityMm3 = palletCapacityMm3(pallets);
  const typeCount = clampInt(typeCountInput, 1, MAX_SANDBOX_TYPES);
  const dispersion = Math.max(0, Math.min(1, sizeDispersionPercent / 100));

  const minPalletWidth = Math.min(...pallets.map((pallet) => pallet.width));
  const minPalletDepth = Math.min(...pallets.map((pallet) => pallet.depth));
  const maxWidth = Math.max(150, Math.min(600, Math.floor((minPalletWidth - 100) / 50) * 50));
  const maxDepth = Math.max(150, Math.min(500, Math.floor((minPalletDepth - 100) / 50) * 50));
  const maxHeight = 450;
  const minWidth = 150;
  const minDepth = 150;
  const minHeight = 100;

  const types: ItemType[] = [];
  for (let index = 0; index < typeCount; index += 1) {
    const size: Size3 = {
      width: roundTo50(350 + (random() * 2 - 1) * 250 * dispersion, minWidth, maxWidth),
      depth: roundTo50(300 + (random() * 2 - 1) * 200 * dispersion, minDepth, maxDepth),
      height: roundTo50(250 + (random() * 2 - 1) * 200 * dispersion, minHeight, maxHeight),
    };
    types.push({
      id: `sandbox-type-${index + 1}`,
      size,
    });
  }

  const typeVolumes = types.map((type) => type.size.width * type.size.depth * type.size.height);
  let oneEachVolume = typeVolumes.reduce((sum, volume) => sum + volume, 0);
  const oneEachLimit = capacityMm3 * 0.42;
  for (let attempt = 0; attempt < 4 && oneEachVolume > oneEachLimit; attempt += 1) {
    const factor = Math.cbrt(oneEachLimit / oneEachVolume);
    for (let index = 0; index < types.length; index += 1) {
      const type = types[index];
      type.size = {
        width: roundTo50(type.size.width * factor, minWidth, maxWidth),
        depth: roundTo50(type.size.depth * factor, minDepth, maxDepth),
        height: roundTo50(type.size.height * factor, minHeight, maxHeight),
      };
      typeVolumes[index] = type.size.width * type.size.depth * type.size.height;
    }
    oneEachVolume = typeVolumes.reduce((sum, volume) => sum + volume, 0);
  }

  const averageVolume = oneEachVolume / typeCount;
  const targetFill = 0.36 + random() * 0.28;
  let targetCount = clampInt(
    Math.round((capacityMm3 * targetFill) / Math.max(1, averageVolume)),
    typeCount,
    MAX_SANDBOX_ITEMS,
  );
  const counts = new Array<number>(typeCount).fill(1);
  let totalCount = typeCount;
  while (totalCount < targetCount) {
    const index = pickInt(typeCount, random);
    counts[index] += 1;
    totalCount += 1;
  }

  let totalVolumeMm3 = typeVolumes.reduce((sum, volume, index) => sum + volume * counts[index], 0);
  const maxFillVolume = capacityMm3 * 0.72;
  while (totalVolumeMm3 > maxFillVolume && totalCount > typeCount) {
    let index = pickInt(typeCount, random);
    let attempts = 0;
    while (counts[index] <= 1 && attempts < typeCount) {
      index = (index + 1) % typeCount;
      attempts += 1;
    }
    if (counts[index] <= 1) {
      break;
    }
    counts[index] -= 1;
    totalCount -= 1;
    totalVolumeMm3 -= typeVolumes[index];
  }

  const items: Item[] = [];
  for (let index = 0; index < typeCount; index += 1) {
    const typeId = types[index].id;
    for (let copy = 0; copy < counts[index]; copy += 1) {
      items.push({
        id: `${typeId}-${String(copy + 1).padStart(2, '0')}`,
        typeId,
      });
    }
  }

  return {
    request: {
      pallets,
      itemTypes: types,
      items,
      settings: cloneSettings(base),
    },
    totalCount: items.length,
    totalVolumeMm3,
    capacityMm3,
  };
}
