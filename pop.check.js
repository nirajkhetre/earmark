// Every pop-up in every state: does it play, and does its text fit? Open pop.html through a local server and run in its console:
// await (0, eval)(await (await fetch("pop.check.js")).text())
(async () => {
  const e = (level, out, worn, charging) => ({ level, out: !!out, worn: !!worn, charging: !!charging });
  const W = (l, r, c, x = {}) => ({ ears: { 1: l, 2: r, 3: c }, noise: 'max', smartLevel: 'mid', bass: 2, switches: { 4: true, 27: true, 29: true, 40: true }, ...x });
  const on = W(e(100, 1, 1), e(100, 1, 1), e(null)), off = { ...on, switches: {} }, chg = W(e(100, 0, 0, 1), e(100, 0, 0, 1), e(100, 0, 0, 1)), one = i => W(e(100, i === 0, i === 0), e(100, i === 1, i === 1), e(100)), low = W(e(10, 1, 1), e(20, 1, 1), e(20));
  const L = [], add = (n, s, m) => L.push([n, s, m]), modes = ['off', 'clear', 'low', 'mid', 'max', 'smart'];
  for (const [n, s] of Object.entries({ on, off, chg, one0: one(0), one1: one(1), low }))
    for (const kind of ['link', 'gone', 'in', 'out', 'case', 'full', 'low']) for (const side of kind === 'full' || kind === 'low' ? [0, 1, 2, 3] : [0, 1, 2]) for (const noise of kind === 'in' ? modes : ['max']) add(`${kind} ${side} ${n} ${noise}`, { ...s, noise }, { kind, side });
  for (const kind of ['game', 'space', 'bass']) for (const s of [on, off]) for (const x of [{}, { app: '' }, { app: 'valorant' }, { app: 'Visual Studio Code', also: ['noise', 'Bass'] }]) add(`${kind} ${s === on ? 'on' : 'off'} ${JSON.stringify(x)}`, s, { kind, side: 2, ...x });
  for (const noise of modes) for (const x of [{}, { app: '' }, { app: 'valorant' }]) add(`noise ${noise} ${JSON.stringify(x)}`, { ...on, noise }, { kind: 'noise', side: 2, ...x });
  for (const name of ['Balanced', 'Bass', 'Serenade', 'Night bus', 'My very long curve name for the train']) add('eq', on, { kind: 'eq', side: 2, name });
  for (const name of ['OnePlus 13', "Someone's very long tablet name"]) for (const side of [0, 1]) add('move', on, { kind: 'move', side, name });
  for (const name of ['on', 'off']) add('mic', on, { kind: 'mic', name }); add('talk', on, { kind: 'talk' });
  for (const app of ['Spotify', 'Visual Studio Code']) { for (const noise of modes) add('ask', { ...on, noise }, { kind: 'ask', app, name: noise, also: ['noise'] }); add('ask', on, { kind: 'ask', app, name: 'Serenade', also: ['eq'] }); add('ask', on, { kind: 'ask', app, name: 'off', also: ['game'] }); add('kept', on, { kind: 'kept', app }); }
  // other models: long names, one strength of noise cancelling, six bands, a neckband with one battery
  const other = { ...on, own: false, name: 'OnePlus BulletsWireless Z2 ANC', modes: ['off', 'clear', 'max', 'adaptive'], game: 6, bass: null, switches: { 6: true, 29: true } }, neck = { ...other, neck: true, ears: { 1: e(100, 1), 2: e(null, 1), 3: e(null) } };
  for (const [n, s] of Object.entries({ other, neck })) {
    for (const kind of ['link', 'gone', 'low', 'full']) add(`${kind} ${n}`, s, { kind, side: 2 });
    for (const noise of other.modes) for (const kind of ['noise', 'in']) add(`${kind} ${noise} ${n}`, { ...s, noise }, { kind, side: kind === 'in' ? 0 : 2 });
    for (const kind of ['game', 'bass']) add(`${kind} ${n}`, s, { kind, side: 2 });
  }
  for (const name of ['Natural Inspiration', 'Dynaudio Original', 'Thundering Bass']) add('eq other', other, { kind: 'eq', side: 2, name });
  add('eq six', other, { kind: 'eq', side: 2, name: 'Night bus', gains: [4, 2, -1, 1, 3, 2] });
  // any other maker: headphones with one battery, earbuds without any noise control
  const any = { ...other, any: true, name: 'boAt Rockerz 550', modes: [], game: null, bass: null, switches: {} }, over = { ...any, over: true, neck: true, ears: { 1: e(100, 1), 2: e(null, 1), 3: e(null) } }, long = { ...over, name: 'Bose QuietComfort Ultra Headphones' };
  // on a cable or USB: no battery, nothing but their name
  const bare = { ...over, bare: true, noise: null, ears: { 1: e(null, 1), 2: e(null, 1), 3: e(null) } };
  for (const s of [{ ...bare, name: 'Headphones' }, { ...bare, name: 'PRO X Wireless Gaming Headset' }, { ...bare, over: false, name: 'Headset Earphone' }]) add(`link ${s.name}`, s, { kind: 'link', side: 2 });
  for (const [n, s] of Object.entries({ any, over, long, realme: { ...other, name: 'realme Buds T500 Pro Harry Potter Edition' } })) {
    for (const kind of ['link', 'gone', 'low', 'full']) add(`${kind} ${n}`, s, { kind, side: 2 });
    for (const noise of ['off', 'clear', 'adaptive', 'max']) add(`noise ${noise} ${n}`, { ...s, noise }, { kind: 'noise', side: 2 });
  }
  // Nothing and CMF: their own words, a level without a sign, headphones that have controls
  const words = { max: 'High', mid: 'Mid', smart: 'Adaptive', 6: 'Low lag mode', 27: 'Spatial audio', 29: 'Bass Enhance' }, ear = { ...on, nt: true, own: false, name: 'Nothing Ear (stick)', modes, game: 6, words, switches: { 4: true, 6: true, 27: true, 29: true } }, phones = { ...ear, over: true, neck: true, name: 'Nothing Headphone (1) Pro', space: 'Head tracking', ears: { 1: e(100, 1), 2: e(null, 1), 3: e(null) } };
  for (const [n, s] of Object.entries({ ear, phones, earOff: { ...ear, switches: { 6: false, 27: false, 29: false } } })) {
    for (const kind of ['link', 'gone', 'low', 'full', 'game', 'space', 'bass']) for (const x of [{}, { app: 'valorant' }]) add(`${kind} ${n} ${JSON.stringify(x)}`, s, { kind, side: 2, ...x });
    for (const noise of modes) for (const kind of n === 'phones' ? ['noise'] : ['noise', 'in']) add(`${kind} ${noise} ${n}`, { ...s, noise }, { kind, side: 2 });
  }
  for (const name of ['Dirac OPTEO', 'Immersion Boost', 'Enhance Vocals']) add('eq nothing', ear, { kind: 'eq', side: 2, name });
  add('eq three', ear, { kind: 'eq', side: 2, name: 'Custom', gains: [4, 0, -2] });
  const cut = [], broke = []; loud = false;
  for (const [n, s, m] of L) {
    state = structuredClone(s); up = false; now = null; $('#words').classList.remove('on');
    try { play(m); } catch (x) { broke.push(n + ': ' + x.message); continue; }
    await new Promise(r => setTimeout(r, 6));
    for (const q of ['p', 'h1']) { const t = $(q), c = t.querySelector('i:last-child') ?? t; const r = new Range(); r.selectNodeContents(c); const need = r.getBoundingClientRect().width, has = c.getBoundingClientRect().width; if (t.textContent && need > has + .05) cut.push(`${n} | "${t.textContent}" ${need.toFixed(1)}>${has.toFixed(1)}`); }
  }
  timers.forEach(clearTimeout); clearTimeout(closing);
  return JSON.stringify({ tested: L.length, broke, cut: cut.length, first: cut.slice(0, 60) }, null, 1);
})()
