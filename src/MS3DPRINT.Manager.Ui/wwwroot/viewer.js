// 3D viewer: draws a mesh read by the C# loaders (MeshPacket) with three.js. Z is up, as in slicers.
import * as THREE from "./lib/three/three.module.min.js";
import { OrbitControls } from "./lib/three/OrbitControls.js";

const viewers = new WeakMap();

export function open(canvas, dark) {
    const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
    renderer.setPixelRatio(window.devicePixelRatio);
    const scene = new THREE.Scene();
    const camera = new THREE.PerspectiveCamera(35, 1, 0.1, 100000);
    camera.up.set(0, 0, 1);
    scene.add(new THREE.HemisphereLight(0xffffff, 0x404048, 1.6));
    const sun = new THREE.DirectionalLight(0xffffff, 1.4);
    scene.add(sun);
    const controls = new OrbitControls(camera, canvas);
    controls.enableDamping = true;
    renderer.localClippingEnabled = true;
    const state = { renderer, scene, camera, controls, sun, mesh: null, grid: null, dark, frame: 0, offset: new THREE.Vector3(),
        look: { color: 0xb8c2ff, wireframe: false, grid: true }, clip: null, picks: new THREE.Group(), markers: null, measuring: null, press: null, edges: null };
    scene.add(state.picks);
    // A click (not a drag) on the part adds a measure point while measuring.
    canvas.addEventListener("pointerdown", e => { state.press = { x: e.clientX, y: e.clientY }; });
    canvas.addEventListener("pointerup", e => {
        if (!state.measuring || !state.mesh || !state.press || Math.abs(e.clientX - state.press.x) + Math.abs(e.clientY - state.press.y) > 4 || e.button !== 0) return;
        const box = canvas.getBoundingClientRect();
        const ray = new THREE.Raycaster();
        ray.setFromCamera(new THREE.Vector2((e.clientX - box.left) / box.width * 2 - 1, -(e.clientY - box.top) / box.height * 2 + 1), camera);
        const hit = ray.intersectObject(state.mesh, false).find(h => !state.clip || state.clip.distanceToPoint(h.point) >= 0);
        if (!hit) return;
        addPick(state, hit.point);
        const p = hit.point.clone().sub(state.offset);
        state.measuring.invokeMethodAsync("Picked", p.x, p.y, p.z);
    });
    const resize = () => {
        const { clientWidth: w, clientHeight: h } = canvas;
        if (!w || !h) return;
        renderer.setSize(w, h, false);
        camera.aspect = w / h;
        camera.updateProjectionMatrix();
    };
    state.observer = new ResizeObserver(resize);
    state.observer.observe(canvas);
    const loop = () => {
        state.frame = requestAnimationFrame(loop);
        controls.update();
        sun.position.copy(camera.position);
        renderer.render(scene, camera);
    };
    resize();
    loop();
    viewers.set(canvas, state);
}

/// Loads the packet at url; returns the triangle count.
export async function show(canvas, url) {
    const state = viewers.get(canvas);
    const data = await (await fetch(url)).arrayBuffer();
    const head = new DataView(data, 0, 8);
    const vertices = head.getInt32(0, true), indices = head.getInt32(4, true);
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute("position", new THREE.BufferAttribute(new Float32Array(data, 8, vertices * 3), 3));
    geometry.setIndex(new THREE.BufferAttribute(new Uint32Array(data, 8 + vertices * 12, indices), 1));
    geometry.computeBoundingBox();
    const box = geometry.boundingBox;
    // Centred on the plate: middle in X/Y, resting on Z = 0.
    state.offset.set(-(box.min.x + box.max.x) / 2, -(box.min.y + box.max.y) / 2, -box.min.z);
    geometry.translate(state.offset.x, state.offset.y, state.offset.z);
    geometry.computeBoundingSphere();

    if (state.mesh) { state.scene.remove(state.mesh); state.mesh.geometry.dispose(); }
    if (state.grid) { state.scene.remove(state.grid); state.grid.geometry.dispose(); }
    const material = new THREE.MeshStandardMaterial({ color: state.look.color, roughness: 0.55, metalness: 0.05, flatShading: true, side: THREE.DoubleSide });
    state.mesh = new THREE.Mesh(geometry, material);
    state.scene.add(state.mesh);

    const radius = geometry.boundingSphere.radius || 1;
    const size = Math.ceil(radius * 3 / 10) * 10;
    state.grid = new THREE.GridHelper(size, size / 10, state.dark ? 0x3a3a42 : 0xc8c8cc, state.dark ? 0x222228 : 0xe2e2e4);
    state.grid.rotation.x = Math.PI / 2;
    state.scene.add(state.grid);
    clearPicks(state); setMarkers(state, []);
    state.clip = null;
    applyLook(state);

    const target = new THREE.Vector3(0, 0, (box.max.z - box.min.z) / 2);
    state.controls.target.copy(target);
    state.camera.position.copy(target).add(new THREE.Vector3(1, -1.4, 0.9).normalize().multiplyScalar(radius * 3.2));
    state.camera.near = radius / 100; state.camera.far = radius * 100;
    state.camera.updateProjectionMatrix();
    return indices / 3;
}

export function clear(canvas) {
    const state = viewers.get(canvas);
    if (state?.mesh) { state.scene.remove(state.mesh); state.mesh.geometry.dispose(); state.mesh = null; }
}

export function close(canvas) {
    const state = viewers.get(canvas);
    if (!state) return;
    cancelAnimationFrame(state.frame);
    state.observer.disconnect();
    state.controls.dispose();
    state.mesh?.geometry.dispose();
    state.renderer.dispose();
    viewers.delete(canvas);
}

function applyLook(state) {
    if (!state.mesh) return;
    state.mesh.material.color.set(state.look.color);
    state.mesh.material.wireframe = state.look.wireframe;
    state.mesh.material.clippingPlanes = state.clip ? [state.clip] : [];
    state.mesh.material.needsUpdate = true;
    if (state.grid) state.grid.visible = state.look.grid;
}

/// Colour (#RRGGBB), wireframe and floor grid.
export function look(canvas, color, wireframe, grid) {
    const state = viewers.get(canvas);
    if (!state) return;
    state.look = { color: new THREE.Color(color).getHex(), wireframe, grid };
    applyLook(state);
}

/// Cutting plane across an axis (0 X, 1 Y, 2 Z) at a share of the part's size; axis -1 removes it. flip shows the other side.
export function clip(canvas, axis, share, flip) {
    const state = viewers.get(canvas);
    if (!state?.mesh) return null;
    if (axis < 0) { state.clip = null; applyLook(state); return null; }
    const box = state.mesh.geometry.boundingBox;
    const min = [box.min.x, box.min.y, box.min.z][axis], max = [box.max.x, box.max.y, box.max.z][axis];
    const at = min + (max - min) * share;
    const normal = new THREE.Vector3(axis === 0 ? 1 : 0, axis === 1 ? 1 : 0, axis === 2 ? 1 : 0).multiplyScalar(flip ? 1 : -1);
    state.clip = new THREE.Plane(normal, flip ? -at : at);
    applyLook(state);
    return at - min;
}

/// Measuring on or off: clicks call page.Picked(x, y, z) in the model's own coordinates.
export function measure(canvas, page) {
    const state = viewers.get(canvas);
    if (state) state.measuring = page;
}

function addPick(state, point) {
    const radius = (state.mesh.geometry.boundingSphere.radius || 1) / 120;
    const dot = new THREE.Mesh(new THREE.SphereGeometry(radius, 12, 8), new THREE.MeshBasicMaterial({ color: 0xff8a3d, depthTest: false }));
    dot.position.copy(point);
    dot.renderOrder = 10;
    state.picks.add(dot);
    const dots = state.picks.children.filter(c => c.isMesh);
    if (dots.length % 2 === 0) {
        const line = new THREE.Line(new THREE.BufferGeometry().setFromPoints([dots[dots.length - 2].position, point]), new THREE.LineBasicMaterial({ color: 0xff8a3d, depthTest: false }));
        line.renderOrder = 10;
        state.picks.add(line);
    }
}

function clearPicks(state) {
    for (const child of [...state.picks.children]) { state.picks.remove(child); child.geometry.dispose(); child.material.dispose(); }
}

export function clearMeasures(canvas) {
    const state = viewers.get(canvas);
    if (state) clearPicks(state);
}

function setMarkers(state, flat) {
    if (state.markers) { state.scene.remove(state.markers); state.markers.geometry.dispose(); state.markers.material.dispose(); state.markers = null; }
    if (!flat.length || !state.mesh) return;
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute("position", new THREE.BufferAttribute(new Float32Array(flat), 3));
    geometry.translate(state.offset.x, state.offset.y, state.offset.z);
    state.markers = new THREE.Points(geometry, new THREE.PointsMaterial({ color: 0xff8a3d, size: 7, sizeAttenuation: false, depthTest: false }));
    state.markers.renderOrder = 9;
    state.scene.add(state.markers);
}

/// Orange points (thin walls…) at positions given in the model's own coordinates, as a flat x, y, z list.
export function markers(canvas, flat) {
    const state = viewers.get(canvas);
    if (state) setMarkers(state, flat);
}

/// Back to the framing of a newly opened model.
export function frame(canvas) {
    const state = viewers.get(canvas);
    if (!state?.mesh) return;
    const geometry = state.mesh.geometry, radius = geometry.boundingSphere.radius || 1, box = geometry.boundingBox;
    const target = new THREE.Vector3(0, 0, (box.max.z - box.min.z) / 2);
    state.controls.target.copy(target);
    state.camera.position.copy(target).add(new THREE.Vector3(1, -1.4, 0.9).normalize().multiplyScalar(radius * 3.2));
}

/// A second version of the model over the first, orange and see-through; shift moves it (centres aligned); null url removes it.
export async function compare(canvas, url, dx, dy, dz) {
    const state = viewers.get(canvas);
    if (!state) return;
    if (state.second) { state.scene.remove(state.second); state.second.geometry.dispose(); state.second.material.dispose(); state.second = null; }
    if (!url) return;
    const data = await (await fetch(url)).arrayBuffer();
    const head = new DataView(data, 0, 8);
    const vertices = head.getInt32(0, true), indices = head.getInt32(4, true);
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute("position", new THREE.BufferAttribute(new Float32Array(data, 8, vertices * 3), 3));
    geometry.setIndex(new THREE.BufferAttribute(new Uint32Array(data, 8 + vertices * 12, indices), 1));
    geometry.translate(state.offset.x + dx, state.offset.y + dy, state.offset.z + dz);
    state.second = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ color: 0xff8a3d, roughness: 0.6, transparent: true, opacity: 0.45, depthWrite: false, flatShading: true, side: THREE.DoubleSide }));
    state.scene.add(state.second);
}
