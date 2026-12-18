import { readFile } from 'node:fs/promises';

const root = new URL('../public/assets/', import.meta.url);
const glb = await readFile(new URL('sakura-low-poly.glb', root));
if (glb.toString('utf8', 0, 4) !== 'glTF') throw new Error('Invalid GLB magic');
if (glb.readUInt32LE(4) !== 2) throw new Error('Unsupported GLB version');
if (glb.readUInt32LE(8) !== glb.length) throw new Error('GLB length mismatch');
const jsonLength = glb.readUInt32LE(12);
const document = JSON.parse(glb.toString('utf8', 20, 20 + jsonLength));
let triangles = 0;
let vertices = 0;
for (const mesh of document.meshes || []) {
  for (const primitive of mesh.primitives) {
    if (primitive.mode !== undefined && primitive.mode !== 4) throw new Error('Non-triangle primitive');
    const vertexCount = document.accessors[primitive.attributes.POSITION].count;
    triangles += (primitive.indices === undefined
      ? vertexCount
      : document.accessors[primitive.indices].count) / 3;
    vertices += vertexCount;
    if (primitive.attributes.COLOR_0 === undefined) throw new Error('Missing vertex colors');
  }
}
if (triangles !== 5200) throw new Error(`GLB triangle count: ${triangles}`);
if ((document.materials || []).length !== 2) throw new Error('Expected two GLB materials');

const obj = await readFile(new URL('sakura-low-poly.obj', root), 'utf8');
const objTriangles = obj.split('\n').filter((line) => line.startsWith('f ')).length;
if (objTriangles !== 5200) throw new Error(`OBJ face count: ${objTriangles}`);
for (const name of ['Sakura_Wood', 'Sakura_Blossoms']) {
  if (!obj.includes(`usemtl ${name}`)) throw new Error(`Missing OBJ material ${name}`);
}
if (!obj.startsWith('mtllib sakura-low-poly.mtl\n')) throw new Error('Missing MTL reference');

console.log(JSON.stringify({ glbBytes: glb.length, glbTriangles: triangles, glbVertices: vertices,
  materials: document.materials.length, objTriangles, vertexColors: true }, null, 2));
