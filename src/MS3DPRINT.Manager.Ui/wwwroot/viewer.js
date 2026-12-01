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
    const state = { renderer, scene, camera, controls, sun, mesh: null, grid: null, dark, frame: 0 };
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
    geometry.translate(-(box.min.x + box.max.x) / 2, -(box.min.y + box.max.y) / 2, -box.min.z);
    geometry.computeBoundingSphere();

    if (state.mesh) { state.scene.remove(state.mesh); state.mesh.geometry.dispose(); }
    if (state.grid) { state.scene.remove(state.grid); state.grid.geometry.dispose(); }
    const material = new THREE.MeshStandardMaterial({ color: 0xb8c2ff, roughness: 0.55, metalness: 0.05, flatShading: true });
    state.mesh = new THREE.Mesh(geometry, material);
    state.scene.add(state.mesh);

    const radius = geometry.boundingSphere.radius || 1;
    const size = Math.ceil(radius * 3 / 10) * 10;
    state.grid = new THREE.GridHelper(size, size / 10, state.dark ? 0x3a3a42 : 0xc8c8cc, state.dark ? 0x222228 : 0xe2e2e4);
    state.grid.rotation.x = Math.PI / 2;
    state.scene.add(state.grid);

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
