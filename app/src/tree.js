import * as THREE from 'three';

export const TARGET_TRIANGLES = 5200;
export const TREE_SEED = 14122026;

function mulberry32(seed) {
  return function random() {
    let t = seed += 0x6d2b79f5;
    t = Math.imul(t ^ (t >>> 15), t | 1);
    t ^= t + Math.imul(t ^ (t >>> 7), t | 61);
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

class TriangleBuilder {
  constructor() {
    this.positions = [];
    this.colors = [];
    this.triangles = 0;
  }

  triangle(a, b, c, color) {
    for (const point of [a, b, c]) {
      this.positions.push(point.x, point.y, point.z);
      this.colors.push(color.r, color.g, color.b);
    }
    this.triangles += 1;
  }

  quad(a, b, c, d, color) {
    this.triangle(a, b, c, color);
    this.triangle(a, c, d, color);
  }

  mesh(name, material) {
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.Float32BufferAttribute(this.positions, 3));
    geometry.setAttribute('color', new THREE.Float32BufferAttribute(this.colors, 3));
    geometry.computeVertexNormals();
    geometry.computeBoundingBox();
    geometry.computeBoundingSphere();
    const mesh = new THREE.Mesh(geometry, material);
    mesh.name = name;
    mesh.castShadow = true;
    mesh.receiveShadow = true;
    return mesh;
  }
}

function pick(palette, random) {
  return palette[Math.floor(random() * palette.length)];
}

function addTube(builder, points, radii, sides, palette, random) {
  const rings = [];
  let previousNormal = null;

  for (let i = 0; i < points.length; i += 1) {
    const tangent = new THREE.Vector3();
    if (i === 0) tangent.subVectors(points[1], points[0]);
    else if (i === points.length - 1) tangent.subVectors(points[i], points[i - 1]);
    else tangent.subVectors(points[i + 1], points[i - 1]);
    tangent.normalize();

    let normal;
    if (previousNormal) {
      normal = previousNormal.clone().addScaledVector(tangent, -previousNormal.dot(tangent));
    } else {
      const reference = Math.abs(tangent.y) > 0.88
        ? new THREE.Vector3(1, 0, 0)
        : new THREE.Vector3(0, 1, 0);
      normal = new THREE.Vector3().crossVectors(tangent, reference);
    }
    if (normal.lengthSq() < 0.0001) normal.set(1, 0, 0);
    normal.normalize();
    const binormal = new THREE.Vector3().crossVectors(tangent, normal).normalize();
    previousNormal = normal;

    const ring = [];
    for (let j = 0; j < sides; j += 1) {
      const angle = (j / sides) * Math.PI * 2;
      const unevenRadius = radii[i] * (0.91 + random() * 0.18);
      const radial = normal.clone().multiplyScalar(Math.cos(angle))
        .addScaledVector(binormal, Math.sin(angle));
      ring.push(points[i].clone().addScaledVector(radial, unevenRadius));
    }
    rings.push(ring);
  }

  for (let i = 0; i < rings.length - 1; i += 1) {
    for (let j = 0; j < sides; j += 1) {
      const next = (j + 1) % sides;
      builder.quad(
        rings[i][j], rings[i][next], rings[i + 1][next], rings[i + 1][j],
        pick(palette, random),
      );
    }
  }

  for (let j = 0; j < sides; j += 1) {
    const next = (j + 1) % sides;
    builder.triangle(points[0], rings[0][next], rings[0][j], pick(palette, random));
    const last = rings.length - 1;
    builder.triangle(points[last], rings[last][j], rings[last][next], pick(palette, random));
  }
}

function curvedBranch(start, end, segments, bend, random) {
  const points = [];
  const delta = end.clone().sub(start);
  const horizontal = new THREE.Vector3(delta.x, 0, delta.z);
  const sideways = new THREE.Vector3(-horizontal.z, 0, horizontal.x).normalize();
  const bendAmount = bend * (random() - 0.5);

  for (let i = 0; i <= segments; i += 1) {
    const t = i / segments;
    const point = start.clone();
    point.x += delta.x * t;
    point.z += delta.z * t;
    point.y += delta.y * Math.sin(t * Math.PI * 0.5);
    point.addScaledVector(sideways, Math.sin(t * Math.PI) * bendAmount);
    points.push(point);
  }
  return points;
}

function addBlossomCluster(builder, cluster, baseGeometry, palette, random) {
  const positions = baseGeometry.getAttribute('position');
  const index = baseGeometry.getIndex();
  const faceCount = index ? index.count / 3 : positions.count / 3;
  const deformations = new Map();
  const rotation = new THREE.Euler(cluster.tiltX, cluster.rotationY, cluster.tiltZ);
  const quaternion = new THREE.Quaternion().setFromEuler(rotation);

  function transformedVertex(vertexIndex) {
    const source = new THREE.Vector3().fromBufferAttribute(positions, vertexIndex);
    const key = `${source.x.toFixed(5)}:${source.y.toFixed(5)}:${source.z.toFixed(5)}`;
    if (!deformations.has(key)) {
      deformations.set(key, new THREE.Vector3(
        0.88 + random() * 0.24,
        0.84 + random() * 0.32,
        0.88 + random() * 0.24,
      ));
    }
    const deformation = deformations.get(key);
    source.set(
      source.x * cluster.scale.x * deformation.x,
      source.y * cluster.scale.y * deformation.y,
      source.z * cluster.scale.z * deformation.z,
    );
    source.applyQuaternion(quaternion).add(cluster.center);
    return source;
  }

  for (let face = 0; face < faceCount; face += 1) {
    const ids = index
      ? [index.getX(face * 3), index.getX(face * 3 + 1), index.getX(face * 3 + 2)]
      : [face * 3, face * 3 + 1, face * 3 + 2];
    const [a, b, c] = ids.map(transformedVertex);
    const normal = new THREE.Vector3().crossVectors(
      b.clone().sub(a), c.clone().sub(a),
    ).normalize();
    let color = pick(palette, random);
    if (normal.y > 0.3 && random() > 0.42) color = palette[palette.length - 1];
    if (normal.y < -0.25 && random() > 0.35) color = palette[0];
    builder.triangle(a, b, c, color);
  }
}

function addPetalTriangle(builder, cluster, palette, random) {
  const theta = random() * Math.PI * 2;
  const y = 0.15 + random() * 0.8;
  const radial = Math.sqrt(1 - y * y);
  const direction = new THREE.Vector3(Math.cos(theta) * radial, y, Math.sin(theta) * radial);
  const rotation = new THREE.Quaternion().setFromEuler(
    new THREE.Euler(cluster.tiltX, cluster.rotationY, cluster.tiltZ),
  );
  const surface = new THREE.Vector3(
    direction.x * cluster.scale.x,
    direction.y * cluster.scale.y,
    direction.z * cluster.scale.z,
  ).applyQuaternion(rotation).add(cluster.center);
  const normal = new THREE.Vector3(
    direction.x / cluster.scale.x,
    direction.y / cluster.scale.y,
    direction.z / cluster.scale.z,
  ).normalize().applyQuaternion(rotation);
  const tangent = new THREE.Vector3().crossVectors(normal,
    Math.abs(normal.y) > 0.9 ? new THREE.Vector3(1, 0, 0) : new THREE.Vector3(0, 1, 0),
  ).normalize();
  const bitangent = new THREE.Vector3().crossVectors(normal, tangent).normalize();
  const size = 0.09 + random() * 0.13;
  surface.addScaledVector(normal, 0.025);
  const a = surface.clone().addScaledVector(tangent, size);
  const b = surface.clone().addScaledVector(tangent, -size * 0.65).addScaledVector(bitangent, size * 0.7);
  const c = surface.clone().addScaledVector(tangent, -size * 0.65).addScaledVector(bitangent, -size * 0.7);
  builder.triangle(a, b, c, palette[2 + Math.floor(random() * (palette.length - 2))]);
}

export function generateSakura() {
  const random = mulberry32(TREE_SEED);
  const wood = new TriangleBuilder();
  const foliage = new TriangleBuilder();
  const woodPalette = ['#403029', '#513a2f', '#654738', '#775643', '#89634b', '#967257']
    .map((value) => new THREE.Color(value));
  const blossomPalette = ['#b44f78', '#c96388', '#dc789c', '#e890ad', '#efa6bf', '#f4bacf', '#f8cedc']
    .map((value) => new THREE.Color(value));

  const trunkPoints = [
    new THREE.Vector3(0, 0.02, 0),
    new THREE.Vector3(0.05, 0.58, 0.03),
    new THREE.Vector3(-0.22, 1.28, 0.08),
    new THREE.Vector3(-0.32, 2.02, 0.16),
    new THREE.Vector3(-0.05, 2.77, 0.06),
    new THREE.Vector3(0.28, 3.48, -0.06),
    new THREE.Vector3(0.18, 4.18, 0.05),
    new THREE.Vector3(-0.12, 4.88, 0.12),
    new THREE.Vector3(-0.42, 5.53, 0.08),
    new THREE.Vector3(-0.20, 6.08, 0),
  ];
  addTube(wood, trunkPoints,
    [0.90, 0.79, 0.68, 0.58, 0.49, 0.40, 0.32, 0.25, 0.18, 0.08],
    10, woodPalette, random);

  for (let i = 0; i < 8; i += 1) {
    const angle = (i / 8) * Math.PI * 2 + (random() - 0.5) * 0.24;
    const direction = new THREE.Vector3(Math.cos(angle), 0, Math.sin(angle));
    const length = 1.65 + random() * 0.7;
    const points = [
      new THREE.Vector3(0, 0.42 + random() * 0.16, 0),
      direction.clone().multiplyScalar(0.60).setY(0.19),
      direction.clone().multiplyScalar(length * 0.68).setY(0.07),
      direction.clone().multiplyScalar(length).setY(0.025),
    ];
    points[2].x += (random() - 0.5) * 0.28;
    points[2].z += (random() - 0.5) * 0.28;
    addTube(wood, points, [0.34, 0.25, 0.12, 0.018], 5, woodPalette, random);
  }

  const clusters = [];
  const baseCluster = new THREE.IcosahedronGeometry(1, 1);

  for (let i = 0; i < 12; i += 1) {
    const tier = Math.floor(i / 4);
    const angle = i * 2.399963 + (random() - 0.5) * 0.25;
    const direction = new THREE.Vector3(Math.cos(angle), 0, Math.sin(angle));
    const start = trunkPoints[4 + tier * 2 + (i % 2)].clone();
    const length = [3.45, 2.95, 2.25][tier] * (0.91 + random() * 0.18);
    const end = start.clone().addScaledVector(direction, length);
    end.y = [4.25, 5.60, 6.82][tier] + (random() - 0.5) * 0.38;
    const major = curvedBranch(start, end, 4, 0.55, random);
    addTube(wood, major,
      [0.28 - tier * 0.035, 0.22 - tier * 0.025, 0.15, 0.085, 0.025],
      6, woodPalette, random);

    const clusterScale = [
      new THREE.Vector3(1.42, 0.43, 1.08),
      new THREE.Vector3(1.28, 0.39, 0.98),
      new THREE.Vector3(1.08, 0.35, 0.84),
    ][tier];
    clusters.push({
      center: end.clone().add(new THREE.Vector3(0, 0.15, 0)),
      scale: clusterScale.clone().multiplyScalar(0.92 + random() * 0.16),
      rotationY: random() * Math.PI,
      tiltX: (random() - 0.5) * 0.22,
      tiltZ: (random() - 0.5) * 0.18,
    });

    for (let j = 0; j < 2; j += 1) {
      const secondaryStart = major[2 + (j === 1 ? 1 : 0)].clone();
      const secondaryAngle = angle + (j === 0 ? -0.56 : 0.56) + (random() - 0.5) * 0.18;
      const secondaryDirection = new THREE.Vector3(Math.cos(secondaryAngle), 0, Math.sin(secondaryAngle));
      const secondaryEnd = secondaryStart.clone()
        .addScaledVector(secondaryDirection, length * (0.37 + random() * 0.10));
      secondaryEnd.y += 0.32 + random() * 0.38;
      const secondary = curvedBranch(secondaryStart, secondaryEnd, 3, 0.26, random);
      addTube(wood, secondary, [0.12, 0.085, 0.047, 0.014], 5, woodPalette, random);

      if (!((i === 10 || i === 11) && j === 1)) {
        clusters.push({
          center: secondaryEnd.clone().add(new THREE.Vector3(0, 0.10, 0)),
          scale: clusterScale.clone().multiplyScalar(0.68 + random() * 0.16),
          rotationY: random() * Math.PI,
          tiltX: (random() - 0.5) * 0.28,
          tiltZ: (random() - 0.5) * 0.24,
        });
      }
    }

    const twigStart = major[3].clone();
    const twigAngle = angle + (random() > 0.5 ? 1 : -1) * (0.85 + random() * 0.3);
    const twigEnd = twigStart.clone().add(new THREE.Vector3(
      Math.cos(twigAngle) * (0.65 + random() * 0.4),
      0.22 + random() * 0.35,
      Math.sin(twigAngle) * (0.65 + random() * 0.4),
    ));
    addTube(wood, curvedBranch(twigStart, twigEnd, 2, 0.15, random),
      [0.065, 0.035, 0.008], 3, woodPalette, random);
  }

  for (const cluster of clusters) {
    addBlossomCluster(foliage, cluster, baseCluster, blossomPalette, random);
  }
  baseCluster.dispose();

  const woodTriangles = wood.triangles;
  const clusterTriangles = foliage.triangles;
  const remaining = TARGET_TRIANGLES - woodTriangles - clusterTriangles;
  if (remaining < 0) throw new Error(`Triangle budget exceeded before petals: ${-remaining}`);
  for (let i = 0; i < remaining; i += 1) {
    addPetalTriangle(foliage, clusters[Math.floor(random() * clusters.length)], blossomPalette, random);
  }

  const woodMaterial = new THREE.MeshStandardMaterial({
    name: 'Sakura_Wood', vertexColors: true, flatShading: true,
    roughness: 0.96, metalness: 0,
  });
  const foliageMaterial = new THREE.MeshStandardMaterial({
    name: 'Sakura_Blossoms', vertexColors: true, flatShading: true,
    roughness: 0.88, metalness: 0, side: THREE.DoubleSide,
  });

  const group = new THREE.Group();
  group.name = 'Sakura_LowPoly_5200tris';
  group.add(wood.mesh(`Wood_${wood.triangles}tris`, woodMaterial));
  group.add(foliage.mesh(`Blossoms_${foliage.triangles}tris`, foliageMaterial));
  group.userData = {
    seed: TREE_SEED,
    triangles: wood.triangles + foliage.triangles,
    woodTriangles,
    blossomClusterTriangles: clusterTriangles,
    petalAccentTriangles: remaining,
    clusters: clusters.length,
  };
  group.updateMatrixWorld(true);
  return group;
}

export function measureModel(root) {
  let triangles = 0;
  let vertices = 0;
  let meshes = 0;
  root.traverse((object) => {
    if (!object.isMesh) return;
    meshes += 1;
    const geometry = object.geometry;
    vertices += geometry.getAttribute('position').count;
    triangles += (geometry.index ? geometry.index.count : geometry.getAttribute('position').count) / 3;
  });
  return { triangles, vertices, meshes };
}
