import * as THREE from 'three';

function hashString(value: string): number {
  let hash = 2166136261;
  for (let index = 0; index < value.length; index += 1) {
    hash ^= value.charCodeAt(index);
    hash = Math.imul(hash, 16777619);
  }
  return hash >>> 0;
}

function mulberry32(seed: number): () => number {
  let state = seed >>> 0;
  return () => {
    state += 0x6d2b79f5;
    let value = Math.imul(state ^ (state >>> 15), 1 | state);
    value ^= value + Math.imul(value ^ (value >>> 7), 61 | value);
    return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
  };
}

function createCanvas(width: number, height: number): {
  canvas: HTMLCanvasElement;
  context: CanvasRenderingContext2D;
} {
  const canvas = document.createElement('canvas');
  canvas.width = width;
  canvas.height = height;
  const context = canvas.getContext('2d');
  if (!context) {
    throw new Error('Не удалось создать 2D-контекст для процедурной текстуры.');
  }
  return { canvas, context };
}

function cssColor(hex: number, alpha = 1): string {
  const red = (hex >> 16) & 255;
  const green = (hex >> 8) & 255;
  const blue = hex & 255;
  return `rgba(${red}, ${green}, ${blue}, ${alpha})`;
}

function finalizeTexture(canvas: HTMLCanvasElement): THREE.CanvasTexture {
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  return texture;
}

/** Процедурная текстура гофрокороба: цвет типа, скотч, этикетка и лёгкий износ. */
export function createBoxTexture(typeId: string, colorHex: number): THREE.CanvasTexture {
  const size = 128;
  const { canvas, context } = createCanvas(size, size);
  const random = mulberry32(hashString(typeId));

  context.fillStyle = cssColor(colorHex);
  context.fillRect(0, 0, size, size);

  const verticalGradient = context.createLinearGradient(0, 0, 0, size);
  verticalGradient.addColorStop(0, 'rgba(255, 255, 255, 0.2)');
  verticalGradient.addColorStop(0.4, 'rgba(255, 255, 255, 0.02)');
  verticalGradient.addColorStop(1, 'rgba(0, 0, 0, 0.26)');
  context.fillStyle = verticalGradient;
  context.fillRect(0, 0, size, size);

  // Тонкие вертикальные линии гофры.
  context.lineWidth = 1;
  for (let x = 3; x < size; x += 7) {
    context.strokeStyle = `rgba(0, 0, 0, ${0.035 + random() * 0.025})`;
    context.beginPath();
    context.moveTo(x + 0.5, 0);
    context.lineTo(x + 0.5, size);
    context.stroke();
  }

  // Мелкие волокна и потёртости картона.
  for (let index = 0; index < 150; index += 1) {
    const x = random() * size;
    const y = random() * size;
    const width = 1 + random() * 2;
    context.fillStyle =
      random() > 0.5
        ? `rgba(255, 255, 255, ${0.03 + random() * 0.05})`
        : `rgba(0, 0, 0, ${0.04 + random() * 0.06})`;
    context.fillRect(x, y, width, 1);
  }

  // Скотч по верхней кромке.
  const tapeHeight = 12 + Math.floor(random() * 4);
  const tapeGradient = context.createLinearGradient(0, 0, size, tapeHeight);
  tapeGradient.addColorStop(0, 'rgba(226, 204, 163, 0.76)');
  tapeGradient.addColorStop(0.5, 'rgba(246, 230, 198, 0.7)');
  tapeGradient.addColorStop(1, 'rgba(206, 180, 138, 0.74)');
  context.fillStyle = tapeGradient;
  context.fillRect(0, 0, size, tapeHeight);
  context.fillStyle = 'rgba(58, 42, 24, 0.25)';
  context.fillRect(0, tapeHeight, size, 1.5);
  context.fillStyle = 'rgba(255, 255, 255, 0.28)';
  context.fillRect(0, 2, size, 1.5);

  // Этикетка с баркодом.
  const labelWidth = 36 + Math.floor(random() * 8);
  const labelHeight = 27;
  const labelX = size - labelWidth - 8;
  const labelY = size - labelHeight - 9;
  context.fillStyle = 'rgba(244, 240, 228, 0.94)';
  context.fillRect(labelX, labelY, labelWidth, labelHeight);
  context.strokeStyle = 'rgba(28, 37, 51, 0.55)';
  context.lineWidth = 1;
  context.strokeRect(labelX + 0.5, labelY + 0.5, labelWidth - 1, labelHeight - 1);
  context.fillStyle = 'rgba(34, 44, 61, 0.85)';
  context.font = '700 8px system-ui, sans-serif';
  context.textBaseline = 'top';
  context.fillText(`A-${100 + (hashString(typeId) % 900)}`, labelX + 4, labelY + 3);
  let barX = labelX + 4;
  while (barX < labelX + labelWidth - 4) {
    const barWidth = random() > 0.55 ? 2 : 1;
    if (random() > 0.3) {
      context.fillRect(barX, labelY + 13, barWidth, 10);
    }
    barX += barWidth + 1;
  }

  // Маркировка «верх» слева внизу.
  context.strokeStyle = 'rgba(24, 32, 45, 0.6)';
  context.lineWidth = 1.4;
  context.beginPath();
  context.moveTo(16, 104);
  context.lineTo(16, 90);
  context.moveTo(11, 95);
  context.lineTo(16, 89);
  context.lineTo(21, 95);
  context.moveTo(25, 104);
  context.lineTo(25, 90);
  context.moveTo(20, 95);
  context.lineTo(25, 89);
  context.lineTo(30, 95);
  context.stroke();

  // Затемнение нижней кромки и блик сверху слева.
  const bottomGradient = context.createLinearGradient(0, size - 14, 0, size);
  bottomGradient.addColorStop(0, 'rgba(0, 0, 0, 0)');
  bottomGradient.addColorStop(1, 'rgba(0, 0, 0, 0.25)');
  context.fillStyle = bottomGradient;
  context.fillRect(0, size - 14, size, 14);
  context.strokeStyle = 'rgba(255, 255, 255, 0.18)';
  context.lineWidth = 1;
  context.beginPath();
  context.moveTo(0.5, size - 0.5);
  context.lineTo(0.5, 0.5);
  context.lineTo(size - 0.5, 0.5);
  context.stroke();
  context.strokeStyle = 'rgba(0, 0, 0, 0.3)';
  context.beginPath();
  context.moveTo(size - 0.5, 0.5);
  context.lineTo(size - 0.5, size - 0.5);
  context.lineTo(0.5, size - 0.5);
  context.stroke();

  return finalizeTexture(canvas);
}

/** Деревянный настил паллеты: доски, швы, гвозди и древесные волокна. */
export function createPalletTexture(): THREE.CanvasTexture {
  const width = 256;
  const height = 160;
  const { canvas, context } = createCanvas(width, height);
  const random = mulberry32(0x5a17c0de);

  context.fillStyle = '#6f5036';
  context.fillRect(0, 0, width, height);

  const planks = 6;
  const plankHeight = height / planks;
  for (let index = 0; index < planks; index += 1) {
    const y = index * plankHeight;
    const base = 104 + Math.floor(random() * 32);
    const red = base + 16;
    const green = base - 14;
    const blue = base - 48;
    context.fillStyle = `rgb(${red}, ${green}, ${blue})`;
    context.fillRect(0, y + 1.5, width, plankHeight - 3);
    context.fillStyle = 'rgba(25, 17, 10, 0.42)';
    context.fillRect(0, y, width, 1.5);
    context.fillStyle = 'rgba(255, 231, 194, 0.12)';
    context.fillRect(0, y + 2, width, 1);

    for (let grain = 0; grain < 12; grain += 1) {
      const lineY = y + 4 + random() * (plankHeight - 8);
      context.strokeStyle =
        random() > 0.5 ? 'rgba(42, 27, 14, 0.18)' : 'rgba(245, 215, 170, 0.12)';
      context.lineWidth = 1;
      context.beginPath();
      const startX = random() * width;
      context.moveTo(startX, lineY);
      context.bezierCurveTo(
        startX + 35,
        lineY + (random() - 0.5) * 4,
        startX + 70,
        lineY + (random() - 0.5) * 4,
        startX + 115,
        lineY,
      );
      context.stroke();
    }

    context.fillStyle = 'rgba(30, 22, 15, 0.55)';
    for (const nailX of [10, 46, 210, 246]) {
      context.beginPath();
      context.arc(nailX, y + plankHeight / 2, 1.4, 0, Math.PI * 2);
      context.fill();
    }
  }

  // Боковые обвязки паллеты.
  context.fillStyle = 'rgba(41, 27, 16, 0.35)';
  context.fillRect(0, 0, 7, height);
  context.fillRect(width - 7, 0, 7, height);
  context.fillStyle = 'rgba(255, 228, 190, 0.1)';
  context.fillRect(7, 0, 1, height);
  context.fillRect(width - 8, 0, 1, height);

  return finalizeTexture(canvas);
}

/** Бетонный пол склада: разводы, крошка и швы плит. */
export function createFloorTexture(): THREE.CanvasTexture {
  const size = 512;
  const { canvas, context } = createCanvas(size, size);
  const random = mulberry32(0x0f100a11);

  context.fillStyle = '#1a222e';
  context.fillRect(0, 0, size, size);

  for (let index = 0; index < 26; index += 1) {
    const x = random() * size;
    const y = random() * size;
    const radius = 45 + random() * 120;
    const gradient = context.createRadialGradient(x, y, 0, x, y, radius);
    const light = random() > 0.5;
    gradient.addColorStop(0, light ? 'rgba(126, 150, 180, 0.06)' : 'rgba(2, 5, 10, 0.12)');
    gradient.addColorStop(1, 'rgba(0, 0, 0, 0)');
    context.fillStyle = gradient;
    context.fillRect(x - radius, y - radius, radius * 2, radius * 2);
  }

  for (let index = 0; index < 2600; index += 1) {
    const x = random() * size;
    const y = random() * size;
    const alpha = 0.025 + random() * 0.055;
    context.fillStyle = random() > 0.5 ? `rgba(255,255,255,${alpha})` : `rgba(0,0,0,${alpha})`;
    context.fillRect(x, y, 1 + random() * 2, 1 + random() * 2);
  }

  // Швы между плитами (у краёв тайла — бесшовное повторение).
  context.strokeStyle = 'rgba(5, 8, 13, 0.62)';
  context.lineWidth = 5;
  context.strokeRect(2.5, 2.5, size - 5, size - 5);
  context.strokeStyle = 'rgba(137, 163, 196, 0.1)';
  context.lineWidth = 1.5;
  context.strokeRect(6, 6, size - 12, size - 12);
  context.strokeStyle = 'rgba(4, 7, 12, 0.28)';
  context.lineWidth = 2;
  context.beginPath();
  context.moveTo(size / 2, 0);
  context.lineTo(size / 2, size);
  context.moveTo(0, size / 2);
  context.lineTo(size, size / 2);
  context.stroke();

  return finalizeTexture(canvas);
}

/** Металлические стены ангара: панели, рёбра и потёки. */
/** Кровельная панель ангара: профнастил с рёбрами, стыками и лёгкими потёками. */
export function createRoofTexture(): THREE.CanvasTexture {
  const width = 256;
  const height = 256;
  const { canvas, context } = createCanvas(width, height);
  const random = mulberry32(0x0f0f0a11);

  context.fillStyle = '#2b3c50';
  context.fillRect(0, 0, width, height);
  for (let x = 0; x < width; x += 16) {
    context.fillStyle = 'rgba(9, 15, 24, 0.34)';
    context.fillRect(x, 0, 3, height);
    context.fillStyle = 'rgba(175, 200, 230, 0.18)';
    context.fillRect(x + 3, 0, 2, height);
    context.fillStyle = 'rgba(8, 13, 21, 0.16)';
    context.fillRect(x + 8, 0, 2, height);
  }
  for (let y = 0; y < height; y += 64) {
    context.fillStyle = 'rgba(4, 8, 14, 0.42)';
    context.fillRect(0, y, width, 3);
    context.fillStyle = 'rgba(152, 180, 214, 0.08)';
    context.fillRect(0, y + 3, width, 2);
  }
  for (let index = 0; index < 18; index += 1) {
    const x = random() * width;
    const y = random() * height * 0.6;
    const streak = 20 + random() * 80;
    const gradient = context.createLinearGradient(0, y, 0, y + streak);
    gradient.addColorStop(0, 'rgba(8, 12, 18, 0.22)');
    gradient.addColorStop(1, 'rgba(8, 12, 18, 0)');
    context.fillStyle = gradient;
    context.fillRect(x, y, 3 + random() * 6, streak);
  }
  return finalizeTexture(canvas);
}

export function createWallTexture(): THREE.CanvasTexture {
  const width = 256;
  const height = 256;
  const { canvas, context } = createCanvas(width, height);
  const random = mulberry32(0xca11ab1e);

  context.fillStyle = '#17212f';
  context.fillRect(0, 0, width, height);

  for (let y = 0; y < height; y += 16) {
    context.fillStyle = 'rgba(0, 0, 0, 0.16)';
    context.fillRect(0, y, width, 2);
    context.fillStyle = 'rgba(145, 174, 214, 0.055)';
    context.fillRect(0, y + 2, width, 2);
  }
  for (let x = 0; x < width; x += 64) {
    context.fillStyle = 'rgba(4, 8, 14, 0.35)';
    context.fillRect(x, 0, 2, height);
  }
  for (let index = 0; index < 28; index += 1) {
    const x = random() * width;
    const y = random() * height * 0.55;
    const streak = 25 + random() * 110;
    const gradient = context.createLinearGradient(0, y, 0, y + streak);
    gradient.addColorStop(0, 'rgba(4, 7, 12, 0.16)');
    gradient.addColorStop(1, 'rgba(4, 7, 12, 0)');
    context.fillStyle = gradient;
    context.fillRect(x, y, 2 + random() * 5, streak);
  }
  const lower = context.createLinearGradient(0, height * 0.72, 0, height);
  lower.addColorStop(0, 'rgba(3, 6, 11, 0)');
  lower.addColorStop(1, 'rgba(3, 6, 11, 0.45)');
  context.fillStyle = lower;
  context.fillRect(0, height * 0.72, width, height * 0.28);

  return finalizeTexture(canvas);
}

/** Секционные ворота дока со швами и защитной полосой. */
export function createDockDoorTexture(): THREE.CanvasTexture {
  const width = 192;
  const height = 256;
  const { canvas, context } = createCanvas(width, height);
  const random = mulberry32(0xd00c0d00);

  context.fillStyle = '#344354';
  context.fillRect(0, 0, width, height);

  for (let y = 0; y < height - 44; y += 15) {
    context.fillStyle = 'rgba(9, 14, 22, 0.5)';
    context.fillRect(0, y, width, 2);
    context.fillStyle = 'rgba(165, 190, 220, 0.1)';
    context.fillRect(0, y + 2, width, 2);
  }

  for (let index = 0; index < 18; index += 1) {
    const x = random() * width;
    const y = random() * 120;
    const streak = context.createLinearGradient(0, y, 0, y + 80);
    streak.addColorStop(0, 'rgba(4, 8, 13, 0.25)');
    streak.addColorStop(1, 'rgba(4, 8, 13, 0)');
    context.fillStyle = streak;
    context.fillRect(x, y, 2 + random() * 3, 80);
  }

  const stripeHeight = 32;
  const stripeY = height - stripeHeight;
  context.save();
  context.beginPath();
  context.rect(0, stripeY, width, stripeHeight);
  context.clip();
  context.fillStyle = '#e4b23f';
  context.fillRect(0, stripeY, width, stripeHeight);
  context.fillStyle = '#1a1d23';
  for (let x = -stripeHeight; x < width + stripeHeight; x += 32) {
    context.beginPath();
    context.moveTo(x, stripeY + stripeHeight);
    context.lineTo(x + 16, stripeY + stripeHeight);
    context.lineTo(x + 16 + stripeHeight, stripeY);
    context.lineTo(x + stripeHeight, stripeY);
    context.closePath();
    context.fill();
  }
  context.restore();
  context.fillStyle = 'rgba(0, 0, 0, 0.42)';
  context.fillRect(0, stripeY - 3, width, 3);

  const border = context.createLinearGradient(0, 0, width, 0);
  border.addColorStop(0, 'rgba(0,0,0,0.35)');
  border.addColorStop(0.08, 'rgba(0,0,0,0)');
  border.addColorStop(0.92, 'rgba(0,0,0,0)');
  border.addColorStop(1, 'rgba(0,0,0,0.35)');
  context.fillStyle = border;
  context.fillRect(0, 0, width, height);

  return finalizeTexture(canvas);
}

/** Табличка склада на задней стене. */
export function createSignTexture(): THREE.CanvasTexture {
  const width = 512;
  const height = 128;
  const { canvas, context } = createCanvas(width, height);

  context.fillStyle = 'rgba(8, 13, 21, 0.88)';
  context.fillRect(0, 0, width, height);
  context.strokeStyle = 'rgba(90, 167, 255, 0.65)';
  context.lineWidth = 4;
  context.strokeRect(6, 6, width - 12, height - 12);
  context.fillStyle = '#5aa7ff';
  context.fillRect(24, 28, 8, height - 56);
  context.fillStyle = '#eef5ff';
  context.font = '800 42px system-ui, sans-serif';
  context.textBaseline = 'middle';
  context.fillText('COMPACTY', 50, 48);
  context.fillStyle = '#9db3d0';
  context.font = '600 22px system-ui, sans-serif';
  context.fillText('СКЛАД · A-01', 52, 90);

  const texture = finalizeTexture(canvas);
  texture.anisotropy = 4;
  return texture;
}

/** Разметка зоны паллетирования на полу. */
export function createFloorZoneTexture(): THREE.CanvasTexture {
  const width = 512;
  const height = 288;
  const { canvas, context } = createCanvas(width, height);

  context.clearRect(0, 0, width, height);
  context.strokeStyle = 'rgba(228, 178, 63, 0.62)';
  context.lineWidth = 3;
  context.setLineDash([16, 12]);
  context.strokeRect(12, 12, width - 24, height - 24);
  context.setLineDash([]);

  // Уголки.
  context.strokeStyle = 'rgba(246, 202, 92, 0.86)';
  context.lineWidth = 6;
  const corner = 30;
  for (const [x, y, sx, sy] of [
    [8, 8, 1, 1],
    [width - 8, 8, -1, 1],
    [8, height - 8, 1, -1],
    [width - 8, height - 8, -1, -1],
  ] as const) {
    context.beginPath();
    context.moveTo(x + sx * corner, y);
    context.lineTo(x, y);
    context.lineTo(x, y + sy * corner);
    context.stroke();
  }

  context.fillStyle = 'rgba(230, 189, 88, 0.52)';
  context.font = '600 16px system-ui, sans-serif';
  context.textBaseline = 'top';
  context.fillText('ЗОНА ПАЛЛЕТ · A-01', 26, 22);

  context.strokeStyle = 'rgba(228, 178, 63, 0.22)';
  context.lineWidth = 1.5;
  for (let x = 24; x < width - 24; x += 24) {
    context.beginPath();
    context.moveTo(x, height - 24);
    context.lineTo(x + 10, height - 34);
    context.stroke();
  }

  return finalizeTexture(canvas);
}

/** Лента конвейера с поперечными насечками; смещается через texture.offset. */
export function createBeltTexture(): THREE.CanvasTexture {
  const width = 128;
  const height = 64;
  const { canvas, context } = createCanvas(width, height);
  const random = mulberry32(0xbe17be17);

  context.fillStyle = '#202630';
  context.fillRect(0, 0, width, height);
  context.fillStyle = 'rgba(255, 255, 255, 0.035)';
  for (let index = 0; index < 120; index += 1) {
    context.fillRect(random() * width, random() * height, 1, 1);
  }
  context.fillStyle = 'rgba(7, 10, 15, 0.62)';
  for (let x = 0; x < width; x += 16) {
    context.fillRect(x, 0, 4, height);
    context.fillStyle = 'rgba(155, 180, 214, 0.14)';
    context.fillRect(x + 4, 0, 2, height);
    context.fillStyle = 'rgba(7, 10, 15, 0.62)';
  }

  const texture = finalizeTexture(canvas);
  texture.wrapS = THREE.RepeatWrapping;
  texture.wrapT = THREE.RepeatWrapping;
  return texture;
}

/** Мягкая круглая частица пыли. */
export function createDustTexture(): THREE.CanvasTexture {
  const size = 64;
  const { canvas, context } = createCanvas(size, size);
  const gradient = context.createRadialGradient(size / 2, size / 2, 0, size / 2, size / 2, size / 2);
  gradient.addColorStop(0, 'rgba(255, 255, 255, 0.9)');
  gradient.addColorStop(0.35, 'rgba(220, 235, 255, 0.45)');
  gradient.addColorStop(1, 'rgba(200, 220, 255, 0)');
  context.fillStyle = gradient;
  context.fillRect(0, 0, size, size);
  return finalizeTexture(canvas);
}

/** Полосатая текстура для защитных стоек и бордюров. */
export function createHazardTexture(): THREE.CanvasTexture {
  const width = 64;
  const height = 64;
  const { canvas, context } = createCanvas(width, height);
  context.fillStyle = '#d8a533';
  context.fillRect(0, 0, width, height);
  context.fillStyle = '#1a1e25';
  for (let x = -height; x < width + height; x += 24) {
    context.beginPath();
    context.moveTo(x, height);
    context.lineTo(x + 12, height);
    context.lineTo(x + 12 + height, 0);
    context.lineTo(x + height, 0);
    context.closePath();
    context.fill();
  }
  const texture = finalizeTexture(canvas);
  texture.wrapS = THREE.RepeatWrapping;
  texture.wrapT = THREE.RepeatWrapping;
  texture.repeat.set(1, 2);
  return texture;
}
