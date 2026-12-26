'use strict';
const $ = s => document.querySelector(s), main = $('#main');
let S = null, page = 'home', cat = 'Most used', find = '', calls = 0;
const waiting = new Map();
const call = (method, args) => new Promise((ok, no) => { const id = ++calls; waiting.set(id, { ok, no }); chrome.webview.postMessage({ id, method, args: args || {} }); });
const h = (tag, props, ...kids) => {
  const e = document.createElement(tag);
  for (const [k, v] of Object.entries(props || {})) k.startsWith('on') ? e.addEventListener(k.slice(2), v) : k in e && k !== 'list' ? e[k] = v : e.setAttribute(k, v);
  e.append(...kids.flat().filter(k => k !== null && k !== undefined && k !== false)); return e;
};
let toastTimer;
const toast = (text, err) => { const t = $('#toast'); t.textContent = text; t.className = 'on' + (err ? ' err' : ''); clearTimeout(toastTimer); toastTimer = setTimeout(() => t.className = '', err ? 9000 : 4000); };
const act = f => async (...a) => { try { return await f(...a); } catch (e) { toast(e.message || String(e), true); } };
const size = b => b > 1e9 ? (b / 1073741824).toFixed(1) + ' GB' : b > 1e6 ? (b / 1048576).toFixed(1) + ' MB' : Math.ceil(b / 1024) + ' KB';
const btn = (text, on, cls) => h('button', { type: 'button', className: 'b ' + (cls || ''), onclick: act(on) }, text);

const LAUNCH = [
  { k: 'console', l: 'Console quality', d: 'Series X looks best. Series S needs less video memory.', c: [['series-x', 'Series X'], ['series-s', 'Series S']] },
  { k: 'resolution', l: 'Resolution', d: 'The size the game is shown at. Upscaling draws it smaller first.', c: () => [['default', 'Auto (' + S.screen + ')'], ...RESOLUTIONS.map(r => [r, r])] },
  { k: 'skipIntro', l: 'Skip intro videos' }, { k: 'autoMinimize', l: 'Minimise Suat while playing' },
  { k: 'gameLanguage', l: 'Game language', c: [['auto', 'Auto'], ...['en-US', 'fr-FR', 'de-DE', 'it-IT', 'es-ES', 'es-MX', 'pt-BR', 'pt-PT', 'ru-RU', 'pl-PL', 'ko-KR', 'zh-CN', 'zh-TW'].map(x => [x, x])] },
  { k: 'vsync', l: 'VSync', d: 'Stops tearing. Adds some input delay.' }, { k: 'allowTearing', l: 'Allow tearing', d: 'Lowest input delay, and needed for G-Sync and FreeSync.' },
  { k: 'ultrawide', l: 'Ultrawide options file', d: 'Uses uw-options.ini for size, FOV and HUD. Works with Resolution on Auto.' }, { k: 'noLetterbox', l: 'Remove cutscene black bars' },
  { k: 'rainFix', l: 'Rain fix', d: 'Brings back missing rain in free roam.' }, { k: 'weatherFix', l: 'Weather fix' }, { k: 'steadierSound', l: 'Steadier sound', d: 'A larger sound buffer, for crackling.' },
  { k: 'dlssPreset', l: 'DLSS model', c: [['default', 'Auto'], 'M', 'L', 'K', 'J'] }, { k: 'rrPreset', l: 'Ray reconstruction model', c: [['auto', 'Auto'], 'F', 'E', 'D', ['default', 'NVIDIA default']] },
  { k: 'dlssInt8', l: 'DLSS INT8', d: 'For RTX 20 and 30 cards.', c: [['off', 'Off'], ['auto-precision', 'Auto, quality'], ['auto-performance', 'Auto, speed'], 'm-int8', 'm-perf', 'l-int8', 'l-perf'] },
  { k: 'useMfgUnlocker', l: 'Unlock DLSS frame generation', d: 'For RTX 20, 30 and 40 cards. RTX 50 has it built in.' },
  { k: 'dsInput', l: 'PlayStation controller input', c: [['auto', 'Auto'], ['native', 'Native'], ['sdl', 'SDL']] }, { k: 'dsTriggers', l: 'Adaptive triggers' },
  { k: 'dsTriggerStrength', l: 'Trigger strength', c: [['strong', 'Strong'], ['medium', 'Medium'], ['weak', 'Weak'], ['off', 'Off']] }, { k: 'dsHaptics', l: 'DualSense haptics' },
  { k: 'dsLightbar', l: 'Light bar', c: ['dynamic', 'off', 'blue', 'red', 'amber', 'magenta', 'white'].map(x => [x, x[0].toUpperCase() + x.slice(1)]) },
  { k: 'prepareMode', l: 'Shader preparation', d: 'Full takes longest and stutters least.', c: [['full', 'Full'], ['balanced', 'Balanced'], ['fast', 'Fast']] },
  { k: 'lazyPipelines', l: 'Build shaders only when needed', d: 'Starts sooner but stutters more.' }, { k: 'hidePipelineBanner', l: 'Hide the shader notice' },
  { k: 'subrenderWorkers', l: 'Rendering threads', c: [['0', 'Auto'], '5', '6', '7', '8'] }, { k: 'asyncCompute', l: 'Async compute' },
  { k: 'streamBudget', l: 'Streaming memory budget', d: 'In MB, at least 512. Empty is automatic.', t: 1 }, { k: 'cardBudget', l: 'Video memory budget', d: 'In MB, at least 512. Empty is automatic.', t: 1 },
  { k: 'keptMipsMb', l: 'Kept textures', d: 'In MB. Empty is automatic.', t: 1 }, { k: 'dstorageCacheGb', l: 'Streaming cache limit', d: 'In GB. Empty is automatic.', t: 1 }, { k: 'mipBias', l: 'Texture sharpness bias', d: 'Below 0 is sharper. Empty is automatic.', t: 1 },
  { k: 'disableNativeMods', l: 'Start without mods' }, { k: 'gpuCrashDiagnostics', l: 'Graphics crash details', d: 'Slows the game. Only for finding a crash.' },
  { k: 'customEnv', l: 'Extra engine variables', d: 'LARP_NAME=value, with a semicolon between two of them.', t: 1 },
];
const PRESETS = {
  'Smooth': { about: 'Even frame times, cheaper reflections', set: { frame_pacing: 'on', full_reflections: 'off' } },
  'Sharp': { about: 'Full reflections, no blur effects', set: { full_reflections: 'on', depth_of_field: 'off', motion_blur: 'off', vignette: 'off', dark_edges: 'off' } },
  'More FPS': { about: 'Lower upscaling quality, fewer people and cars', set: { upscaler_mode: 'performance', full_reflections: 'off', raw_reflections: 'off', crowd_density: '75%', traffic_density: '75%' } },
};
const PADS = [['Moving', { MoveUp: 'Forward', MoveDown: 'Back', MoveLeft: 'Left', MoveRight: 'Right', Sprint: 'Auto-sprint', Dive: 'Dive', Focus: 'Focus' }],
  ['Buttons', { A: 'A: run, confirm', B: 'B: reload, back', X: 'X: jump', Y: 'Y: enter vehicle', LB: 'LB: weapon wheel', RB: 'RB: cover', LT: 'LT: aim', RT: 'RT: shoot', LS: 'Left stick press', RS: 'Right stick press', Menu: 'Pause', View: 'Camera', DpadUp: 'D-pad up', DpadDown: 'D-pad down', DpadLeft: 'D-pad left', DpadRight: 'D-pad right' }],
  ['Extra actions', { QuickThrow: 'Quick throw', SwitchShoulder: 'Switch shoulder', Headlights: 'Headlights', VehicleAim: 'Aim in vehicles', Handbrake: 'Handbrake', RightStickMouse: 'Mouse as right stick', LookUp: 'Look up', LookDown: 'Look down', LookLeft: 'Look left', LookRight: 'Look right' }],
  ['Aircraft', { AircraftYawLeft: 'Yaw left', AircraftYawRight: 'Yaw right', AircraftPitchForward: 'Pitch forward', AircraftPitchBack: 'Pitch back', AircraftRollLeft: 'Roll left', AircraftRollRight: 'Roll right', AircraftFire: 'Fire', AircraftGear: 'Landing gear' }]];
const KEYOPTS = [['Enabled', 'Keyboard and mouse', 'sw'], ['Sensitivity', 'Mouse sensitivity', 'num'], ['AimSensitivity', 'Aim sensitivity', 'num'], ['InvertY', 'Invert mouse up and down', 'sw'], ['NativeAim', 'Direct mouse aim', 'sw'], ['MenuMouse', 'Mouse in menus', 'sw'], ['KeyboardDriving', 'Keyboard vehicle controls', 'sw'], ['NativeActions', 'Extra PC keys', 'sw'], ['WheelWeaponSwitch', 'Mouse wheel switches weapons', 'sw'],
  ['Prompts', 'Button icons', [['auto', 'Auto'], ['keys', 'Keyboard'], ['xbox', 'Xbox'], ['playstation', 'PlayStation']]], ['SprintMode', 'Sprint input', [['tap', 'Tap'], ['click', 'Click'], ['hold', 'Hold'], ['holda', 'Hold A']]], ['VehicleAutoCenter', 'Vehicle camera auto-centre', [['auto', 'After 1.5 s'], ['on', 'Console'], ['off', 'Off']]]];

const SETUPS = [['own', 'My own', 'Your settings, exactly as you left them'], ['balanced', 'Balanced', 'Looks good and stays at an even 40 FPS. The one for missions'], ['fastest', 'Fastest', 'The most FPS, but less even. Softer picture, emptier streets']];
// What most people change, first. The cost is how much a setting slowed the game down when it was measured: 0 none, 1 little, 2 some, 3 a lot.
const MAIN = ['upscaler', 'upscaler_mode', 'frame_generation', 'frame_rate', 'draw_scale', 'crowd_density', 'traffic_density', 'full_reflections', 'global_illumination_quality', 'local_shadow_quality', 'texture_detail', 'motion_blur', 'perf_overlay'];
const COST = { upscaler: 3, upscaler_mode: 3, draw_scale: 3, crowd_density: 2, traffic_density: 2, lod_scale: 2, global_illumination_quality: 1, local_shadow_quality: 1, rt_directional_shadows: 0, volumetrics_quality: 0, water_quality: 0, vrs_enabled: 0, small_cull_threshold: 0, tessellation: 0, lighting_quality: 0, bvh_quality: 0, rt_dynamic_shadows: 0 };

// What stands on a key in the keyboard picture.
const SHORT = { MoveUp: 'Ahead', MoveDown: 'Back', MoveLeft: 'Left', MoveRight: 'Right', Sprint: 'Sprint', Dive: 'Dive', Focus: 'Focus', A: 'Run', B: 'Reload', X: 'Jump', Y: 'Get in', LB: 'Weapons', RB: 'Cover', LT: 'Aim', RT: 'Shoot', LS: 'Stick', RS: 'Stick', Menu: 'Pause', View: 'View', DpadUp: 'Pad ↑', DpadDown: 'Pad ↓', DpadLeft: 'Pad ←', DpadRight: 'Pad →', QuickThrow: 'Throw', SwitchShoulder: 'Swap', Headlights: 'Lights', VehicleAim: 'Aim', Handbrake: 'Brake', RightStickMouse: 'Stick', LookUp: 'Look ↑', LookDown: 'Look ↓', LookLeft: 'Look←', LookRight: 'Look→', AircraftYawLeft: 'Yaw ←', AircraftYawRight: 'Yaw →', AircraftPitchForward: 'Pitch ↓', AircraftPitchBack: 'Pitch ↑', AircraftRollLeft: 'Roll ←', AircraftRollRight: 'Roll →', AircraftFire: 'Fire', AircraftGear: 'Gear', F9: 'FPS', F10: 'Menu' };

const pretty = c => /^(dlss|fsr|rcas|cas|nis|f\d+)$/.test(c) ? c.toUpperCase() : c === 'xess' ? 'XeSS' : /^[a-z]/.test(c) ? c[0].toUpperCase() + c.slice(1) : c;
const pairs = choices => choices.map(c => Array.isArray(c) ? c : [c, c]);
const select = (choices, value, change) => { const list = pairs(choices); if (!list.some(c => c[0] === value)) list.push([value, value]); const e = h('select', { onchange: () => change(e.value) }, list.map(([v, t]) => h('option', { value: v }, t))); e.value = value; return e; };
// A few choices are shown side by side, so one click is enough; many go in a menu.
const pick1 = (choices, value, change, label) => {
  const list = pairs(choices);
  if (list.length > 5 || list.reduce((n, c) => n + c[1].length, 0) > 44) return select(choices, value, change);
  const row = h('div', { className: 'seg', role: 'group', 'aria-label': label }, list.map(([v, t]) => { const b = h('button', { type: 'button', onclick: () => { if (b.getAttribute('aria-pressed') !== 'true') change(v); } }, t); b.setAttribute('aria-pressed', v === value); return b; }));
  return row;
};
const toggle = (on, change) => { const e = h('input', { type: 'checkbox', className: 'sw', checked: on, onchange: () => change(e.checked) }); return e; };
const item = (title, sub, control, extra) => { const id = 'c' + (++calls), c = control.matches?.('select,input') ? control : control.querySelector?.('select,input'); if (c) c.id = id; return h('div', { className: 'item' }, h('div', {}, h('div', {}, h(c ? 'label' : 'span', c ? { className: 't', htmlFor: id } : { className: 't' }, title), extra), sub && h('div', { className: 's' }, sub)), h('div', { className: 'ctl' }, control)); };
const head = (title, text, ...right) => h('header', { className: 'sign head' }, h('div', {}, h('h1', {}, title), h('p', {}, text)), h('div', { className: 'row' }, right));
const setLaunch = act(async (k, v) => { await call('setLaunch', { values: { [k]: v } }); S.launch[k] = v; });
const setGame = act(async values => { S.settings = await call('setSettings', { values }); });
const swap = (row, make) => { const n = make(), at = [...row.querySelectorAll('button,select,input')].indexOf(document.activeElement); row.replaceWith(n); n.querySelectorAll('button,select,input')[Math.max(at, 0)]?.focus(); };
const setup = async k => { if (S.setup === k) return; await call('setup', { name: k }); await refresh(); toast(k === 'own' ? 'Your own settings are back.' : SETUPS.find(s => s[0] === k)[1] + ' is on. Your own settings are kept.'); };

function launchItem(o) {
  const v = S.launch[o.k];
  if (o.t) { const e = h('input', { type: 'text', value: v ?? '', onchange: () => setLaunch(o.k, e.value.trim()) }); return item(o.l, o.d, e); }
  if (o.c) { const row = item(o.l, o.d, pick1(typeof o.c === 'function' ? o.c() : o.c, String(v), async x => { await setLaunch(o.k, x); swap(row, () => launchItem(o)); }, o.l)); return row; }
  return item(o.l, o.d, toggle(v === true, x => setLaunch(o.k, x)));
}
function gameItem(o) {
  const v = S.settings[o.k], known = o.c.includes(o.f), set = async x => { await setGame({ [o.k]: x === '' || x === o.f ? null : x }); swap(row, () => gameItem(o)); };
  const onoff = known && o.c.length === 2 && o.c.includes('on') && o.c.includes('off');
  const control = onoff ? toggle((v ?? o.f) === 'on', on => set(on ? 'on' : 'off')) : pick1([...(known ? [] : [['', o.f === 'game' ? 'Game’s own' : 'Automatic']]), ...o.c.map(c => [c, pretty(c)])], v ?? (known ? o.f : ''), set, o.l);
  const cost = COST[o.k], meter = cost === undefined ? null : h('span', { className: 'cost', title: 'Measured in the city and at the pier' }, h('i', {}, h('s')), ['No effect on speed', 'Little effect on speed', 'Some effect on speed', 'Big effect on speed'][cost]);
  if (meter) meter.dataset.c = cost;
  const back = v !== undefined && h('button', { type: 'button', className: 'undo', title: 'Back to ' + (o.f === 'game' ? 'the game’s own' : known ? pretty(o.f) : o.f), onclick: () => set('') }, 'Reset');
  const row = item(o.l, o.d + (o.r ? ' Used from the next start.' : ''), h('div', { className: 'ctl' }, back, control), meter);
  return row;
}

// Where a save stands: its name is the last story mission done.
function place(save) {
  const name = save.label.replace(/^\(Autosave\) /, ''), at = typeof STORY === 'undefined' ? -1 : STORY.steps.findIndex(s => s[0] === name);
  if (at < 0) return { name, chapter: 0, done: 0 };
  const last = at === STORY.steps.length - 1, next = STORY.steps[Math.min(at + 1, STORY.steps.length - 1)][1], mine = STORY.steps.map((s, i) => [s, i]).filter(([s]) => s[1] === next), inside = Math.max(0, at + 1 - mine[0][1]) / mine.length;
  return { name, chapter: next, title: STORY.chapters[next - 1], done: last ? 1 : (next - 1 + inside) / STORY.chapters.length };
}
const when = t => { const d = new Date(t * 1000), days = Math.round((new Date().setHours(0, 0, 0, 0) - new Date(d).setHours(0, 0, 0, 0)) / 864e5), clock = d.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }); return (days === 0 ? 'today' : days === 1 ? 'yesterday' : d.toLocaleDateString([], { day: 'numeric', month: 'long' })) + ' at ' + clock; };
const ARROW = '<svg viewBox="0 0 34 34" aria-hidden="true"><path d="M17 3v24M6.500 17.500 17 28l10.500-10.500" fill="none" stroke="currentColor" stroke-width="5"/></svg>';
const CITY = (() => { let s = '', x = 0, n = 7; const r = () => (n = (n * 73 + 41) % 997) / 997; while (x < 1600) { const w = 26 + r() * 46, t = 22 + r() * r() * 92, f = r() > .5 ? '#1a222c' : '#212a34'; s += `<path fill="${f}" d="M${x.toFixed(0)} 120V${(120 - t).toFixed(0)}h${w.toFixed(0)}v${t.toFixed(0)}z"/>`; for (let y = 120 - t + 7; y < 112; y += 9) for (let a = x + 5; a < x + w - 5; a += 8) if (r() > .72) s += `<path fill="${r() > .3 ? '#ffd98a' : '#cfe3ee'}" opacity="${(.35 + r() * .5).toFixed(2)}" d="M${a.toFixed(0)} ${y.toFixed(0)}h3v4h-3z"/>`; x += w + (r() > .8 ? 14 : 2); } return `<svg class="city" viewBox="0 0 1600 120" preserveAspectRatio="xMidYMax slice" aria-hidden="true">${s}</svg>`; })();

const pages = {
  async home() {
    const run = S.running, ready = S.engine && S.parts && S.gameOk, save = (await call('saves'))[0], at = save && place(save), g = S.settings, hours = S.playSeconds / 3600;
    const night = h('div', { className: 'night' }); night.innerHTML = CITY + '<div class="ground"><div class="road"></div></div>';
    const road = night.querySelector('.road'); road.dataset.pace = S.setup;
    const lane = (tag, k, ...kids) => { const b = h('button', { type: 'button', className: tag, disabled: !!run, onclick: act(() => setup(k)) }, kids); b.setAttribute('aria-pressed', S.setup === k); return b; };
    SETUPS.forEach(([k]) => { const b = lane('lane', k); b.tabIndex = -1; b.setAttribute('aria-hidden', 'true'); road.append(b); });
    const gantry = h('div', { className: 'gantry', role: 'group', 'aria-label': 'Choose how the game runs', title: run ? 'Close the game to change lanes' : '' }, h('div', { className: 'truss' }), SETUPS.map(([k, l, d]) => { const b = lane('', k, h('b', {}, l), h('span', {}, d)); b.insertAdjacentHTML('beforeend', ARROW); return b; }));
    const light = h('button', { type: 'button', className: 'signal ' + (run === 'play' ? 'run' : run ? 'wait' : ready ? 'go' : ''), disabled: !run && !ready, onclick: act(async () => { if (!run) return void await call('play'); if (await ask(run === 'play' ? 'Close the game?' : 'Stop preparing shaders?', run === 'play' ? 'Progress since the last save is lost.' : 'You can carry on later.', 'Stop')) await call('stop'); }) }, h('span', { className: 'lamps' }, h('i'), h('i'), h('i')), h('b', {}, run ? 'Stop' : 'Play'));
    const title = run === 'play' ? 'The game is running' : run ? 'Preparing shaders' : !S.parts ? 'Add the engine files' : !S.gameOk ? 'Where is your game?' : save ? at.name : 'A new story';
    const text = run ? S.gpu : !S.parts ? 'Suat takes some files from your own VODKA 0.9.1. Choose its folder; nothing there is changed.' : !S.gameOk ? 'Choose the folder with your copy of the game, then you can start.' : save ? `${at.chapter ? 'Chapter ' + at.chapter + ', ' + at.title + '. ' : ''}Saved ${when(save.time)}.` : 'No saves yet. The game starts from the beginning.';
    night.append(gantry, h('div', { className: 'trip' }, h('div', { className: 'where' }, h('b', {}, title), h('span', { id: 'live' }, text)), run ? null : !S.parts ? btn('Choose VODKA folder', addParts, 'main') : !S.gameOk ? btn('Choose game folder', pick, 'main') : null, light));
    const fact = (k, v) => h('div', {}, k, h('b', {}, v));
    const prepare = btn('Prepare shaders', async () => { await call('prepare'); }, 'small'); prepare.disabled = !!run || !ready; prepare.title = 'Builds them all now, so the game stutters less later';
    main.append(night, h('div', { className: 'facts' },
      fact('Resolution', S.launch.resolution === 'default' ? S.screen.replace('x', ' × ') : S.launch.resolution.replace('x', ' × ')), fact('Upscaling', g.upscaler === 'off' ? 'the game’s own' : g.upscaler && g.upscaler !== 'default' ? g.upscaler.toUpperCase() + (g.upscaler_mode && g.upscaler_mode !== 'default' ? ', ' + g.upscaler_mode : '') : 'automatic'), fact('Frame generation', g.frame_generation && !['off', 'default'].includes(g.frame_generation) ? g.frame_generation : 'off'), fact('Played', hours < 1 ? Math.round(hours * 60) + ' min' : hours.toFixed(1) + ' hours'),
      h('div', { className: 'row' }, btn('Bring things over from Vodka', welcome, 'small'), prepare)));
  },
  settings() {
    const cats = ['Most used', 'Launch', ...new Set(SETTINGS.map(s => s.g))].sort((a, b) => ORDER.indexOf(a) - ORDER.indexOf(b));
    const list = h('div', {}), side = h('div', { className: 'cats' });
    const draw = () => {
      const q = find.trim().toLowerCase(), hit = o => (o.l + ' ' + (o.d || '') + ' ' + o.k).toLowerCase().includes(q);
      const L = LAUNCH.filter(o => q ? hit(o) : cat === 'Launch'), G = q ? SETTINGS.filter(hit) : cat === 'Most used' ? MAIN.map(k => SETTINGS.find(s => s.k === k)).filter(Boolean) : SETTINGS.filter(o => o.g === cat);
      side.replaceChildren(...cats.map(c => { const b = h('button', { type: 'button', onclick: () => { cat = c; find = search.value = ''; draw(); main.scrollTop = 0; } }, c); if (!q && c === cat) b.setAttribute('aria-current', 'true'); return b; }));
      const lanes = !q && cat === 'Most used' ? h('div', { className: 'list', style: 'margin-bottom:18px' }, item('Setup', SETUPS.find(s => s[0] === S.setup)[2] + '.', S.running ? h('span', { className: 'dim' }, 'Close the game to change') : pick1(SETUPS.map(s => [s[0], s[1]]), S.setup, act(setup), 'Setup'))) : null;
      list.replaceChildren(...[lanes, L.length + G.length ? h('div', { className: 'list' }, L.map(launchItem), G.map(gameItem)) : h('div', { className: 'empty' }, 'Nothing is called “' + find + '”. Try a shorter word, such as “shadow”.')].filter(Boolean));
    };
    const search = h('input', { type: 'search', placeholder: 'Find a setting', value: find, 'aria-label': 'Find a setting', oninput: () => { find = search.value; draw(); } });
    const own = select([['', 'My profiles'], ...S.profiles.map(p => [p, p])], '', act(async n => { if (n && await ask('Switch to “' + n + '”?', 'This replaces the current settings. Save them as a profile first if you want them back.', 'Switch')) { await call('applyProfile', { name: n }); await refresh(); toast('Using “' + n + '”.'); } else own.value = ''; }));
    own.setAttribute('aria-label', 'My profiles');
    main.append(head('Settings', 'Changes are saved right away. The bars show how much a setting matters for speed.', search, S.profiles.length > 0 && own),
      h('div', { className: 'split' }, side, h('div', {}, list,
        h('h2', {}, 'All at once'), h('div', { className: 'bar' }, Object.entries(PRESETS).map(([n, p]) => { const b = btn(n, async () => { await setGame(p.set); draw(); toast(n + ': ' + p.about.toLowerCase() + '.'); }); b.title = p.about; return b; }),
          btn('Save as a profile', async () => { const n = await askText('Save these settings as a profile', 'Profile name'); if (n) { await call('saveProfile', { name: n }); await refresh(); toast('Profile saved.'); } }), S.profiles.length > 0 && btn('Delete a profile', async () => { const n = await askChoice('Delete which profile?', S.profiles); if (n) { await call('deleteProfile', { name: n }); await refresh(); } }),
          btn('Reset everything', async () => { if (await ask('Reset every game setting?', 'Your Launch options, keys and profiles stay.', 'Reset')) { await call('resetSettings'); await refresh(); } }, 'danger')))));
    draw();
  },
  keys() {
    const K = S.bindings, save = act(async (k, v) => { S.bindings = await call('setBindings', { values: { [k]: v } }); board(); });
    const names = k => { const v = S.bindings[k]; return !v || /^none$/i.test(v) ? [] : v.split(/\s*,\s*/); }, short = l => l.replace(/^[^:]+: /, '');
    const all = PADS.flatMap(([, keys], g) => Object.entries(keys).map(([k, l]) => [k, short(l), g])), keyOf = (o, f) => (S.settings[o] || f).toUpperCase();
    const same = (key, n) => { key = key.toLowerCase(); n = n.toLowerCase(); return key === n || (n === 'shift' || n === 'ctrl' || n === 'alt') && key.slice(1) === n; };
    const ROWS = [[['Esc:Esc', '::1', 'F1', 'F2', 'F3', 'F4', '::.5', 'F5', 'F6', 'F7', 'F8', '::.5', 'F9', 'F10', 'F11', 'F12'], ['Mouse1:Left click', 'Mouse3:Wheel click', 'Mouse2:Right click']],
      [['0xC0:`', ...'1234567890', '0xBD:-', '0xBB:=', 'Backspace:Backspace:2'], ['Insert:Ins', 'Home', 'PageUp:PgUp', 'Mouse4:Side 1', 'Mouse5:Side 2']],
      [['Tab:Tab:1.500', ...'QWERTYUIOP', '0xDB:[', '0xDD:]', '0xDC:\\:1.500'], ['Delete:Del', 'End', 'PageDown:PgDn', 'WheelUp:Wheel ↑', 'WheelDown:Wheel ↓']],
      [['CapsLock:Caps:1.800', ...'ASDFGHJKL', '0xBA:;', "0xDE:'", 'Enter:Enter:2.200'], ['::5']],
      [['LShift:Shift:2.300', ...'ZXCVBNM', '0xBC:,', '0xBE:.', '0xBF:/', 'RShift:Shift:2.700'], ['::1', 'Up:↑', '::1', '::2']],
      [['LCtrl:Ctrl:1.400', '::1.200', 'LAlt:Alt:1.400', 'Space:Space:7', 'RAlt:Alt:1.400', '::1.200', 'RCtrl:Ctrl:1.400'], ['Left:←', 'Down:↓', 'Right:→', '::2']]];
    const keys = h('div', { className: 'keys' }), say = h('b', {}, 'Point at a key to see what it does'), legend = h('div', { className: 'legend' }, PADS.map(([t], i) => { const s = h('span', {}, t); s.style.setProperty('--c', ['var(--green)', 'var(--blue)', 'var(--brown)', '#8a4a10'][i]); return s; }), say);
    const cap = spec => {
      const gap = spec.startsWith('::'), [id, name = id, w = 1] = gap ? ['', '', spec.slice(2)] : spec.split(':');
      const does = gap ? [] : [...all.filter(([k]) => names(k).some(n => same(id, n))), ...(id === keyOf('panel_key', 'f9') ? [['F9', 'FPS counter', 1]] : []), ...(id === keyOf('menu_key', 'f10') ? [['F10', 'Settings in the game', 1]] : [])];
      const b = h('button', { type: 'button', className: gap ? 'gap' : '', tabIndex: does.length ? 0 : -1, onmouseenter: () => { say.textContent = does.length ? name + ': ' + does.map(d => d[1]).join(', ').toLowerCase() : name + ' is free'; }, onclick: () => { const row = does.length && document.querySelector(`[data-key="${does[0][0]}"]`); if (row) { row.scrollIntoView({ block: 'center' }); row.querySelector('.key').focus({ preventScroll: true }); } } }, h('b', {}, name), does.length ? h('span', {}, SHORT[does[0][0]]) : null);
      b.onfocus = b.onmouseenter; b.style.setProperty('--w', w); if (does.length) b.dataset.g = does[0][2]; b.dataset.id = id; return b;
    };
    const board = () => keys.replaceChildren(...ROWS.map(r => h('div', {}, r.map(part => h('div', {}, part.map(cap))))));
    board();
    const light = (k, on) => keys.querySelectorAll('button').forEach(b => b.classList.toggle('hot', on && b.dataset.id !== '' && names(k).some(n => same(b.dataset.id, n))));
    main.append(head('Controls', 'This is your keyboard and mouse. Coloured keys do something in the game.', btn('Reset all keys', async () => { if (await ask('Reset all keys?', 'The current file is kept as bindings.ini.bak.', 'Reset')) { S.bindings = await call('resetBindings'); show(); } })),
      h('div', { className: 'board' }, keys, legend),
      h('p', { className: 'dim', style: 'margin:22px 0 0' }, 'To change one, click its box below and press the new key or mouse button. Esc cancels, Delete clears it.'),
      ...PADS.map(([title, ks], g) => { const t = h('h2', { className: 'group' }, title); t.style.setProperty('--c', ['var(--green)', 'var(--blue)', 'var(--brown)', '#8a4a10'][g]); return [t, h('div', { className: 'list' }, Object.entries(ks).map(([k, l]) => { const cur = () => names(k).join(', ') || 'Not set'; const b = h('button', { type: 'button', className: 'b key', 'aria-label': l + ', ' + cur() }, cur()); b.onclick = () => listen(b, async v => { if (v !== undefined) await save(k, v); b.textContent = cur(); }); const r = item(short(l)[0].toUpperCase() + short(l).slice(1), null, h('div', { className: 'ctl' }, h('button', { type: 'button', className: 'undo', 'aria-label': 'Add another key for ' + l, onclick: () => listen(b, async v => { if (v && v !== 'none') await save(k, [...new Set([...names(k), v])].join(', ')); b.textContent = cur(); }) }, 'Add another'), b)); r.dataset.key = k; r.onmouseenter = () => light(k, true); r.onmouseleave = () => light(k, false); return r; }))]; }).flat(),
      h('h2', {}, 'Mouse and keyboard'),
      h('div', { className: 'list' }, KEYOPTS.map(([k, l, t]) => { const make = () => { const K = S.bindings; if (t === 'sw') return item(l, null, toggle(!/^(0|off|false|no)$/i.test(K[k] ?? '1'), v => save(k, v ? '1' : '0'))); if (t === 'num') { const e = h('input', { type: 'text', value: K[k] ?? '', onchange: () => { if (!(Number(e.value) > 0)) { e.value = S.bindings[k] ?? ''; return toast('Enter a number above 0.', true); } save(k, e.value.trim()); } }); return item(l, null, e); } const row = item(l, null, pick1(t, (K[k] || t[0][0]).toLowerCase(), async v => { await save(k, v); swap(row, make); }, l)); return row; }; return make(); })));
  },
  async saves() {
    const [saves, backups] = await Promise.all([call('saves'), call('backups')]), top = saves[0], at = top && place(top);
    main.append(head('Story and saves', 'The game always carries on from your newest save. Suat keeps a backup every time you change one.', btn('Back up now', async () => { toast('Backed up as “' + await call('backup') + '”.'); show(); }), btn('Open saves folder', () => call('open', { what: 'saves' }))));
    if (top) {
      const n = typeof STORY === 'undefined' ? 0 : STORY.chapters.length, way = h('div', { className: 'way' }); way.style.setProperty('--cols', `repeat(${n},1fr)`); way.style.setProperty('--done', (at.done * 100).toFixed(1) + '%');
      if (at.chapter) way.append(h('div', { className: 'you' }, 'You are here'), ...STORY.chapters.map((t, i) => { const c = i + 1, now = c === at.chapter, e = h('button', { type: 'button', disabled: !S.editor, className: 'exit ' + (c < at.chapter ? 'past' : now ? 'here' : ''), onclick: act(() => edit(top.slot, 'Story & missions', now || c === 1 ? 0 : c)) }, h('i', {}, String(c)), h('b', {}, t), h('span', {}, now ? 'See the missions' : c > at.chapter ? 'Jump here' : c === 1 ? 'See the missions' : 'Go back here')); return e; }));
      main.append(h('section', { className: 'route' }, h('div', { className: 'now' }, h('div', {}, h('h2', {}, at.name), h('p', { className: 'dim' }, `${at.chapter ? 'Chapter ' + at.chapter + '. ' : ''}${top.completion.toFixed(1)}% complete, saved ${when(top.time)}`)), h('div', { className: 'row' }, S.editor && !at.chapter && btn('Move the story', () => edit(top.slot, 'Story & missions')), S.editor && btn('Edit money, cars and items', () => edit(top.slot), 'main'))), at.chapter ? way : null));
    }
    main.append(h('h2', {}, 'All saves'),
      saves.length ? h('div', { className: 'list' }, saves.map((s, i) => { const p = place(s); return item(p.name, `${s.label.startsWith('(Autosave)') ? 'Autosave' : 'Saved by you'}, ${when(s.time)}. ${s.completion.toFixed(1)}% complete.${i === 0 ? ' The game carries on from this one.' : ''}`, S.editor ? h('div', { className: 'ctl' }, btn('Story', () => edit(s.slot, 'Story & missions')), btn('Edit', () => edit(s.slot))) : ''); })) : h('div', { className: 'empty' }, 'No saves yet. Play once, or bring your saves over from Vodka.', h('div', { style: 'margin-top:14px' }, btn('Bring things over from Vodka', welcome))),
      h('h2', {}, 'Backups'),
      backups.length ? h('div', { className: 'list' }, backups.map(b => item(b.name, size(b.bytes), h('div', { className: 'ctl' }, btn('Restore', async () => { if (await ask('Restore this backup?', 'Your current saves are backed up first.', 'Restore')) { await call('restore', { name: b.name }); toast('Backup restored.'); show(); } }, 'small'), btn('Delete', async () => { if (await ask('Delete this backup?', 'This can’t be undone.', 'Delete')) { await call('deleteBackup', { name: b.name }); show(); } }, 'small danger'))))) : h('p', { className: 'dim' }, 'None yet. The first one is made when you change a save.'));
  },
  async mods() {
    const mods = await call('mods');
    main.append(head('Mods', 'Only use mods you trust: they run as programs on your PC. Close the game before you change them.', btn('Open mods folder', () => call('open', { what: 'mods' })), btn('Look again', show)));
    if (!mods.length) main.append(h('div', { className: 'empty' }, 'No mods installed. Put .asi or .dll files in the mods folder, or bring yours over from Vodka.'));
    for (const f of ['mods', 'plugins']) { const L = mods.filter(m => m.folder === f); if (L.length) main.append(h('h2', {}, f === 'mods' ? 'Native mods' : 'VISE plugins'), h('div', { className: 'list' }, L.map(m => { const t = toggle(m.on, act(async on => { try { await call('toggleMod', { path: m.path, on }); } catch (e) { t.checked = !on; throw e; } })); return item(m.name, size(m.bytes) + (m.loader ? '. Loads the .asi mods, so turning it off stops them too' : ''), t); }))); }
    main.append(h('h2', {}, 'Other folders'), h('div', { className: 'bar' }, btn('Plugins folder', () => call('open', { what: 'plugins' })), btn('Scripts folder', () => call('open', { what: 'scripts' }))));
  },
  async system() {
    const H = await call('health'), log = await call('log'), bad = H.checks.filter(c => c.level !== 'ok').length;
    main.append(head('System', bad ? (bad === 1 ? 'One thing needs' : bad + ' things need') + ' your attention.' : 'Everything is in order.'),
      h('div', { className: 'list' }, H.checks.map(c => h('div', { className: 'item check' }, h('div', { className: 'dot ' + c.level, role: 'img', 'aria-label': { ok: 'Good', warn: 'Check this', bad: 'Fix this' }[c.level] }, h('span', {}, { ok: '✓', warn: '!', bad: '×' }[c.level])), h('div', {}, h('div', { className: 't' }, c.title), h('div', { className: 's' }, c.text))))),
      h('h2', {}, 'Folders and tools'),
      h('div', { className: 'list' }, item('Game folder', S.game || 'Not chosen', btn('Change', pick)), item('Shader cache', S.cache + ', ' + size(H.cacheBytes), btn('Change', async () => { S.cache = await call('pickCache'); show(); })), item('Suat’s folder', S.root, btn('Open', () => call('open', { what: 'root' }))),
        item('NVIDIA shader profile', 'Raises the driver’s shader memory for the game. Windows may ask for permission.', btn('Set', async () => toast(await call('nvprofile')))), item('Licences and credits', 'Suat and its engine are open source.', btn('Open', () => call('open', { what: 'licenses' })))),
      h('h2', {}, 'Engine log'), h('pre', { id: 'log' }, log.join('\n') || 'Nothing yet. The log fills when you play.'), h('div', { className: 'bar' }, btn('Open log folder', () => call('open', { what: 'logs' }))));
    const p = $('#log'); p.scrollTop = p.scrollHeight;
  },
};
const ORDER = ['Most used', 'Launch', 'Display', 'Upscaling', 'Ray tracing', 'Shadows', 'Lighting and more', 'Textures', 'World detail', 'Water', 'Camera and effects', 'HDR', 'DLSS 5 neural rendering', 'Overlay and shortcuts', 'Controller sticks'];

// One page is drawn at a time, so quick clicks never mix two pages.
let drawing = Promise.resolve();
const show = () => drawing = drawing.then(async () => {
  const now = page, same = main.dataset.page === now, keep = main.scrollTop;
  mark(); main.replaceChildren();
  try { await pages[now](); } catch (e) { main.replaceChildren(head('That didn’t load', e.message)); }
  main.dataset.page = now; main.scrollTop = same ? keep : 0;
  $('#navstate').textContent = S.running === 'play' ? 'Game running' : S.running ? 'Preparing shaders' : '';
  still();
});
// The road stands still while the game runs or the window is out of sight: it never costs the game anything.
const still = () => document.body.classList.toggle('still', !!S?.running || document.hidden || !document.hasFocus());
for (const e of ['focus', 'blur']) addEventListener(e, still); document.addEventListener('visibilitychange', still);
main.addEventListener('pointermove', e => { const s = e.target.closest?.('.sign'); if (!s) return; const r = s.getBoundingClientRect(); s.style.setProperty('--x', e.clientX - r.left + 'px'); s.style.setProperty('--y', e.clientY - r.top + 'px'); });
function mark() { document.body.dataset.page = page; document.querySelectorAll('#nav button').forEach(b => b.dataset.page === page ? b.setAttribute('aria-current', 'page') : b.removeAttribute('aria-current')); }
async function go(p) {
  if (!$('#editor').hidden) {
    if ($('#editor').contentWindow.suatDirty?.() && !await ask('Leave the save editor?', 'Your unsaved changes are lost.', 'Leave')) return;
    $('#editor').hidden = true; $('#editor').src = 'about:blank'; main.hidden = false;
  }
  page = p; await show();
}
addEventListener('keydown', e => { if (e.ctrlKey && !e.altKey && !e.shiftKey && e.key >= '1' && e.key <= '6' && !$('#dialog').open) { e.preventDefault(); act(go)(Object.keys(pages)[e.key - 1]); } });
async function refresh() { S = await call('state'); await show(); }
async function pick() { S.game = await call('pickGame'); await refresh(); if (S.game && !S.gameOk) toast('That folder has no game_scarlett_master.exe.', true); }

async function addParts() {
  const from = await call('pickParts'); if (from) await copyParts(from);
}
async function copyParts(from) {
  const job = call('addParts', { from }).then(() => '', x => x.message); // Escape hides the window, the copy goes on
  await dialog(end => { job.then(end); return [h('h2', {}, 'Adding the engine files'), h('p', { className: 'dim' }, 'Suat checks every file first. This takes about a minute.'), h('p', { id: 'progress', className: 'dim' }, 'Checking…')]; });
  const e = await job; await refresh(); if (e) toast(e, true); else toast('The engine is complete.');
}
async function edit(slot, tab, chapter) {
  const files = await call('readSaves'), f = $('#editor');
  await new Promise((ok, no) => { f.onload = () => f.contentWindow.suatOpen ? ok() : no(new Error('The save editor did not load.')); f.src = 'editor/index.html'; });
  f.contentWindow.suatOpen(files, slot, tab, chapter); page = 'saves'; mark(); main.hidden = true; f.hidden = false; f.focus();
}
window.suatWrite = files => call('writeSaves', { files });

function dialog(fill) { return new Promise(done => { const d = $('#dialog'); const end = v => { d.oncancel = null; d.close(); done(v); }; d.replaceChildren(...fill(end)); d.oncancel = () => done(undefined); d.showModal(); }); }
const ask = (title, text, yes) => dialog(end => [h('h2', {}, title), h('p', { className: 'dim' }, text), h('div', { className: 'row' }, btn('Cancel', () => end(false)), btn(yes, () => end(true), 'main'))]);
const askText = (title, label) => dialog(end => { const i = h('input', { type: 'text', maxLength: 40, 'aria-label': label, placeholder: label, style: 'width:100%', onkeydown: e => { if (e.key === 'Enter') end(i.value.trim()); } }); return [h('h2', {}, title), i, h('div', { className: 'row' }, btn('Cancel', () => end()), btn('Save', () => end(i.value.trim()), 'main'))]; });
const askChoice = (title, list) => dialog(end => [h('h2', {}, title), h('div', { className: 'row', style: 'justify-content:flex-start' }, list.map(x => btn(x, () => end(x)))), h('div', { className: 'row' }, btn('Cancel', () => end()))]);

async function welcome() {
  const v = await call('findVodka');
  if (!v) { await call('welcomed'); if (!S.gameOk) return toast('No Vodka found. Choose your game folder to start.'); return toast('No Vodka was found on this PC.', true); }
  const box = (k, t, s, on, able = true) => { const c = h('input', { type: 'checkbox', className: 'sw', checked: on && able, disabled: !able }); c.dataset.k = k; return h('label', {}, c, h('span', {}, h('b', {}, t), h('div', { className: 'dim', style: 'font-size:13px' }, s))); };
  const pickd = await dialog(end => {
    const boxes = [box('settings', 'Settings and keys', 'Graphics, launch options and key bindings', true), box('saves', 'Saves', v.hasSaves ? 'Copied; saves already in Suat are backed up first' : 'None found', true, v.hasSaves), box('mods', 'Mods', 'Everything in Vodka’s mods, plugins and scripts folders', true, v.hasMods), box('cache', 'Shader cache', v.cacheBytes ? size(v.cacheBytes) + '. Makes the first start faster' : 'None found', v.cacheBytes > 0, v.cacheBytes > 0)];
    return [h('h2', {}, 'Bring things over from Vodka'), h('p', { className: 'dim' }, 'Suat makes its own copies. Vodka stays exactly as it is, and Suat works without it afterwards.'), ...boxes, h('p', { id: 'progress', className: 'dim' }),
      h('div', { className: 'row', style: 'margin-top:16px;justify-content:flex-end' }, btn('Not now', () => end(null)), btn('Copy', async () => { const d = $('#dialog'), want = Object.fromEntries([...d.querySelectorAll('[data-k]')].map(c => [c.dataset.k, c.checked])); d.querySelectorAll('button,input').forEach(b => b.disabled = true); $('#progress').textContent = 'Copying…'; try { end({ done: await call('import', want) }); } catch (e) { end({ error: e.message }); } }, 'main'))];
  });
  await call('welcomed'); await refresh();
  if (pickd?.error) toast(pickd.error, true); else if (pickd) toast('Copied: ' + pickd.done.join(', ') + '.');
}

const VK = { Escape: null, Delete: 'none', ' ': 'Space', Backspace: 'Backspace', Tab: 'Tab', Enter: 'Enter', CapsLock: 'CapsLock', PageUp: 'PageUp', PageDown: 'PageDown', End: 'End', Home: 'Home', Insert: 'Insert', ArrowLeft: 'Left', ArrowUp: 'Up', ArrowRight: 'Right', ArrowDown: 'Down' };
const CODES = { ShiftLeft: 'LShift', ShiftRight: 'RShift', ControlLeft: 'LCtrl', ControlRight: 'RCtrl', AltLeft: 'LAlt', AltRight: 'RAlt', Semicolon: '0xBA', Equal: '0xBB', Comma: '0xBC', Minus: '0xBD', Period: '0xBE', Slash: '0xBF', Backquote: '0xC0', BracketLeft: '0xDB', Backslash: '0xDC', BracketRight: '0xDD', Quote: '0xDE' };
function keyName(e) {
  if (e.key in VK) return VK[e.key]; if (CODES[e.code]) return CODES[e.code];
  if (/^F([1-9]|1[0-2])$/.test(e.key)) return e.key; const n = /^Numpad(\d)$/.exec(e.code); if (n) return 'Num' + n[1];
  const c = e.keyCode; if (c >= 48 && c <= 57 || c >= 65 && c <= 90) return String.fromCharCode(c); // the letter Windows reports, on any keyboard layout
  return c > 0 && c < 255 ? '0x' + c.toString(16).toUpperCase().padStart(2, '0') : undefined;
}
function listen(b, done) {
  if (b.classList.contains('listen')) return; b.classList.add('listen'); b.textContent = 'Press a key…';
  const stop = async v => { removeEventListener('keydown', key, true); removeEventListener('mousedown', mouse, true); removeEventListener('wheel', wheel, true); b.classList.remove('listen'); await done(v === null ? undefined : v); };
  const key = e => { e.preventDefault(); e.stopPropagation(); stop(keyName(e) ?? null); };
  const mouse = e => { e.preventDefault(); e.stopPropagation(); addEventListener('click', x => { x.preventDefault(); x.stopPropagation(); }, { capture: true, once: true }); setTimeout(() => {}, 0); stop(['Mouse1', 'Mouse3', 'Mouse2', 'Mouse4', 'Mouse5'][e.button]); };
  const wheel = e => { e.preventDefault(); stop(e.deltaY < 0 ? 'WheelUp' : 'WheelDown'); };
  setTimeout(() => { addEventListener('keydown', key, true); addEventListener('mousedown', mouse, true); addEventListener('wheel', wheel, { capture: true, passive: false }); }, 0);
}

chrome.webview.addEventListener('message', async e => {
  const m = e.data;
  if (m.event === 'log') { const p = $('#log'); if (p) { const end = p.scrollTop + p.clientHeight > p.scrollHeight - 30; p.append('\n' + m.data); if (end) p.scrollTop = p.scrollHeight; } const f = /([\d.]+) fps,/.exec(m.data), l = $('#live'); if (l && f) l.textContent = f[1] + ' FPS drawn'; else if (l && S?.running === 'prepare') l.textContent = m.data.replace(/^\S+Z\s+\w+\s+/, '').slice(0, 110); return; }
  if (m.event === 'progress') { const p = $('#progress'); if (p) p.textContent = m.data; return; }
  if (m.event === 'started') { S.running = m.data; if (!main.hidden) await show(); return; }
  if (m.event === 'stopped') { if (!main.hidden) await refresh(); else S = await call('state'); const d = m.data; if (!d.cancelled && d.code !== 0) toast((d.kind === 'play' ? 'The game closed with an error' : 'Shader preparation stopped') + ' (code ' + d.code + '). The engine log on the System page shows why.', true); else if (d.kind === 'prepare' && !d.cancelled) toast('Shaders are ready.'); return; }
  const w = waiting.get(m.id); if (!w) return; waiting.delete(m.id); m.error ? w.no(new Error(m.error)) : w.ok(m.result);
});
document.querySelectorAll('#nav button').forEach(b => b.onclick = act(() => go(b.dataset.page)));
act(async () => { await refresh(); if (!S.welcomed) await welcome(); })();
