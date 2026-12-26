import * as THREE from 'three';
import { TOUCH } from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import {
  SCALE,
  TYPE_COLOR_HEX,
  type Orientation,
  type Pallet,
  type RenderPlacement,
  type RequestData,
  type Size3,
  type Vec3Mm,
} from './types';
import { createBoxTexture, createPalletTexture } from './textures';
import { createWarehouseEnvironment, type WarehouseEnvironment } from './warehouse';

const PALLET_GAP_MM = 300;
const FALLBACK_TYPE_HEX = 0x8fa3bf;

const ORIENTATION_QUATERNIONS = new Map<Orientation, THREE.Quaternion>();

/**
 * Переводит строку ориентации (какая исходная ось W/D/H смотрит в мировые X/Z/Y)
 * в собственный поворот коробки. Отрицательный определитель исправляется знаком
 * оси Z, чтобы получить корректное вращение без отражения.
 */
function orientationQuaternion(orientation: Orientation): THREE.Quaternion {
  const cached = ORIENTATION_QUATERNIONS.get(orientation);
  if (cached) {
    return cached;
  }
  const sourceByLetter: Record<string, 'W' | 'D' | 'H'> = {
    W: 'W',
    D: 'D',
    H: 'H',
  };
  const worldByPosition = [
    new THREE.Vector3(1, 0, 0), // позиция 0 -> мировая ширина (X)
    new THREE.Vector3(0, 0, 1), // позиция 1 -> мировая глубина (Z)
    new THREE.Vector3(0, 1, 0), // позиция 2 -> мировая высота (Y)
  ];
  const mapped: Record<'W' | 'D' | 'H', THREE.Vector3> = {
    W: new THREE.Vector3(1, 0, 0),
    D: new THREE.Vector3(0, 0, 1),
    H: new THREE.Vector3(0, 1, 0),
  };
  for (let index = 0; index < 3; index += 1) {
    const letter = sourceByLetter[orientation[index] ?? ''];
    if (letter) {
      mapped[letter].copy(worldByPosition[index]);
    }
  }
  const localX = mapped.W;
  const localY = mapped.H;
  const localZ = mapped.D;
  const determinant = localX.dot(new THREE.Vector3().crossVectors(localY, localZ));
  if (determinant < 0) {
    localZ.negate();
  }
  const matrix = new THREE.Matrix4().makeBasis(localX, localY, localZ);
  const quaternion = new THREE.Quaternion().setFromRotationMatrix(matrix);
  ORIENTATION_QUATERNIONS.set(orientation, quaternion);
  return quaternion;
}

function createGhostArrowGeometry(): THREE.BufferGeometry {
  const shaftHalf = 0.16;
  const headHalf = 0.45;
  const neckY = 0.04;
  // Стрелка в плоскости XY (острие в +Y): древко — два треугольника, шляпка — один.
  const vertices = [
    -shaftHalf, -0.5, 0,
    shaftHalf, -0.5, 0,
    shaftHalf, neckY, 0,
    -shaftHalf, -0.5, 0,
    shaftHalf, neckY, 0,
    -shaftHalf, neckY, 0,
    -headHalf, neckY, 0,
    headHalf, neckY, 0,
    0, 0.5, 0,
  ];
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(vertices, 3));
  geometry.computeVertexNormals();
  return geometry;
}

type GhostArrowFace = 'px' | 'nx' | 'pz' | 'nz' | 'top';

interface GhostArrowMesh {
  mesh: THREE.Mesh;
  face: GhostArrowFace;
  slot: -1 | 0 | 1;
}

interface PalletVisual {
  pallet: Pallet;
  offsetX: number;
  offsetZ: number;
}

export interface PickedPoint {
  palletId: string;
  localX: number;
  localY: number;
  topZ: number;
  kind: 'box' | 'floor' | 'plane';
  itemId?: string;
}

export interface GhostPlacement {
  palletId: string;
  size: Size3;
  baseSize: Size3;
  orientation: Orientation;
  origin: Vec3Mm;
  valid: boolean;
  magnetized?: boolean;
}

export interface RenderHighlightStyle {
  ids: Set<string>;
  color: number;
  emissive: number;
  emissiveIntensity: number;
  edgeColor: number;
  edgeOpacity: number;
}

interface BoxVisual {
  mesh: THREE.Mesh;
  edges: THREE.LineSegments;
  material: THREE.MeshStandardMaterial;
  edgeMaterial: THREE.LineBasicMaterial;
  key: string;
  typeId: string;
}

export class PackingScene {
  private readonly container: HTMLElement;
  private readonly renderer: THREE.WebGLRenderer;
  private readonly scene: THREE.Scene;
  private readonly camera: THREE.PerspectiveCamera;
  private readonly controls: OrbitControls;
  private readonly layoutRoot = new THREE.Group();
  private readonly boxesRoot = new THREE.Group();
  private readonly ghostRoot = new THREE.Group();
  private readonly ghostMesh: THREE.Mesh;
  private readonly ghostArrowRoot = new THREE.Group();
  private readonly ghostArrowMaterial: THREE.MeshBasicMaterial;
  private readonly ghostArrowMeshes: GhostArrowMesh[] = [];
  private readonly ghostMaterial: THREE.MeshStandardMaterial;
  private readonly ghostEdgesMaterial: THREE.LineBasicMaterial;
  private readonly ghostTargetPosition = new THREE.Vector3();
  private readonly ghostTargetScale = new THREE.Vector3(1, 1, 1);
  private ghostArrowLayoutKey = '';
  private readonly clock = new THREE.Clock();
  private readonly raycaster = new THREE.Raycaster();
  private readonly pointerNdc = new THREE.Vector2();
  private readonly palletVisuals = new Map<string, PalletVisual>();
  private readonly typeHexes = new Map<string, number>();
  private readonly typeSizes = new Map<string, Size3>();
  private readonly boxVisuals = new Map<string, BoxVisual>();
  private readonly geometryCache = new Map<string, THREE.BoxGeometry>();
  private readonly edgeGeometryCache = new Map<string, THREE.EdgesGeometry>();
  private readonly boxTextures = new Map<string, THREE.CanvasTexture>();
  private readonly palletTexture: THREE.CanvasTexture;
  private readonly warehouse: WarehouseEnvironment;
  private basePickables: THREE.Mesh[] = [];
  private pickables: THREE.Mesh[] = [];
  private request: RequestData | null = null;
  private activePalletId: string | null = null;
  private deleteHoverItemId: string | null = null;
  private ghostValid = true;
  private reducedMotion = false;
  private panBounds = { minX: -2, maxX: 2, minZ: -2, maxZ: 2 };
  private readonly resizeObserver: ResizeObserver;

  constructor(container: HTMLElement) {
    this.container = container;
    // Three.js r181 masks context creation failures with a TypeError; create the WebGL2 context
    // explicitly to show a clear message when hardware acceleration/WebGL2 is unavailable.
    const canvas = document.createElement('canvas');
    const context =
      canvas.getContext('webgl2', { alpha: false, antialias: true }) ?? canvas.getContext('webgl2');
    if (!context) {
      throw new Error(
        'WebGL2 недоступен. Обновите драйверы видеокарты или включите аппаратное ускорение.',
      );
    }
    this.renderer = new THREE.WebGLRenderer({
      canvas,
      context,
      antialias: true,
      alpha: false,
    });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    this.renderer.setClearColor(0x0c121b, 1);
    this.renderer.shadowMap.enabled = true;
    this.renderer.shadowMap.type = THREE.PCFSoftShadowMap;
    this.renderer.shadowMap.autoUpdate = false;
    this.renderer.toneMapping = THREE.ACESFilmicToneMapping;
    this.renderer.toneMappingExposure = 1.14;
    this.renderer.domElement.className = 'scene-canvas';
    this.renderer.domElement.tabIndex = -1;
    this.renderer.domElement.setAttribute('aria-label', '3D-сцена укладки коробок');
    this.container.appendChild(this.renderer.domElement);
    const maxAnisotropy = Math.min(4, this.renderer.capabilities.getMaxAnisotropy());

    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x0c121b);
    this.scene.fog = new THREE.Fog(0x0c121b, 10, 29);

    this.camera = new THREE.PerspectiveCamera(45, 1, 0.05, 100);
    this.camera.position.set(1.8, 1.9, 3.4);

    const hemi = new THREE.HemisphereLight(0xdce9ff, 0x1c1918, 1.12);
    this.scene.add(hemi);
    const key = new THREE.DirectionalLight(0xfff1dc, 2.25);
    key.position.set(5.5, 9, 6.5);
    key.castShadow = true;
    key.shadow.mapSize.set(1024, 1024);
    key.shadow.camera.left = -7.5;
    key.shadow.camera.right = 7.5;
    key.shadow.camera.top = 7.5;
    key.shadow.camera.bottom = -7.5;
    key.shadow.camera.near = 1;
    key.shadow.camera.far = 30;
    key.shadow.bias = -0.0004;
    key.shadow.normalBias = 0.025;
    key.target.position.set(0, 0.4, 0);
    this.scene.add(key);
    this.scene.add(key.target);
    const fill = new THREE.DirectionalLight(0x8fb4ff, 0.62);
    fill.position.set(-5, 4, -4);
    this.scene.add(fill);
    const warmLeft = new THREE.PointLight(0xffc78a, 22, 18, 2);
    warmLeft.position.set(-4, 4.2, -3);
    this.scene.add(warmLeft);
    const warmRight = new THREE.PointLight(0xffc78a, 18, 16, 2);
    warmRight.position.set(4, 4.2, -4);
    this.scene.add(warmRight);

    this.warehouse = createWarehouseEnvironment(maxAnisotropy);
    this.scene.add(this.warehouse.root);
    this.palletTexture = createPalletTexture();
    this.palletTexture.anisotropy = maxAnisotropy;

    this.scene.add(this.layoutRoot);
    this.scene.add(this.boxesRoot);
    this.scene.add(this.ghostRoot);

    const ghostGeometry = new THREE.BoxGeometry(1, 1, 1);
    this.ghostMaterial = new THREE.MeshStandardMaterial({
      color: 0x4ade80,
      transparent: true,
      opacity: 0.45,
      roughness: 0.5,
      depthWrite: false,
    });
    this.ghostMesh = new THREE.Mesh(ghostGeometry, this.ghostMaterial);
    this.ghostRoot.add(this.ghostMesh);
    this.ghostEdgesMaterial = new THREE.LineBasicMaterial({
      color: 0xffffff,
      transparent: true,
      opacity: 0.9,
    });
    const ghostEdges = new THREE.LineSegments(
      new THREE.EdgesGeometry(ghostGeometry),
      this.ghostEdgesMaterial,
    );
    this.ghostMesh.add(ghostEdges);

    this.ghostArrowMaterial = new THREE.MeshBasicMaterial({
      color: 0xffffff,
      side: THREE.DoubleSide,
      transparent: true,
      opacity: 0.96,
      depthWrite: false,
    });
    const arrowGeometry = createGhostArrowGeometry();
    const arrowSpecs: Array<{ face: GhostArrowFace; slot: -1 | 0 | 1 }> = [
      { face: 'pz', slot: -1 },
      { face: 'pz', slot: 1 },
      { face: 'nz', slot: -1 },
      { face: 'nz', slot: 1 },
      { face: 'px', slot: -1 },
      { face: 'px', slot: 1 },
      { face: 'nx', slot: -1 },
      { face: 'nx', slot: 1 },
      { face: 'top', slot: 0 },
    ];
    for (const spec of arrowSpecs) {
      const mesh = new THREE.Mesh(arrowGeometry, this.ghostArrowMaterial);
      mesh.renderOrder = 2;
      mesh.visible = false;
      if (spec.face === 'pz') {
        mesh.rotation.set(0, 0, 0);
      } else if (spec.face === 'nz') {
        mesh.rotation.set(0, Math.PI, 0);
      } else if (spec.face === 'px') {
        mesh.rotation.set(0, Math.PI / 2, 0);
      } else if (spec.face === 'nx') {
        mesh.rotation.set(0, -Math.PI / 2, 0);
      } else {
        // Верхняя грань: стрелка смотрит в локальную -Z, как стрелки текстуры на верхней грани.
        mesh.rotation.set(-Math.PI / 2, 0, 0);
      }
      this.ghostArrowRoot.add(mesh);
      this.ghostArrowMeshes.push({ mesh, face: spec.face, slot: spec.slot });
    }
    this.ghostRoot.add(this.ghostArrowRoot);
    this.ghostRoot.visible = false;

    this.controls = new OrbitControls(this.camera, this.renderer.domElement);
    this.controls.enableDamping = true;
    this.controls.dampingFactor = 0.08;
    this.controls.minDistance = 0.8;
    this.controls.maxDistance = 18;
    this.controls.maxPolarAngle = Math.PI * 0.49;
    this.controls.target.set(0, 0.4, 0);
    // Right mouse button no longer pans; desktop panning uses WASD within bounded area.
    this.controls.mouseButtons.RIGHT = null;
    // Two-finger touch: standard pinch zoom + pan; one-finger camera rotation starts off-box.
    this.controls.touches.TWO = TOUCH.DOLLY_PAN;

    this.renderer.domElement.addEventListener('contextmenu', (event) => event.preventDefault());
    this.resizeObserver = new ResizeObserver(() => this.resize());
    this.resizeObserver.observe(container);
    this.resize();
    this.animate();
  }

  get canvas(): HTMLCanvasElement {
    return this.renderer.domElement;
  }

  setRequest(request: RequestData): void {
    this.request = request;
    this.clearLayout();
    this.typeHexes.clear();
    this.typeSizes.clear();
    request.itemTypes.forEach((type, index) => {
      this.typeHexes.set(type.id, TYPE_COLOR_HEX[index % TYPE_COLOR_HEX.length]);
      this.typeSizes.set(type.id, type.size);
    });

    this.activePalletId = request.pallets[0]?.id ?? null;
    const palletMaterial = new THREE.MeshStandardMaterial({
      map: this.palletTexture,
      roughness: 0.84,
      metalness: 0.04,
    });
    const totalWidthMm =
      request.pallets.reduce((sum, pallet) => sum + pallet.width, 0) +
      PALLET_GAP_MM * Math.max(0, request.pallets.length - 1);
    let cursor = -totalWidthMm / 2;

    for (const pallet of request.pallets) {
      const offsetX = (cursor + pallet.width / 2) * SCALE;
      const offsetZ = 0;
      this.palletVisuals.set(pallet.id, { pallet, offsetX, offsetZ });
      cursor += pallet.width + PALLET_GAP_MM;

      const w = pallet.width * SCALE;
      const d = pallet.depth * SCALE;
      const h = pallet.maxHeight * SCALE;

      const base = new THREE.Mesh(new THREE.BoxGeometry(w, 0.04, d), palletMaterial);
      base.position.set(offsetX, -0.02, offsetZ);
      base.castShadow = true;
      base.receiveShadow = true;
      base.userData = { palletId: pallet.id, topZ: 0 };
      this.layoutRoot.add(base);
      this.basePickables.push(base);
      this.pickables.push(base);

      const frameGeometry = new THREE.BoxGeometry(w, h, d);
      const frame = new THREE.LineSegments(
        new THREE.EdgesGeometry(frameGeometry),
        new THREE.LineBasicMaterial({ color: 0x6f9bd1, transparent: true, opacity: 0.35 }),
      );
      frame.position.set(offsetX, h / 2, offsetZ);
      this.layoutRoot.add(frame);

      const label = this.createLabelSprite(pallet.id);
      label.position.set(offsetX, 0.12, offsetZ + d / 2 + 0.24);
      this.layoutRoot.add(label);
    }

    let minX = Infinity;
    let maxX = -Infinity;
    let minZ = Infinity;
    let maxZ = -Infinity;
    for (const visual of this.palletVisuals.values()) {
      const halfWidth = (visual.pallet.width * SCALE) / 2;
      const halfDepth = (visual.pallet.depth * SCALE) / 2;
      minX = Math.min(minX, visual.offsetX - halfWidth);
      maxX = Math.max(maxX, visual.offsetX + halfWidth);
      minZ = Math.min(minZ, visual.offsetZ - halfDepth);
      maxZ = Math.max(maxZ, visual.offsetZ + halfDepth);
    }
    const panMargin = 1.6;
    if (Number.isFinite(minX)) {
      this.panBounds = {
        minX: minX - panMargin,
        maxX: maxX + panMargin,
        minZ: minZ - panMargin,
        maxZ: maxZ + panMargin,
      };
    }

    this.fitCamera();
    this.renderer.shadowMap.needsUpdate = true;
  }

  /** Moves the camera and orbit target horizontally (forward/right in view space), clamped to bounds. */
  panCamera(forward: number, side: number): void {
    if (forward === 0 && side === 0) {
      return;
    }
    const forwardVector = new THREE.Vector3().subVectors(this.controls.target, this.camera.position);
    forwardVector.y = 0;
    if (forwardVector.lengthSq() < 1e-8) {
      return;
    }
    forwardVector.normalize();
    const rightVector = new THREE.Vector3()
      .crossVectors(forwardVector, this.camera.up)
      .normalize();
    const deltaX = forwardVector.x * forward + rightVector.x * side;
    const deltaZ = forwardVector.z * forward + rightVector.z * side;
    const target = this.controls.target;
    const nextX = THREE.MathUtils.clamp(target.x + deltaX, this.panBounds.minX, this.panBounds.maxX);
    const nextZ = THREE.MathUtils.clamp(target.z + deltaZ, this.panBounds.minZ, this.panBounds.maxZ);
    const appliedX = nextX - target.x;
    const appliedZ = nextZ - target.z;
    if (appliedX === 0 && appliedZ === 0) {
      return;
    }
    this.camera.position.x += appliedX;
    this.camera.position.z += appliedZ;
    target.x = nextX;
    target.z = nextZ;
    this.controls.update();
  }

  setReducedMotion(reduced: boolean): void {
    this.reducedMotion = reduced;
    this.warehouse.setReducedMotion(reduced);
  }

  /** Enables/disables single-finger camera rotation (disabled while dragging the item from a box). */
  setTouchOneFingerRotate(enabled: boolean): void {
    this.controls.touches.ONE = enabled ? TOUCH.ROTATE : null;
  }

  renderPlacements(placements: RenderPlacement[], highlight?: RenderHighlightStyle): void {
    this.deleteHoverItemId = null;
    let shadowsDirty = false;
    const desired = new Set<string>();
    for (const placement of placements) {
      if (!this.palletVisuals.has(placement.palletId)) {
        continue;
      }

      desired.add(placement.itemId);
      const size = placement.size;
      const key =
        `${placement.palletId}|${placement.typeId}|${placement.orientation}|` +
        `${size.width}x${size.depth}x${size.height}|` +
        `${placement.origin.x},${placement.origin.y},${placement.origin.z}`;
      let visual = this.boxVisuals.get(placement.itemId);
      if (visual && visual.key !== key) {
        this.removeBoxVisual(placement.itemId);
        visual = undefined;
        shadowsDirty = true;
      }

      if (!visual) {
        visual = this.createBoxVisual(placement, key);
        this.boxVisuals.set(placement.itemId, visual);
        this.boxesRoot.add(visual.mesh);
        this.boxesRoot.add(visual.edges);
        shadowsDirty = true;
      }

      const highlighted = highlight?.ids.has(placement.itemId) ?? false;
      if (highlighted && highlight) {
        visual.material.color.set(highlight.color);
        visual.material.emissive.set(highlight.emissive);
        visual.material.emissiveIntensity = highlight.emissiveIntensity;
        visual.edgeMaterial.color.set(highlight.edgeColor);
        visual.edgeMaterial.opacity = highlight.edgeOpacity;
      } else {
        this.applyBaseStyle(visual);
      }
    }

    for (const itemId of [...this.boxVisuals.keys()]) {
      if (!desired.has(itemId)) {
        this.removeBoxVisual(itemId);
        shadowsDirty = true;
      }
    }

    this.pickables = [...this.basePickables];
    for (const visual of this.boxVisuals.values()) {
      this.pickables.push(visual.mesh);
    }
    if (shadowsDirty) {
      this.renderer.shadowMap.needsUpdate = true;
    }
  }

  private boxTextureFor(typeId: string): THREE.CanvasTexture {
    let texture = this.boxTextures.get(typeId);
    if (!texture) {
      const colorHex = this.typeHexes.get(typeId) ?? FALLBACK_TYPE_HEX;
      texture = createBoxTexture(typeId, colorHex);
      texture.anisotropy = Math.min(4, this.renderer.capabilities.getMaxAnisotropy());
      this.boxTextures.set(typeId, texture);
    }
    return texture;
  }

  private createBoxVisual(placement: RenderPlacement, key: string): BoxVisual {
    const size = placement.size;
    const baseSize = this.typeSizes.get(placement.typeId) ?? size;
    const geometryKey = `${baseSize.width}x${baseSize.depth}x${baseSize.height}`;
    let geometry = this.geometryCache.get(geometryKey);
    if (!geometry) {
      geometry = new THREE.BoxGeometry(
        Math.max(0.001, baseSize.width * SCALE - 0.002),
        Math.max(0.001, baseSize.height * SCALE - 0.002),
        Math.max(0.001, baseSize.depth * SCALE - 0.002),
      );
      this.geometryCache.set(geometryKey, geometry);
    }
    let edgeGeometry = this.edgeGeometryCache.get(geometryKey);
    if (!edgeGeometry) {
      edgeGeometry = new THREE.EdgesGeometry(geometry);
      this.edgeGeometryCache.set(geometryKey, edgeGeometry);
    }

    const material = new THREE.MeshStandardMaterial({
      map: this.boxTextureFor(placement.typeId),
      color: 0xffffff,
      roughness: 0.72,
      metalness: 0.03,
    });
    const mesh = new THREE.Mesh(geometry, material);
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    mesh.quaternion.copy(orientationQuaternion(placement.orientation));
    mesh.position.copy(this.toWorld(placement.palletId, size, placement.origin));
    mesh.userData = {
      palletId: placement.palletId,
      itemId: placement.itemId,
      topZ: placement.origin.z + size.height,
    };

    const edgeMaterial = new THREE.LineBasicMaterial({
      transparent: true,
    });
    const edges = new THREE.LineSegments(edgeGeometry, edgeMaterial);
    edges.quaternion.copy(mesh.quaternion);
    edges.position.copy(mesh.position);
    return { mesh, edges, material, edgeMaterial, key, typeId: placement.typeId };
  }

  private applyBaseStyle(visual: BoxVisual): void {
    visual.material.color.set(0xffffff);
    visual.material.emissive.set(0x000000);
    visual.material.emissiveIntensity = 0;
    visual.edgeMaterial.color.set(0x0b0d11);
    visual.edgeMaterial.opacity = 0.3;
  }

  setDeleteHover(itemId: string | null): void {
    if (this.deleteHoverItemId === itemId) {
      return;
    }
    const previous = this.deleteHoverItemId
      ? this.boxVisuals.get(this.deleteHoverItemId)
      : undefined;
    if (previous) {
      this.applyBaseStyle(previous);
    }
    this.deleteHoverItemId = itemId;
    const next = itemId ? this.boxVisuals.get(itemId) : undefined;
    if (next) {
      next.material.color.set(0xf87171);
      next.material.emissive.set(0xf87171);
      next.material.emissiveIntensity = 0.6;
      next.edgeMaterial.color.set(0xffe4e4);
      next.edgeMaterial.opacity = 0.9;
    }
  }

  private removeBoxVisual(itemId: string): void {
    const visual = this.boxVisuals.get(itemId);
    if (!visual) {
      return;
    }
    if (this.deleteHoverItemId === itemId) {
      this.deleteHoverItemId = null;
    }
    this.boxVisuals.delete(itemId);
    this.boxesRoot.remove(visual.mesh);
    this.boxesRoot.remove(visual.edges);
    visual.material.dispose();
    visual.edgeMaterial.dispose();
  }

  private updateGhostArrowLayout(baseSize: Size3, orientation: Orientation): void {
    const layoutKey =
      `${baseSize.width}x${baseSize.depth}x${baseSize.height}|${orientation}`;
    if (layoutKey === this.ghostArrowLayoutKey) {
      return;
    }
    this.ghostArrowLayoutKey = layoutKey;

    const bx = Math.max(0.001, baseSize.width * SCALE);
    const by = Math.max(0.001, baseSize.height * SCALE);
    const bz = Math.max(0.001, baseSize.depth * SCALE);
    const offset = 0.007;

    for (const arrow of this.ghostArrowMeshes) {
      const { mesh, face, slot } = arrow;
      mesh.visible = true;
      if (face === 'top') {
        const length = Math.max(0.045, Math.min(0.16, Math.min(bx, bz) * 0.42));
        mesh.scale.set(length * 0.56, length, 1);
        mesh.position.set(0, by / 2 + offset, 0);
        continue;
      }
      const faceWidth = face === 'px' || face === 'nx' ? bz : bx;
      const arrowHeight = Math.max(0.03, Math.min(0.12, Math.min(by * 0.28, faceWidth * 0.45)));
      const scaleX = arrowHeight * 0.58;
      const separation = Math.min(faceWidth * 0.22, arrowHeight * 0.68) * slot;
      mesh.scale.set(scaleX, arrowHeight, 1);
      if (face === 'pz') {
        mesh.position.set(separation, 0, bz / 2 + offset);
      } else if (face === 'nz') {
        mesh.position.set(separation, 0, -bz / 2 - offset);
      } else if (face === 'px') {
        mesh.position.set(bx / 2 + offset, 0, separation);
      } else {
        mesh.position.set(-bx / 2 - offset, 0, separation);
      }
    }

    const quaternion = orientationQuaternion(orientation);
    this.ghostArrowRoot.quaternion.copy(quaternion);
    this.ghostMesh.quaternion.copy(quaternion);
  }

  updateGhost(candidate: GhostPlacement | null): void {
    if (!candidate) {
      this.ghostRoot.visible = false;
      return;
    }

    const size = candidate.size;
    const baseSize = candidate.baseSize;
    this.ghostTargetScale.set(
      Math.max(0.001, baseSize.width * SCALE),
      Math.max(0.001, baseSize.height * SCALE),
      Math.max(0.001, baseSize.depth * SCALE),
    );
    this.ghostTargetPosition.copy(this.toWorld(candidate.palletId, size, candidate.origin));
    this.updateGhostArrowLayout(baseSize, candidate.orientation);
    this.ghostValid = candidate.valid;
    const magnetized = candidate.valid && candidate.magnetized === true;
    const mainColor = candidate.valid ? (magnetized ? 0xfacc15 : 0x4ade80) : 0xf87171;
    const edgeColor = candidate.valid ? (magnetized ? 0xfff3bf : 0xffffff) : 0xffd6d6;
    this.ghostMaterial.color.set(mainColor);
    this.ghostMaterial.emissive.set(mainColor);
    this.ghostMaterial.emissiveIntensity = magnetized ? 0.32 : 0.16;
    this.ghostMaterial.opacity = candidate.valid ? 0.42 : 0.34;
    this.ghostEdgesMaterial.color.set(edgeColor);
    this.ghostArrowMaterial.color.set(edgeColor);

    const wasVisible = this.ghostRoot.visible;
    if (!wasVisible) {
      this.ghostMesh.position.copy(this.ghostTargetPosition);
      this.ghostMesh.scale.copy(this.ghostTargetScale);
      this.ghostArrowRoot.position.copy(this.ghostTargetPosition);
    }
    this.ghostRoot.visible = true;
  }

  /** True when the pointer ray hits the visible ghost box (for touch drag/tap on the ghost itself). */
  hitsGhost(clientX: number, clientY: number): boolean {
    if (!this.ghostRoot.visible || !this.updateRay(clientX, clientY)) {
      return false;
    }
    this.ghostRoot.updateMatrixWorld(true);
    return this.raycaster.intersectObject(this.ghostMesh, false).length > 0;
  }

  pickOrPlane(clientX: number, clientY: number): PickedPoint | null {
    const request = this.request;
    if (!request || !this.updateRay(clientX, clientY)) {
      return null;
    }
    const hits = this.raycaster.intersectObjects(this.pickables, false);
    if (hits.length > 0) {
      const hit = hits[0];
      const palletId = hit.object.userData.palletId;
      if (typeof palletId !== 'string') {
        return null;
      }
      const visual = this.palletVisuals.get(palletId);
      if (!visual) {
        return null;
      }
      const rawTopZ = hit.object.userData.topZ;
      const topZ = typeof rawTopZ === 'number' ? rawTopZ : 0;
      const itemId = typeof hit.object.userData.itemId === 'string' ? hit.object.userData.itemId : undefined;
      const isBox = itemId !== undefined;
      this.activePalletId = palletId;
      return {
        palletId,
        localX: (hit.point.x - visual.offsetX) / SCALE + visual.pallet.width / 2,
        localY: (hit.point.z - visual.offsetZ) / SCALE + visual.pallet.depth / 2,
        topZ,
        kind: isBox ? 'box' : 'floor',
        itemId,
      };
    }

    const activePallet =
      (this.activePalletId ? this.palletVisuals.get(this.activePalletId)?.pallet : undefined) ??
      request.pallets[0];
    const visual = this.palletVisuals.get(activePallet.id);
    if (!visual) {
      return null;
    }
    const ray = this.raycaster.ray;
    if (ray.direction.y >= -0.0001) {
      return null;
    }
    const planeT = -ray.origin.y / ray.direction.y;
    if (planeT <= 0) {
      return null;
    }
    const point = ray.origin.clone().addScaledVector(ray.direction, planeT);
    return {
      palletId: activePallet.id,
      localX: (point.x - visual.offsetX) / SCALE + activePallet.width / 2,
      localY: (point.z - visual.offsetZ) / SCALE + activePallet.depth / 2,
      topZ: 0,
      kind: 'plane',
    };
  }

  private updateRay(clientX: number, clientY: number): boolean {
    if (!this.request || this.request.pallets.length === 0) {
      return false;
    }
    const rect = this.renderer.domElement.getBoundingClientRect();
    if (rect.width <= 0 || rect.height <= 0) {
      return false;
    }
    this.pointerNdc.x = ((clientX - rect.left) / rect.width) * 2 - 1;
    this.pointerNdc.y = -((clientY - rect.top) / rect.height) * 2 + 1;
    this.raycaster.setFromCamera(this.pointerNdc, this.camera);
    return true;
  }

  private toWorld(palletId: string, size: Size3, origin: Vec3Mm): THREE.Vector3 {
    const visual = this.palletVisuals.get(palletId);
    if (!visual) {
      return new THREE.Vector3();
    }
    return new THREE.Vector3(
      visual.offsetX + (origin.x + size.width / 2 - visual.pallet.width / 2) * SCALE,
      (origin.z + size.height / 2) * SCALE,
      visual.offsetZ + (origin.y + size.depth / 2 - visual.pallet.depth / 2) * SCALE,
    );
  }

  private fitCamera(): void {
    if (!this.request || this.request.pallets.length === 0) {
      return;
    }
    const pallets = this.request.pallets;
    const totalWidthMm =
      pallets.reduce((sum, pallet) => sum + pallet.width, 0) +
      PALLET_GAP_MM * Math.max(0, pallets.length - 1);
    const maxDepth = Math.max(...pallets.map((p) => p.depth));
    const maxHeight = Math.max(...pallets.map((p) => p.maxHeight));
    const width = totalWidthMm * SCALE;
    const depth = maxDepth * SCALE;
    const height = maxHeight * SCALE;
    const verticalFov = (this.camera.fov * Math.PI) / 180;
    const horizontalFov = 2 * Math.atan(Math.tan(verticalFov / 2) * Math.max(0.1, this.camera.aspect));
    const fitWidth = (width / 2) / Math.tan(horizontalFov / 2);
    const fitHeight = (Math.max(height, depth * 0.65) / 2) / Math.tan(verticalFov / 2);
    const distance = Math.max(fitWidth, fitHeight) * 1.42 + depth * 0.65;
    this.camera.position.set(distance * 0.38, Math.max(0.55, height * 0.72) + distance * 0.28, distance * 0.82);
    this.controls.target.set(0, Math.max(0.25, height * 0.3), 0);
    this.controls.update();
  }

  private createLabelSprite(text: string): THREE.Sprite {
    const canvas = document.createElement('canvas');
    canvas.width = 256;
    canvas.height = 64;
    const context = canvas.getContext('2d');
    if (context) {
      context.fillStyle = 'rgba(15, 20, 28, 0.78)';
      context.beginPath();
      context.roundRect(4, 8, 248, 48, 12);
      context.fill();
      context.font = '600 30px system-ui, sans-serif';
      context.textAlign = 'center';
      context.textBaseline = 'middle';
      context.fillStyle = '#dce8f8';
      context.fillText(text, 128, 33);
    }
    const texture = new THREE.CanvasTexture(canvas);
    texture.colorSpace = THREE.SRGBColorSpace;
    const sprite = new THREE.Sprite(
      new THREE.SpriteMaterial({ map: texture, transparent: true, depthWrite: false }),
    );
    sprite.scale.set(0.46, 0.115, 1);
    return sprite;
  }

  private clearLayout(): void {
    for (const child of [...this.layoutRoot.children]) {
      this.disposeObject(child);
      this.layoutRoot.remove(child);
    }
    this.clearBoxes();
    for (const texture of this.boxTextures.values()) {
      texture.dispose();
    }
    this.boxTextures.clear();
    for (const geometry of this.geometryCache.values()) {
      geometry.dispose();
    }
    for (const edgeGeometry of this.edgeGeometryCache.values()) {
      edgeGeometry.dispose();
    }
    this.geometryCache.clear();
    this.edgeGeometryCache.clear();
    this.palletVisuals.clear();
    this.activePalletId = null;
    this.deleteHoverItemId = null;
    this.basePickables = [];
    this.pickables = [];
    this.updateGhost(null);
  }

  private clearBoxes(): void {
    for (const itemId of [...this.boxVisuals.keys()]) {
      this.removeBoxVisual(itemId);
    }
  }

  private disposeObject(object: THREE.Object3D): void {
    object.traverse((child) => {
      const mesh = child as THREE.Mesh;
      if (mesh.geometry) {
        mesh.geometry.dispose();
      }
      const material = mesh.material;
      if (Array.isArray(material)) {
        material.forEach((item) => item.dispose());
      } else if (material) {
        material.dispose();
      }
    });
  }

  private resize(): void {
    const width = Math.max(1, this.container.clientWidth);
    const height = Math.max(1, this.container.clientHeight);
    this.renderer.setSize(width, height, false);
    this.camera.aspect = width / height;
    this.camera.updateProjectionMatrix();
  }

  private animate(): void {
    const delta = Math.min(0.05, this.clock.getDelta());
    const elapsed = this.clock.elapsedTime;
    this.controls.update();
    // Keep the orbit camera under the warehouse roof so the new roof never hides the pallets.
    const maxCameraY = 5.35;
    if (this.camera.position.y > maxCameraY) {
      const offset = this.camera.position.clone().sub(this.controls.target);
      const dy = offset.y;
      if (dy > 1e-4) {
        offset.multiplyScalar((maxCameraY - this.controls.target.y) / dy);
        this.camera.position.copy(this.controls.target).add(offset);
        this.camera.lookAt(this.controls.target);
      }
    }
    this.warehouse.update(delta);
    if (this.ghostRoot.visible) {
      const factor = 1 - Math.exp(-delta * 20);
      this.ghostMesh.position.lerp(this.ghostTargetPosition, factor);
      this.ghostMesh.scale.lerp(this.ghostTargetScale, factor);
      this.ghostArrowRoot.position.copy(this.ghostMesh.position);
      if (this.ghostValid && !this.reducedMotion) {
        this.ghostMaterial.opacity = 0.4 + 0.06 * Math.sin(elapsed * 5);
      }
    }
    this.renderer.render(this.scene, this.camera);
    requestAnimationFrame(() => this.animate());
  }
}
