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
      for (const line of lines) line.textContent = `Version ${version}, released ${date}. ${size}\u00a0MB, free.`;
    })
    .catch(() => {}); // The text already in the page stays.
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
    // An example model fills in the search and takes you there.
    for (const example of document.querySelectorAll('.kinds button')) example.addEventListener('click', () => {
      find.value = example.value;
      show();
      find.focus({ preventScroll: true });
      document.getElementById('hardware').scrollIntoView();
    });
    show();
  }).catch(() => {
    count.textContent = 'The list could not be loaded. Reload the page to try again.';
  });
}

// A link to one of the fixes opens it.
const fix = location.hash.length > 1 && document.getElementById(location.hash.slice(1));
if (fix && fix.tagName === 'DETAILS') { fix.open = true; fix.scrollIntoView(); }
