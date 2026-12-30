// The lights on this page: which effect runs, what color each LED shows, and the controls that change it.
// The effects are calculated the way the app does it (src/Common/Lighting/EffectRenderer.cs).
const still = matchMedia('(prefers-reduced-motion: reduce)');
const byId = id => document.getElementById(id);

export const state = { on: false, effect: 'synapse', color: [47, 107, 255], second: [255, 47, 158], front: -1 };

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

const limit = (value, low = 0, high = 1) => Math.min(high, Math.max(low, value));
const swell = turns => .5 - .5 * Math.cos(turns * Math.PI * 2);
// Mixing the squares keeps the middle of two colors as bright as its ends.
const mix = (from, to, amount) => from.map((channel, i) => Math.sqrt(channel ** 2 * (1 - amount) + to[i] ** 2 * amount));
const along = (colors, at) => {
  const scaled = limit(at) * (colors.length - 1), index = Math.min(Math.floor(scaled), colors.length - 2);
  return mix(colors[index], colors[index + 1], scaled - index);
};
const white = [255, 255, 255];
const glowing = light => scale(mix(state.color, white, limit((light - .7) * 2, 0, .6)), light);
const pulse = (beat, center) => Math.exp(-(((beat - center) / (beat < center ? .1 : .14)) ** 2));
const aurora = [[16, 255, 112], [0, 224, 160], [32, 128, 255], [144, 48, 255]];
const ocean = [[0, 12, 96], [0, 48, 192], [0, 144, 216], [48, 224, 208]];
const lava = [[56, 0, 0], [176, 8, 0], [255, 48, 0], [255, 144, 16]];
// The app listens to what the PC plays. This page has no sound, so it follows a made-up beat, from bass to treble.
let heardAt = -1;
const bands = Array(12).fill(0);
const hear = t => {
  if (t === heardAt) return bands;
  heardAt = t;
  const beat = t * 1.9, kick = Math.exp(-wrap(beat) * 4), clap = Math.exp(-wrap(beat / 2 + .5) * 7);
  for (let i = 0; i < 12; i++) {
    const melody = noise(t * 3.4, i, 5) ** 2;
    bands[i] = limit(kick * Math.max(0, 1 - i / 4) + clap * Math.exp(-(((i - 7) / 2) ** 2)) * .8 + melody * (i > 2 ? .85 : .3));
  }
  return bands;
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
  static: () => state.color,
  aurora: (t, i, place, seed) => {
    const shift = seed * .17, light = .6 * swell(2 * place + t / 7 + shift) + .4 * swell(3 * place - t / 5);
    return scale(along(aurora, .6 * swell(place + t / 14 + shift) + .4 * swell(2 * place - t / 9)), .08 + .92 * light * light);
  },
  ocean: (t, i, place, seed) => {
    const height = .65 * swell(place - t / 6 + seed * .17) + .35 * swell(3 * place + t / 4);
    return mix(along(ocean, height), [208, 255, 255], limit((height - .82) * 4, 0, .7));
  },
  lava: (t, i, place, seed) => {
    const shift = seed * .17;
    return along(lava, (.45 * swell(place + t / 16 + shift) + .35 * swell(2 * place - t / 11) + .2 * swell(3 * place + t / 7 - shift) - .15) * 1.35);
  },
  rain: (t, i, place, seed) => {
    let light = .04;
    for (let drop = 0; drop < 4; drop++) {
      const local = t / 2.9 + drop / 4 + random(1, seed), cycle = Math.floor(local), strength = random(drop + cycle * 17, seed + 29);
      if (strength <= .2) continue;
      const behind = (local - cycle) * 1.21 - .05 - place;
      light = Math.max(light, (.4 + .6 * strength) * (behind < 0 ? Math.max(0, 1 + behind / .05) : Math.max(0, 1 - behind / .16) ** 2));
    }
    return scale(state.color, light);
  },
  comet: (t, i, place) => {
    const behind = wrap(t / 3 - place);
    return glowing(behind > .94 ? (behind - .94) / .06 : (1 - behind) ** 4);
  },
  lightning: (t, i, place, seed) => {
    const strike = Math.floor(t / 2.4), since = t - strike * 2.4 - .6 * random(strike, seed + 3);
    if (since < 0 || random(strike, seed + 5) > .8) return glowing(.03);
    const distance = Math.abs(place - random(strike, seed + 13)) / (.12 + .14 * random(strike, seed + 11));
    const light = (since < .12 ? since / .12 : Math.exp(-(since - .12) / .3)) * limit((1.75 - since) / .3);
    return glowing(.03 + .97 * light * Math.exp(-distance * distance));
  },
  candle: (t, i, place, seed) => {
    const light = .4 + .6 * (.5 * noise(t * 1.3, 0, seed) + .3 * noise(t * 4, 0, seed + 3) + .2 * noise(t * 3, i, seed + 7));
    return [255 * light, 118 * light ** 2, 22 * light ** 3];
  },
  heartbeat: t => {
    const beat = wrap(t / 1.4);
    return scale(state.color, .05 + .95 * Math.max(pulse(beat, .22), .65 * pulse(beat, .5)));
  },
  cycle: (t, i, place) => {
    const turn = Math.floor(t / 2.5), front = Math.min(1, (t / 2.5 - turn) / .7) * 1.25;
    return mix(hue(turn / 6), hue((turn + 1) / 6), limit((front - place) / .25));
  },
  gradient: (t, i, place) => mix(state.color, state.second, swell(place - t / 8)),
  music: (t, i, place) => {
    const heard = hear(t), at = place * 11, band = Math.min(Math.floor(at), 11), next = Math.min(band + 1, 11);
    const level = heard[band] + (heard[next] - heard[band]) * (at - band);
    return scale(mix(state.color, state.second, place), .06 + .94 * limit(Math.max(level, .4 * heard[0])));
  }
};
// Before the app connects them, each brand does its own thing.
const alone = {
  fans: (t, i, place) => hue(place + t * .3),
  memory: () => [255, 30, 20],
  card: () => [215, 228, 255],
  cooler: t => scale([150, 30, 255], .3 + .7 * Math.abs(Math.sin(t * .9))),
  strip: () => [255, 120, 0],
  keyboard: () => [0, 190, 120],
  mouse: () => [255, 60, 170],
  mat: (t, i, place) => hue(place - t * .12),
  headset: () => [60, 130, 255]
};

// The moment to show when nothing may move. Some effects are dark most of the time.
export const stillAt = () => ({ heartbeat: .31, lightning: 108.5, music: 2.65 })[state.effect] ?? 2.5;

// A light has a kind, an index, a place, a seed, and "at": how far right it stands, from 0 to 1.
export const colorOf = (light, t) => light.at < state.front ? effects[state.effect](t, light.index, light.place, light.seed)
  : alone[light.kind](t, light.index, light.place);

const dock = byId('dock'), power = byId('power'), color = byId('color'), second = byId('second'), said = byId('said');
const usesColor = new Set(['starlight', 'breathing', 'static', 'rain', 'comet', 'lightning', 'heartbeat', 'gradient', 'music']);
let sweep = null;

const describe = () => {
  said.textContent = !state.on ? 'Off: every brand shows its own colors.'
    : state.effect === 'synapse' ? 'On: all lights follow Razer Synapse.'
    : state.effect === 'music' ? 'On: all lights move to music. This page plays a silent sample beat.'
    : 'On: all lights show this effect.';
};
const apply = () => {
  power.checked = state.on;
  dock.elements.effect.value = state.effect;
  color.parentElement.hidden = !usesColor.has(state.effect);
  second.parentElement.hidden = state.effect !== 'gradient' && state.effect !== 'music';
  const chosen = dock.querySelector('.effect input:checked').parentElement, row = chosen.parentElement;
  row.scrollTo({ left: chosen.offsetLeft - row.offsetLeft - (row.clientWidth - chosen.offsetWidth) / 2, behavior: still.matches ? 'auto' : 'smooth' });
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
for (const [input, name] of [[color, 'color'], [second, 'second']]) {
  input.value = toHex(state[name]);
  input.addEventListener('input', () => {
    touched = true;
    setLights({ on: true, [name]: [1, 3, 5].map(at => parseInt(input.value.slice(at, at + 2), 16)) });
  });
}
const row = dock.querySelector('fieldset');
for (const button of dock.querySelectorAll('.more')) button.addEventListener('click', () => {
  row.scrollBy({ left: button.value * row.clientWidth * .8, behavior: still.matches ? 'auto' : 'smooth' });
});
const edges = () => {
  dock.dataset.start = row.scrollLeft < 4;
  dock.dataset.end = row.scrollLeft + row.clientWidth > row.scrollWidth - 4;
};
row.addEventListener('scroll', edges, { passive: true });
addEventListener('resize', edges);
edges();
for (const button of document.querySelectorAll('[data-try]')) button.addEventListener('click', () => { touched = true; setLights({ on: true, effect: button.dataset.try }); });

// The page itself is lit by the same effect.
const glow = byId('glow'), maker = document.querySelector('.maker img');
const ambient = () => {
  const t = still.matches ? stillAt() : performance.now() / 1000;
  const parts = [0, 1].map(i => state.on ? effects[state.effect](t, i * 9, i * .45, 3) : i ? [255, 60, 20] : [70, 60, 255]);
  parts.forEach((part, i) => {
    const css = `rgb(${part.map(Math.round).join()})`;
    glow.children[i].style.backgroundColor = css;
    maker?.style.setProperty(i ? '--lit-b' : '--lit-a', css);
  });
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
