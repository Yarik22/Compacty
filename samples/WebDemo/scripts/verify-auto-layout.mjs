import { spawnSync } from 'node:child_process';
import { existsSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { LEVELS, buildLevelRequest, levelStats } from '../src/levels.ts';

const webRoot = dirname(dirname(fileURLToPath(import.meta.url)));
const repoRoot = resolve(webRoot, '..', '..');
const basePath = join(webRoot, 'public', 'data', 'sample_request.json');
const hostProject = join(repoRoot, 'src', 'Compacty.Palletization.Host', 'Compacty.Palletization.Host.csproj');
const hostBin = join(repoRoot, 'src', 'Compacty.Palletization.Host', 'bin', 'Release', 'net11.0');
const hostExe = join(hostBin, 'Compacty.Palletization.Host.exe');
const hostDll = join(hostBin, 'Compacty.Palletization.Host.dll');

const THRESHOLDS = {
  maxDropMm: 150,
  worstTopDeviation: 0.10,
  lateralGapRatio: 0.03,
  fill: 0.80,
};

// Levels whose geometry cannot satisfy all V1 thresholds simultaneously with 100% support
// and no overhang. Each exception still enforces every non-waived threshold and a documented
// regression ceiling for the waived metrics.
const EXCEPTIONS = {
  bakery: {
    waived: ['worstTopDeviation', 'lateralGapRatio'],
    ceilings: { worstTopDeviation: 0.31, lateralGapRatio: 0.17 },
    reason:
      '500x350 and 500x300 bases cannot tile a rectangle together with 600x400/400x300 under full support; a flat top and a rectangular footprint conflict.',
  },
  drinks: {
    waived: ['maxDropMm', 'worstTopDeviation', 'lateralGapRatio'],
    ceilings: { maxDropMm: 260, worstTopDeviation: 0.16, lateralGapRatio: 0.26 },
    reason:
      '360x240 bases are off the 100 mm grid and cannot tile cleanly with 600x400/400x300; balancing all mixed columns without a tall step is geometrically impossible.',
  },
  'beer-snacks': {
    waived: ['worstTopDeviation'],
    ceilings: { worstTopDeviation: 0.58 },
    reason:
      '500x400 boxes can only be supported by 500x400 boxes; stacking all four in one 1200 mm column leaves a large unavoidable height step versus the smaller columns.',
  },
};

const base = JSON.parse(readFileSync(basePath, 'utf8'));

function ensureHostBuilt() {
  if (existsSync(hostExe) || existsSync(hostDll)) {
    return;
  }

  console.log('Building host (Release)...');
  const build = spawnSync(
    'dotnet',
    ['build', hostProject, '-c', 'Release', '--no-restore'],
    { cwd: repoRoot, stdio: 'inherit' },
  );
  if (build.status !== 0 || (!existsSync(hostExe) && !existsSync(hostDll))) {
    throw new Error('Failed to build Compacty.Palletization.Host in Release configuration.');
  }
}

function runHost(requestPath, responsePath) {
  const command = process.platform === 'win32' && existsSync(hostExe) ? hostExe : 'dotnet';
  const args =
    command === 'dotnet'
      ? [hostDll, requestPath, responsePath]
      : [requestPath, responsePath];
  const run = spawnSync(command, args, { cwd: repoRoot, encoding: 'utf8' });
  if (run.status !== 0) {
    throw new Error(
      `Host exit ${run.status ?? 'null'} for ${requestPath}:\n${run.stdout ?? ''}\n${run.stderr ?? ''}`,
    );
  }
  if (!existsSync(responsePath)) {
    throw new Error(`Host produced no response file for ${requestPath}.`);
  }
  return JSON.parse(readFileSync(responsePath, 'utf8'));
}

function parseRatio(value) {
  if (value === null || value === undefined) {
    return 0;
  }
  const text = String(value).trim();
  const slash = text.indexOf('/');
  if (slash >= 0) {
    const numerator = Number(text.slice(0, slash));
    const denominator = Number(text.slice(slash + 1));
    return denominator === 0 ? 0 : numerator / denominator;
  }
  return Number(text);
}

function computeMetrics(response, request) {
  const pallets = response.evaluation?.pallets ?? [];
  let maxDropMm = 0;
  let boundingVolume = 0;
  let roofVolume = 0;
  let occupiedVolume = 0;
  for (const pallet of pallets) {
    if (!pallet.itemCount || !pallet.topSurface) {
      continue;
    }
    const top = pallet.topSurface;
    maxDropMm = Math.max(maxDropMm, top.maxDropMm ?? 0);
    const roof = (top.footprintAreaMm2 ?? 0) * (top.topHeightMm ?? 0);
    boundingVolume += pallet.boundingVolumeMm3 ?? 0;
    roofVolume += roof;
    occupiedVolume += pallet.occupiedVolumeMm3 ?? 0;
  }
  const gapVolume = Math.max(0, boundingVolume - roofVolume);
  const footprint = computeFootprintCoverage(response, request);
  return {
    maxDropMm,
    worstTopDeviation: parseRatio(response.evaluation?.aggregate?.worstTopDeviation),
    lateralGapRatio: boundingVolume > 0 ? gapVolume / boundingVolume : 0,
    fill: roofVolume > 0 ? occupiedVolume / roofVolume : 0,
    usedPallets: response.evaluation?.aggregate?.usedPalletCount ?? 0,
    coverage: footprint.coverage,
    perimeterCoverage: footprint.perimeterCoverage,
  };
}

function computeFootprintCoverage(response, request) {
  const specs = new Map((request.pallets ?? []).map((pallet) => [pallet.id, pallet]));
  let usedArea = 0;
  let coveredArea = 0;
  let totalPerimeter = 0;
  let coveredPerimeter = 0;
  for (const entry of response.finalLayout?.pallets ?? []) {
    if (!entry.placements?.length) {
      continue;
    }
    const id = entry.pallet?.id ?? entry.palletId;
    const spec = specs.get(id);
    if (!spec) {
      continue;
    }
    const width = spec.width;
    const depth = spec.depth;
    const cell = 10;
    const nx = Math.floor(width / cell);
    const ny = Math.floor(depth / cell);
    const grid = new Uint8Array(nx * ny);
    for (const placement of entry.placements) {
      const x0 = Math.max(0, placement.origin.x);
      const y0 = Math.max(0, placement.origin.y);
      const x1 = Math.min(width, placement.origin.x + placement.size.width);
      const y1 = Math.min(depth, placement.origin.y + placement.size.depth);
      const cx0 = Math.max(0, Math.floor(x0 / cell));
      const cy0 = Math.max(0, Math.floor(y0 / cell));
      const cx1 = Math.min(nx, Math.ceil(x1 / cell));
      const cy1 = Math.min(ny, Math.ceil(y1 / cell));
      for (let cy = cy0; cy < cy1; cy += 1) {
        for (let cx = cx0; cx < cx1; cx += 1) {
          grid[cy * nx + cx] = 1;
        }
      }
    }
    let covered = 0;
    for (let i = 0; i < grid.length; i += 1) {
      covered += grid[i];
    }
    const palletArea = width * depth;
    usedArea += palletArea;
    coveredArea += covered * (width / nx) * (depth / ny);
    // Approximate perimeter coverage: fraction of 10 mm boundary samples with an
    // occupied adjacent border cell.
    let coveredBoundary = 0;
    const boundarySamples = 2 * nx + 2 * ny;
    for (let cx = 0; cx < nx; cx += 1) {
      coveredBoundary += grid[cx] + grid[(ny - 1) * nx + cx];
    }
    for (let cy = 0; cy < ny; cy += 1) {
      coveredBoundary += grid[cy * nx] + grid[cy * nx + nx - 1];
    }
    totalPerimeter += boundarySamples;
    coveredPerimeter += coveredBoundary;
  }
  return {
    coverage: usedArea > 0 ? coveredArea / usedArea : 0,
    perimeterCoverage: totalPerimeter > 0 ? coveredPerimeter / totalPerimeter : 0,
  };
}

function validateResponse(level, request, response, stats, metrics) {
  const errors = [];
  if (!response.ok) {
    errors.push(`response ok=false (${response.error?.code}: ${response.error?.message})`);
    return errors;
  }
  if (response.status !== 'Solved') {
    errors.push(`status=${response.status}, expected Solved`);
  }
  if (response.optimizer?.id !== 'surface-aware') {
    errors.push(`default optimizer=${response.optimizer?.id}, expected surface-aware`);
  }
  if (response.evaluation?.placedCount !== stats.itemCount) {
    errors.push(`placed=${response.evaluation?.placedCount}/${stats.itemCount}`);
  }
  if (response.evaluation?.totalItemCount !== stats.itemCount) {
    errors.push(`totalItemCount=${response.evaluation?.totalItemCount}, expected ${stats.itemCount}`);
  }
  if ((response.unplaced ?? []).length > 0) {
    errors.push(`unplaced items: ${response.unplaced.length}`);
  }
  if (!response.evaluation?.hardConstraintsValid) {
    errors.push('hardConstraintsValid=false');
  }
  if ((response.evaluation?.violations ?? []).length > 0) {
    errors.push(`violations: ${response.evaluation.violations.length}`);
  }

  // Orientations: WDH/DWH unless the type explicitly lists allowedOrientations.
  const typeById = new Map(request.itemTypes.map((type) => [type.id, type]));
  const placements = response.finalLayout?.pallets?.flatMap((pallet) => pallet.placements ?? []) ?? [];
  for (const placement of placements) {
    const type = typeById.get(placement.typeId);
    const explicit = Array.isArray(type?.allowedOrientations) && type.allowedOrientations.length > 0;
    const allowed = explicit ? type.allowedOrientations : ['WDH', 'DWH'];
    if (!allowed.includes(placement.orientation)) {
      errors.push(`item ${placement.itemId} uses orientation ${placement.orientation}`);
    }
  }

  // Picking plan must keep the original item order and input indices.
  const steps = response.pickingPlan?.chunks?.flatMap((chunk) => chunk.steps ?? []) ?? [];
  const expectedIds = request.items.map((item) => item.id);
  const pickedIds = steps.map((step) => step.placement?.itemId ?? null);
  if (steps.length !== expectedIds.length) {
    errors.push(`picking plan steps=${steps.length}, expected ${expectedIds.length}`);
  } else {
    for (let i = 0; i < expectedIds.length; i += 1) {
      if (pickedIds[i] !== expectedIds[i]) {
        errors.push(`picking order mismatch at ${i}: ${pickedIds[i]} !== ${expectedIds[i]}`);
        break;
      }
      if (steps[i].inputIndex !== i) {
        errors.push(`inputIndex mismatch at ${i}: ${steps[i].inputIndex}`);
        break;
      }
    }
  }

  // Chunks are assembled bottom-up: a box must never rest on a box from a later chunk.
  // Items inside one chunk may be reordered freely.
  const chunkByItem = new Map();
  for (const chunk of response.pickingPlan?.chunks ?? []) {
    for (const step of chunk.steps ?? []) {
      if (step.placement?.itemId) {
        chunkByItem.set(step.placement.itemId, chunk.number);
      }
    }
  }
  for (const entry of response.finalLayout?.pallets ?? []) {
    const placements = entry.placements ?? [];
    for (const p of placements) {
      if (p.origin.z <= 0) {
        continue;
      }
      const pChunk = chunkByItem.get(p.itemId);
      if (pChunk === undefined) {
        continue;
      }
      const px0 = p.origin.x;
      const px1 = px0 + p.size.width;
      const py0 = p.origin.y;
      const py1 = py0 + p.size.depth;
      for (const q of placements) {
        if (q.itemId === p.itemId) {
          continue;
        }
        if (q.origin.z + q.size.height !== p.origin.z) {
          continue;
        }
        const qx0 = q.origin.x;
        const qx1 = qx0 + q.size.width;
        const qy0 = q.origin.y;
        const qy1 = qy0 + q.size.depth;
        if (Math.min(px1, qx1) <= Math.max(px0, qx0) ||
            Math.min(py1, qy1) <= Math.max(py0, qy0)) {
          continue;
        }
        const qChunk = chunkByItem.get(q.itemId);
        if (qChunk !== undefined && qChunk > pChunk) {
          errors.push(
            `chunk order: ${p.itemId} (chunk ${pChunk}) rests on ${q.itemId} (chunk ${qChunk})`,
          );
          break;
        }
      }
    }
  }

  const exception = EXCEPTIONS[level.id];
  const waived = new Set(exception?.waived ?? []);
  const limits = { ...THRESHOLDS, ...(exception?.ceilings ?? {}) };
  if (!waived.has('maxDropMm') && metrics.maxDropMm > limits.maxDropMm) {
    errors.push(`maxDropMm=${metrics.maxDropMm} > ${limits.maxDropMm}`);
  }
  if (!waived.has('worstTopDeviation') && metrics.worstTopDeviation > limits.worstTopDeviation) {
    errors.push(
      `worstTopDeviation=${metrics.worstTopDeviation.toFixed(3)} > ${limits.worstTopDeviation.toFixed(3)}`,
    );
  }
  if (!waived.has('lateralGapRatio') && metrics.lateralGapRatio > limits.lateralGapRatio) {
    errors.push(
      `lateralGapRatio=${(metrics.lateralGapRatio * 100).toFixed(1)}% > ${(limits.lateralGapRatio * 100).toFixed(1)}%`,
    );
  }
  if (!waived.has('fill') && metrics.fill < limits.fill) {
    errors.push(`fill=${(metrics.fill * 100).toFixed(1)}% < ${(limits.fill * 100).toFixed(1)}%`);
  }
  // Waived metrics still must stay under their documented regression ceiling.
  if (waived.has('maxDropMm') && metrics.maxDropMm > limits.maxDropMm) {
    errors.push(`exception maxDropMm=${metrics.maxDropMm} > ceiling ${limits.maxDropMm}`);
  }
  if (waived.has('worstTopDeviation') && metrics.worstTopDeviation > limits.worstTopDeviation) {
    errors.push(
      `exception worstTopDeviation=${metrics.worstTopDeviation.toFixed(3)} > ceiling ${limits.worstTopDeviation.toFixed(3)}`,
    );
  }
  if (waived.has('lateralGapRatio') && metrics.lateralGapRatio > limits.lateralGapRatio) {
    errors.push(
      `exception lateralGapRatio=${(metrics.lateralGapRatio * 100).toFixed(1)}% > ceiling ${(limits.lateralGapRatio * 100).toFixed(1)}%`,
    );
  }
  if (waived.has('fill') && metrics.fill < limits.fill) {
    errors.push(`exception fill=${(metrics.fill * 100).toFixed(1)}% < ceiling ${(limits.fill * 100).toFixed(1)}%`);
  }
  return errors;
}

function formatPercent(value) {
  return `${(value * 100).toFixed(1)}%`;
}

ensureHostBuilt();
const tempDir = mkdtempSync(join(tmpdir(), 'compacty-verify-auto-layout-'));
let failed = false;
try {
  console.log('Auto layout quality verification (9 campaign levels)');
  for (const level of LEVELS) {
    const stats = levelStats(base, level);
    const request = buildLevelRequest(base, level);
    const requestPath = join(tempDir, `${level.id}.request.json`);
    const responsePath = join(tempDir, `${level.id}.response.json`);
    writeFileSync(requestPath, JSON.stringify(request));
    const response = runHost(requestPath, responsePath);
    const metrics = computeMetrics(response, request);
    const errors = validateResponse(level, request, response, stats, metrics);
    const tag = errors.length === 0 ? (EXCEPTIONS[level.id] ? 'EXCEPTION' : 'PASS') : 'FAIL';
    console.log(
      `${level.id.padEnd(18)} ${tag.padEnd(9)} placed=${response.evaluation?.placedCount ?? 0}/${stats.itemCount} ` +
        `pallets=${metrics.usedPallets} drop=${metrics.maxDropMm} ` +
        `topDev=${metrics.worstTopDeviation.toFixed(3)} gap=${formatPercent(metrics.lateralGapRatio)} ` +
        `fill=${formatPercent(metrics.fill)} cov=${formatPercent(metrics.coverage)} ` +
        `perim=${formatPercent(metrics.perimeterCoverage)}`,
    );
    if (errors.length > 0) {
      failed = true;
      for (const error of errors) {
        console.error(`  - ${level.id}: ${error}`);
      }
    }
    if (EXCEPTIONS[level.id]) {
      console.log(`  exception: ${EXCEPTIONS[level.id].reason}`);
    }
  }
} finally {
  rmSync(tempDir, { recursive: true, force: true });
}

if (failed) {
  console.error('Auto layout quality verification FAILED.');
  process.exit(1);
}
console.log('Auto layout quality verification PASSED.');
