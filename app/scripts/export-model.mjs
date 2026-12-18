import * as THREE from 'three';
import { GLTFExporter } from 'three/addons/exporters/GLTFExporter.js';
import { OBJExporter } from 'three/addons/exporters/OBJExporter.js';
import { mkdir, writeFile } from 'node:fs/promises';
import { generateSakura, measureModel } from '../src/tree.js';

class NodeFileReader {
  readAsArrayBuffer(blob) {
    blob.arrayBuffer().then((buffer) => {
      this.result = buffer;
      this.onloadend?.();
    });
  }
}
globalThis.FileReader = NodeFileReader;

const outputDir = new URL('../public/assets/', import.meta.url);
await mkdir(outputDir, { recursive: true });
const model = generateSakura();
const stats = measureModel(model);
if (stats.triangles !== 5200) throw new Error(`Expected 5200 triangles, got ${stats.triangles}`);

const glb = await new GLTFExporter().parseAsync(model, { binary: true, onlyVisible: true });
await writeFile(new URL('sakura-low-poly.glb', outputDir), Buffer.from(glb));

const obj = `mtllib sakura-low-poly.mtl\n${new OBJExporter().parse(model)}`;
await writeFile(new URL('sakura-low-poly.obj', outputDir), obj);
const mtl = `# Sakura low-poly base materials\nnewmtl Sakura_Wood\nKa 0.08 0.05 0.04\nKd 0.35 0.22 0.16\nKs 0.02 0.02 0.02\nNs 8\n\nnewmtl Sakura_Blossoms\nKa 0.12 0.04 0.08\nKd 0.91 0.42 0.64\nKs 0.01 0.01 0.01\nNs 5\n`;
await writeFile(new URL('sakura-low-poly.mtl', outputDir), mtl);

const bounds = new THREE.Box3().setFromObject(model);
const size = bounds.getSize(new THREE.Vector3());
const metadata = {
  name: 'Low Poly Sakura',
  ...stats,
  targetTriangles: 5200,
  dimensionsMetres: { x: size.x, y: size.y, z: size.z },
  upAxis: 'Y',
  generator: model.userData,
  files: {
    glb: 'sakura-low-poly.glb — two materials and per-face vertex colors',
    obj: 'sakura-low-poly.obj + sakura-low-poly.mtl — geometry, normals and two base materials',
  },
};
await writeFile(new URL('model-stats.json', outputDir), `${JSON.stringify(metadata, null, 2)}\n`);
console.log(JSON.stringify(metadata, null, 2));
