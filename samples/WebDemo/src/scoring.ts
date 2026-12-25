import type { HostEvaluation, HostPalletMetrics } from './types';

export interface LayoutQuality {
  /** Final quality index in [0, 1] used by the score. */
  quality: number;
  /** Share of the stack bounding footprint covered by items (1 - lateralGapRatio). */
  gapFree: number;
  /** Share of the stack bounding volume occupied by empty vertical gap columns. */
  lateralGapRatio: number;
  /** Volume fill under the footprint roof (air above shorter stacks and inner voids reduce it). */
  fill: number;
  edgeAlignment: number;
  flatness: number;
  balance: number;
  usedPalletCount: number;
}

export const PLACEMENT_POINTS_PER_ITEM = 20;
export const QUALITY_POINTS_PER_ITEM = 200;
export const SOLVED_BONUS = 500;

export function ratioToNumber(value: string | null | undefined): number {
  if (!value) {
    return 0;
  }
  const slash = value.indexOf('/');
  if (slash >= 0) {
    const numerator = Number(value.slice(0, slash));
    const denominator = Number(value.slice(slash + 1));
    if (Number.isFinite(numerator) && Number.isFinite(denominator) && denominator !== 0) {
      return numerator / denominator;
    }
  }
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : 0;
}

export function clamp01(value: number): number {
  return Math.max(0, Math.min(1, value));
}

interface PalletVolumes {
  bounding: number;
  lateralGap: number;
  roof: number;
  occupied: number;
}

function createEmptyQuality(): LayoutQuality {
  return {
    quality: 0,
    gapFree: 0,
    lateralGapRatio: 0,
    fill: 0,
    edgeAlignment: 0,
    flatness: 0,
    balance: 0,
    usedPalletCount: 0,
  };
}

function accumulatePalletVolumes(pallets: HostPalletMetrics[] | null | undefined): PalletVolumes {
  let bounding = 0;
  let lateralGap = 0;
  let roof = 0;
  let occupied = 0;
  for (const pallet of pallets ?? []) {
    const top = pallet.topSurface;
    if (pallet.itemCount <= 0 || !top || top.topHeightMm <= 0 || pallet.boundingVolumeMm3 <= 0) {
      continue;
    }
    // Volume of the bounding prism that belongs to the footprint roof (items or top air).
    // Everything inside the bounding prism that the footprint does not cover is a vertical gap
    // between stacks, i.e. empty space between items.
    const roofVolume = top.footprintAreaMm2 * top.topHeightMm;
    bounding += pallet.boundingVolumeMm3;
    roof += roofVolume;
    occupied += pallet.occupiedVolumeMm3;
    lateralGap += Math.max(0, pallet.boundingVolumeMm3 - roofVolume);
  }
  return { bounding, lateralGap, roof, occupied };
}

export function computeLayoutQuality(evaluation: HostEvaluation | null | undefined): LayoutQuality {
  const aggregate = evaluation?.aggregate;
  if (!evaluation || !aggregate || aggregate.usedPalletCount <= 0) {
    return createEmptyQuality();
  }

  const compactness = 1 - clamp01(ratioToNumber(aggregate.weightedFreeSpace ?? aggregate.totalFreeSpace));
  const edgeAlignment = 1 - clamp01(ratioToNumber(aggregate.worstPerimeter));
  const flatness = 1 - clamp01(ratioToNumber(aggregate.worstTopDeviation));
  const balance = 1 - clamp01(ratioToNumber(aggregate.imbalance));

  const volumes = accumulatePalletVolumes(evaluation.pallets);
  let lateralGapRatio = 0;
  let gapFree = 1;
  let fill = compactness;
  if (volumes.bounding > 0 && volumes.roof > 0) {
    lateralGapRatio = clamp01(volumes.lateralGap / volumes.bounding);
    gapFree = 1 - lateralGapRatio;
    fill = clamp01(volumes.occupied / volumes.roof);
  }

  const usedPalletCount = aggregate.usedPalletCount;
  // Gaps between items are a hard gate: they multiply the whole quality, so a flat top,
  // aligned edges or balanced pallets cannot compensate for empty space between stacks.
  const neatness = usedPalletCount > 1
    ? fill * 0.4 + edgeAlignment * 0.25 + flatness * 0.2 + balance * 0.15
    : fill * 0.45 + edgeAlignment * 0.3 + flatness * 0.25;
  const quality = clamp01(gapFree * clamp01(neatness));

  return {
    quality,
    gapFree,
    lateralGapRatio,
    fill,
    edgeAlignment,
    flatness,
    balance,
    usedPalletCount,
  };
}

export function computeScore(evaluation: HostEvaluation | null | undefined, status: string | null): number {
  if (!evaluation) {
    return 0;
  }
  const { quality } = computeLayoutQuality(evaluation);
  const placed = evaluation.placedCount;
  const solvedBonus = status === 'Solved' ? SOLVED_BONUS : 0;
  return Math.round(placed * (PLACEMENT_POINTS_PER_ITEM + QUALITY_POINTS_PER_ITEM * quality)) + solvedBonus;
}
