export const SCALE = 0.001;
export const GRID_MM = 10;
export const MAGNET_RADIUS_MM = 25;

export const ORIENTATION_ORDER = ['WDH', 'DWH', 'WHD', 'HWD', 'DHW', 'HDW'] as const;
export type Orientation = (typeof ORIENTATION_ORDER)[number];

export const ORIENTATION_INFO: Record<Orientation, { title: string; baseHint: string }> = {
  WDH: { title: 'Стоя', baseHint: 'основание ширина × глубина' },
  DWH: { title: 'Стоя, повёрнут', baseHint: 'основание глубина × ширина' },
  WHD: { title: 'На боку', baseHint: 'вертикаль — глубина' },
  HWD: { title: 'На боку, повёрнут', baseHint: 'вертикаль — глубина' },
  DHW: { title: 'На торце', baseHint: 'вертикаль — ширина' },
  HDW: { title: 'На торце, повёрнут', baseHint: 'вертикаль — ширина' },
};

export const TYPE_COLOR_HEX = [
  0x5a9ee6, 0xeb9440, 0x6bc784, 0xdc6773, 0xb88cdb, 0xf2d659,
  0x40c7d1, 0xadd14d, 0xb8845c, 0xc7ccd6, 0x8ca6f2, 0x809959,
];

export interface Size3 {
  width: number;
  depth: number;
  height: number;
}

export interface Vec3Mm {
  x: number;
  y: number;
  z: number;
}

export interface Pallet {
  id: string;
  width: number;
  depth: number;
  maxHeight: number;
}

export interface ItemType {
  id: string;
  size: Size3;
  weightGrams?: number;
  allowedOrientations?: string[];
  tags?: string[];
}

export interface Item {
  id: string;
  typeId: string;
  allowedOrientations?: string[];
  extraTags?: string[];
}

export interface SupportSettings {
  minSupportRatio: string | number;
  supportTolerance: string | number;
}

export interface BoundarySettings {
  overhangToleranceMm: number;
  heightToleranceMm: number;
}

export interface ToleranceGates {
  perimeterMax: string | number | null;
  topDeviationMax: string | number | null;
  topEpsilonMm: number;
}

export interface ChunkSettings {
  maxChunkVolumeMm3: number;
}

export interface Settings {
  support: SupportSettings;
  boundaries: BoundarySettings;
  gates: ToleranceGates;
  chunk: ChunkSettings;
}

export interface RequestData {
  pallets: Pallet[];
  itemTypes: ItemType[];
  items: Item[];
  settings: Settings;
}

export interface Placement {
  itemId: string;
  palletId: string;
  orientation: Orientation;
  origin: Vec3Mm;
}

export interface RenderPlacement extends Placement {
  typeId: string;
  size: Size3;
}

export interface HostPlacement {
  itemId: string;
  typeId: string;
  palletId: string;
  orientation: Orientation;
  origin: Vec3Mm;
  size: Size3;
}

export interface HostPalletLayout {
  pallet: Pallet;
  placements: HostPlacement[];
}

export interface HostFinalLayout {
  pallets: HostPalletLayout[];
  unplacedItemIds: string[];
  notes: unknown[];
}

export interface HostViolation {
  code: string;
  message: string;
  itemId?: string | null;
  palletId?: string | null;
}

export interface HostEvaluation {
  hardConstraintsValid: boolean;
  withinToleranceGates: boolean;
  placedCount: number;
  totalItemCount: number;
  status: string;
  tieBreakKey: string;
  violations: HostViolation[];
  gateViolations: unknown[];
  aggregate: Record<string, unknown>;
  pallets: unknown[];
}

export interface HostResult {
  ok: boolean;
  error?: { code: string; message: string } | null;
  status: string | null;
  optimizer?: { id: string; beamWidth: number | null } | null;
  finalLayout?: HostFinalLayout | null;
  evaluation?: HostEvaluation | null;
  unplaced?: unknown[];
  inputErrors?: { code: string; message: string }[];
  diagnostics?: unknown;
  pickingPlan?: unknown;
}

export interface SetDefinition {
  id: string;
  label: string;
  file: string;
  recordKey: string;
}

export const SET_DEFINITIONS: SetDefinition[] = [
  { id: 'base', label: 'Базовый набор', file: 'sample_request.json', recordKey: 'demo' },
  { id: 'winter', label: 'Зима', file: 'seasonal_winter.json', recordKey: 'seasonal-winter' },
  { id: 'spring', label: 'Весна', file: 'seasonal_spring.json', recordKey: 'seasonal-spring' },
  { id: 'summer', label: 'Лето', file: 'seasonal_summer.json', recordKey: 'seasonal-summer' },
  { id: 'autumn', label: 'Осень', file: 'seasonal_autumn.json', recordKey: 'seasonal-autumn' },
];

export function applyOrientation(orientation: Orientation, size: Size3): Size3 {
  switch (orientation) {
    case 'WDH':
      return { width: size.width, depth: size.depth, height: size.height };
    case 'DWH':
      return { width: size.depth, depth: size.width, height: size.height };
    case 'WHD':
      return { width: size.width, depth: size.height, height: size.depth };
    case 'HWD':
      return { width: size.height, depth: size.width, height: size.depth };
    case 'DHW':
      return { width: size.depth, depth: size.height, height: size.width };
    case 'HDW':
      return { width: size.height, depth: size.depth, height: size.width };
    default:
      throw new Error(`Unknown orientation: ${String(orientation)}`);
  }
}

export function buildLookups(request: RequestData): {
  typesById: Map<string, ItemType>;
  itemsById: Map<string, Item>;
  palletsById: Map<string, Pallet>;
} {
  return {
    typesById: new Map(request.itemTypes.map((t) => [t.id, t])),
    itemsById: new Map(request.items.map((i) => [i.id, i])),
    palletsById: new Map(request.pallets.map((p) => [p.id, p])),
  };
}

export function allowedOrientationsFor(
  item: Item,
  typesById: Map<string, ItemType>,
): Orientation[] {
  const type = typesById.get(item.typeId);
  const raw = item.allowedOrientations ?? type?.allowedOrientations;
  if (!raw || raw.length === 0) {
    return [...ORIENTATION_ORDER];
  }
  const normalized = new Set(raw.map((o) => String(o).toUpperCase()));
  return ORIENTATION_ORDER.filter((o) => normalized.has(o));
}

export function formatWeight(grams: number | undefined): string {
  if (!grams || grams <= 0) {
    return '';
  }
  if (grams >= 1000) {
    const kg = grams / 1000;
    return `${kg.toFixed(kg >= 10 ? 0 : 1).replace('.', ',')} кг`;
  }
  return `${grams} г`;
}

export function formatSeconds(ms: number): string {
  return `${(ms / 1000).toFixed(1)} с`;
}

export function statusLabel(status: string | null | undefined): string {
  switch (status) {
    case 'Solved':
      return 'Решено';
    case 'SolvedBelowTolerance':
      return 'Решено (допуск превышен)';
    case 'PartiallyPlaced':
      return 'Частично размещено';
    case 'PartiallyPlacedBelowTolerance':
      return 'Частично (допуск превышен)';
    case 'InvalidInput':
      return 'Ошибка входа';
    case 'Cancelled':
      return 'Отменено';
    default:
      return status ?? '—';
  }
}

export function snap(value: number, step = GRID_MM): number {
  return Math.round(value / step) * step;
}

export function clamp(value: number, min: number, max: number): number {
  return Math.max(min, Math.min(max, value));
}

export function typeColorHex(request: RequestData, typeId: string): number {
  const index = request.itemTypes.findIndex((type) => type.id === typeId);
  if (index < 0) {
    return 0x8fa3bf;
  }
  return TYPE_COLOR_HEX[index % TYPE_COLOR_HEX.length];
}

export function formatTypeName(typeId: string): string {
  return typeId
    .split('-')
    .filter(Boolean)
    .map((part) => part.charAt(0).toUpperCase() + part.slice(1))
    .join(' ');
}
