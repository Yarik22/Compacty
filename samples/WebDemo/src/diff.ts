import type { HostFinalLayout, RenderPlacement, Size3, Vec3Mm } from './types';

export const DIFF_POSITION_TOLERANCE_MM = 20;

export interface DiffPlacement {
  key: string;
  typeId: string;
  palletId: string;
  size: Size3;
  origin: Vec3Mm;
}

export interface LayoutDiff {
  manualUnmatched: Set<string>;
  autoUnmatched: Set<string>;
}

export function manualDiffPlacements(placements: RenderPlacement[]): DiffPlacement[] {
  return placements.map((placement) => ({
    key: placement.itemId,
    typeId: placement.typeId,
    palletId: placement.palletId,
    size: placement.size,
    origin: placement.origin,
  }));
}

export function autoDiffPlacements(layout: HostFinalLayout): DiffPlacement[] {
  const result: DiffPlacement[] = [];
  for (const pallet of layout.pallets) {
    for (const placement of pallet.placements) {
      result.push({
        key: placement.itemId,
        typeId: placement.typeId ?? '',
        palletId: placement.palletId || pallet.pallet.id,
        size: placement.size,
        origin: placement.origin,
      });
    }
  }
  return result;
}

function matchDistance(first: DiffPlacement, second: DiffPlacement, toleranceMm: number): number {
  if (first.palletId !== second.palletId) {
    return -1;
  }
  if (first.typeId !== '' && second.typeId !== '' && first.typeId !== second.typeId) {
    return -1;
  }
  if (
    first.size.width !== second.size.width ||
    first.size.depth !== second.size.depth ||
    first.size.height !== second.size.height
  ) {
    return -1;
  }
  const dx = Math.abs(first.origin.x - second.origin.x);
  const dy = Math.abs(first.origin.y - second.origin.y);
  const dz = Math.abs(first.origin.z - second.origin.z);
  if (dx > toleranceMm || dy > toleranceMm || dz > toleranceMm) {
    return -1;
  }
  return dx * dx + dy * dy + dz * dz;
}

export function computeLayoutDiff(
  manual: DiffPlacement[],
  auto: DiffPlacement[],
  toleranceMm = DIFF_POSITION_TOLERANCE_MM,
): LayoutDiff {
  const leftByKey = new Map(manual.map((placement) => [placement.key, placement]));
  const rightByKey = new Map(auto.map((placement) => [placement.key, placement]));
  const leftIds = [...leftByKey.keys()].sort();
  const rightIds = [...rightByKey.keys()].sort();

  const adjacency = new Map<string, string[]>();
  for (const leftId of leftIds) {
    const left = leftByKey.get(leftId)!;
    const candidates: Array<{ id: string; dist: number }> = [];
    for (const rightId of rightIds) {
      const right = rightByKey.get(rightId)!;
      const dist = matchDistance(left, right, toleranceMm);
      if (dist >= 0) {
        candidates.push({ id: rightId, dist });
      }
    }
    candidates.sort((a, b) => a.dist - b.dist || a.id.localeCompare(b.id));
    adjacency.set(
      leftId,
      candidates.map((candidate) => candidate.id),
    );
  }

  const matchRight = new Map<string, string>();
  const tryMatch = (leftId: string, visited: Set<string>): boolean => {
    const neighbors = adjacency.get(leftId) ?? [];
    for (const rightId of neighbors) {
      if (visited.has(rightId)) {
        continue;
      }
      visited.add(rightId);
      const previousLeft = matchRight.get(rightId);
      if (previousLeft === undefined || tryMatch(previousLeft, visited)) {
        matchRight.set(rightId, leftId);
        return true;
      }
    }
    return false;
  };

  for (const leftId of leftIds) {
    tryMatch(leftId, new Set());
  }

  const matchedLeft = new Set(matchRight.values());
  return {
    manualUnmatched: new Set(leftIds.filter((id) => !matchedLeft.has(id))),
    autoUnmatched: new Set(rightIds.filter((id) => !matchRight.has(id))),
  };
}
