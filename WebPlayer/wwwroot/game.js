// طبقة العرض والإدخال: كود C# للعبة يعمل في WebAssembly ويرسل ما تغير، وهذا الملف يرسمه.
// Unity يسارية الاتجاه وthree.js يمينية: كل z تُعكس عند العبور.
import * as THREE from './three.module.min.js';
import { dotnet } from './_framework/dotnet.js';

const $ = id => document.getElementById(id);
const touchDevice = matchMedia('(pointer: coarse)').matches;
let game = null, started = false, running = false, sensitivity = 1;

// ---------- المشهد ----------
const renderer = new THREE.WebGLRenderer({ canvas: $('view'), antialias: true, powerPreference: 'high-performance' });
renderer.shadowMap.enabled = true;
renderer.shadowMap.type = THREE.PCFSoftShadowMap;
const scene = new THREE.Scene();
scene.fog = new THREE.FogExp2(0xbfae8c, 0.008);
const camera = new THREE.PerspectiveCamera(60, 1, 0.12, 900);
const sun = new THREE.DirectionalLight(0xffffff, 3);
sun.castShadow = true;
sun.shadow.mapSize.setScalar(touchDevice ? 1024 : 2048);
Object.assign(sun.shadow.camera, { left: -34, right: 34, top: 34, bottom: -34, near: 1, far: 220 });
sun.shadow.normalBias = 0.06;
const fill = new THREE.HemisphereLight(0xffffff, 0x8a775c, 1);
scene.add(sun, sun.target, fill);

const sky = new THREE.Mesh(new THREE.SphereGeometry(600, 24, 16), new THREE.ShaderMaterial({
  side: THREE.BackSide, depthWrite: false, fog: false,
  uniforms: { low: { value: new THREE.Color() }, high: { value: new THREE.Color() }, sunColor: { value: new THREE.Color() }, sunDir: { value: new THREE.Vector3() } },
  vertexShader: 'varying vec3 d; void main(){ d = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
  fragmentShader: `varying vec3 d; uniform vec3 low, high, sunColor, sunDir;
    void main(){ vec3 n = normalize(d); float s = max(dot(n, sunDir), 0.);
      vec3 c = mix(low, high, smoothstep(0., .55, n.y));
      c += sunColor * (pow(s, 6.) * .18 + pow(s, 900.) * 2.);
      gl_FragColor = vec4(c, 1.); #include <colorspace_fragment>
    }`.replace(' #include', '\n#include')
}));
sky.frustumCulled = false;
sky.renderOrder = -1;
scene.add(sky);

// آلاف الأشكال البسيطة: دفعة رسم واحدة لكل شكل
const solid = () => new THREE.MeshStandardMaterial({ roughness: 0.92, flatShading: false });
class Batch {
  constructor(geometry) {
    this.geometry = geometry;
    this.free = [];
    this.count = 0;
    this.grow(256);
  }
  grow(size) {
    const next = new THREE.InstancedMesh(this.geometry, solid(), size);
    next.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(size * 3).fill(1), 3);
    next.castShadow = next.receiveShadow = true;
    next.frustumCulled = false;
    if (this.mesh) {
      next.instanceMatrix.array.set(this.mesh.instanceMatrix.array);
      next.instanceColor.array.set(this.mesh.instanceColor.array);
      scene.remove(this.mesh);
      this.mesh.dispose();
    }
    next.count = this.count;
    this.mesh = next;
    this.size = size;
    scene.add(next);
  }
  take() {
    if (this.free.length) return this.free.pop();
    if (this.count === this.size) this.grow(this.size * 2);
    this.mesh.count = ++this.count;
    return this.count - 1;
  }
  set(slot, matrix) { this.mesh.setMatrixAt(slot, matrix); this.mesh.instanceMatrix.needsUpdate = true; }
  paint(slot, color) { this.mesh.setColorAt(slot, color); this.mesh.instanceColor.needsUpdate = true; }
}
const shapes = {
  Cube: new THREE.BoxGeometry(1, 1, 1),
  Sphere: new THREE.SphereGeometry(0.5, 16, 12),
  Capsule: new THREE.CapsuleGeometry(0.5, 1, 5, 14),
  Cylinder: new THREE.CylinderGeometry(0.5, 0.5, 2, 10),
};
const batches = Object.fromEntries(Object.entries(shapes).map(([k, g]) => [k, new Batch(g)]));
const things = new Map(); // id → { kind, slot } أو { mesh }
const matrix = new THREE.Matrix4(), at = new THREE.Vector3();
const tone = new THREE.Color(), hidden = new THREE.Matrix4().makeScale(0, 0, 0);
const paint = (r, g, b) => tone.setRGB(r, g, b, THREE.SRGBColorSpace);

function detach(id, thing) { // شفاف: يخرج من الدفعة إلى شكل مستقل
  const batch = batches[thing.kind];
  thing.mesh = new THREE.Mesh(batch.geometry, new THREE.MeshStandardMaterial({ roughness: 0.4 }));
  thing.mesh.matrixAutoUpdate = false;
  batch.mesh.getMatrixAt(thing.slot, thing.mesh.matrix);
  batch.set(thing.slot, hidden);
  batch.free.push(thing.slot);
  scene.add(thing.mesh);
}

const host = {
  create(id, kind) {
    const thing = { kind };
    if (batches[kind]) { thing.slot = batches[kind].take(); batches[kind].set(thing.slot, hidden); }
    things.set(id, thing);
  },
  mesh(id, vertices, triangles, colors) {
    const v = new Float32Array(vertices), c = new Float32Array(colors.length);
    for (let i = 2; i < v.length; i += 3) v[i] = -v[i];
    for (let i = 0; i < colors.length; i += 3) paint(colors[i], colors[i + 1], colors[i + 2]).toArray(c, i);
    const order = new Uint32Array(triangles.length);
    for (let i = 0; i < order.length; i += 3) { order[i] = triangles[i]; order[i + 1] = triangles[i + 2]; order[i + 2] = triangles[i + 1]; }
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.BufferAttribute(v, 3));
    if (c.length) geometry.setAttribute('color', new THREE.BufferAttribute(c, 3));
    geometry.setIndex(new THREE.BufferAttribute(order, 1));
    geometry.computeVertexNormals();
    const mesh = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ roughness: 1, vertexColors: c.length > 0 }));
    mesh.receiveShadow = true;
    mesh.matrixAutoUpdate = false;
    things.get(id).mesh = mesh;
    scene.add(mesh);
  },
  move(rows) {
    for (let i = 0; i < rows.length; i += 13) {
      const thing = things.get(rows[i]);
      if (!thing) continue;
      const m = thing.mesh ? thing.mesh.matrix : matrix;
      m.set(rows[i + 1], rows[i + 4], -rows[i + 7], rows[i + 10],
        rows[i + 2], rows[i + 5], -rows[i + 8], rows[i + 11],
        -rows[i + 3], -rows[i + 6], rows[i + 9], -rows[i + 12],
        0, 0, 0, 1);
      if (thing.mesh) thing.mesh.visible = rows[i + 5] !== 0 || rows[i + 1] !== 0;
      else batches[thing.kind].set(thing.slot, m);
    }
  },
  tint(id, r, g, b, a, transparent) {
    const thing = things.get(id);
    if (!thing) return;
    if (transparent && !thing.mesh) detach(id, thing);
    if (!thing.mesh) return batches[thing.kind].paint(thing.slot, paint(r, g, b));
    const material = thing.mesh.material;
    material.color.copy(material.vertexColors ? tone.set(0xffffff) : paint(r, g, b));
    if (transparent) {
      Object.assign(material, { transparent: true, opacity: a, roughness: 0.15, metalness: 0.1, depthWrite: false });
      thing.mesh.castShadow = false;
    }
  },
  remove(id) {
    const thing = things.get(id);
    things.delete(id);
    if (thing?.mesh) { scene.remove(thing.mesh); thing.mesh.material.dispose(); }
    else if (thing?.slot !== undefined) { batches[thing.kind].set(thing.slot, hidden); batches[thing.kind].free.push(thing.slot); }
    nodes.get(id)?.element.remove();
    if (nodes.delete(id)) layoutDirty = true;
  },
  env(e) {
    camera.position.set(e[0], e[1], -e[2]);
    camera.lookAt(e[0] + e[3], e[1] + e[4], -(e[2] + e[5]));
    if (camera.fov !== e[23] || camera.near !== e[24]) { camera.fov = e[23]; camera.near = e[24]; camera.updateProjectionMatrix(); }
    camera.updateMatrixWorld();
    // ثبات الظل: الهدف يقفز بخطوات صغيرة
    const ahead = 12, step = 0.5;
    sun.target.position.set(Math.round((e[0] + e[3] * ahead) / step) * step, Math.round(e[1] / step) * step, -Math.round((e[2] + e[5] * ahead) / step) * step);
    at.set(-e[6], -e[7], e[8]);
    sun.position.copy(sun.target.position).addScaledVector(at, 90);
    sun.target.updateMatrixWorld();
    sun.color.copy(paint(e[9], e[10], e[11]));
    sun.intensity = e[12] * Math.PI;
    scene.fog.color.copy(paint(e[13], e[14], e[15]));
    scene.fog.density = e[16];
    fill.color.copy(paint(Math.min(1, e[17] * 1.7), Math.min(1, e[18] * 1.75), Math.min(1, e[19] * 1.95)));
    fill.intensity = 2.6;
    sky.position.copy(camera.position);
    sky.material.uniforms.low.value.copy(scene.fog.color);
    sky.material.uniforms.high.value.copy(paint(e[20], e[21], e[22])).lerp(tone.clone().set(0x3d4452), 0.55);
    sky.material.uniforms.sunColor.value.copy(sun.color);
    sky.material.uniforms.sunDir.value.copy(at);
  },
  sound: name => play(name),
  label(id, text, x, y, z, alpha) {
    let element = labels.get(id);
    if (text === null) { element?.remove(); labels.delete(id); return; }
    if (!element) { element = document.createElement('b'); $('labels').append(element); labels.set(id, element); }
    element.textContent = text;
    element.style.opacity = place(element, x, y, z) ? alpha : 0;
  },
  uiRect(id, parent, rect, active, world, order) {
    Object.assign(node(id), { parent, rect, active, world, order });
    layoutDirty = true;
  },
  uiStyle(id, text, color, points, anchor, button) {
    const n = node(id);
    if (button && n.element.tagName !== 'BUTTON') {
      const element = document.createElement('button');
      element.type = 'button';
      element.addEventListener('click', () => { game.Click(id); });
      n.element.replaceWith(element);
      element.append(...n.element.childNodes);
      n.element = element;
      layoutDirty = true;
    }
    const css = `rgba(${color.slice(0, 3).map(v => Math.round(v * 255)).join()},${color[3]})`;
    if (text !== null) {
      n.element.className = 'text';
      let label = n.element.firstElementChild;
      if (!label) n.element.append(label = document.createElement('span'));
      if (label.textContent !== text) label.textContent = text;
      Object.assign(n.element.style, {
        color: css, fontSize: points + 'px',
        justifyContent: ['flex-start', 'center', 'flex-end'][anchor % 3], textAlign: ['left', 'center', 'right'][anchor % 3],
        alignItems: ['flex-start', 'center', 'flex-end'][Math.floor(anchor / 3)],
      });
    } else n.element.style.background = css;
    if (button) n.element.disabled = button === 2;
    n.button = button > 0;
  },
};

// ---------- الواجهة: شجرة RectTransform إلى HTML ----------
const nodes = new Map(), labels = new Map();
let layoutDirty = true, uiScale = 1, menuOpen = false;

function node(id) {
  let n = nodes.get(id);
  if (!n) nodes.set(id, n = { id, parent: 0, element: document.createElement('div'), active: true, order: 0 });
  return n;
}

function place(element, x, y, z) {
  at.set(x, y, -z).project(camera);
  if (at.z > 1) return false;
  element.style.transform = `translate(${(at.x + 1) / 2 * innerWidth}px,${(1 - at.y) / 2 * innerHeight}px) translate(-50%,-50%)`;
  return true;
}

function layout() {
  layoutDirty = false;
  const children = new Map();
  for (const n of nodes.values()) if (n.rect) (children.get(n.parent) ?? children.set(n.parent, []).get(n.parent)).push(n);
  let buttons = false;
  const visit = (parentId, box, W, H, shown) => {
    const list = (children.get(parentId) ?? []).sort((a, b) => a.order - b.order);
    list.forEach((n, z) => {
      const r = n.rect, e = n.element, on = shown && n.active;
      if (e.parentElement !== box) box.append(e);
      e.style.display = n.active ? '' : 'none';
      e.style.zIndex = z;
      let w = W, h = H;
      if (n.world) {
        w = r[8]; h = r[9];
        Object.assign(e.style, { width: w + 'px', height: h + 'px' });
        n.hang = true;
      } else if (parentId === 0) Object.assign(e.style, { inset: 0 });
      else {
        w = Math.min((r[2] - r[0]) * W + r[8], W);
        h = (r[3] - r[1]) * H + r[9];
        let left = r[0] * W + r[4] * (r[2] - r[0]) * W + r[6] - r[4] * w;
        const bottom = r[1] * H + r[5] * (r[3] - r[1]) * H + r[7] - r[5] * h;
        left = Math.max(0, Math.min(left, W - w)); // الشاشات الضيقة: لا شيء يخرج عن أبيه
        Object.assign(e.style, { left: left + 'px', bottom: bottom + 'px', width: w + 'px', height: h + 'px', transform: r[10] === 1 ? '' : `scaleX(${r[10]})` });
      }
      if (n.button && on) buttons = true;
      visit(n.id, e, w, h, on);
    });
  };
  visit(0, $('hud'), innerWidth / uiScale, innerHeight / uiScale, true);
  if (buttons !== menuOpen) {
    menuOpen = buttons;
    $('touch').hidden = !touchDevice || menuOpen || !running;
    if (menuOpen && document.pointerLockElement) document.exitPointerLock();
  }
}

function hangWorldBars() {
  for (const n of nodes.values()) {
    if (!n.hang) continue;
    at.set(n.rect[12], n.rect[13], -n.rect[14]).project(camera);
    n.element.style.visibility = at.z > 1 ? 'hidden' : '';
    n.element.style.transform = `translate(${(at.x + 1) / 2 * innerWidth / uiScale - n.rect[8] / 2}px,${(1 - at.y) / 2 * innerHeight / uiScale}px)`;
  }
}

function resize() {
  renderer.setPixelRatio(Math.min(devicePixelRatio, touchDevice ? 1.5 : 2));
  renderer.setSize(innerWidth, innerHeight, false);
  camera.aspect = innerWidth / innerHeight;
  camera.updateProjectionMatrix();
  uiScale = Math.max(0.62, Math.min(1.5, innerWidth / 1000, innerHeight / 600));
  Object.assign($('hud').style, { width: innerWidth / uiScale + 'px', height: innerHeight / uiScale + 'px', transform: `scale(${uiScale})` });
  layoutDirty = true;
}
addEventListener('resize', resize);
resize();

// ---------- الإدخال ----------
const keyPath = code => {
  if (/^Key[A-Z]$/.test(code)) return '<Keyboard>/' + code[3].toLowerCase();
  return { ShiftLeft: '<Keyboard>/leftShift', ShiftRight: '<Keyboard>/leftShift', Space: '<Keyboard>/space', Tab: '<Keyboard>/tab' }[code];
};
const arrows = { ArrowLeft: 0, ArrowRight: 0, ArrowUp: 0, ArrowDown: 0 };
addEventListener('keydown', e => {
  if (!running) { if (started && e.code === 'Escape') resume(); return; }
  if (e.code === 'Escape' || e.code === 'KeyP') { pause(); return; }
  if (e.code in arrows) { arrows[e.code] = 1; e.preventDefault(); return; }
  const path = keyPath(e.code);
  if (!path || e.ctrlKey || e.metaKey) return;
  e.preventDefault();
  if (!e.repeat) game.Key(path, true);
});
addEventListener('keyup', e => {
  if (e.code in arrows) arrows[e.code] = 0;
  const path = keyPath(e.code);
  if (path && game) game.Key(path, false);
});
const mouse = ['<Mouse>/leftButton', null, '<Mouse>/rightButton'];
const view = $('view');
async function lockPointer() {
  if (touchDevice || !view.requestPointerLock) return;
  try { await view.requestPointerLock(); } catch { /* الإطار يرفض: النظر يبقى بتحريك الماوس أو الأسهم */ }
}
view.addEventListener('mousedown', e => {
  if (!running || touchDevice) return;
  if (!document.pointerLockElement && !menuOpen) lockPointer();
  if (mouse[e.button] && !menuOpen) game.Key(mouse[e.button], true);
});
addEventListener('mouseup', e => { if (mouse[e.button] && game) game.Key(mouse[e.button], false); });
addEventListener('contextmenu', e => e.preventDefault());
let wasLocked = false, settleUntil = 0;
document.addEventListener('pointerlockchange', () => {
  const locked = !!document.pointerLockElement;
  if (wasLocked && !locked && running && !menuOpen) pause();
  wasLocked = locked;
  settleUntil = performance.now() + 150; // المتصفح يرسل قفزة كبيرة عند تغير القفل
});
addEventListener('mousemove', e => {
  if (!running || touchDevice || menuOpen || performance.now() < settleUntil) return;
  const calm = v => Math.max(-160, Math.min(160, v)) * sensitivity;
  game.MouseDelta(calm(e.movementX), -calm(e.movementY));
});
addEventListener('blur', () => { if (running) pause(); });
document.addEventListener('visibilitychange', () => { if (document.hidden && running) pause(); });

// اللمس: عصا يسار، سحب للنظر، وأزرار بمسارات يد التحكم نفسها
const stick = { x: 0, y: 0, id: null };
if (touchDevice) {
  const base = $('stick'), knob = base.firstElementChild;
  const steer = e => {
    const b = base.getBoundingClientRect();
    let x = (e.clientX - b.left) / b.width * 2 - 1, y = 1 - (e.clientY - b.top) / b.height * 2;
    const m = Math.hypot(x, y), k = m > 1 ? 1 / m : 1;
    game.Key('<Gamepad>/leftStickPress', m > 1.25);
    stick.x = x * k; stick.y = y * k;
    knob.style.transform = `translate(${stick.x * 38}px,${-stick.y * 38}px)`;
  };
  base.addEventListener('pointerdown', e => { stick.id = e.pointerId; base.setPointerCapture(e.pointerId); steer(e); });
  base.addEventListener('pointermove', e => { if (e.pointerId === stick.id) steer(e); });
  const drop = () => { stick.id = null; stick.x = stick.y = 0; knob.style.transform = ''; game.Key('<Gamepad>/leftStickPress', false); };
  base.addEventListener('pointerup', drop);
  base.addEventListener('pointercancel', drop);

  let look = null;
  view.addEventListener('pointerdown', e => { look = { id: e.pointerId, x: e.clientX, y: e.clientY }; });
  view.addEventListener('pointermove', e => {
    if (!look || e.pointerId !== look.id || !running || menuOpen) return;
    game.MouseDelta((e.clientX - look.x) * 2.2 * sensitivity, -(e.clientY - look.y) * 2.2 * sensitivity);
    look.x = e.clientX; look.y = e.clientY;
  });

  const pads = [ // النص، المسار، يمين، أسفل، كبير
    ['ضربة', '<Gamepad>/rightShoulder', 0, 0, 1], ['تفادٍ', '<Gamepad>/buttonEast', 78, 0], ['صدّ', '<Gamepad>/leftShoulder', 72, 56],
    ['ثقيلة', '<Gamepad>/rightTrigger', 10, 78], ['قفل', '<Gamepad>/rightStickPress', 134, 0], ['تفاعل', '<Gamepad>/buttonSouth', 128, 56],
    ['سحر', '<Gamepad>/buttonWest', 66, 112], ['مهارة', '<Gamepad>/leftTrigger', 8, 134], ['حصان', '<Gamepad>/select', 122, 112], ['سلاح', '<Gamepad>/dpad/right', 64, 166],
  ];
  for (const [text, path, right, bottom, big] of pads) {
    const b = document.createElement('button');
    b.type = 'button'; b.textContent = text; b.className = big ? 'big' : '';
    Object.assign(b.style, { right: right + 'px', bottom: bottom + 'px' });
    b.addEventListener('pointerdown', e => { e.preventDefault(); b.classList.add('on'); game.Key(path, true); });
    for (const type of ['pointerup', 'pointercancel', 'pointerleave'])
      b.addEventListener(type, () => { b.classList.remove('on'); game.Key(path, false); });
    $('pads').append(b);
  }
}

const padPaths = ['buttonSouth', 'buttonEast', 'buttonWest', null, 'leftShoulder', 'rightShoulder', 'leftTrigger', 'rightTrigger',
  'select', null, 'leftStickPress', 'rightStickPress', null, 'dpad/down', 'dpad/left', 'dpad/right'];
let padDown = [];
function pollPads() {
  const dead = v => Math.abs(v) < 0.18 ? 0 : v;
  const pad = navigator.getGamepads ? [...navigator.getGamepads()].find(p => p?.mapping === 'standard') : null;
  const a = pad?.axes ?? [0, 0, 0, 0];
  pad?.buttons.forEach((b, i) => {
    if (padPaths[i] && b.pressed !== !!padDown[i]) game.Key('<Gamepad>/' + padPaths[i], padDown[i] = b.pressed);
  });
  game.Sticks(stick.x + dead(a[0]), stick.y - dead(a[1]),
    (arrows.ArrowRight - arrows.ArrowLeft + dead(a[2])) * sensitivity, (arrows.ArrowUp - arrows.ArrowDown - dead(a[3])) * sensitivity);
}

// ---------- الصوت: مولّد بالكامل، بلا ملفات ----------
let audio = null, noise = null;
function wakeAudio() {
  try {
    audio ??= new AudioContext();
    audio.resume();
    if (noise) return;
    noise = audio.createBuffer(1, audio.sampleRate * 2, audio.sampleRate);
    const data = noise.getChannelData(0);
    for (let i = 0; i < data.length; i++) data[i] = Math.random() * 2 - 1;
    // ريح المرج: ضجيج منخفض يتموج ببطء
    const wind = audio.createBufferSource(), low = audio.createBiquadFilter(), gain = audio.createGain();
    const sway = audio.createOscillator(), depth = audio.createGain();
    wind.buffer = noise; wind.loop = true; low.type = 'lowpass'; low.frequency.value = 320; gain.gain.value = 0.045;
    sway.frequency.value = 0.11; depth.gain.value = 0.025;
    sway.connect(depth).connect(gain.gain);
    wind.connect(low).connect(gain).connect(audio.destination);
    wind.start(); sway.start();
  } catch { audio = null; }
}
function hiss(from, to, seconds, volume, delay = 0) {
  const s = audio.createBufferSource(), f = audio.createBiquadFilter(), g = audio.createGain(), t = audio.currentTime + delay;
  s.buffer = noise; f.type = 'bandpass'; f.Q.value = 1.1;
  f.frequency.setValueAtTime(from, t); f.frequency.exponentialRampToValueAtTime(to, t + seconds);
  g.gain.setValueAtTime(volume, t); g.gain.exponentialRampToValueAtTime(0.001, t + seconds);
  s.connect(f).connect(g).connect(audio.destination);
  s.start(t, Math.random()); s.stop(t + seconds);
}
function tonal(from, to, seconds, volume, type = 'sine', delay = 0) {
  const o = audio.createOscillator(), g = audio.createGain(), t = audio.currentTime + delay;
  o.type = type; o.frequency.setValueAtTime(from, t); o.frequency.exponentialRampToValueAtTime(to, t + seconds);
  g.gain.setValueAtTime(volume, t); g.gain.exponentialRampToValueAtTime(0.001, t + seconds);
  o.connect(g).connect(audio.destination);
  o.start(t); o.stop(t + seconds);
}
const bell = base => [1, 2.01, 2.76, 5.4].forEach((k, i) => tonal(base * k, base * k, 3.2 / (i + 1), 0.14 / (i + 1)));
const sounds = {
  swing: () => hiss(900, 2600, 0.16, 0.16),
  heavy: () => hiss(420, 1500, 0.28, 0.26),
  hit: () => { hiss(2400, 500, 0.12, 0.4); tonal(170, 60, 0.16, 0.4); },
  hurt: () => { hiss(700, 200, 0.2, 0.4); tonal(120, 45, 0.28, 0.45); },
  block: () => { tonal(1250, 900, 0.22, 0.14, 'triangle'); hiss(3200, 1800, 0.1, 0.22); },
  dodge: () => hiss(500, 230, 0.3, 0.2),
  slam: () => { tonal(85, 28, 0.7, 0.7); hiss(300, 80, 0.6, 0.5); },
  cast: () => tonal(420, 1250, 0.4, 0.12, 'triangle'),
  bell: () => bell(196),
  fell: () => { bell(98); bell(147); },
  death: () => { tonal(110, 41, 1.8, 0.4, 'sawtooth'); hiss(400, 90, 1.6, 0.25); },
};
function play(name) { if (audio && running) sounds[name]?.(); }

// ---------- القائمة ----------
const keyRows = touchDevice
  ? [['العصا', 'الحركة، وادفعها خارج الدائرة للعدو'], ['السحب', 'تحريك الكاميرا'], ['تفاعل', 'راحة، حوار، جرس']]
  : [['W A S D', 'الحركة، ومع Shift عدو'], ['Mouse', 'الكاميرا (أو الأسهم)'], ['Left click', 'ضربة خفيفة، ومع Shift ثقيلة'], ['Right click', 'صدّ'],
    ['Space', 'تفادٍ'], ['Q', 'قفل على العدو'], ['E', 'راحة، حوار، جرس'], ['C / V', 'سحر / تبديله'], ['F', 'مهارة السلاح'], ['R', 'الحصان'],
    ['Tab / G', 'تبديل السلاح / الدرع'], ['Esc', 'إيقاف مؤقت']];
for (const [key, what] of keyRows) {
  const dt = document.createElement('dt'), dd = document.createElement('dd');
  dt.textContent = key; dd.textContent = what;
  if (/[؀-ۿ]/.test(key)) dt.style.direction = 'rtl';
  $('keys').append(dt, dd);
}
$('sensitivity').addEventListener('input', e => { sensitivity = +e.target.value; });

function resume() {
  running = true;
  settleUntil = performance.now() + 150;
  $('menu').hidden = true;
  $('hud').hidden = false;
  $('pauseButton').hidden = false;
  $('touch').hidden = !touchDevice || menuOpen;
  if (!menuOpen) lockPointer();
  wakeAudio();
  if (!started) { started = true; game.Key('<Keyboard>/e', true); game.Key('<Keyboard>/e', false); }
}
function pause() {
  running = false;
  game.ReleaseKeys();
  audio?.suspend();
  for (const k in arrows) arrows[k] = 0;
  $('menu').hidden = false;
  $('touch').hidden = $('pauseButton').hidden = true;
  $('travel').hidden = false;
  $('line').textContent = 'اللعبة متوقفة.';
  $('play').textContent = 'متابعة';
  if (document.pointerLockElement) document.exitPointerLock();
}
$('play').addEventListener('click', resume);
$('pauseButton').addEventListener('click', pause);

// ---------- الإقلاع والحلقة ----------
$('hud').hidden = true;
let last = 0;
function frame(now) {
  const dt = Math.min(0.05, (now - last) / 1000 || 0);
  last = now;
  if (running) { pollPads(); game.Frame(dt); }
  if (layoutDirty) layout();
  hangWorldBars();
  renderer.render(scene, camera);
  requestAnimationFrame(frame);
}

try {
  const runtime = await dotnet.withModuleConfig({
    onDownloadResourceProgress(done, total) { $('bar').style.transform = `scaleX(${total ? done / total : 0})`; },
  }).create();
  runtime.setModuleImports('host', host);
  await runtime.runMain('SoulsGame.Web.dll', []);
  game = (await runtime.getAssemblyExports('SoulsGame.Web.dll')).WebGame;
  $('status').textContent = 'يُبنى العالم…';
  await new Promise(requestAnimationFrame);
  game.Boot();
  for (const place of JSON.parse(game.Places())) {
    const b = document.createElement('button');
    b.type = 'button'; b.textContent = place.name;
    b.addEventListener('click', () => { game.Teleport(place.x, place.y, place.z); resume(); });
    $('places').append(b);
  }
  $('loading').hidden = true;
  $('play').hidden = false;
  $('play').focus();
  window.withered = { game, renderer, scene, camera, V: THREE.Vector3, state: () => JSON.parse(game.State()) };
  // لقطة الافتتاح: الحصن من أسفل المرج
  camera.position.set(34, 9, 62);
  camera.lookAt(-6, 7, 0);
  requestAnimationFrame(frame);
} catch (error) {
  console.error(error);
  $('status').textContent = 'تعذّر التشغيل: ' + (error?.message ?? error);
}
