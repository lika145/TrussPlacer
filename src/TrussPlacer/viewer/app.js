import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';

const COLORS = {
  BottomChord: 0x4a90d9,
  TopChord: 0x1aa3a3,
  Vertical: 0xe8b84a,
  Diagonal: 0xe07a5f,
  Column: 0xc4b5fd
};

const KIND_LABELS = {
  BottomChord: 'Нижний пояс',
  TopChord: 'Верхний пояс',
  Vertical: 'Стойка',
  Diagonal: 'Раскос',
  Column: 'Колонна'
};

const MM_TO_M = 0.001;
const RADIUS = 0.045;

const canvas = document.getElementById('c');
const statusEl = document.getElementById('status');
const propsEl = document.getElementById('props');
const propId = document.getElementById('prop-id');
const propKind = document.getElementById('prop-kind');
const propFrame = document.getElementById('prop-frame');
const propLen = document.getElementById('prop-len');
const propFamily = document.getElementById('prop-family');
const propMsg = document.getElementById('prop-msg');
const btnApply = document.getElementById('btn-apply');
const btnClear = document.getElementById('btn-clear');

const renderer = new THREE.WebGLRenderer({ canvas, antialias: true, alpha: true });
renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
renderer.setClearColor(0x000000, 0);

const scene = new THREE.Scene();
const camera = new THREE.PerspectiveCamera(50, 1, 0.05, 800);
const controls = new OrbitControls(camera, canvas);
controls.enableDamping = true;
controls.dampingFactor = 0.06;

scene.add(new THREE.AmbientLight(0xffffff, 0.55));
const key = new THREE.DirectionalLight(0xffffff, 0.85);
key.position.set(4, 8, 6);
scene.add(key);
const fill = new THREE.DirectionalLight(0x88aacc, 0.35);
fill.position.set(-6, 2, -4);
scene.add(fill);

const rootGroup = new THREE.Group();
scene.add(rootGroup);

const grid = new THREE.GridHelper(60, 60, 0x2a3b55, 0x1a2740);
grid.position.y = -0.001;
scene.add(grid);

const raycaster = new THREE.Raycaster();
const pointer = new THREE.Vector2();

let lastJson = '';
let framed = false;
let lastFrameSig = '';
let sceneData = null;
let selectedId = null;
let meshById = new Map();
let pointerDown = null;

function setStatus(text) {
  statusEl.textContent = text;
}

function setPropMsg(text, ok = true) {
  propMsg.textContent = text || '';
  propMsg.style.color = ok ? '#9ad7c7' : '#f0a0a0';
}

function clearSceneMeshes() {
  while (rootGroup.children.length) {
    const obj = rootGroup.children.pop();
    obj.traverse?.((c) => {
      if (c.geometry) c.geometry.dispose();
      if (c.material) {
        if (Array.isArray(c.material)) c.material.forEach((m) => m.dispose());
        else c.material.dispose();
      }
    });
  }
  meshById.clear();
}

function cylinderBetween(a, b, color) {
  const dir = new THREE.Vector3().subVectors(b, a);
  const len = dir.length();
  if (len < 1e-6) return null;

  const geom = new THREE.CylinderGeometry(RADIUS, RADIUS, len, 10, 1, false);
  const mat = new THREE.MeshStandardMaterial({
    color,
    metalness: 0.35,
    roughness: 0.45
  });
  const mesh = new THREE.Mesh(geom, mat);
  mesh.position.copy(a).add(b).multiplyScalar(0.5);
  mesh.quaternion.setFromUnitVectors(new THREE.Vector3(0, 1, 0), dir.clone().normalize());
  return mesh;
}

function toVec(p) {
  return new THREE.Vector3(p.x * MM_TO_M, p.y * MM_TO_M, (p.z || 0) * MM_TO_M);
}

function frameCamera(box) {
  const size = new THREE.Vector3();
  const center = new THREE.Vector3();
  box.getSize(size);
  box.getCenter(center);
  const lookAt = new THREE.Vector3(0, Math.max(center.y, size.y * 0.45), 0);
  const maxDim = Math.max(size.x, size.y, size.z, 1);
  const dist = maxDim * 1.55;
  camera.near = Math.max(0.01, dist / 200);
  camera.far = dist * 50;
  camera.updateProjectionMatrix();
  camera.position.set(lookAt.x + dist * 0.85, lookAt.y + dist * 0.35, lookAt.z + dist * 0.95);
  controls.target.copy(lookAt);
  controls.update();
  framed = true;
}

function normalizeElements(data) {
  if (Array.isArray(data.elements) && data.elements.length)
    return data.elements;

  return (data.members || []).map((m, i) => ({
    id: `f0-m${i}`,
    frameIndex: 0,
    kind: m.kind,
    role: 'truss',
    familyId: '',
    lengthMm: m.lengthMm,
    start: m.start,
    end: m.end
  }));
}

function familyListFor(el) {
  if (!sceneData?.families) return [];
  return el.kind === 'Column'
    ? (sceneData.families.columns || [])
    : (sceneData.families.framing || []);
}

function fillFamilySelect(el) {
  const list = familyListFor(el);
  propFamily.innerHTML = '';
  const empty = document.createElement('option');
  empty.value = '';
  empty.textContent = list.length ? '— по умолчанию роли —' : '— нет семейств (демо) —';
  propFamily.appendChild(empty);

  for (const f of list) {
    const opt = document.createElement('option');
    opt.value = f.id;
    opt.textContent = f.name;
    propFamily.appendChild(opt);
  }

  const def = sceneData?.defaults?.[el.kind] || '';
  const current = el.familyId || def || '';
  if ([...propFamily.options].some((o) => o.value === current))
    propFamily.value = current;
  else
    propFamily.value = '';
}

function highlightSelection() {
  for (const [id, mesh] of meshById) {
    const base = COLORS[mesh.userData.kind] ?? 0xcccccc;
    const selected = id === selectedId;
    mesh.material.emissive = new THREE.Color(selected ? 0xffffff : 0x000000);
    mesh.material.emissiveIntensity = selected ? 0.35 : 0;
    mesh.material.color.setHex(base);
  }
}

function showProps(el) {
  selectedId = el.id;
  propsEl.classList.remove('hidden');
  propId.textContent = el.id;
  propKind.textContent = KIND_LABELS[el.kind] || el.kind;
  propFrame.textContent = String(el.frameIndex ?? 0);
  propLen.textContent = `${Number(el.lengthMm || 0).toFixed(0)} мм`;
  fillFamilySelect(el);
  setPropMsg('');
  highlightSelection();
}

function hideProps() {
  selectedId = null;
  propsEl.classList.add('hidden');
  highlightSelection();
}

function renderScene(data) {
  sceneData = data;
  clearSceneMeshes();
  const elements = normalizeElements(data);

  const rawPts = [];
  for (const el of elements) {
    rawPts.push(toVec(el.start), toVec(el.end));
  }
  const rawBox = new THREE.Box3();
  if (rawPts.length) rawBox.setFromPoints(rawPts);
  const rawCenter = new THREE.Vector3();
  rawBox.getCenter(rawCenter);
  const offset = new THREE.Vector3(
    -rawCenter.x,
    rawPts.length ? -rawBox.min.y : 0,
    -rawCenter.z
  );

  const box = new THREE.Box3();

  for (const el of elements) {
    const a = toVec(el.start).add(offset);
    const b = toVec(el.end).add(offset);
    const color = COLORS[el.kind] ?? 0xcccccc;
    const tube = cylinderBetween(a, b, color);
    if (!tube) continue;
    tube.userData = { id: el.id, kind: el.kind, element: el };
    rootGroup.add(tube);
    meshById.set(el.id, tube);
    box.expandByPoint(a);
    box.expandByPoint(b);
  }

  for (const el of elements) {
    for (const p of [el.start, el.end]) {
      const v = toVec(p).add(offset);
      const geom = new THREE.SphereGeometry(RADIUS * 1.15, 10, 10);
      const mat = new THREE.MeshStandardMaterial({ color: 0xd8e2ee, metalness: 0.15, roughness: 0.55 });
      const s = new THREE.Mesh(geom, mat);
      s.position.copy(v);
      s.raycast = () => {};
      rootGroup.add(s);
      box.expandByPoint(v);
    }
  }

  if (!box.isEmpty()) {
    const size = new THREE.Vector3();
    box.getSize(size);
    const gridSpan = Math.max(size.x, size.z, 8) * 1.6;
    const s = gridSpan / 60;
    grid.scale.set(s, 1, s);

    const sig = [
      data.placementMode || '',
      data.spanMm || 0,
      data.frameCount || 1,
      data.frameStepMm || 0,
      elements.length,
      size.x.toFixed(2),
      size.y.toFixed(2),
      size.z.toFixed(2)
    ].join('|');
    if (sig !== lastFrameSig) {
      framed = false;
      lastFrameSig = sig;
    }
  }

  if (!box.isEmpty() && !framed) frameCamera(box);

  if (selectedId && meshById.has(selectedId)) {
    const el = meshById.get(selectedId).userData.element;
    const fresh = elements.find((e) => e.id === selectedId) || el;
    meshById.get(selectedId).userData.element = fresh;
    showProps(fresh);
  } else if (selectedId) {
    hideProps();
  }

  const mode = data.placementMode || data.meta?.mode || 'Truss';
  const n = elements.length;
  const frames = data.frameCount || 1;
  setStatus(
    `${data.title || 'Каркас'} · ${mode} · рам: ${frames} · элементов: ${n}` +
    (data.overrides && Object.keys(data.overrides).length
      ? ` · оверрайды: ${Object.keys(data.overrides).length}`
      : '')
  );
}

async function loadJson() {
  const urls = ['/api/truss', '/api/scene', './sample-truss.json'];
  let lastError = null;
  for (const url of urls) {
    try {
      const res = await fetch(url, { cache: 'no-store' });
      if (!res.ok) throw new Error(`${url} → ${res.status}`);
      const text = await res.text();
      if (text === lastJson) return;
      const data = JSON.parse(text);
      if (!data.elements && !data.members) throw new Error('Нет elements/members');
      lastJson = text;
      if (url.endsWith('sample-truss.json')) framed = false;
      renderScene(data);
      return;
    } catch (err) {
      lastError = err;
    }
  }
  setStatus('Не удалось загрузить сцену. ' + (lastError?.message || ''));
}

async function postOverride(id, familyId) {
  const res = await fetch('/api/override', {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ id, familyId })
  });
  const payload = await res.json().catch(() => ({}));
  if (!res.ok || payload.ok === false)
    throw new Error(payload.error || `HTTP ${res.status}`);
  return payload;
}

btnApply.addEventListener('click', async () => {
  if (!selectedId) return;
  try {
    setPropMsg('Отправка…');
    await postOverride(selectedId, propFamily.value);
    setPropMsg('Сохранено в плагин');
    lastJson = '';
    await loadJson();
  } catch (err) {
    setPropMsg(err.message || String(err), false);
  }
});

btnClear.addEventListener('click', async () => {
  if (!selectedId) return;
  try {
    propFamily.value = '';
    setPropMsg('Сброс…');
    await postOverride(selectedId, '');
    setPropMsg('Сброшено к умолчанию роли');
    lastJson = '';
    await loadJson();
  } catch (err) {
    setPropMsg(err.message || String(err), false);
  }
});

function eventToNdc(event) {
  const rect = canvas.getBoundingClientRect();
  pointer.x = ((event.clientX - rect.left) / rect.width) * 2 - 1;
  pointer.y = -((event.clientY - rect.top) / rect.height) * 2 + 1;
}

canvas.addEventListener('pointerdown', (e) => {
  if (e.button !== 0) return;
  pointerDown = { x: e.clientX, y: e.clientY, t: performance.now() };
});

canvas.addEventListener('pointerup', (e) => {
  if (e.button !== 0 || !pointerDown) return;
  const dx = e.clientX - pointerDown.x;
  const dy = e.clientY - pointerDown.y;
  const dt = performance.now() - pointerDown.t;
  pointerDown = null;
  if (dx * dx + dy * dy > 16 || dt > 500) return;

  eventToNdc(e);
  raycaster.setFromCamera(pointer, camera);
  const hits = raycaster.intersectObjects([...meshById.values()], false);
  if (hits.length) {
    const el = hits[0].object.userData.element;
    showProps(el);
  } else {
    hideProps();
  }
});

function resize() {
  const w = canvas.clientWidth;
  const h = canvas.clientHeight;
  if (canvas.width !== w || canvas.height !== h) {
    renderer.setSize(w, h, false);
    camera.aspect = w / Math.max(h, 1);
    camera.updateProjectionMatrix();
  }
}

function animate() {
  resize();
  controls.update();
  renderer.render(scene, camera);
  requestAnimationFrame(animate);
}

window.addEventListener('keydown', (e) => {
  if (e.key === 'r' || e.key === 'R') {
    framed = false;
    lastJson = '';
    loadJson();
  }
  if (e.key === 'Escape') hideProps();
});

setStatus('Подключение к /api/truss…');
loadJson();
setInterval(loadJson, 1500);
animate();
