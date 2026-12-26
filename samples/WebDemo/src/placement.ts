import {
  GRID_MM,
  MAGNET_RADIUS_MM,
  applyOrientation,
  clamp,
  snap,
  type Item,
  type ItemType,
  type Orientation,
  type Pallet,
  type Placement,
  type RequestData,
  type Size3,
} from './types';

export interface BoxMm {
  minX: number;
  minY: number;
  minZ: number;
  maxX: number;
  maxY: number;
  maxZ: number;
}

export interface PlacedBoxInfo {
  itemId: string;
  box: BoxMm;
  tags: Set<string>;
}

export interface PickedSurfacePoint {
  palletId: string;
  localX: number;
  localY: number;
  topZ: number;
  kind: 'box' | 'floor' | 'plane';
}

export interface MagnetSearchInput {
  request: RequestData;
  item: Item;
  type: ItemType;
  pallet: Pallet;
  orientation: Orientation;
  picked: PickedSurfacePoint;
  placedBoxesOnPallet: PlacedBoxInfo[];
  allowLevelFallback?: boolean;
}

export interface MagnetSearchResult {
  placement: Placement;
  magnetX: boolean;
  magnetY: boolean;
  levelFallback: boolean;
  autoAdjusted: boolean;
  clampedToEdge: boolean;
}

interface Rect {
  x1: number;
  x2: number;
  y1: number;
  y2: number;
}

interface OriginOption {
  origin: number;
  distance: number;
}

interface SearchContext {
  request: RequestData;
  itemId: string;
  orientation: Orientation;
  itemTags: Set<string>;
  pallet: Pallet;
  oriented: Size3;
  placed: PlacedBoxInfo[];
  guidesX: number[];
  guidesY: number[];
  lowX: number;
  highX: number;
  lowY: number;
  highY: number;
  rawX: number;
  rawY: number;
}

interface Found2D {
  found: boolean;
  x: number;
  y: number;
}

export function tagsForItem(item: Item, type: ItemType | undefined): Set<string> {
  const tags = new Set<string>();
  for (const tag of type?.tags ?? []) {
    tags.add(tag);
  }
  for (const tag of item.extraTags ?? []) {
    tags.add(tag);
  }
  return tags;
}

export function boxForPlacement(placement: Placement, size: Size3): BoxMm {
  return {
    minX: placement.origin.x,
    minY: placement.origin.y,
    minZ: placement.origin.z,
    maxX: placement.origin.x + size.width,
    maxY: placement.origin.y + size.depth,
    maxZ: placement.origin.z + size.height,
  };
}

export function placedBoxesForPallet(
  lookups: { typesById: Map<string, ItemType>; itemsById: Map<string, Item> },
  placements: Placement[],
  palletId: string,
): PlacedBoxInfo[] {
  const result: PlacedBoxInfo[] = [];
  for (const placement of placements) {
    if (placement.palletId !== palletId) {
      continue;
    }
    const item = lookups.itemsById.get(placement.itemId);
    const type = item ? lookups.typesById.get(item.typeId) : undefined;
    if (!item || !type) {
      continue;
    }
    const oriented = applyOrientation(placement.orientation, type.size);
    result.push({
      itemId: item.id,
      box: boxForPlacement(placement, oriented),
      tags: tagsForItem(item, type),
    });
  }
  return result;
}

function parseRatio(value: string | number): number {
  if (typeof value === 'number') {
    return Number.isFinite(value) ? value : 0;
  }
  const text = String(value).trim();
  const slash = text.indexOf('/');
  if (slash >= 0) {
    const numerator = Number(text.slice(0, slash));
    const denominator = Number(text.slice(slash + 1));
    if (!Number.isFinite(numerator) || !Number.isFinite(denominator) || denominator === 0) {
      return 0;
    }
    return numerator / denominator;
  }
  const parsed = Number(text);
  return Number.isFinite(parsed) ? parsed : 0;
}

function boxesOverlap(a: BoxMm, b: BoxMm): boolean {
  return (
    Math.min(a.maxX, b.maxX) - Math.max(a.minX, b.minX) > 0 &&
    Math.min(a.maxY, b.maxY) - Math.max(a.minY, b.minY) > 0 &&
    Math.min(a.maxZ, b.maxZ) - Math.max(a.minZ, b.minZ) > 0
  );
}

function addSupportRect(rects: Rect[], base: BoxMm, minX: number, maxX: number, minY: number, maxY: number): void {
  const x1 = Math.max(base.minX, minX);
  const x2 = Math.min(base.maxX, maxX);
  const y1 = Math.max(base.minY, minY);
  const y2 = Math.min(base.maxY, maxY);
  if (x1 < x2 && y1 < y2) {
    rects.push({ x1, x2, y1, y2 });
  }
}

function unionArea(rects: Rect[]): number {
  if (rects.length === 0) {
    return 0;
  }
  const xs = new Set<number>();
  for (const rect of rects) {
    xs.add(rect.x1);
    xs.add(rect.x2);
  }
  const sortedX = [...xs].sort((a, b) => a - b);
  let area = 0;
  for (let i = 0; i + 1 < sortedX.length; i++) {
    const x1 = sortedX[i];
    const x2 = sortedX[i + 1];
    if (x2 <= x1) {
      continue;
    }
    const intervals: Array<[number, number]> = [];
    for (const rect of rects) {
      if (rect.x1 <= x1 && x2 <= rect.x2) {
        intervals.push([rect.y1, rect.y2]);
      }
    }
    if (intervals.length === 0) {
      continue;
    }
    intervals.sort((a, b) => a[0] - b[0] || a[1] - b[1]);
    let covered = 0;
    let currentStart = intervals[0][0];
    let currentEnd = intervals[0][1];
    for (let k = 1; k < intervals.length; k++) {
      const [start, end] = intervals[k];
      if (start > currentEnd) {
        covered += currentEnd - currentStart;
        currentStart = start;
        currentEnd = end;
      } else if (end > currentEnd) {
        currentEnd = end;
      }
    }
    covered += currentEnd - currentStart;
    area += covered * (x2 - x1);
  }
  return area;
}

export type PlacementIssue =
  | { code: 'below-floor' }
  | { code: 'bounds' }
  | { code: 'height' }
  | { code: 'fragile-orientation' }
  | { code: 'overlap'; itemId: string }
  | { code: 'on-food'; itemId: string }
  | { code: 'water-on-water'; itemId: string }
  | { code: 'insufficient-support'; supportedPercent: number; requiredPercent: number };

export interface PlacementCheck {
  valid: boolean;
  issue: PlacementIssue | null;
}

function invalidPlacement(issue: PlacementIssue): PlacementCheck {
  return { valid: false, issue };
}

export function checkPlacement(
  request: RequestData,
  itemTags: Set<string>,
  pallet: Pallet,
  oriented: Size3,
  placement: Placement,
  placedBoxes: PlacedBoxInfo[],
): PlacementCheck {
  const box = boxForPlacement(placement, oriented);
  const boundaries = request.settings.boundaries;

  if (box.minZ < 0) {
    return invalidPlacement({ code: 'below-floor' });
  }
  const overhang = Math.max(
    0,
    -box.minX,
    box.maxX - pallet.width,
    -box.minY,
    box.maxY - pallet.depth,
  );
  if (overhang > boundaries.overhangToleranceMm) {
    return invalidPlacement({ code: 'bounds' });
  }
  if (box.maxZ - pallet.maxHeight > boundaries.heightToleranceMm) {
    return invalidPlacement({ code: 'height' });
  }
  if (itemTags.has('fragile') && placement.orientation !== 'WDH' && placement.orientation !== 'DWH') {
    return invalidPlacement({ code: 'fragile-orientation' });
  }

  const baseArea = (box.maxX - box.minX) * (box.maxY - box.minY);
  if (baseArea <= 0) {
    return invalidPlacement({ code: 'bounds' });
  }

  const rects: Rect[] = [];
  if (box.minZ === 0) {
    addSupportRect(rects, box, 0, pallet.width, 0, pallet.depth);
  }
  const itemWater = itemTags.has('water');
  for (const other of placedBoxes) {
    const otherBox = other.box;
    if (boxesOverlap(box, otherBox)) {
      return invalidPlacement({ code: 'overlap', itemId: other.itemId });
    }
    if (otherBox.maxZ === box.minZ) {
      const overlapsTop =
        Math.min(box.maxX, otherBox.maxX) - Math.max(box.minX, otherBox.minX) > 0 &&
        Math.min(box.maxY, otherBox.maxY) - Math.max(box.minY, otherBox.minY) > 0;
      if (overlapsTop) {
        if (other.tags.has('food')) {
          return invalidPlacement({ code: 'on-food', itemId: other.itemId });
        }
        if (itemWater && other.tags.has('water')) {
          return invalidPlacement({ code: 'water-on-water', itemId: other.itemId });
        }
        addSupportRect(rects, box, otherBox.minX, otherBox.maxX, otherBox.minY, otherBox.maxY);
      }
    }
  }

  const threshold = Math.max(
    0,
    parseRatio(request.settings.support.minSupportRatio) -
      parseRatio(request.settings.support.supportTolerance),
  );
  const supported = unionArea(rects);
  if (supported < threshold * baseArea - 0.0001) {
    return invalidPlacement({
      code: 'insufficient-support',
      supportedPercent: Math.round((supported / baseArea) * 100),
      requiredPercent: Math.round(threshold * 100),
    });
  }

  return { valid: true, issue: null };
}

export function isCandidateValid(
  request: RequestData,
  itemTags: Set<string>,
  pallet: Pallet,
  oriented: Size3,
  placement: Placement,
  placedBoxes: PlacedBoxInfo[],
): boolean {
  return checkPlacement(request, itemTags, pallet, oriented, placement, placedBoxes).valid;
}

function isValidAt(ctx: SearchContext, x: number, y: number, z: number): boolean {
  const placement: Placement = {
    itemId: ctx.itemId,
    palletId: ctx.pallet.id,
    orientation: ctx.orientation,
    origin: { x, y, z },
  };
  return isCandidateValid(
    ctx.request,
    ctx.itemTags,
    ctx.pallet,
    ctx.oriented,
    placement,
    ctx.placed,
  );
}

function magnetOptions(
  gridValue: number,
  itemExtent: number,
  guides: number[],
  minOrigin: number,
  maxOrigin: number,
): OriginOption[] {
  const candidates: OriginOption[] = [];
  const seen = new Set<number>();
  for (const guide of guides) {
    for (const origin of [guide, guide - itemExtent]) {
      if (origin === gridValue) {
        continue;
      }
      if (origin < minOrigin || origin > maxOrigin) {
        continue;
      }
      if (origin % GRID_MM !== 0) {
        continue;
      }
      const distance = Math.abs(origin - gridValue);
      if (distance > MAGNET_RADIUS_MM) {
        continue;
      }
      if (seen.has(origin)) {
        continue;
      }
      seen.add(origin);
      candidates.push({ origin, distance });
    }
  }
  candidates.sort((a, b) => a.distance - b.distance);
  return candidates.slice(0, 2);
}

function edgeOriginOptions(
  guides: number[],
  itemExtent: number,
  minOrigin: number,
  maxOrigin: number,
  rawValue: number,
  baseValue: number,
): number[] {
  const seen = new Set<number>();
  const pairs: Array<{ value: number; delta: number }> = [];
  if (baseValue >= minOrigin && baseValue <= maxOrigin && baseValue % GRID_MM === 0) {
    seen.add(baseValue);
    pairs.push({ value: baseValue, delta: Math.abs(baseValue - rawValue) });
  }
  for (const guide of guides) {
    for (const origin of [guide, guide - itemExtent]) {
      if (origin < minOrigin || origin > maxOrigin) {
        continue;
      }
      if (origin % GRID_MM !== 0) {
        continue;
      }
      if (seen.has(origin)) {
        continue;
      }
      seen.add(origin);
      pairs.push({ value: origin, delta: Math.abs(origin - rawValue) });
    }
  }
  pairs.sort((a, b) => a.delta - b.delta || a.value - b.value);
  // With hundreds of placed boxes the full guide list is huge; the nearest edge
  // anchors are enough here because the ring search below covers nearby grid cells.
  const limit = Math.min(pairs.length, 16);
  const result: number[] = [];
  for (let index = 0; index < limit; index += 1) {
    result.push(pairs[index].value);
  }
  return result;
}

function findNearestValid(ctx: SearchContext, baseX: number, baseY: number, z: number): Found2D {
  if (isValidAt(ctx, baseX, baseY, z)) {
    return { found: true, x: baseX, y: baseY };
  }

  const boundaries = ctx.request.settings.boundaries;
  if (z + ctx.oriented.height - ctx.pallet.maxHeight > boundaries.heightToleranceMm) {
    return { found: false, x: baseX, y: baseY };
  }
  if (
    ctx.oriented.width > ctx.pallet.width + boundaries.overhangToleranceMm ||
    ctx.oriented.depth > ctx.pallet.depth + boundaries.overhangToleranceMm
  ) {
    return { found: false, x: baseX, y: baseY };
  }

  const xs = edgeOriginOptions(ctx.guidesX, ctx.oriented.width, ctx.lowX, ctx.highX, ctx.rawX, baseX);
  const ys = edgeOriginOptions(ctx.guidesY, ctx.oriented.depth, ctx.lowY, ctx.highY, ctx.rawY, baseY);
  let found = false;
  let bestDist = Infinity;
  let bestX = baseX;
  let bestY = baseY;

  for (const cx of xs) {
    const dx = cx - ctx.rawX;
    const dx2 = dx * dx;
    if (found && dx2 > bestDist) {
      break;
    }
    for (const cy of ys) {
      const dy = cy - ctx.rawY;
      const dist = dx2 + dy * dy;
      if (found && dist >= bestDist) {
        break;
      }
      if (!isValidAt(ctx, cx, cy, z)) {
        continue;
      }
      found = true;
      bestDist = dist;
      bestX = cx;
      bestY = cy;
    }
  }

  const maxRing = found ? Math.min(10, Math.floor(Math.sqrt(bestDist) / GRID_MM)) : 10;
  for (let step = 1; step <= maxRing; step++) {
    for (let dix = -step; dix <= step; dix++) {
      for (let diy = -step; diy <= step; diy++) {
        if (Math.max(Math.abs(dix), Math.abs(diy)) !== step) {
          continue;
        }
        const cx = baseX + dix * GRID_MM;
        const cy = baseY + diy * GRID_MM;
        if (cx < ctx.lowX || cx > ctx.highX || cy < ctx.lowY || cy > ctx.highY) {
          continue;
        }
        const dx = cx - ctx.rawX;
        const dy = cy - ctx.rawY;
        const dist = dx * dx + dy * dy;
        if (found && dist >= bestDist) {
          continue;
        }
        if (!isValidAt(ctx, cx, cy, z)) {
          continue;
        }
        found = true;
        bestDist = dist;
        bestX = cx;
        bestY = cy;
      }
    }
  }

  return { found, x: bestX, y: bestY };
}

function findAnyLevelValid(
  ctx: SearchContext,
  baseX: number,
  baseY: number,
  currentZ: number,
): { found: boolean; x: number; y: number; z: number } {
  const levelSet = new Set<number>([0]);
  for (const placed of ctx.placed) {
    if (placed.box.maxZ > 0) {
      levelSet.add(placed.box.maxZ);
    }
  }
  const levels = [...levelSet]
    .filter((z) => z !== currentZ)
    .sort((a, b) => Math.abs(a - currentZ) - Math.abs(b - currentZ) || a - b)
    .slice(0, 16);
  let best: { found: boolean; x: number; y: number; z: number } = {
    found: false,
    x: baseX,
    y: baseY,
    z: currentZ,
  };
  let bestDist = Infinity;
  for (const z of levels) {
    const found = findNearestValid(ctx, baseX, baseY, z);
    if (!found.found) {
      continue;
    }
    const dx = found.x - ctx.rawX;
    const dy = found.y - ctx.rawY;
    const dist = dx * dx + dy * dy;
    if (dist < bestDist) {
      bestDist = dist;
      best = { found: true, x: found.x, y: found.y, z };
    }
  }
  return best;
}

export function findMagnetPlacement(input: MagnetSearchInput): MagnetSearchResult {
  const {
    request,
    item,
    type,
    pallet,
    orientation,
    picked,
    placedBoxesOnPallet,
    allowLevelFallback = true,
  } = input;

  const itemTags = tagsForItem(item, type);
  const oriented = applyOrientation(orientation, type.size);
  const rawX = picked.localX - oriented.width / 2;
  const rawY = picked.localY - oriented.depth / 2;

  const lowX = 0;
  const lowY = 0;
  const highX = Math.max(0, Math.floor((pallet.width - oriented.width) / GRID_MM) * GRID_MM);
  const highY = Math.max(0, Math.floor((pallet.depth - oriented.depth) / GRID_MM) * GRID_MM);
  const gridX = clamp(snap(rawX), lowX, highX);
  const gridY = clamp(snap(rawY), lowY, highY);
  const surfaceZ = Math.max(0, picked.topZ);
  const clampedToEdge =
    picked.localX < 0 ||
    picked.localX > pallet.width ||
    picked.localY < 0 ||
    picked.localY > pallet.depth;

  // Keep the aimed placement where the user points when the spot itself is forbidden by a
  // stacking/orientation rule (food top, water on water, fragile on its side). Otherwise the
  // magnet would jump to a free spot elsewhere and the player could not even try to place there.
  const aimedPlacement: Placement = {
    itemId: item.id,
    palletId: pallet.id,
    orientation,
    origin: { x: gridX, y: gridY, z: surfaceZ },
  };
  const aimedCheck = checkPlacement(
    request,
    itemTags,
    pallet,
    oriented,
    aimedPlacement,
    placedBoxesOnPallet,
  );
  if (
    aimedCheck.issue &&
    (aimedCheck.issue.code === 'on-food' ||
      aimedCheck.issue.code === 'water-on-water' ||
      aimedCheck.issue.code === 'fragile-orientation')
  ) {
    return {
      placement: aimedPlacement,
      magnetX: false,
      magnetY: false,
      levelFallback: false,
      autoAdjusted: false,
      clampedToEdge,
    };
  }

  const guidesXSet = new Set<number>([0, pallet.width]);
  const guidesYSet = new Set<number>([0, pallet.depth]);
  for (const placed of placedBoxesOnPallet) {
    guidesXSet.add(placed.box.minX);
    guidesXSet.add(placed.box.maxX);
    guidesYSet.add(placed.box.minY);
    guidesYSet.add(placed.box.maxY);
  }
  const guidesX = [...guidesXSet];
  const guidesY = [...guidesYSet];

  const ctx: SearchContext = {
    request,
    itemId: item.id,
    orientation,
    itemTags,
    pallet,
    oriented,
    placed: placedBoxesOnPallet,
    guidesX,
    guidesY,
    lowX,
    highX,
    lowY,
    highY,
    rawX,
    rawY,
  };

  const optionsX = magnetOptions(gridX, oriented.width, guidesX, lowX, highX);
  const optionsY = magnetOptions(gridY, oriented.depth, guidesY, lowY, highY);
  const allX: OriginOption[] = [{ origin: gridX, distance: 0 }, ...optionsX];
  const allY: OriginOption[] = [{ origin: gridY, distance: 0 }, ...optionsY];

  let chosenX = gridX;
  let chosenY = gridY;
  let foundBoth = false;
  let bestBothTotal = Infinity;
  let bothX = gridX;
  let bothY = gridY;
  let foundSingle = false;
  let bestSingleTotal = Infinity;
  let singleX = gridX;
  let singleY = gridY;

  for (const ox of allX) {
    for (const oy of allY) {
      const dx = ox.distance;
      const dy = oy.distance;
      if (dx === 0 && dy === 0) {
        continue;
      }
      if (!isValidAt(ctx, ox.origin, oy.origin, surfaceZ)) {
        continue;
      }
      const total = dx + dy;
      if (dx > 0 && dy > 0) {
        if (total < bestBothTotal) {
          bestBothTotal = total;
          bothX = ox.origin;
          bothY = oy.origin;
          foundBoth = true;
        }
      } else if (total < bestSingleTotal) {
        bestSingleTotal = total;
        singleX = ox.origin;
        singleY = oy.origin;
        foundSingle = true;
      }
    }
  }

  if (foundBoth) {
    chosenX = bothX;
    chosenY = bothY;
  } else if (foundSingle) {
    chosenX = singleX;
    chosenY = singleY;
  }

  let chosenZ = surfaceZ;
  let levelFallback = false;
  let autoAdjusted = false;

  const nearest = findNearestValid(ctx, chosenX, chosenY, surfaceZ);
  if (nearest.found) {
    if (nearest.x !== chosenX || nearest.y !== chosenY) {
      autoAdjusted = true;
    }
    chosenX = nearest.x;
    chosenY = nearest.y;
  } else if (allowLevelFallback) {
    const anyLevel = findAnyLevelValid(ctx, chosenX, chosenY, surfaceZ);
    if (anyLevel.found) {
      autoAdjusted = anyLevel.x !== chosenX || anyLevel.y !== chosenY;
      chosenX = anyLevel.x;
      chosenY = anyLevel.y;
      chosenZ = anyLevel.z;
      levelFallback = true;
    }
  }

  const magnetX = guidesX.some((guide) => guide === chosenX || guide - oriented.width === chosenX);
  const magnetY = guidesY.some((guide) => guide === chosenY || guide - oriented.depth === chosenY);

  return {
    placement: {
      itemId: item.id,
      palletId: pallet.id,
      orientation,
      origin: { x: chosenX, y: chosenY, z: chosenZ },
    },
    magnetX,
    magnetY,
    levelFallback,
    autoAdjusted,
    clampedToEdge,
  };
}
