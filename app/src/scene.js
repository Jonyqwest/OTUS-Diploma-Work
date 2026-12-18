import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { GLTFLoader } from 'three/addons/loaders/GLTFLoader.js';
import { measureModel } from './tree.js';

window.__SCENE_READY__ = false;
window.__SCENE_ERROR__ = null;
const params = new URLSearchParams(location.search);
const CAPTURE_MODE = params.get('capture') === '1';
const CLEAN_VIEW = params.get('clean') === '1';
if (CLEAN_VIEW) document.body.classList.add('clean-view');
window.__CAPTURE_MODE__ = CAPTURE_MODE;

const BACKGROUND = new THREE.Color('#e7e2dc');
const viewport = document.getElementById('viewport');
const renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
renderer.setPixelRatio(Math.min(devicePixelRatio, 2));
renderer.setSize(innerWidth, innerHeight);
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
renderer.toneMapping = THREE.ACESFilmicToneMapping;
renderer.toneMappingExposure = 1.0;
viewport.appendChild(renderer.domElement);

const scene = new THREE.Scene();
scene.background = BACKGROUND;
scene.fog = new THREE.Fog(BACKGROUND, 25, 70);

const camera = new THREE.PerspectiveCamera(40, innerWidth / innerHeight, 0.05, 500);
const controls = new OrbitControls(camera, renderer.domElement);
controls.enableDamping = false;
controls.minDistance = 5;
controls.maxDistance = 35;
controls.maxPolarAngle = Math.PI * 0.49;
controls.enabled = !CAPTURE_MODE;

scene.add(new THREE.HemisphereLight(0xfff6f0, 0x615149, 1.8));
const sun = new THREE.DirectionalLight(0xfff4e8, 2.4);
sun.position.set(8, 15, 10);
sun.castShadow = true;
sun.shadow.mapSize.set(2048, 2048);
sun.shadow.camera.left = -11;
sun.shadow.camera.right = 11;
sun.shadow.camera.top = 12;
sun.shadow.camera.bottom = -8;
sun.shadow.camera.near = 1;
sun.shadow.camera.far = 42;
sun.shadow.bias = -0.0004;
scene.add(sun);
const fill = new THREE.DirectionalLight(0xcad9ff, 0.75);
fill.position.set(-10, 7, -8);
scene.add(fill);

const ground = new THREE.Mesh(
  new THREE.CircleGeometry(200, 80).rotateX(-Math.PI / 2),
  new THREE.MeshStandardMaterial({ color: 0xc9c1b8, roughness: 1 }),
);
ground.position.y = -0.025;
ground.receiveShadow = true;
scene.add(ground);

const distantGeometry = new THREE.DodecahedronGeometry(1, 0);
const distantMaterial = new THREE.MeshBasicMaterial({ color: BACKGROUND });
for (let i = 0; i < 16; i += 1) {
  const angle = (i / 16) * Math.PI * 2;
  const radius = 37 + (i % 5) * 4;
  const mass = new THREE.Mesh(distantGeometry, distantMaterial);
  mass.position.set(Math.cos(angle) * radius, 0.5, Math.sin(angle) * radius);
  mass.scale.set(5 + (i % 3), 1.1 + (i % 4) * 0.3, 4 + ((i + 1) % 3));
  mass.rotation.y = angle * 1.7;
  scene.add(mass);
}

let model = null;
let ready = false;
let captureState = null;
const target = new THREE.Vector3(0, 3.8, 0);
const initialDirection = new THREE.Vector3(0.64, 0.29, 0.72).normalize();
let viewDistance = 16;

function draw() {
  renderer.render(scene, camera);
}

function updateStats(stats) {
  document.getElementById('triangle-count').textContent = stats.triangles.toLocaleString('ru-RU');
  document.getElementById('mesh-count').textContent = String(stats.meshes);
  document.getElementById('vertex-count').textContent = stats.vertices.toLocaleString('ru-RU');
  window.__MODEL_STATS__ = stats;
}

function setCamera(direction, distance = viewDistance) {
  camera.position.copy(target).addScaledVector(direction.clone().normalize(), distance);
  camera.lookAt(target);
  controls.target.copy(target);
  controls.update();
}

function resetView() {
  setCamera(initialDirection);
  if (ready) draw();
}

window.__setView = (name = 'hero') => {
  const views = {
    hero: initialDirection,
    front: new THREE.Vector3(0, 0.18, 1),
    side: new THREE.Vector3(1, 0.18, 0),
    back: new THREE.Vector3(0, 0.18, -1),
    top: new THREE.Vector3(0.001, 1, 0.001),
  };
  setCamera(views[name] || initialDirection, name === 'top' ? viewDistance * 1.24 : viewDistance);
  if (ready) draw();
};

window.__setOrbit = (index = 0) => {
  const angle = (Number(index) / 8) * Math.PI * 2;
  setCamera(new THREE.Vector3(Math.sin(angle) * 0.86, 0.34, Math.cos(angle) * 0.86));
  if (ready) draw();
};
window.__getViewState = () => ({
  position: camera.position.toArray(),
  target: controls.target.toArray(),
});

document.getElementById('reset-view').addEventListener('click', resetView);
document.getElementById('toggle-wireframe').addEventListener('click', (event) => {
  if (!model) return;
  const enabled = event.currentTarget.getAttribute('aria-pressed') !== 'true';
  event.currentTarget.setAttribute('aria-pressed', String(enabled));
  model.traverse((object) => {
    if (object.isMesh) {
      const materials = Array.isArray(object.material) ? object.material : [object.material];
      materials.forEach((material) => { material.wireframe = enabled; });
    }
  });
  draw();
});

controls.addEventListener('change', () => {
  if (ready && !CAPTURE_MODE && !captureState) draw();
});

window.__seek = () => {
  if (!ready) throw new Error('Model is not loaded');
  window.__SCENE_READY__ = false;
  draw();
  window.__SCENE_READY__ = true;
};
window.__play = () => {};
window.__capture = () => {
  if (captureState) throw new Error('Capture already active');
  captureState = { enabled: controls.enabled };
  controls.enabled = false;
  window.__seek(0);
};
window.__restore = () => {
  if (!captureState) return;
  controls.enabled = captureState.enabled;
  captureState = null;
  draw();
};

addEventListener('resize', () => {
  camera.aspect = innerWidth / innerHeight;
  camera.updateProjectionMatrix();
  renderer.setSize(innerWidth, innerHeight);
  if (ready) draw();
});

async function startScene() {
  const loader = new GLTFLoader();
  const gltf = await loader.loadAsync('./assets/sakura-low-poly.glb');
  model = gltf.scene;
  model.name = 'Sakura_LowPoly_5200tris';
  model.traverse((object) => {
    if (!object.isMesh) return;
    object.castShadow = true;
    object.receiveShadow = true;
    const materials = Array.isArray(object.material) ? object.material : [object.material];
    materials.forEach((material) => {
      material.flatShading = true;
      material.needsUpdate = true;
    });
  });
  scene.add(model);

  const bounds = new THREE.Box3().setFromObject(model);
  const size = bounds.getSize(new THREE.Vector3());
  const center = bounds.getCenter(new THREE.Vector3());
  const compositionOffset = !CLEAN_VIEW && innerWidth > 700 ? 2.1 : 0;
  target.set(center.x - compositionOffset, size.y * 0.46, center.z);
  viewDistance = Math.max(size.x, size.y, size.z) * 1.72;
  camera.near = viewDistance / 1000;
  camera.far = Math.max(500, viewDistance * 20);
  camera.updateProjectionMatrix();
  if (params.has('orbit')) window.__setOrbit(Number(params.get('orbit')));
  else window.__setView(params.get('view') || 'hero');
  if (params.get('wireframe') === '1') {
    model.traverse((object) => {
      if (object.isMesh) object.material.wireframe = true;
    });
  }

  const stats = measureModel(model);
  if (stats.triangles !== 5200) throw new Error(`Unexpected model triangle count: ${stats.triangles}`);
  updateStats(stats);
  ready = true;
  draw();
  window.__SCENE_READY__ = true;
}

startScene().catch((error) => {
  window.__SCENE_READY__ = false;
  window.__SCENE_ERROR__ = String(error.stack || error);
});
