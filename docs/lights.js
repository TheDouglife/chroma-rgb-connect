// The lights on this page: which effect runs, what color each LED shows, and the controls that change it.
// The effects are calculated the way the app does it (src/Common/Lighting/EffectRenderer.cs).
const still = matchMedia('(prefers-reduced-motion: reduce)');
const byId = id => document.getElementById(id);

export const state = { on: false, effect: 'synapse', color: [47, 107, 255], front: -1 };

const scale = (color, factor) => color.map(channel => channel * factor);
const wrap = value => value - Math.floor(value);
const hue = turns => {
  const h = wrap(turns) * 6, clamp = value => Math.min(1, Math.max(0, value)) * 255;
  return [clamp(Math.abs(h - 3) - 1), clamp(2 - Math.abs(h - 2)), clamp(2 - Math.abs(h - 4))];
};
const random = (value, seed) => {
  let hash = (Math.imul(value, 374761393) + Math.imul(seed, 668265263)) >>> 0;
  hash = Math.imul(hash ^ (hash >>> 13), 1274126177) >>> 0;
  return ((hash ^ (hash >>> 16)) >>> 0) / 4294967295;
};
const noise = (t, i, seed) => {
  const step = Math.floor(t), part = t - step, blend = part * part * (3 - 2 * part);
  return random(i + step * 131, seed) * (1 - blend) + random(i + (step + 1) * 131, seed) * blend;
};

// Each gives the color of one LED from the time, its number, its place on the device from 0 to 1, and a seed per device.
const effects = {
  synapse: t => hue(t / 12 + .36),
  wave: (t, i, place) => hue(place - t / 4),
  fire: (t, i, place, seed) => {
    const heat = .65 * noise(t * 3, Math.floor(i / 3), seed) + .35 * noise(t * 9, i, seed + 7);
    return [255 * Math.min(1, .35 + heat), 150 * heat * heat, 18 * heat ** 3];
  },
  starlight: (t, i, place, seed) => {
    const local = t / 3 + random(i, seed), cycle = Math.floor(local);
    return scale(state.color, random(i + 1013, seed + cycle) > .45 ? 0 : Math.sin((local - cycle) * Math.PI) ** 2);
  },
  spectrum: t => hue(t / 12 + .36),
  breathing: t => scale(state.color, .5 - .5 * Math.cos(t / 4 * Math.PI * 2)),
  static: () => state.color
};
// Before the app connects them, each brand does its own thing.
const alone = {
  fans: (t, i, place) => hue(place + t * .3),
  memory: () => [255, 30, 20],
  card: () => [215, 228, 255],
  cooler: t => scale([150, 30, 255], .3 + .7 * Math.abs(Math.sin(t * .9))),
  strip: () => [255, 120, 0],
  keyboard: () => [0, 190, 120],
  mouse: () => [255, 60, 170]
};

// A light has a kind, an index, a place, a seed, and "at": how far right it stands, from 0 to 1.
export const colorOf = (light, t) => light.at < state.front ? effects[state.effect](t, light.index, light.place, light.seed)
  : alone[light.kind](t, light.index, light.place);

const dock = byId('dock'), power = byId('power'), color = byId('color'), said = byId('said');
const usesColor = new Set(['starlight', 'breathing', 'static']);
let sweep = null;

const describe = () => {
  said.textContent = !state.on ? 'Off: every brand shows its own colors.'
    : state.effect === 'synapse' ? 'On: all lights follow Razer Synapse.'
    : 'On: all lights show this effect.';
};
const apply = () => {
  power.checked = state.on;
  dock.elements.effect.value = state.effect;
  const chosen = dock.querySelector('.effect input:checked').parentElement, row = chosen.parentElement;
  row.scrollTo({ left: chosen.offsetLeft - row.offsetLeft - (row.clientWidth - chosen.offsetWidth) / 2, behavior: still.matches ? 'auto' : 'smooth' });
  color.parentElement.hidden = !usesColor.has(state.effect);
  document.documentElement.dataset.effect = state.on ? state.effect : 'none';
  describe();
  dispatchEvent(new Event('lights'));
};
export const setLights = next => {
  const connecting = !state.on && next.on;
  Object.assign(state, next);
  if (!state.on) { state.front = -1; sweep = null; }
  else if (still.matches) state.front = 2;
  else if (connecting) { state.front = -1; sweep = performance.now(); }
  apply();
};
// Turning the app on carries the effect across the desk.
export const step = now => {
  if (sweep === null) return;
  state.front = (now - sweep) / 1100;
  if (state.front > 1.1) { state.front = 2; sweep = null; }
};

let touched = false;
const toHex = rgb => '#' + rgb.map(channel => channel.toString(16).padStart(2, '0')).join('');
dock.addEventListener('submit', event => event.preventDefault());
power.addEventListener('change', () => { touched = true; setLights({ on: power.checked }); });
for (const input of dock.elements.effect) input.addEventListener('change', () => { touched = true; setLights({ on: true, effect: input.value }); });
color.value = toHex(state.color);
color.addEventListener('input', () => {
  touched = true;
  setLights({ on: true, color: [1, 3, 5].map(at => parseInt(color.value.slice(at, at + 2), 16)) });
});

// The page itself is lit by the same effect.
const glow = byId('glow');
const ambient = () => {
  const t = still.matches ? 2.5 : performance.now() / 1000;
  const parts = [0, 1].map(i => state.on ? effects[state.effect](t, i * 9, i * .45, 3) : i ? [255, 60, 20] : [70, 60, 255]);
  parts.forEach((part, i) => glow.children[i].style.backgroundColor = `rgb(${part.map(Math.round).join()})`);
};
setInterval(() => { if (!document.hidden && !still.matches) ambient(); }, 120);
addEventListener('lights', ambient);

// Where the visitor is in the story: 0 at the top, then 1 to 4 for the stops of the tour.
const tour = byId('tour'), stops = [...tour.querySelectorAll('li')];
const room = () => tour.offsetHeight - innerHeight;
export const journey = () => {
  const top = tour.getBoundingClientRect().top;
  return top > 0 ? Math.max(0, 1 - top / innerHeight) : 1 + Math.min(1, -top / room()) * (stops.length - 1);
};
const mark = () => { const now = Math.max(1, Math.round(journey())) - 1; stops.forEach((stop, i) => stop.classList.toggle('now', i === now)); };
tour.classList.add('live');
stops.forEach((stop, i) => stop.querySelector('button').addEventListener('click', () => {
  scrollTo({ top: scrollY + tour.getBoundingClientRect().top + room() * i / (stops.length - 1), behavior: still.matches ? 'auto' : 'smooth' });
}));
addEventListener('scroll', mark, { passive: true });
addEventListener('resize', mark);
mark();

// Questions for an assistant of the visitor's choice. The question goes in the link, and on the clipboard for those that ignore it.
let question = byId('ask').querySelector('[aria-pressed=true]').value;
const copied = byId('copied'), questions = [...document.querySelectorAll('#ask button')];
for (const button of questions) button.addEventListener('click', () => {
  question = button.value;
  questions.forEach(other => other.setAttribute('aria-pressed', other === button));
});
for (const link of document.querySelectorAll('.assistants a')) {
  const base = link.getAttribute('href');
  const open = () => {
    if (base.endsWith('=')) link.href = base + encodeURIComponent(question);
    navigator.clipboard?.writeText(question).then(() => { copied.textContent = `Question copied. If ${link.textContent} opens empty, paste it there.`; }, () => {});
  };
  link.addEventListener('click', open);
  link.addEventListener('auxclick', open);
}

// The assistant example: each request changes the lights on this page.
const chat = byId('chat');
if (chat) {
  const asked = chat.querySelector('.asked'), answered = chat.querySelector('.answered'), called = chat.querySelector('.called');
  const requests = {
    calm: { ask: 'Give me a calm blue glow.', call: 'set_effect: Breathing, #2F6BFF, speed 30', answer: 'Your lights are now breathing blue, slowly.', set: { effect: 'breathing', color: [47, 107, 255] } },
    camp: { ask: 'Make my desk feel like a campfire.', call: 'set_effect: Fire', answer: 'Done. The Fire effect is running on all your devices.', set: { effect: 'fire' } },
    night: { ask: 'Something like a night sky, in violet.', call: 'set_effect: Starlight, #9A5CFF', answer: 'Violet stars are now twinkling across your lights.', set: { effect: 'starlight', color: [154, 92, 255] } }
  };
  for (const button of chat.querySelectorAll('button')) {
    button.addEventListener('click', () => {
      const request = requests[button.value];
      asked.textContent = request.ask;
      called.textContent = request.call;
      answered.textContent = request.answer;
      for (const other of chat.querySelectorAll('button')) other.setAttribute('aria-pressed', other === button);
      touched = true;
      if (request.set.color) color.value = toHex(request.set.color);
      setLights({ on: true, ...request.set });
    });
  }
}

// Open with the lights out of step, then connect them once the visitor has had a look.
setLights({ on: still.matches });
const connect = () => { if (!touched) setLights({ on: true }); };

const stage = byId('stage');
// Without 3D there is a picture of the desk, once out of step and once in sync.
const picture = () => {
  const show = () => {
    const name = state.on ? '-synced' : '';
    document.querySelector('#backdrop source').srcset = `img/desk-tall${name}.webp`;
    document.querySelector('#backdrop img').src = `img/desk${name}.webp`;
  };
  addEventListener('lights', show);
  show();
};
const webgl = () => { try { return !!document.createElement('canvas').getContext('webgl2'); } catch { return false; } };
if (navigator.connection?.saveData || !webgl()) {
  picture();
  if (!still.matches) setTimeout(connect, 1500);
} else {
  import('./scene.js')
    .then(({ start }) => start(stage, still))
    .then(() => { stage.classList.add('ready'); setTimeout(connect, 1700); })
    .catch(error => { console.error(error); picture(); connect(); });
}
