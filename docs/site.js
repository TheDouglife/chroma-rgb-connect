// Release line: version, date and size of the newest installer, straight from GitHub.
{
  const lines = document.querySelectorAll('[data-release]');
  fetch('https://api.github.com/repos/TheDouglife/chroma-rgb-connect/releases/latest')
    .then(response => response.ok ? response.json() : Promise.reject(response.status))
    .then(release => {
      const installer = release.assets.find(asset => asset.name === 'ChromaRGBConnectSetup-latest.exe');
      if (!installer) return;
      const date = new Date(release.published_at).toLocaleDateString('en', { year: 'numeric', month: 'long', day: 'numeric' });
      const version = release.tag_name.replace(/^v/, '');
      const size = Math.round(installer.size / 1048576);
      for (const line of lines) line.textContent = `Version ${version}, released ${date}. ${size} MB, free and open source.`;
    })
    .catch(() => {}); // The text already in the page stays.
}

// The bench: draws the hardware, then lights it the way the app does.
const bench = document.getElementById('bench');
if (bench) {
  const still = matchMedia('(prefers-reduced-motion: reduce)');
  const rect = (x, y, w, h, r, name) => `<rect class="${name}" x="${x}" y="${y}" width="${w}" height="${h}" rx="${r}"/>`;
  const led = (x, y, w, h, r = 3) => rect(x, y, w, h, r, 'led');
  const range = (count, draw) => Array.from({ length: count }, (_, i) => draw(i)).join('');

  const draw = {
    fans: () => range(3, fan => {
      const cx = 88 + fan * 182, cy = 88;
      const at = (angle, radius) => `${cx + Math.cos(angle) * radius} ${cy + Math.sin(angle) * radius}`;
      return rect(cx - 86, 2, 172, 172, 16, 'case')
        + `<circle class="part" cx="${cx}" cy="${cy}" r="78"/>`
        + range(7, i => {
          const a = i / 7 * Math.PI * 2;
          return `<path class="detail" d="M${at(a, 24)}Q${at(a + .25, 44)} ${at(a + .75, 56)}"/>`;
        })
        + `<circle class="case" cx="${cx}" cy="${cy}" r="24"/>`
        + range(20, i => {
          const a = i / 20 * Math.PI * 2;
          return `<circle class="led" cx="${cx + Math.cos(a) * 67}" cy="${cy + Math.sin(a) * 67}" r="6"/>`;
        });
    }),
    memory: () => range(4, stick => {
      const x = 6 + stick * 45;
      return rect(x, 2, 32, 172, 5, 'case') + rect(x + 7, 112, 18, 48, 2, 'part')
        + range(6, i => led(x + 9, 12 + i * 16, 14, 11));
    }),
    card: () => rect(2, 22, 476, 140, 12, 'case')
      + range(3, i => `<circle class="part" cx="${88 + i * 152}" cy="102" r="50"/><circle class="detail" cx="${88 + i * 152}" cy="102" r="15"/>`
        + range(9, blade => {
          const a = blade / 9 * Math.PI * 2, x = 88 + i * 152;
          return `<path class="detail" d="M${x + Math.cos(a) * 16} ${102 + Math.sin(a) * 16}L${x + Math.cos(a + .5) * 44} ${102 + Math.sin(a + .5) * 44}"/>`;
        }))
      + rect(60, 162, 170, 12, 2, 'part')
      + range(22, i => led(20 + i * 20.2, 30, 14, 9)),
    keyboard: () => {
      const rows = [Array(15).fill(1), [1.5, ...Array(12).fill(1), 1.5], [1.8, ...Array(11).fill(1), 2.2], [2.3, ...Array(10).fill(1), 2.7], [1.3, 1.3, 1.3, 6, 1.2, 1.3, 1.3, 1.3]];
      return rect(2, 2, 756, 232, 14, 'case') + rows.map((row, y) => {
        const unit = 732 / row.reduce((sum, width) => sum + width);
        let x = 14;
        return row.map(width => {
          const key = led(x + 3, 14 + y * 42, width * unit - 6, 36, 6);
          x += width * unit;
          return key;
        }).join('');
      }).join('');
    },
    mouse: () => `<path class="case" d="M55 2C88 2 102 30 102 74C108 132 108 214 55 214C2 214 2 132 8 74C8 30 22 2 55 2Z"/><path class="detail" d="M55 4V92M9 92Q55 108 101 92"/>`
      + led(48, 30, 14, 36, 7)
      + range(7, i => led(15 + i * 12, 176 + Math.sin(i / 6 * Math.PI) * 16, 8, 8, 4)),
    board: () => rect(2, 2, 348, 212, 8, 'case') + rect(120, 34, 84, 84, 4, 'part') + rect(134, 48, 56, 56, 3, 'detail')
      + range(4, i => rect(232 + i * 16, 24, 9, 112, 2, 'part')) + rect(24, 22, 52, 128, 6, 'part') + rect(98, 160, 200, 13, 3, 'part') + rect(98, 184, 200, 13, 3, 'part')
      + range(7, i => led(44, 34 + i * 16, 12, 10)) + range(9, i => led(322, 30 + i * 18, 11, 11)),
    strip: () => rect(-400, 2, 2000, 26, 4, 'case') + range(40, i => led(9 + i * 30, 9, 13, 13))
  };
  for (const svg of bench.querySelectorAll('[data-draw]')) svg.innerHTML = draw[svg.dataset.draw]();

  const razer = new Set(['keyboard', 'mouse']);
  const hsl = (h, s, l) => {
    const f = n => {
      const k = (n + h * 12) % 12;
      return Math.round(255 * (l - s * Math.min(l, 1 - l) * Math.max(-1, Math.min(k - 3, 9 - k, 1))));
    };
    return [f(0), f(8), f(4)];
  };
  // Each effect gives the color at a position from 0 (left) to 1 (right) and a time in seconds.
  const effects = {
    wave: (x, t) => hsl((((x * .9 - t * .16) % 1) + 1) % 1, 1, .55),
    spectrum: (x, t) => hsl((t * .07 + .28) % 1, 1, .55),
    breathing: (x, t) => {
      const level = .08 + .92 * (.5 - .5 * Math.cos(t * 1.7 + 2.6));
      return [40, 235, 150].map(channel => channel * level);
    },
    fire: (x, t) => {
      const heat = .5 + .28 * Math.sin(t * 5.1 + x * 19) + .22 * Math.sin(t * 8.3 - x * 31);
      return hsl(.01 + heat * .1, 1, .32 + heat * .26);
    }
  };
  // What other brands show on their own: each one does its own thing.
  const alone = {
    fans: (i, t) => hsl((i / 20 + t * .3) % 1, 1, .55),
    memory: () => [255, 40, 30],
    card: () => [225, 235, 255],
    board: (i, t) => [130, 40, 255].map(channel => channel * (.35 + .65 * Math.abs(Math.sin(t * .9)))),
    strip: () => [20, 90, 255]
  };

  const sharp = document.getElementById('leds'), glow = document.getElementById('glow');
  const sharpPen = sharp.getContext('2d'), glowPen = glow.getContext('2d');
  const margin = 60, glowScale = .25;
  const chips = [...document.querySelectorAll('#chips i')];
  const connect = document.getElementById('connect'), state = document.getElementById('state');
  let lights = [], ratio = 1, effect = 'wave', front = 2, frame = 0, last = 0;

  const measure = () => {
    const box = bench.getBoundingClientRect();
    lights = [];
    for (const svg of bench.querySelectorAll('[data-draw]')) {
      const kind = svg.dataset.draw;
      svg.querySelectorAll('.led').forEach((node, index) => {
        const b = node.getBoundingClientRect();
        const x = b.left - box.left, scale = b.width / node.getBBox().width;
        const corner = node.tagName === 'circle' ? b.width / 2 : node.rx.baseVal.value * scale;
        lights.push({ kind, index, x: x + margin, y: b.top - box.top + margin, w: b.width, h: b.height, corner, at: (x + b.width / 2) / box.width });
      });
    }
    const width = box.width + margin * 2, height = box.height + margin * 2;
    ratio = Math.min(devicePixelRatio || 1, 2);
    for (const [canvas, scale] of [[sharp, ratio], [glow, glowScale]]) {
      canvas.width = Math.round(width * scale);
      canvas.height = Math.round(height * scale);
      canvas.style.cssText = `left:${-margin}px;top:${-margin}px;width:${width}px;height:${height}px`;
    }
  };

  const paint = time => {
    const t = time / 1000;
    const five = [0, 1, 2, 3, 4].map(i => effects[effect](i / 5, t));
    sharpPen.setTransform(ratio, 0, 0, ratio, 0, 0);
    glowPen.setTransform(glowScale, 0, 0, glowScale, 0, 0);
    sharpPen.clearRect(0, 0, sharp.width, sharp.height);
    glowPen.clearRect(0, 0, glow.width / glowScale, glow.height / glowScale);
    for (const light of lights) {
      const color = razer.has(light.kind) ? effects[effect](light.at, t)
        // The app repeats the five colors from Synapse along each device.
        : light.at < front ? five[light.index % 5]
        : alone[light.kind](light.index, t);
      sharpPen.fillStyle = glowPen.fillStyle = `rgb(${color.map(Math.round).join()})`;
      sharpPen.beginPath();
      sharpPen.roundRect(light.x, light.y, light.w, light.h, light.corner);
      sharpPen.fill();
      glowPen.fillRect(light.x - 3, light.y - 3, light.w + 6, light.h + 6);
    }
    chips.forEach((chip, i) => { chip.style.background = `rgb(${five[i].map(Math.round).join()})`; });
  };

  // Turning the app on sweeps the effect across the bench from left to right.
  let sweepStart = null;
  const loop = time => {
    frame = requestAnimationFrame(loop);
    if (time - last < 32) return;
    last = time;
    if (sweepStart !== null) {
      front = (time - sweepStart) / 900;
      if (front > 1.1) { front = 2; sweepStart = null; }
    }
    paint(time);
  };
  const run = () => {
    cancelAnimationFrame(frame);
    if (still.matches) {
      front = connect.checked ? 2 : -1;
      paint(1200);
    } else if (visible && !document.hidden) {
      frame = requestAnimationFrame(loop);
    }
  };

  const setConnected = on => {
    connect.checked = on;
    state.textContent = on ? 'Everything follows the effect from Synapse.' : 'Only the Razer keyboard and mouse follow Synapse. Every other brand does its own thing.';
    sweepStart = on && !still.matches ? performance.now() : null;
    front = -1;
    run();
  };

  let visible = true, touched = false;
  const seen = new IntersectionObserver(entries => {
    for (const entry of entries) entry.target.shown = entry.isIntersecting;
    visible = bench.shown || chips[0].parentElement.shown;
    run();
  });
  seen.observe(bench);
  seen.observe(chips[0].parentElement);
  document.addEventListener('visibilitychange', run);
  still.addEventListener('change', run);
  new ResizeObserver(() => { measure(); if (still.matches) run(); }).observe(bench);

  document.getElementById('controls').addEventListener('submit', event => event.preventDefault());
  connect.addEventListener('change', () => { touched = true; setConnected(connect.checked); });
  for (const input of document.querySelectorAll('[name=effect]')) {
    if (input.checked) effect = input.value;
    input.addEventListener('change', () => { effect = input.value; run(); });
  }

  // Open with the lights out of step, then connect them once.
  measure();
  if (still.matches) setConnected(true);
  else {
    setConnected(false);
    setTimeout(() => { if (!touched) setConnected(true); }, 1600);
  }
}

// Hardware search over the app's own brand and device lists.
const find = document.getElementById('find');
if (find) {
  const count = document.getElementById('count'), results = document.getElementById('results');
  const limit = 60;
  const plural = (number, word) => `${number.toLocaleString('en')} ${word}${number === 1 ? '' : 's'}`;
  const matchCount = number => `${number.toLocaleString('en')} ${number === 1 ? 'match' : 'matches'}`;
  const row = (title, detail, risk) => {
    const item = document.createElement('li');
    const name = document.createElement('b');
    name.textContent = title;
    item.append(name);
    for (const [text, style] of [[detail, ''], [risk && 'Hardware risk: off until you accept a warning', 'risk']]) {
      if (!text) continue;
      const small = document.createElement('small');
      small.textContent = text;
      small.className = style;
      item.append(small);
    }
    return item;
  };

  fetch('devices.json').then(response => response.ok ? response.json() : Promise.reject(response.status)).then(brands => {
    const total = brands.reduce((sum, brand) => sum + brand.devices.length, 0);
    const show = () => {
      const words = find.value.toLowerCase().split(/\s+/).filter(Boolean);
      if (!words.length) {
        count.textContent = `${plural(brands.length, 'brand')} and ${plural(total, 'model name')}. Some of the longest lists:`;
        results.replaceChildren(...[...brands].sort((a, b) => b.devices.length - a.devices.length).slice(0, 12)
          .map(brand => row(brand.name, plural(brand.devices.length, 'model name'), brand.risk)));
        return;
      }
      if (words.includes('razer')) {
        count.textContent = 'Razer devices already follow Synapse, so they do not need this app.';
        results.replaceChildren();
        return;
      }
      const matches = [];
      for (const brand of brands) {
        for (const device of brand.devices) {
          const text = `${brand.name} ${device}`.toLowerCase();
          if (words.every(word => text.includes(word))) matches.push(row(device, brand.name, brand.risk));
        }
      }
      const brand = brands.find(({ name }) => words.some(word => word.length > 1 && name.toLowerCase().split(' ').includes(word)));
      if (!matches.length && brand) {
        count.textContent = `${brand.name} is on the list, but not under that model name. Many parts are listed by their lighting controller instead, so turn on ${brand.name} in the app and scan to find out.`;
        results.replaceChildren(row(brand.name, plural(brand.devices.length, 'model name'), brand.risk));
        return;
      }
      count.textContent = !matches.length ? 'No match. Try only the brand, or part of the model name.'
        : matches.length > limit ? `${matchCount(matches.length)}. Showing the first ${limit}. Add part of the model name to narrow it down.`
        : matchCount(matches.length);
      results.replaceChildren(...matches.slice(0, limit));
    };
    find.addEventListener('input', show);
    show();
  }).catch(() => {
    count.textContent = 'The list could not be loaded. Reload the page to try again.';
  });
}
