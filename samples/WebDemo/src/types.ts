export const SCALE = 0.001;
export const GRID_MM = 10;
export const MAGNET_RADIUS_MM = 25;

export const ORIENTATION_ORDER = ['WDH', 'DWH', 'WHD', 'HWD', 'DHW', 'HDW'] as const;
export type Orientation = (typeof ORIENTATION_ORDER)[number];

export const BASE_DATA_FILE = 'sample_request.json';

function hslToHex(hue: number, saturation: number, lightness: number): number {
  const chroma = (1 - Math.abs(2 * lightness - 1)) * saturation;
  const hueSector = hue / 60;
  const x = chroma * (1 - Math.abs((hueSector % 2) - 1));
  let r = 0;
  let g = 0;
  let b = 0;
  if (hueSector < 1) [r, g, b] = [chroma, x, 0];
  else if (hueSector < 2) [r, g, b] = [x, chroma, 0];
  else if (hueSector < 3) [r, g, b] = [0, chroma, x];
  else if (hueSector < 4) [r, g, b] = [0, x, chroma];
  else if (hueSector < 5) [r, g, b] = [x, 0, chroma];
  else [r, g, b] = [chroma, 0, x];
  const m = lightness - chroma / 2;
  const channel = (value: number) => Math.round((value + m) * 255);
  return (channel(r) << 16) | (channel(g) << 8) | channel(b);
}

const BASE_TYPE_COLORS = [
  0x5a9ee6, 0xeb9440, 0x6bc784, 0xdc6773, 0xb88cdb, 0xf2d659,
  0x40c7d1, 0xadd14d, 0xb8845c, 0xc7ccd6, 0x8ca6f2, 0x809959,
  0x4f9aa8, 0xd9a066, 0x9b8cf2, 0xef7f6d, 0x73cfa8, 0xd6bd55,
  0x7e8fa8, 0xa66fb5, 0x6ea8d8, 0xc98b6b, 0x8fbf6a, 0xd48fb5,
  0x5fb7c9,
];

// 70 unique product types: keep the original 25 colors and generate 45 more with a golden-angle hue step.
export const TYPE_COLOR_HEX = [
  ...BASE_TYPE_COLORS,
  ...Array.from({ length: 45 }, (_, index) =>
    hslToHex((index * 137.508 + 17) % 360, 0.58, 0.62),
  ),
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

export interface HostNote {
  kind: string;
  text: string;
}

export interface HostFinalLayout {
  pallets: HostPalletLayout[];
}

export interface HostPickingStep {
  placement: HostPlacement;
  notes: HostNote[];
}

export interface HostPickingChunk {
  number: number;
  steps: HostPickingStep[];
}

export interface HostPickingPlan {
  chunks: HostPickingChunk[];
}

export interface HostViolation {
  code: string;
  message: string;
}

export interface HostAggregate {
  usedPalletCount: number;
  worstPerimeter: string | null;
  worstTopDeviation: string | null;
  worstFreeSpace: string | null;
  weightedFreeSpace: string | null;
  totalFreeSpace: string | null;
  imbalance: string | null;
  minOccupancy: string | null;
  maxOccupancy: string | null;
}

export interface HostPerimeterMetrics {
  negativeX: string;
  positiveX: string;
  negativeY: string;
  positiveY: string;
  worst: string;
  average: string;
}

export interface HostTopSurfaceMetrics {
  deviation: string;
  maxDropMm: number;
  topHeightMm: number;
  epsilonMm: number;
  footprintAreaMm2: number;
}

export interface HostPalletMetrics {
  palletId: string;
  itemCount: number;
  occupiedVolumeMm3: number;
  boundingVolumeMm3: number;
  occupancy: string;
  freeSpace: string | null;
  perimeter?: HostPerimeterMetrics | null;
  topSurface?: HostTopSurfaceMetrics | null;
}

export interface HostEvaluation {
  hardConstraintsValid: boolean;
  withinToleranceGates: boolean;
  placedCount: number;
  totalItemCount: number;
  violations: HostViolation[];
  aggregate?: HostAggregate | null;
  pallets?: HostPalletMetrics[] | null;
}

export interface HostResult {
  ok: boolean;
  status: string | null;
  finalLayout?: HostFinalLayout | null;
  evaluation?: HostEvaluation | null;
  pickingPlan?: HostPickingPlan | null;
}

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
