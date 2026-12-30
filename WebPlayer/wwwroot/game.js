// طبقة العرض والإدخال: كود C# للعبة يعمل في WebAssembly ويرسل ما تغير، وهذا الملف يرسمه.
// Unity يسارية الاتجاه وthree.js يمينية: كل z تُعكس عند العبور.
import * as THREE from './three.module.min.js';
import { dotnet } from './runtime/dotnet.js';
import { openSaves } from './save.js';

let ask = null; // قرار يمسح رحلة: ينتظر تأكيداً
const $ = id => document.getElementById(id);
const touchDevice = matchMedia('(pointer: coarse)').matches;
let game = null, started = false, touring = false, running = false, sensitivity = 1;
// قبل البدء: خبر جديد عن المحفوظ يلغي التأكيد المفتوح، فهو لم يعد يصف ما سيُمسح
const saves = openSaves(() => { if (running) return; if (!started) ask = null; drawMenu(); });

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
sun.shadow.normalBias = 0.12;
sun.shadow.bias = -0.0006;
const fill = new THREE.HemisphereLight(0xffffff, 0x8a775c, 1);
scene.add(sun, sun.target, fill);

const sky = new THREE.Mesh(new THREE.SphereGeometry(600, 24, 16), new THREE.ShaderMaterial({
  side: THREE.BackSide, depthWrite: false, fog: false,
  uniforms: { low: { value: new THREE.Color() }, high: { value: new THREE.Color() }, sunColor: { value: new THREE.Color() }, sunDir: { value: new THREE.Vector3() } },
  vertexShader: 'varying vec3 d; void main(){ d = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
  fragmentShader: `varying vec3 d; uniform vec3 low, high, sunColor, sunDir;
    void main(){ vec3 n = normalize(d); float s = max(dot(n, sunDir), 0.);
      vec3 c = mix(low, high, smoothstep(.02, .3, n.y));
      c += sunColor * (pow(s, 6.) * .18 + pow(s, 900.) * 2.);
      gl_FragColor = vec4(c, 1.); #include <colorspace_fragment>
    }`.replace(' #include', '\n#include')
}));
sky.frustumCulled = false;
sky.renderOrder = -1;
scene.add(sky);

// آلاف الأشكال البسيطة: دفعة رسم واحدة لكل شكل
const noiseCode = `
float hash2(vec2 p){ return fract(sin(dot(p, vec2(41.3, 289.1))) * 43758.5453); }
float noise2(vec2 p){ vec2 i = floor(p), f = fract(p); f = f*f*(3.-2.*f);
  return mix(mix(hash2(i), hash2(i+vec2(1,0)), f.x), mix(hash2(i+vec2(0,1)), hash2(i+vec2(1,1)), f.x), f.y); }`;
const solid = rim => {
  const material = new THREE.MeshStandardMaterial({ roughness: 0.92, flatShading: false });
  if (rim) { // حافة ضوئية تفصل المقاتل عن خلفيته
    material.onBeforeCompile = shader => {
      shader.fragmentShader = shader.fragmentShader.replace('#include <opaque_fragment>',
        'outgoingLight += pow(1. - saturate(dot(normal, normalize(vViewPosition))), 3.) * .3 * vec3(1., .88, .68);\n#include <opaque_fragment>');
    };
  }
  return material;
};
class Batch {
  constructor(geometry, rim, bare, casts = true) {
    this.casts = casts;
    this.geometry = geometry;
    this.rim = rim;
    this.bare = bare; // مؤثرات: خامة بلا إضاءة ولا ظل
    this.free = [];
    this.count = 0;
    this.grow(256);
  }
  grow(size) {
    const next = new THREE.InstancedMesh(this.geometry, this.bare ?? solid(this.rim), size);
    next.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(size * 3).fill(1), 3);
    next.receiveShadow = !this.bare;
    next.castShadow = !this.bare && this.casts;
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
  Sphere: new THREE.SphereGeometry(0.5, 14, 9),
  Capsule: new THREE.CapsuleGeometry(0.5, 1, 3, 12),
  Cylinder: new THREE.CylinderGeometry(0.5, 0.5, 2, 10),
};
const batches = Object.fromEntries(Object.entries(shapes).map(([k, g]) => [k, new Batch(g, k === 'Capsule' || k === 'Sphere')]));
batches.Spark = new Batch(shapes.Cube, false, new THREE.MeshBasicMaterial());
batches.Glow = new Batch(shapes.Sphere, false, new THREE.MeshBasicMaterial()); // فوانيس الغابة
// أكثر من ألف جذع وغصن: أضلاع قليلة، والأغصان بلا ظل — وإلا تضاعف عبء الرسم في العالم كله
batches.Trunk = new Batch(new THREE.CylinderGeometry(0.5, 0.5, 2, 7), false);
batches.Twig = new Batch(new THREE.CylinderGeometry(0.5, 0.5, 2, 5), false, null, false);
batches.Trail = new Batch(shapes.Cube, false, new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.4, depthWrite: false }));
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

// الأرض: تبقع لوني يكسر المساحة الواحدة ويعطي إحساساً بالسرعة
function groundMaterial() {
  const material = new THREE.MeshStandardMaterial({ roughness: 1, vertexColors: true });
  material.onBeforeCompile = shader => {
    shader.vertexShader = shader.vertexShader.replace('#include <common>', '#include <common>\nvarying vec2 groundAt;')
      .replace('#include <begin_vertex>', '#include <begin_vertex>\ngroundAt = (modelMatrix * vec4(position, 1.)).xz;');
    shader.fragmentShader = shader.fragmentShader.replace('#include <common>', `#include <common>\nvarying vec2 groundAt;${noiseCode}`)
      .replace('#include <color_fragment>', `#include <color_fragment>
        float patches = noise2(groundAt * .09) * .65 + noise2(groundAt * .31) * .35;
        diffuseColor.rgb *= mix(vec3(.66, .7, .66), vec3(1.26, 1.14, .92), smoothstep(.2, .8, patches));
        diffuseColor.rgb *= .9 + .2 * noise2(groundAt * 2.5);`);
  };
  return material;
}

// العشب اليابس: خصل على سطح التضاريس نفسه، كل قطعة أرض تحمل عشبها فتُستبعد خارج النظر
const tuft = (() => {
  const v = [];
  for (let i = 0; i < 5; i++) {
    const a = i * 2.51, x = Math.cos(a), z = Math.sin(a), r = 0.09, h = 0.28 + 0.07 * (i % 3);
    v.push(x * r - z * 0.025, 0, z * r + x * 0.025, x * r + z * 0.025, 0, z * r - x * 0.025, x * r * 3, h, z * r * 3);
  }
  const g = new THREE.BufferGeometry();
  g.setAttribute('position', new THREE.Float32BufferAttribute(v, 3));
  g.setAttribute('normal', new THREE.Float32BufferAttribute(v.map((_, i) => i % 3 === 1 ? 1 : 0), 3));
  return g;
})();
const grassMaterial = new THREE.MeshStandardMaterial({ roughness: 1, side: THREE.DoubleSide });
let seed = 7;
const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
const marsh = { x: 120, z: 80, r: 34 }, fort = 21, ash = { x: -104, z: 116, r: 47 };
function sowGrass(mesh, v, order) {
  const spots = [], a = new THREE.Vector3(), b = new THREE.Vector3(), c = new THREE.Vector3(), side = new THREE.Vector3(), up = new THREE.Vector3();
  const density = touchDevice ? 0.05 : 0.11; // خصلة لكل متر مربع
  const m = new THREE.Matrix4(), q = new THREE.Quaternion(), size = new THREE.Vector3(), y = new THREE.Vector3(0, 1, 0);
  for (let i = 0; i < order.length; i += 3) {
    a.fromArray(v, order[i] * 3); b.fromArray(v, order[i + 1] * 3); c.fromArray(v, order[i + 2] * 3);
    up.crossVectors(b.sub(a), c.sub(a));
    const area = up.length() / 2;
    if (up.y / (area * 2) < 0.8) continue; // لا عشب على المنحدرات
    for (let n = area * density; n > 0; n--) {
      if (n < 1 && random() > n) break;
      let s = random(), t = random();
      if (s + t > 1) { s = 1 - s; t = 1 - t; }
      const p = a.clone().addScaledVector(b, s).addScaledVector(c, t);
      const wx = p.x + mesh.matrix.elements[12], wz = -(p.z + mesh.matrix.elements[14]);
      if (Math.hypot(wx - marsh.x, wz - marsh.z) < marsh.r || (Math.abs(wx) < fort && wz > -fort && wz < 42) || (Math.hypot(wx + 140, wz - 20) < 26)) continue;
      if (Math.hypot(wx - ash.x, wz - ash.z) < ash.r && random() > 0.12) continue; // رماد لا عشب
      spots.push(m.compose(p, q.setFromAxisAngle(y, random() * 6.28), size.setScalar(0.8 + random() * 1.1)).clone());
    }
  }
  if (!spots.length) return;
  const grass = new THREE.InstancedMesh(tuft, grassMaterial, spots.length);
  spots.forEach((spot, i) => { grass.setMatrixAt(i, spot); grass.setColorAt(i, tone.setHSL(0.115 + random() * 0.03, 0.34, 0.3 + random() * 0.16)); });
  grass.receiveShadow = true;
  grass.computeBoundingSphere();
  mesh.add(grass);
}

// بوابات الضباب: سديم يتحرك بدل لوح مصمت
const clock = { value: 0 };
const mist = () => new THREE.ShaderMaterial({
  transparent: true, depthWrite: false, side: THREE.DoubleSide,
  uniforms: { time: clock, hue: { value: new THREE.Color() } },
  vertexShader: 'varying vec3 p; void main(){ p = position; gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.); }',
  fragmentShader: `varying vec3 p; uniform float time; uniform vec3 hue;${noiseCode}
    void main(){ vec2 q = p.xy * vec2(5., 3.);
      float n = noise2(q + vec2(time * .12, -time * .35)) * .6 + noise2(q * 2.3 + vec2(-time * .2, -time * .5)) * .4;
      float edge = (1. - smoothstep(.4, .5, abs(p.x))) * (1. - smoothstep(.38, .5, p.y));
      gl_FragColor = vec4(hue * (.75 + n), (.4 + n * .5) * edge);
      #include <colorspace_fragment>
    }`,
});

// مواقع الراحة: لهب وعمود نور يُرى من بعيد حين تُكتشف
const flame = new THREE.LatheGeometry([[0, -0.9], [0.12, -0.75], [0.17, -0.5], [0.13, -0.1], [0.05, 0.35], [0, 0.7]].map(p => new THREE.Vector2(...p)), 12); // لهب مدبب
const shaft = new THREE.CylinderGeometry(0.05, 0.22, 18, 12, 6, true).translate(0, 9, 0);
{ // يتلاشى صعوداً
  const y = shaft.attributes.position, fade = new Float32Array(y.count * 3);
  for (let i = 0; i < y.count; i++) fade.fill(1 - y.getY(i) / 18, i * 3, i * 3 + 3);
  shaft.setAttribute('color', new THREE.BufferAttribute(fade, 3));
}
const graces = new Map(), bells = [];
const glows = [0, 1, 2].map(() => { const l = new THREE.PointLight(0xffb060, 0, 18, 1.6); scene.add(l); return l; });

const host = {
  create(id, kind, name) {
    if (name.startsWith('Combat')) kind = name.slice(6); // CombatSpark / CombatTrail
    if (name === 'AshTree') kind = 'Trunk';
    if (name === 'Branch' || name === 'Bramble') kind = 'Twig';
    if (name.startsWith('Lantern_')) kind = 'Glow';
    if (name.startsWith('AshStone_')) kind = 'Spark'; // يُرى في الضباب
    const thing = { kind };
    if (/^(Crypt|Wall_|BossWall_)/.test(name)) thing.lift = 1.8; // حجر يُقرأ أمامه المقاتل
    if (/Fog(Visual|Barrier)$/.test(name) || /^Grace_\d/.test(name)) {
      const fog = !name.startsWith('Grace');
      thing.mesh = new THREE.Mesh(fog ? shapes.Cube : flame, fog ? mist() : new THREE.MeshBasicMaterial());
      thing.mesh.matrixAutoUpdate = false;
      if (!fog) {
        const beam = new THREE.Mesh(shaft, new THREE.MeshBasicMaterial({ color: 0xffd27a, vertexColors: true, transparent: true, opacity: 0.16, blending: THREE.AdditiveBlending, depthWrite: false, side: THREE.DoubleSide, fog: false }));
        scene.add(beam);
        graces.set(id, thing.beam = beam);
      }
      thing.effect = true;
      scene.add(thing.mesh);
      things.set(id, thing);
      return;
    }
    if (/^(FallenBell|Lantern)_/.test(name)) bells.push(thing);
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
    const mesh = new THREE.Mesh(geometry, c.length ? groundMaterial() : new THREE.MeshStandardMaterial({ roughness: 1 }));
    mesh.receiveShadow = true;
    mesh.matrixAutoUpdate = false;
    things.get(id).mesh = mesh;
    if (c.length) things.get(id).sow = () => sowGrass(mesh, v, order);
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
      thing.at = [rows[i + 10], rows[i + 11], -rows[i + 12]];
      if (thing.beam) { m.makeTranslation(...thing.at); thing.beam.position.set(...thing.at); thing.beam.updateMatrixWorld(); }
      if (thing.sow) { thing.sow(); thing.sow = null; }
      if (thing.mesh) thing.mesh.visible = thing.beam ? true : rows[i + 5] !== 0 || rows[i + 1] !== 0;
      else batches[thing.kind].set(thing.slot, m);
    }
  },
  tint(id, r, g, b, a, transparent) {
    const thing = things.get(id);
    if (!thing) return;
    if (thing.effect) {
      if (thing.beam) {
        thing.beam.visible = r > 0.6; // المطفأة رمادية داكنة
        thing.mesh.material.color.copy(paint(r, g, b)).multiplyScalar(thing.beam.visible ? 1.6 : 1);
      } else thing.mesh.material.uniforms.hue.value.copy(paint(r, g, b));
      return;
    }
    if (thing.lift) { r = Math.min(1, r * thing.lift); g = Math.min(1, g * thing.lift); b = Math.min(1, b * thing.lift); }
    if (transparent && !thing.mesh && thing.kind !== 'Trail') detach(id, thing);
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
    // أقرب ثلاثة مصادر دافئة حول الكاميرا: أجراس السرداب ومواقع الراحة المضاءة
    const near = [...bells, ...[...graces.values()].filter(g => g.visible).map(g => ({ at: g.position.toArray() }))]
      .filter(t => t.at).map(t => [t.at, Math.hypot(t.at[0] - e[0], t.at[1] - e[1], t.at[2] + e[2])]).sort((a, b) => a[1] - b[1]);
    // العمود معلم للبعيد: يخفت حين تقف عنده
    for (const beam of graces.values())
      beam.material.opacity = Math.max(0, Math.min(0.2, (Math.hypot(beam.position.x - e[0], beam.position.z + e[2]) - 7) * 0.012));
    glows.forEach((light, i) => {
      if (!near[i] || near[i][1] > 45) { light.intensity = 0; return; }
      light.position.set(near[i][0][0], near[i][0][1] + 2.5, near[i][0][2]);
      light.intensity = 26 + Math.sin(clock.value * 7 + i * 2) * 2;
    });
    sky.position.copy(camera.position);
    sky.material.uniforms.low.value.copy(scene.fog.color);
    sky.material.uniforms.high.value.copy(paint(e[20], e[21], e[22])).lerp(tone.clone().set(0x3d4452), 0.55);
    sky.material.uniforms.sunColor.value.copy(sun.color);
    sky.material.uniforms.sunDir.value.copy(at);
  },
  sound: name => play(name),
  save: text => saves.write(text),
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

  const pads = [ // النص، المسار، يمين، أسفل، الشكل
    ['ضربة', '<Gamepad>/rightShoulder', 0, 0, 'big'], ['تفادٍ', '<Gamepad>/buttonEast', 78, 0], ['صدّ', '<Gamepad>/leftShoulder', 72, 56],
    ['ثقيلة', '<Gamepad>/rightTrigger', 10, 78], ['قفل', '<Gamepad>/rightStickPress', 134, 0], ['تفاعل', '<Gamepad>/buttonSouth', 128, 56],
    ['سحر', '<Gamepad>/buttonWest', 66, 112], ['مهارة', '<Gamepad>/leftTrigger', 8, 134], ['علاج', '<Gamepad>/dpad/up', 122, 112, 'heal'], ['حصان', '<Gamepad>/select', 120, 168], ['سلاح', '<Gamepad>/dpad/right', 64, 166],
  ];
  for (const [text, path, right, bottom, look] of pads) {
    const b = document.createElement('button');
    b.type = 'button'; b.textContent = text; b.className = look ?? '';
    Object.assign(b.style, { right: right + 'px', bottom: bottom + 'px' });
    b.addEventListener('pointerdown', e => { e.preventDefault(); b.classList.add('on'); game.Key(path, true); });
    for (const type of ['pointerup', 'pointercancel', 'pointerleave'])
      b.addEventListener(type, () => { b.classList.remove('on'); game.Key(path, false); });
    $('pads').append(b);
  }
}

const padPaths = ['buttonSouth', 'buttonEast', 'buttonWest', null, 'leftShoulder', 'rightShoulder', 'leftTrigger', 'rightTrigger',
  'select', null, 'leftStickPress', 'rightStickPress', 'dpad/up', 'dpad/down', 'dpad/left', 'dpad/right'];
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
  f.frequency.setValueAtTime(from * pitch, t); f.frequency.exponentialRampToValueAtTime(to * pitch, t + seconds);
  g.gain.setValueAtTime(volume, t); g.gain.exponentialRampToValueAtTime(0.001, t + seconds);
  s.connect(f).connect(g).connect(audio.destination);
  s.start(t, Math.random()); s.stop(t + seconds);
}
function tonal(from, to, seconds, volume, type = 'sine', delay = 0) {
  const o = audio.createOscillator(), g = audio.createGain(), t = audio.currentTime + delay;
  o.type = type; o.frequency.setValueAtTime(from * pitch, t); o.frequency.exponentialRampToValueAtTime(to * pitch, t + seconds);
  g.gain.setValueAtTime(volume, t); g.gain.exponentialRampToValueAtTime(0.001, t + seconds);
  o.connect(g).connect(audio.destination);
  o.start(t); o.stop(t + seconds);
}
const bell = base => [1, 2.01, 2.76, 5.4].forEach((k, i) => tonal(base * k, base * k, 3.2 / (i + 1), 0.14 / (i + 1)));
const sounds = {
  swing: () => hiss(900, 2600, 0.16, 0.16),
  heavy: () => hiss(420, 1500, 0.28, 0.26),
  hitHeavy: () => { hiss(1900, 260, 0.2, 0.5); tonal(125, 38, 0.3, 0.6); },
  crack: () => { hiss(4200, 700, 0.16, 0.4); tonal(520, 70, 0.4, 0.4, 'triangle', 0.02); },
  kill: () => { hiss(1500, 160, 0.34, 0.5); tonal(105, 32, 0.5, 0.6); },
  hit: () => { hiss(2400, 500, 0.12, 0.4); tonal(170, 60, 0.16, 0.4); },
  hurt: () => { hiss(700, 200, 0.2, 0.4); tonal(120, 45, 0.28, 0.45); },
  block: () => { tonal(1250, 900, 0.22, 0.14, 'triangle'); hiss(3200, 1800, 0.1, 0.22); },
  dodge: () => hiss(500, 230, 0.3, 0.2),
  slam: () => { tonal(85, 28, 0.7, 0.7); hiss(300, 80, 0.6, 0.5); },
  cast: () => tonal(420, 1250, 0.4, 0.12, 'triangle'),
  drink: () => { [0, 0.11, 0.22].forEach((t, i) => tonal(300 - i * 40, 190 - i * 25, 0.1, 0.2, 'sine', t)); tonal(392, 588, 0.6, 0.09, 'triangle', 0.3); },
  empty: () => { tonal(900, 700, 0.06, 0.12, 'triangle'); hiss(2600, 1500, 0.05, 0.1); },
  bell: () => bell(196),
  fell: () => { bell(98); bell(147); },
  death: () => { tonal(110, 41, 1.8, 0.4, 'sawtooth'); hiss(400, 90, 1.6, 0.25); },
};
// تفاوت طفيف في الطبقة كل مرة: الكومبو لا يبدو تسجيلاً مكرراً
let pitch = 1;
function play(name) {
  if (!audio || !running) return;
  pitch = name === 'bell' || name === 'fell' ? 1 : 0.93 + Math.random() * 0.14;
  sounds[name]?.();
}

// ---------- القائمة ----------
const keyRows = touchDevice
  ? [['العصا', 'الحركة، وادفعها خارج الدائرة للعدو'], ['السحب', 'تحريك الكاميرا'], ['تفاعل', 'راحة وسفر، حوار، جرس'], ['علاج', 'شرب قارورة']]
  : [['W A S D', 'الحركة، ومع Shift عدو'], ['Mouse', 'الكاميرا (أو الأسهم)'], ['Left click', 'ضربة خفيفة، ومع Shift ثقيلة'], ['Right click', 'صدّ'],
    ['Space', 'تفادٍ'], ['X', 'شرب قارورة علاج'], ['Q', 'قفل على العدو'], ['E', 'راحة وسفر، حوار، جرس'], ['C / V', 'سحر / تبديله'], ['F', 'مهارة السلاح'], ['R', 'الحصان'],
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
}
function pause() {
  running = false;
  game.ReleaseKeys();
  keep();
  audio?.suspend();
  for (const k in arrows) arrows[k] = 0;
  $('menu').hidden = false;
  $('touch').hidden = $('pauseButton').hidden = true;
  drawMenu();
  if (document.pointerLockElement) document.exitPointerLock();
}
// يكتب الآن ما لم يُكتب: عند الإيقاف وإخفاء الصفحة
function keep() {
  if (!started || touring) return;
  game.Flush();
  saves.flush();
}
addEventListener('pagehide', () => { if (game) keep(); });

const describe = j => `المستوى ${j.level}${j.place ? `، ${j.place}` : ''}`;
const when = new Intl.DateTimeFormat('ar', { day: 'numeric', month: 'long', hour: 'numeric', minute: '2-digit', numberingSystem: 'latn' });
const describeFully = j => `${describe(j)}، حُفظت ${when.format(j.at * 1000)}`; // رحلتان: الوقت يميّزهما
function drawMenu() {
  const { list, exists } = saves.journeys();
  const waiting = !started && saves.waiting;
  $('play').disabled = waiting;
  $('play').textContent = started ? 'متابعة' : waiting ? 'يبحث عن رحلتك…' : list.length ? 'متابعة الرحلة' : exists ? 'رحلة جديدة' : 'ابدأ اللعب';
  $('fresh').hidden = started || waiting || !list.length;
  $('other').hidden = started || waiting || list.length < 2;
  if (list[1]) $('other').textContent = `الرحلة الأخرى: ${describeFully(list[1])}`;
  $('travel').hidden = started && !touring;
  $('choices').hidden = !!ask;
  $('confirm').hidden = !ask;
  if (ask) $('warning').textContent = ask.warning;
  $('line').textContent = touring ? 'جولة تفرّج لا تُحفظ. لتعود إلى رحلتك أعد فتح الصفحة.'
    : started ? `اللعبة متوقفة. ${saves.describe()}`
    : list.length ? `آخر راحة: ${(list[1] ? describeFully : describe)(list[0])}.`
    : exists && !waiting ? 'وُجدت رحلة محفوظة لكن تعذّرت قراءتها.' : opening;
}
const opening = $('line').textContent;
function start(text, fresh) {
  ask = null;
  saves.begin(text);
  started = true;
  game.Start(text ?? '', fresh);
  resume();
}
// رحلة تحل محل أخرى: لا مسح بلا تأكيد
function replace(warning, yes, go) {
  ask = { warning, go };
  $('yes').textContent = yes;
  drawMenu();
  $('no').focus();
}
const askFresh = () => replace('الرحلة المحفوظة ستُمسح نهائياً.', 'امسحها وابدأ من جديد', () => start(null, true));
$('play').addEventListener('click', () => {
  if (started) return resume();
  const { list, exists } = saves.journeys();
  if (list.length > 1) return replace(`الرحلة الأخرى (${describe(list[1])}) ستُمسح نهائياً.`, 'تابع وامسح الأخرى', () => start(list[0].text, false));
  if (list.length) return start(list[0].text, false);
  exists ? askFresh() : start(null, true);
});
$('other').addEventListener('click', () => {
  const { list } = saves.journeys();
  replace(`الرحلة الأخرى (${describe(list[0])}) ستُمسح نهائياً.`, 'تابع وامسح الأخرى', () => start(list[1].text, false));
});
$('fresh').addEventListener('click', askFresh);
$('yes').addEventListener('click', () => ask.go());
$('no').addEventListener('click', () => { ask = null; drawMenu(); $('play').focus(); });
$('pauseButton').addEventListener('click', pause);

// ---------- الإقلاع والحلقة ----------
$('hud').hidden = true;
let last = 0;
function frame(now) {
  const dt = Math.min(0.05, (now - last) / 1000 || 0);
  last = now;
  if (running) { clock.value += dt; pollPads(); game.Frame(dt); }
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
  const still = matchMedia('(prefers-reduced-motion: reduce)');
  game.ReducedMotion(still.matches);
  still.addEventListener?.('change', () => game.ReducedMotion(still.matches));
  for (const place of JSON.parse(game.Places())) {
    const b = document.createElement('button');
    b.type = 'button'; b.textContent = place.name;
    b.addEventListener('click', () => {
      if (touring) game.Teleport(place.x, place.y, place.z);
      else { touring = started = true; ask = null; game.Tour(place.x, place.y, place.z); }
      resume();
    });
    $('places').append(b);
  }
  $('loading').hidden = true;
  saves.ready(text => JSON.parse(game.SaveInfo(text)));
  drawMenu();
  $('actions').hidden = false;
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
