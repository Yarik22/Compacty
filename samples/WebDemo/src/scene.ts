import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import {
  SCALE,
  TYPE_COLOR_HEX,
  type Pallet,
  type RenderPlacement,
  type RequestData,
  type Size3,
  type Vec3Mm,
} from './types';

const PALLET_GAP_MM = 300;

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
}

export interface GhostPlacement {
  palletId: string;
  size: Size3;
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
  private readonly ghostMaterial: THREE.MeshStandardMaterial;
  private readonly ghostEdgesMaterial: THREE.LineBasicMaterial;
  private readonly ghostTargetPosition = new THREE.Vector3();
  private readonly ghostTargetScale = new THREE.Vector3(1, 1, 1);
  private readonly clock = new THREE.Clock();
  private readonly raycaster = new THREE.Raycaster();
  private readonly pointerNdc = new THREE.Vector2();
  private readonly palletVisuals = new Map<string, PalletVisual>();
  private readonly typeColors = new Map<string, THREE.Color>();
  private readonly boxVisuals = new Map<string, BoxVisual>();
  private readonly geometryCache = new Map<string, THREE.BoxGeometry>();
  private readonly edgeGeometryCache = new Map<string, THREE.EdgesGeometry>();
  private readonly fallbackColor = new THREE.Color(0x8fa3bf);
  private basePickables: THREE.Mesh[] = [];
  private pickables: THREE.Mesh[] = [];
  private request: RequestData | null = null;
  private activePalletId: string | null = null;
  private ghostValid = true;
  private readonly resizeObserver: ResizeObserver;

  constructor(container: HTMLElement) {
    this.container = container;
    this.renderer = new THREE.WebGLRenderer({ antialias: true, alpha: false });
    this.renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 2));
    this.renderer.setClearColor(0x10131a, 1);
    this.renderer.domElement.className = 'scene-canvas';
    this.container.appendChild(this.renderer.domElement);

    this.scene = new THREE.Scene();
    this.scene.background = new THREE.Color(0x10131a);

    this.camera = new THREE.PerspectiveCamera(45, 1, 0.05, 100);
    this.camera.position.set(1.8, 1.9, 3.4);

    const hemi = new THREE.HemisphereLight(0xffffff, 0x1b202b, 1.5);
    this.scene.add(hemi);
    const key = new THREE.DirectionalLight(0xffffff, 2.0);
    key.position.set(3, 6, 4);
    this.scene.add(key);
    const fill = new THREE.DirectionalLight(0x9fc2ff, 0.6);
    fill.position.set(-4, 2, -3);
    this.scene.add(fill);

    const ground = new THREE.Mesh(
      new THREE.PlaneGeometry(14, 14),
      new THREE.MeshStandardMaterial({ color: 0x171b23, roughness: 1 }),
    );
    ground.rotation.x = -Math.PI / 2;
    ground.position.y = -0.031;
    this.scene.add(ground);
    const grid = new THREE.GridHelper(10, 40, 0x2a3342, 0x1e2530);
    grid.position.y = -0.03;
    this.scene.add(grid);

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
    this.ghostRoot.visible = false;

    this.controls = new OrbitControls(this.camera, this.renderer.domElement);
    this.controls.enableDamping = true;
    this.controls.dampingFactor = 0.08;
    this.controls.minDistance = 0.8;
    this.controls.maxDistance = 18;
    this.controls.maxPolarAngle = Math.PI * 0.49;
    this.controls.target.set(0, 0.4, 0);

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
    this.typeColors.clear();
    request.itemTypes.forEach((type, index) => {
      this.typeColors.set(type.id, new THREE.Color(TYPE_COLOR_HEX[index % TYPE_COLOR_HEX.length]));
    });

    this.activePalletId = request.pallets[0]?.id ?? null;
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

      const base = new THREE.Mesh(
        new THREE.BoxGeometry(w, 0.04, d),
        new THREE.MeshStandardMaterial({ color: 0x7a5a3a, roughness: 0.9 }),
      );
      base.position.set(offsetX, -0.02, offsetZ);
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

    this.fitCamera();
  }

  renderPlacements(placements: RenderPlacement[], highlight?: RenderHighlightStyle): void {
    const desired = new Set<string>();
    for (const placement of placements) {
      if (!this.palletVisuals.has(placement.palletId)) {
        continue;
      }

      desired.add(placement.itemId);
      const size = placement.size;
      const key =
        `${placement.palletId}|${placement.typeId}|${size.width}x${size.depth}x${size.height}|` +
        `${placement.origin.x},${placement.origin.y},${placement.origin.z}`;
      let visual = this.boxVisuals.get(placement.itemId);
      if (visual && visual.key !== key) {
        this.removeBoxVisual(placement.itemId);
        visual = undefined;
      }

      if (!visual) {
        visual = this.createBoxVisual(placement, key);
        this.boxVisuals.set(placement.itemId, visual);
        this.boxesRoot.add(visual.mesh);
        this.boxesRoot.add(visual.edges);
      }

      const highlighted = highlight?.ids.has(placement.itemId) ?? false;
      if (highlighted && highlight) {
        visual.material.color.set(highlight.color);
        visual.material.emissive.set(highlight.emissive);
        visual.material.emissiveIntensity = highlight.emissiveIntensity;
        visual.edgeMaterial.color.set(highlight.edgeColor);
        visual.edgeMaterial.opacity = highlight.edgeOpacity;
      } else {
        visual.material.color.copy(this.typeColors.get(placement.typeId) ?? this.fallbackColor);
        visual.material.emissive.set(0x000000);
        visual.material.emissiveIntensity = 0;
        visual.edgeMaterial.color.set(0x0b0d11);
        visual.edgeMaterial.opacity = 0.35;
      }
    }

    for (const itemId of [...this.boxVisuals.keys()]) {
      if (!desired.has(itemId)) {
        this.removeBoxVisual(itemId);
      }
    }

    this.pickables = [...this.basePickables];
    for (const visual of this.boxVisuals.values()) {
      this.pickables.push(visual.mesh);
    }
  }

  private createBoxVisual(placement: RenderPlacement, key: string): BoxVisual {
    const size = placement.size;
    const geometryKey = `${size.width}x${size.depth}x${size.height}`;
    let geometry = this.geometryCache.get(geometryKey);
    if (!geometry) {
      geometry = new THREE.BoxGeometry(
        Math.max(0.001, size.width * SCALE - 0.002),
        Math.max(0.001, size.height * SCALE - 0.002),
        Math.max(0.001, size.depth * SCALE - 0.002),
      );
      this.geometryCache.set(geometryKey, geometry);
    }
    let edgeGeometry = this.edgeGeometryCache.get(geometryKey);
    if (!edgeGeometry) {
      edgeGeometry = new THREE.EdgesGeometry(geometry);
      this.edgeGeometryCache.set(geometryKey, edgeGeometry);
    }

    const material = new THREE.MeshStandardMaterial({
      roughness: 0.5,
      metalness: 0.04,
    });
    const mesh = new THREE.Mesh(geometry, material);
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
    edges.position.copy(mesh.position);
    return { mesh, edges, material, edgeMaterial, key };
  }

  private removeBoxVisual(itemId: string): void {
    const visual = this.boxVisuals.get(itemId);
    if (!visual) {
      return;
    }
    this.boxVisuals.delete(itemId);
    this.boxesRoot.remove(visual.mesh);
    this.boxesRoot.remove(visual.edges);
    visual.material.dispose();
    visual.edgeMaterial.dispose();
  }

  updateGhost(candidate: GhostPlacement | null): void {
    if (!candidate) {
      this.ghostRoot.visible = false;
      return;
    }

    const size = candidate.size;
    this.ghostTargetScale.set(
      Math.max(0.001, size.width * SCALE),
      Math.max(0.001, size.height * SCALE),
      Math.max(0.001, size.depth * SCALE),
    );
    this.ghostTargetPosition.copy(this.toWorld(candidate.palletId, size, candidate.origin));
    this.ghostValid = candidate.valid;
    const magnetized = candidate.valid && candidate.magnetized === true;
    const mainColor = candidate.valid ? (magnetized ? 0xfacc15 : 0x4ade80) : 0xf87171;
    this.ghostMaterial.color.set(mainColor);
    this.ghostMaterial.emissive.set(mainColor);
    this.ghostMaterial.emissiveIntensity = magnetized ? 0.32 : 0.16;
    this.ghostMaterial.opacity = candidate.valid ? 0.42 : 0.34;
    this.ghostEdgesMaterial.color.set(
      candidate.valid ? (magnetized ? 0xfff3bf : 0xffffff) : 0xffd6d6,
    );

    const wasVisible = this.ghostRoot.visible;
    if (!wasVisible) {
      this.ghostMesh.position.copy(this.ghostTargetPosition);
      this.ghostMesh.scale.copy(this.ghostTargetScale);
    }
    this.ghostRoot.visible = true;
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
      const isBox = typeof hit.object.userData.itemId === 'string';
      this.activePalletId = palletId;
      return {
        palletId,
        localX: (hit.point.x - visual.offsetX) / SCALE + visual.pallet.width / 2,
        localY: (hit.point.z - visual.offsetZ) / SCALE + visual.pallet.depth / 2,
        topZ,
        kind: isBox ? 'box' : 'floor',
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
    if (this.ghostRoot.visible) {
      const factor = 1 - Math.exp(-delta * 20);
      this.ghostMesh.position.lerp(this.ghostTargetPosition, factor);
      this.ghostMesh.scale.lerp(this.ghostTargetScale, factor);
      if (this.ghostValid) {
        this.ghostMaterial.opacity = 0.4 + 0.06 * Math.sin(elapsed * 5);
      }
    }
    this.renderer.render(this.scene, this.camera);
    requestAnimationFrame(() => this.animate());
  }
}
