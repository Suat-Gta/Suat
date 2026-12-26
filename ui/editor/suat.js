// Connects the editor page to Suat: saves come from and go back to Suat, which keeps the backup.
const u8 = s => Uint8Array.from(atob(s), c => c.charCodeAt(0));
const b64out = u => { let s = ''; for (let i = 0; i < u.length; i += 0x8000) s += String.fromCharCode.apply(null, u.subarray(i, i + 0x8000)); return btoa(s); };
const kept = () => { BACKED = KEPT = true; };
window.suatOpen = (files, slot, tab, chapter) => {
  load(new Map(files.map(f => [f.path, u8(f.data)]))); LOADED = 'Suat save'; kept();
  const pick = slot && CONTS.find(r => r.c.kind === 'story' && r.name.split('~')[0] === slot);
  if (pick && pick !== STORY) { STORY = pick; $('barname').textContent = pick.c.label || slot; renderConts(); renderTabs(); refreshDirty(); }
  if (tab) { TAB = (EXPERT ? GROUPS : GROUPS.filter(g => SIMPLE[g[0]])).findIndex(g => g[0] === tab); renderTabs(); }
  status('');
  if (chapter) jump(chapter);
};
// An exit on Suat's story route: shows what the jump would change. Nothing is written until Apply and Save changes.
function jump(n) {
  try {
    const G = skipG(), c = G.chapters.find(x => x.n === n), texts = storyTexts(), at = storyWhere(G, StorySkip.read(G, texts), flowRows(G, texts)).ch;
    if (n > at) previewSkip(`Skip to the start of ${c.title}`, (G, t, o) => StorySkip.skip(G, t, 'chapter ' + n, o), true, chapterSelf(G, c));
    else previewSkip(`Go back to the start of ${c.title}`, (G, t, o) => StorySkip.rewind(G, t, 'chapter ' + n, o), true);
    setTimeout(() => $('skipbox')?.scrollIntoView(), 50);
  } catch (e) { status(e.message, 'bad'); }
}
window.suatDirty = () => CONTS.some(isDirty);
writeEdited = async function () {
  status('Rebuilding and signing the save. This takes a few seconds…');
  await new Promise(ok => setTimeout(ok, 30));
  const slot = STORY && STORY.name.split('~')[0];
  const { changed, out, settingsOnly } = await buildOutputs();
  const files = changed.flatMap(r => ['0', '1'].map(f => [`${r.dir}/${f}`, (r.c.kind === 'settings' ? settingsOnly : out).get(`${r.dir}/${f}`)]));
  const backup = await parent.suatWrite(files.map(([path, u]) => ({ path, data: b64out(u) })));
  const all = new Map(FILES); for (const [p, u] of files) all.set(p, u);
  suatOpen([...all].map(([path, u]) => ({ path, data: b64out(u) })), slot);
  status(`Saved. The old version is kept as the backup "${backup}".`, 'ok');
};
