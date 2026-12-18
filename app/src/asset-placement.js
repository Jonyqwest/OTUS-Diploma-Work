import { Box3, Group, Vector3 } from 'three';

// Measure the returned object after its own transforms, not its source metadata.
// Bounds reveal extents/grounding; they alone cannot identify a semantic front.
function worldBounds(root) {
  root.updateWorldMatrix(true, true);
  const bounds = new Box3().setFromObject(root);
  if (bounds.isEmpty() || ![...bounds.min, ...bounds.max].every(Number.isFinite)) {
    throw new Error('Asset has empty or non-finite world bounds');
  }
  return bounds;
}

export function inspectAsset(root) {
  const bounds = worldBounds(root);
  return {
    bounds: { min: bounds.min.toArray(), max: bounds.max.toArray(), size: bounds.getSize(new Vector3()).toArray() },
    position: root.position.toArray(), quaternion: root.quaternion.toArray(), scale: root.scale.toArray(),
    worldMatrix: root.matrixWorld.toArray(),
  };
}

// The returned group is ready to add to an identity/world scene. position is the
// desired world X/Z bounds center and floor Y. Units and yaw must be chosen from
// the measured object; this helper never infers or applies an up-axis correction.
export function placeAsset(root, { scale = 1, yaw = 0, position = [0, 0, 0] } = {}) {
  if (root.parent) throw new Error('Place a detached asset root or clone; do not flatten its hierarchy');
  if (!Number.isFinite(scale) || scale <= 0 || !Number.isFinite(yaw)
      || position.length !== 3 || !position.every(Number.isFinite)) {
    throw new Error('Placement requires positive uniform scale and finite yaw/position');
  }
  worldBounds(root); // validate before changing ownership
  const placement = new Group();
  placement.name = `${root.name || 'asset'}-placement`;
  placement.add(root); // leave the asset's local position/quaternion/scale intact
  placement.scale.setScalar(scale);
  placement.rotation.y = yaw;
  const bounds = worldBounds(placement);
  const center = bounds.getCenter(new Vector3());
  placement.position.set(position[0] - center.x, position[1] - bounds.min.y, position[2] - center.z);
  placement.updateWorldMatrix(true, true);
  return placement;
}
