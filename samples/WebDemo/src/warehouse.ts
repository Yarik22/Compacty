import * as THREE from 'three';
import {
  createBeltTexture,
  createBoxTexture,
  createDockDoorTexture,
  createDustTexture,
  createFloorTexture,
  createFloorZoneTexture,
  createHazardTexture,
  createRoofTexture,
  createSignTexture,
  createWallTexture,
} from './textures';

export interface WarehouseEnvironment {
  root: THREE.Group;
  update(delta: number): void;
  setReducedMotion(reduced: boolean): void;
}

interface BoxInstance {
  size: [number, number, number];
  position: [number, number, number];
  color?: number;
}

interface ConveyorCarton {
  mesh: THREE.Mesh;
  offset: number;
  speed: number;
}

interface DockLight {
  material: THREE.MeshStandardMaterial;
  phase: number;
}

function configureTexture(
  texture: THREE.CanvasTexture,
  anisotropy: number,
  repeat?: [number, number],
): THREE.CanvasTexture {
  texture.anisotropy = anisotropy;
  if (repeat) {
    texture.wrapS = THREE.RepeatWrapping;
    texture.wrapT = THREE.RepeatWrapping;
    texture.repeat.set(repeat[0], repeat[1]);
  }
  return texture;
}

function smoothStep(value: number): number {
  const clamped = Math.max(0, Math.min(1, value));
  return clamped * clamped * (3 - 2 * clamped);
}

export function createWarehouseEnvironment(maxAnisotropy: number): WarehouseEnvironment {
  const anisotropy = Math.max(1, Math.min(4, maxAnisotropy || 1));
  const root = new THREE.Group();
  root.name = 'warehouse';

  const unitBox = new THREE.BoxGeometry(1, 1, 1);
  const dummy = new THREE.Object3D();

  function makeBox(
    parent: THREE.Object3D,
    size: [number, number, number],
    position: [number, number, number],
    material: THREE.Material,
    castShadow = false,
    receiveShadow = false,
  ): THREE.Mesh {
    const mesh = new THREE.Mesh(unitBox, material);
    mesh.scale.set(size[0], size[1], size[2]);
    mesh.position.set(position[0], position[1], position[2]);
    mesh.castShadow = castShadow;
    mesh.receiveShadow = receiveShadow;
    parent.add(mesh);
    return mesh;
  }

  function instancedBoxes(
    material: THREE.Material,
    items: BoxInstance[],
    castShadow = true,
    receiveShadow = true,
  ): THREE.InstancedMesh | null {
    if (items.length === 0) {
      return null;
    }
    const mesh = new THREE.InstancedMesh(unitBox, material, items.length);
    items.forEach((item, index) => {
      dummy.position.set(item.position[0], item.position[1], item.position[2]);
      dummy.rotation.set(0, 0, 0);
      dummy.scale.set(item.size[0], item.size[1], item.size[2]);
      dummy.updateMatrix();
      mesh.setMatrixAt(index, dummy.matrix);
      if (item.color !== undefined) {
        mesh.setColorAt(index, new THREE.Color(item.color));
      }
    });
    mesh.instanceMatrix.needsUpdate = true;
    if (mesh.instanceColor) {
      mesh.instanceColor.needsUpdate = true;
    }
    mesh.castShadow = castShadow;
    mesh.receiveShadow = receiveShadow;
    root.add(mesh);
    return mesh;
  }

  // Пол, разметка и стены ангара.
  const floor = new THREE.Mesh(
    new THREE.PlaneGeometry(30, 30),
    new THREE.MeshStandardMaterial({
      map: configureTexture(createFloorTexture(), anisotropy, [8, 8]),
      color: 0xffffff,
      roughness: 0.94,
      metalness: 0.04,
    }),
  );
  floor.rotation.x = -Math.PI / 2;
  floor.position.y = -0.04;
  floor.receiveShadow = true;
  root.add(floor);

  const zone = new THREE.Mesh(
    new THREE.PlaneGeometry(5.2, 2.9),
    new THREE.MeshBasicMaterial({
      map: configureTexture(createFloorZoneTexture(), anisotropy),
      transparent: true,
      opacity: 0.68,
      depthWrite: false,
    }),
  );
  zone.rotation.x = -Math.PI / 2;
  zone.position.y = -0.035;
  root.add(zone);

  const laneMaterial = new THREE.MeshBasicMaterial({
    color: 0xe4b23f,
    transparent: true,
    opacity: 0.2,
    depthWrite: false,
  });
  for (const laneZ of [-4.18, -5.58]) {
    const line = new THREE.Mesh(new THREE.PlaneGeometry(10.4, 0.07), laneMaterial);
    line.rotation.x = -Math.PI / 2;
    line.position.set(0, -0.035, laneZ);
    root.add(line);
  }

  const wallHeight = 6.44;
  const wallCenterY = -0.04 + wallHeight / 2;
  const wallMaterial = new THREE.MeshStandardMaterial({
    map: configureTexture(createWallTexture(), anisotropy, [8, 2]),
    roughness: 0.93,
    metalness: 0.06,
  });
  const wallGeometry = new THREE.PlaneGeometry(24, wallHeight);
  const wallSpecs: Array<{ position: [number, number, number]; rotationY: number }> = [
    { position: [0, wallCenterY, -12], rotationY: 0 },
    { position: [0, wallCenterY, 12], rotationY: Math.PI },
    { position: [-12, wallCenterY, 0], rotationY: Math.PI / 2 },
    { position: [12, wallCenterY, 0], rotationY: -Math.PI / 2 },
  ];
  for (const spec of wallSpecs) {
    const wall = new THREE.Mesh(wallGeometry, wallMaterial);
    wall.position.set(...spec.position);
    wall.rotation.y = spec.rotationY;
    root.add(wall);
  }

  const trimMaterial = new THREE.MeshStandardMaterial({
    color: 0x111a25,
    roughness: 0.82,
    metalness: 0.16,
  });
  makeBox(root, [24, 0.42, 0.13], [0, 0.17, -11.94], trimMaterial);
  makeBox(root, [24, 0.42, 0.13], [0, 0.17, 11.94], trimMaterial);
  makeBox(root, [0.13, 0.42, 24], [-11.94, 0.17, 0], trimMaterial);
  makeBox(root, [0.13, 0.42, 24], [11.94, 0.17, 0], trimMaterial);

  // Крыша ангара: двускатные панели профнастила, фермы, конёк и подвесные лампы.
  const roofHalfWidth = 12;
  const roofRise = 1.6;
  const roofLength = 24;
  const roofEaveY = -0.04 + wallHeight;
  const roofRidgeY = roofEaveY + roofRise;
  const roofSlope = Math.hypot(roofHalfWidth, roofRise);
  const roofAngle = Math.atan2(roofRise, roofHalfWidth);
  const roofMaterial = new THREE.MeshStandardMaterial({
    map: configureTexture(createRoofTexture(), anisotropy, [6, 6]),
    color: 0xd0dbe8,
    roughness: 0.7,
    metalness: 0.22,
    emissive: 0x182433,
    emissiveIntensity: 0.55,
  });
  const roofPanelGeometry = new THREE.BoxGeometry(roofSlope + 0.16, 0.12, roofLength + 0.2);
  const roofLeft = new THREE.Mesh(roofPanelGeometry, roofMaterial);
  roofLeft.position.set(-roofHalfWidth / 2, roofEaveY + roofRise / 2, 0);
  roofLeft.rotation.z = roofAngle;
  root.add(roofLeft);
  const roofRight = new THREE.Mesh(roofPanelGeometry, roofMaterial);
  roofRight.position.set(roofHalfWidth / 2, roofEaveY + roofRise / 2, 0);
  roofRight.rotation.z = -roofAngle;
  root.add(roofRight);

  const roofTrimMaterial = new THREE.MeshStandardMaterial({
    color: 0x1a2533,
    roughness: 0.62,
    metalness: 0.34,
  });
  makeBox(root, [0.34, 0.18, roofLength + 0.32], [0, roofRidgeY + 0.05, 0], roofTrimMaterial);
  makeBox(root, [0.22, 0.22, roofLength + 0.28], [-roofHalfWidth + 0.03, roofEaveY + 0.12, 0], roofTrimMaterial);
  makeBox(root, [0.22, 0.22, roofLength + 0.28], [roofHalfWidth - 0.03, roofEaveY + 0.12, 0], roofTrimMaterial);

  const gableShape = new THREE.Shape();
  gableShape.moveTo(-roofHalfWidth, roofEaveY);
  gableShape.lineTo(roofHalfWidth, roofEaveY);
  gableShape.lineTo(0, roofRidgeY);
  gableShape.closePath();
  const gableGeometry = new THREE.ShapeGeometry(gableShape);
  const gableMaterial = new THREE.MeshStandardMaterial({
    map: configureTexture(createWallTexture(), anisotropy, [4, 1.4]),
    color: 0xbcc7d5,
    roughness: 0.92,
    metalness: 0.05,
  });
  const backGable = new THREE.Mesh(gableGeometry, gableMaterial);
  backGable.position.z = -11.96;
  root.add(backGable);
  const frontGable = new THREE.Mesh(gableGeometry, gableMaterial);
  frontGable.position.z = 11.96;
  frontGable.rotation.y = Math.PI;
  root.add(frontGable);

  const trussMaterial = new THREE.MeshStandardMaterial({
    color: 0x2a3848,
    roughness: 0.58,
    metalness: 0.36,
  });
  const tieY = roofEaveY - 0.35;
  const kingHeight = roofRidgeY - tieY;
  const trussZ = [-10, -6, -2, 2, 6, 10];
  for (const z of trussZ) {
    makeBox(root, [roofLength - 0.2, 0.14, 0.16], [0, tieY, z], trussMaterial);
    makeBox(root, [0.14, kingHeight, 0.16], [0, tieY + kingHeight / 2, z], trussMaterial);
    for (const side of [-1, 1]) {
      const rafter = makeBox(
        root,
        [roofSlope - 0.12, 0.14, 0.16],
        [side * roofHalfWidth / 2, roofEaveY + roofRise / 2 - 0.13, z],
        trussMaterial,
      );
      rafter.rotation.z = side > 0 ? -roofAngle : roofAngle;
    }
  }
  for (const purlinX of [-8, -4, 0, 4, 8]) {
    const purlinY = roofEaveY + roofRise * (1 - Math.abs(purlinX) / roofHalfWidth) - 0.14;
    makeBox(root, [0.12, 0.12, roofLength], [purlinX, purlinY, 0], trussMaterial);
  }

  const lampShadeMaterial = new THREE.MeshStandardMaterial({
    color: 0x1c2734,
    roughness: 0.5,
    metalness: 0.46,
    side: THREE.DoubleSide,
  });
  const lampBulbMaterial = new THREE.MeshStandardMaterial({
    color: 0xffe4b8,
    emissive: 0xffc37a,
    emissiveIntensity: 1.35,
    roughness: 0.35,
  });
  const lampShadeGeometry = new THREE.CylinderGeometry(0.08, 0.3, 0.22, 12, 1, true);
  const lampBulbGeometry = new THREE.SphereGeometry(0.075, 10, 8);
  const lampPositions: Array<[number, number]> = [
    [-4.2, -4.2],
    [4.0, -4.0],
    [-4.0, 2.4],
    [4.0, 2.4],
  ];
  for (const [x, z] of lampPositions) {
    const lampY = roofEaveY - 1.55;
    makeBox(
      root,
      [0.028, roofEaveY - lampY, 0.028],
      [x, (roofEaveY + lampY) / 2, z],
      roofTrimMaterial,
    );
    const shade = new THREE.Mesh(lampShadeGeometry, lampShadeMaterial);
    shade.position.set(x, lampY - 0.04, z);
    root.add(shade);
    const bulb = new THREE.Mesh(lampBulbGeometry, lampBulbMaterial);
    bulb.position.set(x, lampY - 0.12, z);
    root.add(bulb);
  }

  // Доки на задней стене.
  const dockTexture = configureTexture(createDockDoorTexture(), anisotropy);
  const dockMaterial = new THREE.MeshStandardMaterial({
    map: dockTexture,
    roughness: 0.72,
    metalness: 0.2,
  });
  const dockFrameMaterial = new THREE.MeshStandardMaterial({
    color: 0x273240,
    roughness: 0.62,
    metalness: 0.36,
  });
  const hazardMaterial = new THREE.MeshStandardMaterial({
    map: configureTexture(createHazardTexture(), anisotropy),
    roughness: 0.68,
    metalness: 0.12,
  });
  const rubberMaterial = new THREE.MeshStandardMaterial({
    color: 0x11151c,
    roughness: 0.94,
    metalness: 0.02,
  });
  const plateMaterial = new THREE.MeshStandardMaterial({
    color: 0x323e4c,
    roughness: 0.58,
    metalness: 0.34,
  });
  const dockLights: DockLight[] = [];
  const dockDoorGeometry = new THREE.PlaneGeometry(2.8, 3.4);
  const dockLightGeometry = new THREE.SphereGeometry(0.075, 10, 8);

  function addDockDoor(x: number, statusColor: number, phase: number): void {
    const door = new THREE.Mesh(dockDoorGeometry, dockMaterial);
    door.position.set(x, 1.66, -11.94);
    root.add(door);

    makeBox(root, [3.16, 0.22, 0.2], [x, 3.47, -11.86], dockFrameMaterial);
    makeBox(root, [0.18, 3.56, 0.2], [x - 1.49, 1.74, -11.86], dockFrameMaterial);
    makeBox(root, [0.18, 3.56, 0.2], [x + 1.49, 1.74, -11.86], dockFrameMaterial);
    makeBox(root, [0.21, 0.72, 0.215], [x - 1.49, 0.32, -11.84], hazardMaterial);
    makeBox(root, [0.21, 0.72, 0.215], [x + 1.49, 0.32, -11.84], hazardMaterial);
    makeBox(root, [0.24, 0.52, 0.28], [x - 1.78, 0.24, -11.7], rubberMaterial);
    makeBox(root, [0.24, 0.52, 0.28], [x + 1.78, 0.24, -11.7], rubberMaterial);
    makeBox(root, [2.64, 0.014, 0.92], [x, -0.03, -11.52], plateMaterial, false, true);

    makeBox(root, [0.26, 0.17, 0.1], [x + 1.13, 3.79, -11.88], rubberMaterial);
    const lightMaterial = new THREE.MeshStandardMaterial({
      color: statusColor,
      emissive: statusColor,
      emissiveIntensity: 1.1,
      roughness: 0.35,
      metalness: 0.05,
    });
    const light = new THREE.Mesh(dockLightGeometry, lightMaterial);
    light.position.set(x + 1.13, 3.79, -11.8);
    root.add(light);
    dockLights.push({ material: lightMaterial, phase });
  }

  addDockDoor(-3.4, 0x4ade80, 0.4);
  addDockDoor(3.4, 0xfbbf24, 2.1);

  const sign = new THREE.Mesh(
    new THREE.PlaneGeometry(3.4, 0.86),
    new THREE.MeshBasicMaterial({
      map: configureTexture(createSignTexture(), anisotropy),
      transparent: true,
    }),
  );
  sign.position.set(0, 2.58, -11.92);
  root.add(sign);

  instancedBoxes(
    hazardMaterial,
    [-5.4, -1.6, 1.6, 5.4].map((x) => ({
      size: [0.16, 0.96, 0.16] as [number, number, number],
      position: [x, 0.44, -11.62] as [number, number, number],
    })),
    true,
    false,
  );

  // Стеллажи вдоль боковых стен.
  const uprightItems: BoxInstance[] = [];
  const beamItems: BoxInstance[] = [];
  const deckItems: BoxInstance[] = [];
  const stockItems: BoxInstance[] = [];
  const rackRandom = (() => {
    let state = 0x51a7c0de;
    return () => {
      state += 0x6d2b79f5;
      let value = Math.imul(state ^ (state >>> 15), 1 | state);
      value ^= value + Math.imul(value ^ (value >>> 7), 61 | value);
      return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
    };
  })();
  const stockPalette = [
    0xb68a61, 0x9b7353, 0xc19a6f, 0x7a8fa5, 0x7d946f, 0xa47c8f, 0xc4a052, 0x8f99a5,
  ];
  const rackDepth = 0.95;
  const rackHeight = 3.5;
  const bayLength = 2.4;
  const rackStartZ = -7.4;
  const rackLevels = [0.18, 1.34, 2.5];

  function addRack(xCenter: number): void {
    const bayCount = 3;
    for (let boundary = 0; boundary <= bayCount; boundary += 1) {
      const z = rackStartZ + boundary * bayLength;
      for (const offsetX of [-rackDepth / 2, rackDepth / 2]) {
        uprightItems.push({
          size: [0.075, rackHeight, 0.075],
          position: [xCenter + offsetX, -0.04 + rackHeight / 2, z],
        });
      }
    }
    for (let bay = 0; bay < bayCount; bay += 1) {
      const bayCenterZ = rackStartZ + (bay + 0.5) * bayLength;
      for (const level of rackLevels) {
        for (const offsetX of [-rackDepth / 2, rackDepth / 2]) {
          beamItems.push({
            size: [0.08, 0.11, bayLength - 0.18],
            position: [xCenter + offsetX, level, bayCenterZ],
          });
        }
        deckItems.push({
          size: [rackDepth - 0.12, 0.028, bayLength - 0.26],
          position: [xCenter, level + 0.069, bayCenterZ],
        });

        if (rackRandom() < 0.18) {
          continue;
        }
        const deckTop = level + 0.084;
        const hasPallet = rackRandom() > 0.3;
        const cartonBase = deckTop + (hasPallet ? 0.09 : 0);
        if (hasPallet) {
          stockItems.push({
            size: [rackDepth - 0.16, 0.085, bayLength - 0.38],
            position: [xCenter, deckTop + 0.0425, bayCenterZ],
            color: 0x6f5137,
          });
        }
        const maxStackHeight = level > 2 ? 0.68 : 1.0;
        for (const stackOffset of [-0.55, 0.55]) {
          if (rackRandom() < 0.2) {
            continue;
          }
          const stackCount = rackRandom() > 0.45 ? 2 : 1;
          const totalBudget = stackCount === 2 ? maxStackHeight : maxStackHeight * 0.7;
          const heights: number[] = [];
          if (stackCount === 2) {
            const first = 0.3 + rackRandom() * 0.16;
            const second = Math.min(0.3 + rackRandom() * 0.16, totalBudget - first);
            heights.push(first, Math.max(0.22, second));
          } else {
            heights.push(0.32 + rackRandom() * Math.min(0.22, totalBudget - 0.32));
          }
          let cursorY = cartonBase;
          for (const height of heights) {
            const width = 0.5 + rackRandom() * 0.2;
            const depth = 0.62 + rackRandom() * 0.18;
            stockItems.push({
              size: [width, height, depth],
              position: [
                xCenter + (rackRandom() - 0.5) * 0.08,
                cursorY + height / 2,
                bayCenterZ + stackOffset + (rackRandom() - 0.5) * 0.08,
              ],
              color: stockPalette[Math.floor(rackRandom() * stockPalette.length)],
            });
            cursorY += height;
          }
        }
      }
    }
  }

  addRack(-7.15);
  addRack(7.15);

  const uprightMaterial = new THREE.MeshStandardMaterial({
    color: 0x3c5a78,
    roughness: 0.58,
    metalness: 0.42,
  });
  const beamMaterial = new THREE.MeshStandardMaterial({
    color: 0xd17a2d,
    roughness: 0.56,
    metalness: 0.22,
  });
  const deckMaterial = new THREE.MeshStandardMaterial({
    color: 0x2a3441,
    roughness: 0.78,
    metalness: 0.22,
  });
  const stockMaterial = new THREE.MeshStandardMaterial({
    color: 0xffffff,
    roughness: 0.84,
    metalness: 0.02,
  });
  instancedBoxes(uprightMaterial, uprightItems);
  instancedBoxes(beamMaterial, beamItems);
  instancedBoxes(deckMaterial, deckItems);
  instancedBoxes(stockMaterial, stockItems);

  // Конвейер с движущимися коробками.
  const conveyorRoot = new THREE.Group();
  conveyorRoot.position.set(-2.4, 0, -7.65);
  root.add(conveyorRoot);
  const conveyorLength = 4.2;
  const beltTopY = 0.62;
  const beltTexture = configureTexture(createBeltTexture(), anisotropy, [8, 1]);
  const belt = makeBox(
    conveyorRoot,
    [conveyorLength, 0.04, 0.54],
    [0, beltTopY - 0.02, 0],
    new THREE.MeshStandardMaterial({
      map: beltTexture,
      roughness: 0.78,
      metalness: 0.08,
    }),
    false,
    true,
  );
  belt.name = 'conveyor-belt';

  const conveyorFrameMaterial = new THREE.MeshStandardMaterial({
    color: 0x344354,
    roughness: 0.56,
    metalness: 0.4,
  });
  const rollerMaterial = new THREE.MeshStandardMaterial({
    color: 0x677587,
    roughness: 0.42,
    metalness: 0.52,
  });
  makeBox(conveyorRoot, [conveyorLength + 0.12, 0.08, 0.06], [0, 0.58, 0.3], conveyorFrameMaterial);
  makeBox(conveyorRoot, [conveyorLength + 0.12, 0.08, 0.06], [0, 0.58, -0.3], conveyorFrameMaterial);
  for (const legX of [-1.82, 1.82]) {
    for (const legZ of [-0.27, 0.27]) {
      makeBox(conveyorRoot, [0.09, 0.62, 0.09], [legX, 0.27, legZ], conveyorFrameMaterial);
    }
  }
  for (const braceX of [-1.82, 1.82]) {
    makeBox(conveyorRoot, [0.07, 0.06, 0.58], [braceX, 0.12, 0], conveyorFrameMaterial);
  }
  const rollerGeometry = new THREE.CylinderGeometry(0.065, 0.065, 0.56, 10);
  for (const rollerX of [-conveyorLength / 2 - 0.02, conveyorLength / 2 + 0.02]) {
    const roller = new THREE.Mesh(rollerGeometry, rollerMaterial);
    roller.rotation.x = Math.PI / 2;
    roller.position.set(rollerX, beltTopY - 0.02, 0);
    conveyorRoot.add(roller);
  }

  const cartonMaterials = [0xb48a62, 0x9d7858, 0xc29b6d, 0x8d6f57].map(
    (color, index) =>
      new THREE.MeshStandardMaterial({
        map: configureTexture(createBoxTexture(`belt-carton-${index}`, color), anisotropy),
        roughness: 0.8,
        metalness: 0.02,
      }),
  );
  const cartonSpecs = [
    { width: 0.42, height: 0.34, depth: 0.4, material: 0, offset: 0.15, speed: 0.31 },
    { width: 0.36, height: 0.45, depth: 0.38, material: 1, offset: 1.1, speed: 0.28 },
    { width: 0.44, height: 0.3, depth: 0.4, material: 2, offset: 2.05, speed: 0.34 },
    { width: 0.34, height: 0.38, depth: 0.36, material: 3, offset: 3.0, speed: 0.29 },
    { width: 0.4, height: 0.36, depth: 0.38, material: 0, offset: 3.85, speed: 0.33 },
  ];
  const cartonSpan = conveyorLength - 0.12;
  const conveyorCartons: ConveyorCarton[] = cartonSpecs.map((spec) => {
    const mesh = new THREE.Mesh(unitBox, cartonMaterials[spec.material]);
    mesh.scale.set(spec.width, spec.height, spec.depth);
    mesh.position.set(
      -conveyorLength / 2 + 0.06 + (spec.offset % cartonSpan),
      beltTopY + spec.height / 2,
      0,
    );
    conveyorRoot.add(mesh);
    return { mesh, offset: spec.offset, speed: spec.speed };
  });

  // Низкополигональный погрузчик в проезде за паллетами.
  const forklift = new THREE.Group();
  forklift.name = 'forklift';
  root.add(forklift);
  const forkliftOrange = new THREE.MeshStandardMaterial({
    color: 0xdf9f2f,
    roughness: 0.52,
    metalness: 0.22,
  });
  const forkliftDark = new THREE.MeshStandardMaterial({
    color: 0x252c36,
    roughness: 0.65,
    metalness: 0.28,
  });
  const forkliftSteel = new THREE.MeshStandardMaterial({
    color: 0x8793a3,
    roughness: 0.42,
    metalness: 0.55,
  });
  const wheelMaterial = new THREE.MeshStandardMaterial({
    color: 0x12161d,
    roughness: 0.9,
    metalness: 0.05,
  });
  const beaconMaterial = new THREE.MeshStandardMaterial({
    color: 0xffb347,
    emissive: 0xff8a1f,
    emissiveIntensity: 1.0,
    roughness: 0.35,
    metalness: 0.05,
  });

  makeBox(forklift, [1.55, 0.16, 0.95], [-0.02, 0.2, 0], forkliftDark);
  makeBox(forklift, [1.25, 0.42, 0.88], [-0.08, 0.49, 0], forkliftOrange);
  makeBox(forklift, [0.32, 0.52, 0.9], [-0.72, 0.46, 0], forkliftDark);
  for (const postX of [-0.42, 0.3]) {
    for (const postZ of [-0.36, 0.36]) {
      makeBox(forklift, [0.055, 0.74, 0.055], [postX, 0.86, postZ], forkliftDark);
    }
  }
  makeBox(forklift, [0.86, 0.055, 0.82], [-0.06, 1.23, 0], forkliftDark);
  makeBox(forklift, [0.32, 0.12, 0.42], [-0.15, 0.73, 0], forkliftDark);
  makeBox(forklift, [0.1, 0.38, 0.42], [-0.33, 0.92, 0], forkliftDark);
  makeBox(forklift, [0.05, 0.32, 0.05], [0.13, 0.81, 0], forkliftDark);
  for (const railZ of [-0.23, 0.23]) {
    makeBox(forklift, [0.075, 1.62, 0.06], [0.58, 0.85, railZ], forkliftSteel);
  }
  makeBox(forklift, [0.07, 0.07, 0.52], [0.58, 1.65, 0], forkliftDark);
  makeBox(forklift, [0.07, 0.07, 0.52], [0.58, 0.62, 0], forkliftDark);
  makeBox(forklift, [0.06, 0.58, 0.56], [0.63, 0.34, 0], forkliftDark);
  for (const forkZ of [-0.19, 0.19]) {
    makeBox(forklift, [0.72, 0.05, 0.11], [0.98, 0.1, forkZ], forkliftSteel);
    makeBox(forklift, [0.06, 0.4, 0.11], [0.64, 0.3, forkZ], forkliftSteel);
  }
  const wheelGeometry = new THREE.CylinderGeometry(0.2, 0.2, 0.14, 10);
  for (const wheelX of [-0.48, 0.48]) {
    for (const wheelZ of [-0.47, 0.47]) {
      const wheel = new THREE.Mesh(wheelGeometry, wheelMaterial);
      wheel.rotation.x = Math.PI / 2;
      wheel.position.set(wheelX, 0.2, wheelZ);
      forklift.add(wheel);
    }
  }
  const beacon = new THREE.Mesh(
    new THREE.CylinderGeometry(0.055, 0.065, 0.08, 8),
    beaconMaterial,
  );
  beacon.position.set(-0.06, 1.3, 0);
  forklift.add(beacon);
  const forkliftShadow = new THREE.Mesh(
    new THREE.PlaneGeometry(1.9, 1.25),
    new THREE.MeshBasicMaterial({
      color: 0x000000,
      transparent: true,
      opacity: 0.3,
      depthWrite: false,
    }),
  );
  forkliftShadow.rotation.x = -Math.PI / 2;
  forkliftShadow.position.set(-0.05, 0.012, 0);
  forklift.add(forkliftShadow);
  forklift.scale.setScalar(0.88);
  forklift.position.set(-4.5, -0.04, -4.9);

  // Пыль в лучах света.
  const dustCount = 90;
  const dustPositions = new Float32Array(dustCount * 3);
  const dustBase = new Float32Array(dustCount * 3);
  const dustPhases = new Float32Array(dustCount);
  let dustSeed = 0xdd057123;
  const dustRandom = (): number => {
    dustSeed += 0x6d2b79f5;
    let value = Math.imul(dustSeed ^ (dustSeed >>> 15), 1 | dustSeed);
    value ^= value + Math.imul(value ^ (value >>> 7), 61 | value);
    return ((value ^ (value >>> 14)) >>> 0) / 4294967296;
  };
  for (let index = 0; index < dustCount; index += 1) {
    const baseX = -6 + dustRandom() * 12;
    const baseY = 0.4 + dustRandom() * 4.8;
    const baseZ = -7 + dustRandom() * 10;
    dustBase[index * 3] = baseX;
    dustBase[index * 3 + 1] = baseY;
    dustBase[index * 3 + 2] = baseZ;
    dustPositions[index * 3] = baseX;
    dustPositions[index * 3 + 1] = baseY;
    dustPositions[index * 3 + 2] = baseZ;
    dustPhases[index] = dustRandom() * Math.PI * 2;
  }
  const dustGeometry = new THREE.BufferGeometry();
  dustGeometry.setAttribute('position', new THREE.BufferAttribute(dustPositions, 3));
  const dust = new THREE.Points(
    dustGeometry,
    new THREE.PointsMaterial({
      map: configureTexture(createDustTexture(), anisotropy),
      color: 0xd6e6ff,
      size: 0.055,
      sizeAttenuation: true,
      transparent: true,
      opacity: 0.34,
      depthWrite: false,
    }),
  );
  dust.frustumCulled = false;
  root.add(dust);

  let motionTime = 0;
  let reducedMotion = false;

  function updateForklift(): void {
    const period = 18;
    const t = motionTime % period;
    const xMin = -4.5;
    const xMax = 4.5;
    let x = xMin;
    let yaw = 0;
    if (t < 7.5) {
      x = xMin + (xMax - xMin) * smoothStep(t / 7.5);
      yaw = 0;
    } else if (t < 9) {
      x = xMax;
      yaw = Math.PI * smoothStep((t - 7.5) / 1.5);
    } else if (t < 16.5) {
      x = xMax - (xMax - xMin) * smoothStep((t - 9) / 7.5);
      yaw = Math.PI;
    } else {
      x = xMin;
      yaw = Math.PI + Math.PI * smoothStep((t - 16.5) / 1.5);
    }
    forklift.position.x = x;
    forklift.rotation.y = yaw;
  }

  function updateDust(): void {
    const attribute = dustGeometry.getAttribute('position') as THREE.BufferAttribute;
    for (let index = 0; index < dustCount; index += 1) {
      const phase = dustPhases[index];
      const baseX = dustBase[index * 3];
      const baseY = dustBase[index * 3 + 1];
      const baseZ = dustBase[index * 3 + 2];
      attribute.setXYZ(
        index,
        baseX + Math.sin(motionTime * 0.1 + phase) * 0.45,
        0.2 + ((baseY - 0.2 + motionTime * 0.035) % 5.2),
        baseZ + Math.cos(motionTime * 0.08 + phase) * 0.4,
      );
    }
    attribute.needsUpdate = true;
  }

  function updateDockLights(): void {
    for (const light of dockLights) {
      light.material.emissiveIntensity =
        0.75 + 0.55 * (0.5 + 0.5 * Math.sin(motionTime * 1.8 + light.phase));
    }
    beaconMaterial.emissiveIntensity =
      0.7 + 1.25 * (Math.sin(motionTime * 7) > 0.2 ? 1 : 0.15);
  }

  return {
    root,
    update(delta: number): void {
      if (reducedMotion) {
        dust.visible = false;
        for (const light of dockLights) {
          light.material.emissiveIntensity = 1.0;
        }
        beaconMaterial.emissiveIntensity = 0.65;
        return;
      }
      motionTime += Math.min(delta, 0.1);
      beltTexture.offset.x = -((motionTime * 0.22) % 1);
      for (const carton of conveyorCartons) {
        const travel = (carton.offset + motionTime * carton.speed) % cartonSpan;
        carton.mesh.position.x = -conveyorLength / 2 + 0.06 + travel;
      }
      updateForklift();
      updateDust();
      updateDockLights();
    },
    setReducedMotion(reduced: boolean): void {
      reducedMotion = reduced;
      dust.visible = !reduced;
    },
  };
}
