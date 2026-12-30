// The 3D desk behind the first part of the home page. lights.js decides the colors, this file draws them.
import * as T from './vendor/three.js';
import { colorOf, journey, step, stillAt } from './lights.js';

const FLOOR = -2.36;
const desktop = new Set(['keyboard', 'mouse', 'mat', 'headset']);
const small = matchMedia('(max-width: 820px)');

// Where the camera stands for each part of the story: position, target, and how far the desk moves aside for the text.
const views = [
  { eye: [4.9, 1.7, 12.2], look: [.2, -.62, .6], aside: .23 },
  { eye: [4.1, .75, 3.9], look: [1.25, .1, -.5], aside: .2 },
  { eye: [-2.6, .35, 4.1], look: [-.45, -.55, 0], aside: .2 },
  { eye: [3.6, .7, 9.2], look: [1.25, -1.75, 2.5], aside: .24 },
  { eye: [6.4, 1.9, 12.6], look: [.2, -.7, .6], aside: .23 }
];

export const start = (canvas, still) => {
  const renderer = new T.WebGLRenderer({ canvas, antialias: false, powerPreference: 'high-performance' });
  renderer.toneMapping = T.NeutralToneMapping;
  renderer.toneMappingExposure = 1.05;
  const scene = new T.Scene();
  scene.background = new T.Color(0x07080b);
  scene.fog = new T.Fog(0x07080b, 11, 24);
  const pmrem = new T.PMREMGenerator(renderer);
  scene.environment = pmrem.fromScene(new T.RoomEnvironment(), .04).texture;
  scene.environmentIntensity = .16;
  const camera = new T.PerspectiveCamera(32, 1, .1, 60);

  // ---- Materials
  const metal = new T.MeshStandardMaterial({ color: 0x23262d, metalness: .85, roughness: .42 });
  const dark = new T.MeshStandardMaterial({ color: 0x101216, metalness: .5, roughness: .55 });
  const plastic = new T.MeshStandardMaterial({ color: 0x15171c, metalness: .1, roughness: .5 });
  const circuit = new T.MeshStandardMaterial({ color: 0x0f1319, metalness: .3, roughness: .7 });
  const silver = new T.MeshStandardMaterial({ color: 0x8b919c, metalness: .9, roughness: .5 });
  const glass = new T.MeshBasicMaterial({ color: 0xaab4c8, transparent: true, opacity: .018, depthWrite: false });

  const add = (geometry, material, x = 0, y = 0, z = 0, parent = scene) => {
    const mesh = new T.Mesh(geometry, material);
    mesh.position.set(x, y, z);
    parent.add(mesh);
    return mesh;
  };
  const box = (w, h, d, r = .03) => new T.RoundedBoxGeometry(w, h, d, 2, Math.min(r, w / 2.01, h / 2.01, d / 2.01));

  // ---- LEDs: one instanced mesh, so hundreds of them are a single draw call
  const lights = [], dummy = new T.Object3D();
  const led = (kind, index, place, seed, matrix) => {
    const at = new T.Vector3().setFromMatrixPosition(matrix);
    lights.push({ kind, index, place, seed, matrix: matrix.clone(), at: Math.min(1, Math.max(0, (at.x + 2.4) / 4.8)) });
  };
  const place = (x, y, z, w, h, d, rotation = [0, 0, 0]) => {
    dummy.position.set(x, y, z); dummy.scale.set(w, h, d); dummy.rotation.set(...rotation); dummy.updateMatrix();
    return dummy.matrix;
  };

  // ---- Case
  const W = 4.6, H = 4.5, DEPTH = 2.2;
  add(box(W, .1, DEPTH, .05), metal, 0, H / 2, 0);
  add(box(W, .1, DEPTH, .05), metal, 0, -H / 2, 0);
  add(box(.08, H, DEPTH, .03), metal, -W / 2, 0, 0);
  add(new T.BoxGeometry(W, H, .06), dark, 0, 0, -DEPTH / 2);
  for (const [x, z] of [[-W / 2, DEPTH / 2], [W / 2, DEPTH / 2], [W / 2, -DEPTH / 2]]) add(box(.08, H, .08), metal, x, 0, z);
  for (const x of [-1.9, 1.9]) for (const z of [-.8, .8]) add(new T.CylinderGeometry(.16, .13, .1, 24), dark, x, -H / 2 - .07, z);
  add(new T.PlaneGeometry(W - .08, H - .1), glass, 0, 0, DEPTH / 2);
  add(new T.PlaneGeometry(DEPTH - .08, H - .1), glass, W / 2, 0, 0).rotation.y = Math.PI / 2;

  // Motherboard with its details
  add(new T.BoxGeometry(2.75, 3.1, .06), circuit, -.72, .45, -.98);
  for (const [x, y, w, h, d] of [[-1.72, 1.35, .42, 1.1, .34], [-.95, 1.82, .95, .24, .3], [-.3, -.62, .7, .5, .14], [-1.35, -.35, .8, .16, .12], [-1.1, -.9, 1.3, .12, .12]])
    add(box(w, h, d, .04), metal, x, y, -.85);
  for (let i = 0; i < 9; i++) add(new T.BoxGeometry(.05, .16, .1), dark, -1.9 + i * .13, -1.02, -.92);

  // ---- Fans
  const ringGeometry = new T.TorusGeometry(.6, .035, 10, 48);
  const blade = i => {
    const geometry = new T.PlaneGeometry(.36, .3, 6, 4), points = geometry.attributes.position;
    for (let p = 0; p < points.count; p++) {
      const x = points.getX(p), y = points.getY(p), radius = .33 + x, bend = y / .3 + x * .9;
      const angle = i / 9 * Math.PI * 2 + bend * .62;
      points.setXYZ(p, Math.cos(angle) * radius, Math.sin(angle) * radius, bend * .16);
    }
    geometry.computeVertexNormals();
    return geometry;
  };
  const rotorGeometry = T.mergeGeometries(Array.from({ length: 9 }, (_, i) => blade(i)));
  const rotors = [], fanMaterials = [];
  const fan = (x, y, z, rotation, number, size = 1) => {
    const group = new T.Group();
    group.position.set(x, y, z); group.rotation.set(...rotation); group.scale.setScalar(size);
    scene.add(group);
    for (const [bx, by, bw, bh] of [[0, .69, 1.44, .06], [0, -.69, 1.44, .06], [.69, 0, .06, 1.44], [-.69, 0, .06, 1.44]]) add(box(bw, bh, .3, .02), dark, bx, by, 0, group);
    for (const cx of [-.6, .6]) for (const cy of [-.6, .6]) add(new T.CylinderGeometry(.1, .1, .28, 16), dark, cx, cy, 0, group).rotation.x = Math.PI / 2;
    add(ringGeometry, plastic, 0, 0, .1, group);
    const material = new T.MeshStandardMaterial({ color: 0x23262d, metalness: 0, roughness: .45, side: T.DoubleSide, transparent: true, opacity: .85 });
    fanMaterials.push({ material, kind: 'fans', index: 0, place: 0, seed: number, at: (x + 2.4) / 4.8 });
    rotors.push(add(rotorGeometry, material, 0, 0, 0, group));
    add(new T.CylinderGeometry(.17, .17, .2, 32), plastic, 0, 0, .03, group).rotation.x = Math.PI / 2;
    add(new T.CylinderGeometry(.13, .13, .02, 32), silver, 0, 0, .14, group).rotation.x = Math.PI / 2;
    group.updateMatrixWorld();
    const count = 48;
    for (let i = 0; i < count; i++) {
      const a = i / count * Math.PI * 2;
      led('fans', i, i / count, number, new T.Matrix4().multiplyMatrices(group.matrixWorld, place(Math.cos(a) * .6, Math.sin(a) * .6, .15, .058, .081, .03, [0, 0, a])));
    }
  };
  [1.45, 0, -1.45].forEach((y, i) => fan(1.52, y, -.72, [0, 0, 0], i + 1));
  [-1.35, .1].forEach((x, i) => fan(x, -1.98, .02, [-Math.PI / 2, 0, 0], i + 4, .97));
  fan(-2.08, 1.3, -.1, [0, Math.PI / 2, 0], 6, .92);

  // ---- Memory
  for (let stick = 0; stick < 4; stick++) {
    const x = .16 + stick * .15;
    add(box(.07, 1.24, .5, .02), stick % 2 ? metal : dark, x, 1.05, -.68);
    add(box(.085, .5, .3, .02), silver, x, 1.05, -.66);
    for (let i = 0; i < 12; i++) led('memory', i, i / 12, 10 + stick, place(x, .485 + i * .1027, -.4, .066, .1, .05));
  }

  // ---- Cooler, with two hoses to the top
  const pump = add(new T.CylinderGeometry(.4, .43, .46, 48), plastic, -.72, 1.06, -.68);
  pump.rotation.x = Math.PI / 2;
  add(new T.CylinderGeometry(.27, .27, .02, 48), metal, -.72, 1.06, -.44).rotation.x = Math.PI / 2;
  for (let i = 0; i < 36; i++) {
    const a = i / 36 * Math.PI * 2;
    led('cooler', i, i / 36, 20, place(-.72 + Math.cos(a) * .335, 1.06 + Math.sin(a) * .335, -.44, .04, .062, .02, [0, 0, a]));
  }
  for (const offset of [0, .17]) {
    const path = new T.CatmullRomCurve3([[-1.08, .98 - offset, -.6], [-1.42, .9 - offset, -.3], [-1.5 + offset, 1.4, .1], [-1.15 + offset, 2.2, .15]].map(point => new T.Vector3(...point)));
    add(new T.TubeGeometry(path, 40, .062, 12), plastic);
  }

  // ---- Graphics card
  add(box(3.0, .42, 1.42, .06), metal, -.6, -.42, -.2);
  add(box(2.96, .05, 1.36, .02), silver, -.6, -.19, -.2);
  add(box(2.5, .2, .03, .01), dark, -.72, -.46, .515);
  for (let i = 0; i < 40; i++) led('card', i, i / 40, 30, place(-1.86 + i * .0585, -.46, .535, .0585, .05, .02));
  add(new T.BoxGeometry(.05, .5, 1.3), silver, -2.12, -.45, -.2);
  for (let i = 0; i < 16; i++) add(new T.BoxGeometry(.035, .02, .62), dark, .02 + i * .052, -.162, -.2);
  for (const [x, w] of [[-1.55, .7], [-.72, .66]]) add(box(w, .02, .9, .01), metal, x, -.162, -.2);
  for (let i = 0; i < 7; i++) add(box(.05, .3, .04, .01), dark, .6 + i * .062, -.42, .515).rotation.z = -.35;

  // ---- Light strips along the top and the right edge
  for (let i = 0; i < 60; i++) led('strip', i, i / 60, 40, place(-2.15 + i * .0729, 2.17, .98, .062, .03, .05));

  // ---- Keyboard and mouse on the desk
  const desk = new T.Group();
  desk.position.set(-.35, FLOOR, 3.15); desk.rotation.y = .1;
  scene.add(desk); desk.updateMatrixWorld();
  add(box(3.3, .14, 1.16, .05), plastic, 0, .09, 0, desk);
  const rows = [Array(15).fill(1), [1.5, ...Array(12).fill(1), 1.5], [1.8, ...Array(11).fill(1), 2.2], [2.3, ...Array(10).fill(1), 2.7], [1.3, 1.3, 1.3, 6, 1.2, 1.3, 1.3, 1.3]];
  const caps = [];
  rows.forEach((row, r) => {
    const unit = 3.14 / row.reduce((sum, width) => sum + width);
    let x = -1.57;
    for (const width of row) {
      const w = width * unit, cx = x + w / 2, cz = -.42 + r * .21;
      caps.push(place(cx, .235, cz, w - .05, .07, .155).clone());
      led('keyboard', caps.length, cx / 3.14 + .5, 50, new T.Matrix4().multiplyMatrices(desk.matrixWorld, place(cx, .172, cz, w - .008, .02, .2)));
      led('keyboard', caps.length, cx / 3.14 + .5, 50, new T.Matrix4().multiplyMatrices(desk.matrixWorld, place(cx, .271, cz - .02, .045, .004, .05)));
      x += w;
    }
  });
  const keys = new T.InstancedMesh(box(1, 1, 1, .06), new T.MeshStandardMaterial({ color: 0x14161a, roughness: .6, metalness: .1 }), caps.length);
  caps.forEach((matrix, i) => keys.setMatrixAt(i, matrix));
  desk.add(keys);
  const mouse = new T.Group();
  mouse.position.set(2.42, .03, .02); mouse.rotation.y = -.12;
  desk.add(mouse);
  const shell = new T.CylinderGeometry(1, 1, 1, 48, 12);
  const body = shell.attributes.position;
  for (let p = 0; p < body.count; p++) { // A cylinder pressed into a mouse: long, narrow at the waist, domed on top
    const x = body.getX(p), y = body.getY(p) + .5, z = body.getZ(p), narrow = 1 - .1 * Math.cos(z * 2.4), top = 1 - .32 * y * y;
    body.setXYZ(p, x * .3 * narrow * top, y * (.34 - .1 * (z - .15) ** 2) * (1 - .55 * (x * x + z * z) * y), z * .52 * (1 - .14 * y * y));
  }
  shell.computeVertexNormals();
  add(shell, plastic, 0, .03, 0, mouse);
  mouse.updateMatrixWorld();
  led('mouse', 0, 0, 51, new T.Matrix4().multiplyMatrices(mouse.matrixWorld, place(0, .29, -.28, .05, .05, .13)));
  for (let i = 0; i < 64; i++) {
    const a = i / 64 * Math.PI * 2, turn = Math.atan2(Math.cos(a) * .5, -Math.sin(a) * .285);
    led('mouse', i, i / 64, 51, new T.Matrix4().multiplyMatrices(mouse.matrixWorld, place(Math.cos(a) * .275, .035, Math.sin(a) * .48, .055, .022, .03, [0, -turn, 0])));
  }

  // ---- Mouse mat with a lit edge
  const matW = 1.5, matD = 1.5, corner = .14, round = Math.PI * corner / 2, sideX = matW - 2 * corner, sideZ = matD - 2 * corner;
  add(box(matW, .035, matD, .017), dark, 2.42, .02, .02, desk);
  for (let i = 0; i < 84; i++) {
    let along = i / 84 * (2 * (sideX + sideZ) + 4 * round), side = 0;
    for (; along > (side % 2 ? sideZ : sideX) + round; side++) along -= (side % 2 ? sideZ : sideX) + round;
    const length = side % 2 ? sideZ : sideX, bend = Math.max(0, along - length) / corner, run = Math.min(along, length);
    // One side and its corner, turned a quarter for each next side
    const x = -length / 2 + run + Math.sin(bend) * corner, z = -(side % 2 ? matW : matD) / 2 + corner - Math.cos(bend) * corner;
    const turn = -side * Math.PI / 2, cos = Math.cos(turn), sin = Math.sin(turn);
    led('mat', i, i / 84, 52, new T.Matrix4().multiplyMatrices(desk.matrixWorld, place(2.42 + x * cos + z * sin, .042, .02 - x * sin + z * cos, .074, .02, .028, [0, turn - bend, 0])));
  }

  // ---- Headset on its stand
  const headset = new T.Group(), soft = new T.MeshStandardMaterial({ color: 0x59606d, metalness: .2, roughness: .45 });
  headset.position.set(2.5, FLOOR, 1.72); headset.rotation.y = -1;
  scene.add(headset); headset.updateMatrixWorld();
  add(new T.CylinderGeometry(.36, .4, .06, 48), metal, 0, .03, 0, headset);
  add(new T.CylinderGeometry(.035, .035, 1.4, 16), metal, 0, .72, 0, headset);
  add(box(.4, .06, .2, .03), plastic, 0, 1.43, 0, headset);
  const band = new T.CatmullRomCurve3([[-.5, .8], [-.52, 1.12], [-.37, 1.4], [0, 1.52], [.37, 1.4], [.52, 1.12], [.5, .8]].map(([x, y]) => new T.Vector3(x, y, 0)));
  add(new T.TubeGeometry(band, 48, .045, 12), soft, 0, 0, 0, headset).scale.z = 2.1;
  for (const side of [-1, 1]) {
    add(new T.CylinderGeometry(.27, .29, .16, 48), soft, side * .47, .74, 0, headset).rotation.z = -side * Math.PI / 2;
    add(new T.CylinderGeometry(.25, .22, .12, 48), dark, side * .34, .74, 0, headset).rotation.z = -side * Math.PI / 2;
    add(new T.CylinderGeometry(.14, .14, .02, 48), metal, side * .555, .74, 0, headset).rotation.z = Math.PI / 2;
    for (let i = 0; i < 32; i++) {
      const a = i / 32 * Math.PI * 2;
      led('headset', i, i / 32, 53, new T.Matrix4().multiplyMatrices(headset.matrixWorld, place(side * .555, .74 + Math.cos(a) * .2, Math.sin(a) * .2, .02, .03, .044, [a, 0, 0])));
    }
  }

  const leds = new T.InstancedMesh(new T.BoxGeometry(1, 1, 1), new T.MeshBasicMaterial({ color: 0xffffff }), lights.length);
  leds.frustumCulled = false;
  const paint = new T.Color();
  lights.forEach((light, i) => { leds.setMatrixAt(i, light.matrix); leds.setColorAt(i, paint); });
  leds.instanceColor.setUsage(T.DynamicDrawUsage);
  scene.add(leds);

  // ---- Light that the LEDs throw on what is around them
  const lamp = (kind, x, y, z, power, reach, pick) => {
    const light = new T.PointLight(0xffffff, 0, reach, 1.7);
    light.position.set(x, y, z);
    scene.add(light);
    return { light, power, members: lights.filter(one => one.kind === kind && (!pick || pick(one))) };
  };
  const lamps = [
    lamp('fans', 1.3, .8, .1, 5, 6, one => one.seed <= 3), lamp('fans', -.6, -1.5, .3, 4, 5, one => one.seed > 3),
    lamp('memory', .4, 1.05, .05, 2.6, 3.5), lamp('card', -.6, -.4, 1.0, 3, 4),
    lamp('strip', 0, 1.9, .8, 3, 5), lamp('keyboard', -.3, FLOOR + .7, 3.1, 2.6, 4),
    lamp('mat', 2.1, FLOOR + .5, 2.9, 1.4, 2.6)
  ];

  // ---- Desk surface with a soft reflection
  const simple = small.matches;
  const mirror = new T.Reflector(new T.PlaneGeometry(60, 40), {
    textureWidth: 1024, textureHeight: 640, clipBias: .002,
    shader: {
      name: 'Desk',
      uniforms: { color: { value: null }, tDiffuse: { value: null }, textureMatrix: { value: null } },
      vertexShader: 'uniform mat4 textureMatrix; varying vec4 vUv; varying vec3 vPos; void main(){ vUv = textureMatrix * vec4(position,1.); vPos = (modelMatrix * vec4(position,1.)).xyz; gl_Position = projectionMatrix * modelViewMatrix * vec4(position,1.); }',
      fragmentShader: `uniform sampler2D tDiffuse; varying vec4 vUv; varying vec3 vPos;
        float grain(vec2 p){ return fract(sin(dot(p, vec2(12.9898, 78.233))) * 43758.5453); }
        void main(){
          vec2 uv = vUv.xy / vUv.w; vec3 sum = vec3(0.); float turn = grain(gl_FragCoord.xy) * 6.283;
          for (int i = 0; i < 14; i++) { float f = float(i); float r = sqrt((f + .5) / 14.) * .02; float a = f * 2.4 + turn; sum += min(texture2D(tDiffuse, uv + vec2(cos(a) * r * .6, sin(a) * r * 1.5)).rgb, vec3(1.6)); }
          float fade = 1. - smoothstep(4., 15., length(vPos.xz));
          vec3 base = vec3(.0022, .0025, .0034);
          gl_FragColor = vec4(base + sum / 14. * .3 * fade, 1.);
          #include <tonemapping_fragment>
          #include <colorspace_fragment>
        }`
    }
  });
  mirror.rotation.x = -Math.PI / 2;
  mirror.position.y = FLOOR;
  scene.add(mirror);

  const target = new T.WebGLRenderTarget(1, 1, { type: T.HalfFloatType, samples: simple ? 2 : 4 });
  const composer = new T.EffectComposer(renderer, target);
  composer.addPass(new T.RenderPass(scene, camera));
  const bloom = new T.UnrealBloomPass(new T.Vector2(1, 1), .3, .55, .09);
  composer.addPass(bloom);
  composer.addPass(new T.OutputPass());

  // ---- Camera
  const eye = new T.Vector3(), look = new T.Vector3(), from = new T.Vector3(), to = new T.Vector3();
  let width = 1, height = 1, quality = 1, progress = 0, aside = 0, pointerX = 0, pointerY = 0, swayX = 0, swayY = 0;
  const story = document.getElementById('story');
  const aim = () => {
    const index = Math.min(views.length - 2, Math.floor(progress)), part = progress - index, ease = part * part * (3 - 2 * part);
    const a = views[index], b = views[index + 1];
    eye.fromArray(a.eye).lerp(from.fromArray(b.eye), ease);
    look.fromArray(a.look).lerp(to.fromArray(b.look), ease);
    aside = a.aside + (b.aside - a.aside) * ease;
    const tall = width / height < 1;
    if (tall) eye.sub(look).multiplyScalar(1.95 - .5 * Math.min(1, progress)).add(look);
    else if (width / height < 1.5) eye.sub(look).multiplyScalar(1.18).add(look);
    camera.position.set(eye.x + swayX * .5, eye.y + swayY * .25, eye.z);
    camera.lookAt(look);
    const away = camera.position.distanceTo(look);
    scene.fog.near = away; scene.fog.far = away * 2.1;
    camera.setViewOffset(width, height, tall ? 0 : -width * aside, tall ? -height * (.26 - .08 * Math.min(1, progress)) : 0, width, height);
  };
  const resize = () => {
    width = canvas.clientWidth || innerWidth; height = canvas.clientHeight || innerHeight;
    camera.aspect = width / height;
    const ratio = Math.min(devicePixelRatio || 1, simple ? 1.5 : 1.75) * quality;
    renderer.setPixelRatio(ratio); renderer.setSize(width, height, false);
    composer.setPixelRatio(ratio); composer.setSize(width, height);
    mirror.getRenderTarget().setSize(Math.round(width * ratio * .4), Math.round(height * ratio * .4));
  };

  // ---- Frames
  const draw = (now, seconds) => {
    step(now);
    const t = still.matches ? stillAt() : now / 1000;
    const paintLight = (light, factor) => {
      const [r, g, b] = colorOf(light, t);
      // Pure blue looks darker than pure green, so even out what the eye sees a little.
      return paint.setRGB(r / 255, g / 255, b / 255, T.SRGBColorSpace).multiplyScalar(factor);
    };
    lights.forEach((light, i) => leds.setColorAt(i, paintLight(light, desktop.has(light.kind) ? .8 : .96)));
    leds.instanceColor.needsUpdate = true;
    for (const { light, power, members } of lamps) {
      let r = 0, g = 0, b = 0;
      for (const member of members) { paintLight(member, 1); r += paint.r; g += paint.g; b += paint.b; }
      light.color.setRGB(r / members.length, g / members.length, b / members.length);
      light.intensity = power * .75;
    }
    for (const entry of fanMaterials) { entry.material.emissive.copy(paintLight(entry, .1)); }
    if (!still.matches) rotors.forEach((rotor, i) => { rotor.rotation.z -= seconds * (5 + i * .4); });
    aim();
    composer.render();
  };

  let running = false, last = 0, slow = 0, frames = 0, crawl = false;
  const loop = now => {
    if (!running) return;
    requestAnimationFrame(loop);
    if (crawl && now - last < 250) return;
    const seconds = Math.min(.1, (now - last) / 1000);
    last = now;
    const ease = 1 - Math.exp(-seconds * 6);
    progress += (journey() - progress) * ease;
    swayX += (pointerX - swayX) * ease * .5; swayY += (pointerY - swayY) * ease * .5;
    draw(now, seconds);
    // Slower graphics get fewer pixels instead of fewer frames.
    frames++; slow += seconds;
    if (frames === 40) {
      const average = slow / frames;
      if (average > 1 / 38 && quality > .45) { quality *= .78; resize(); }
      else if (average > 1 / 12) crawl = true; // No real graphics chip: keep the page itself quick
      frames = 0; slow = 0;
    }
  };
  const update = () => {
    const visible = !document.hidden && story.getBoundingClientRect().bottom > 0;
    if (still.matches) { running = false; progress = Math.round(journey()); if (visible) draw(performance.now(), 0); return; }
    if (visible && !running) { running = true; last = performance.now(); frames = slow = 0; requestAnimationFrame(loop); }
    running = visible;
  };
  addEventListener('pointermove', event => { pointerX = event.clientX / innerWidth - .5; pointerY = .5 - event.clientY / innerHeight; }, { passive: true });
  addEventListener('scroll', update, { passive: true });
  addEventListener('lights', () => { if (still.matches) update(); });
  document.addEventListener('visibilitychange', update);
  still.addEventListener('change', update);
  new ResizeObserver(() => { resize(); update(); }).observe(canvas);
  progress = journey();
  resize();
  draw(performance.now(), 0);
  update();
};
