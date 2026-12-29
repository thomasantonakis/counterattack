'use strict';
// Follows the match that is being played, on top of the replay page (Assets/Resources/CpuLeague/viewer.html).
document.title = 'Live match';
document.querySelector('h1').textContent = 'Live match';
['tabs', 'frozen', 'keep', 'report'].forEach(id => { const e = $(id); (id === 'keep' ? e.closest('label') : e).hidden = true; });
document.head.append(make('style', `
#feed small.why{color:var(--accent);white-space:pre-line}
#say{width:100%;min-height:86px;font:inherit;background:var(--page);color:var(--ink);border:1px solid var(--line);border-radius:7px;padding:9px;resize:vertical}
#about{font-weight:600}#said{max-height:calc(100vh - 400px);min-height:160px;margin:0;padding:0;list-style:none}
#said li{padding:9px 13px;border-bottom:1px solid var(--line);cursor:pointer}#said small{display:block;color:var(--soft)}
#said p{margin:2px 0;white-space:pre-wrap}#said .answer{border-left:3px solid var(--accent);padding-left:8px}
#why{padding:0 14px 10px;white-space:pre-line;color:var(--accent);min-height:1.4em}#trouble{color:var(--broken)}`));

const left = $('left'); left.replaceChildren();
const top0 = make('div', null, 'top'), about = make('div', 'Waiting for the match', ''), say = make('textarea'), row = make('div', null, 'row'),
  keep = make('button', 'Save comment', 'main'), trouble = make('span'), said = make('ul', null, 'scroll');
about.id = 'about'; say.id = 'say'; trouble.id = 'trouble'; said.id = 'said'; say.placeholder = 'What do you think of this? Enter saves, Shift+Enter starts a new line.'; say.setAttribute('aria-label', 'Your comment');
row.append(keep, trouble); top0.append(make('h2', 'Your comments'), about, say, row); left.append(top0, said);
const why = make('div'); why.id = 'why'; $('caption').after(why);
const goLive = make('button', 'Follow live', 'main'); $('next').after(goLive);
$('right').querySelector('.top').append(make('span', 'Green: what the CPU weighed. The number is its own score, higher is better. Click an action to comment on it. At a shot, yellow is its path, purple its target, and blue where the goalkeeper can save.', 'soft'));

let id0 = "", live = true, comments = [], pinned = null, state = {}, shownWhy = null;
const lastBeat = () => beats.length - 1;
/** The action a comment is about: the one on screen, or the one that was there when the typing began. */
const subject = () => pinned || (game && beats.length ? beats[beat] : null);
const name = b => `${game.halves > 1 ? `Half ${b.half}, ` : ''}${mmss(b.clock)}: ${b.text}`;
function follow(on) { live = on; goLive.setAttribute('aria-pressed', on); goLive.textContent = on ? 'Following live' : 'Follow live'; }

const drawn = draw;
draw = function () {
  drawn(); const b = subject(); about.textContent = b ? 'About ' + name(b) : 'Waiting for the match';
  const seen = game && beats.length ? beats[beat].why || '' : ''; if (seen !== shownWhy) why.textContent = shownWhy = seen;
};
say.oninput = () => { if (!say.value) pinned = null; else if (!pinned && game) pinned = beats[beat]; draft(); draw(); };
// A started comment outlives a refresh of the page.
const draft = () => sessionStorage.setItem('draft', JSON.stringify(say.value && pinned ? { match: id0, text: say.value, step: pinned.i } : null));
function redraft() {
  const d = JSON.parse(sessionStorage.getItem('draft') || 'null'); if (!d || d.match !== id0 || say.value) return;
  say.value = d.text; follow(false); go(false); seek(start0[beatOf(d.step)]); choose();
}
say.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); save0(); } };
keep.onclick = save0;
async function save0() {
  const b = subject(), text = say.value.trim(); if (!b || !text) return;
  keep.disabled = true;
  try {
    const r = await fetch('comment', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ match: id0, text, step: b.i, half: b.half, clock: b.clock, action: b.text, note: b.note, why: b.why, side: b.side }) });
    if (!r.ok) throw r.status;
    comments.push(await r.json()); say.value = ''; pinned = null; draft(); trouble.textContent = ''; list0(); draw();
  } catch { trouble.textContent = 'Not saved. Your text is still here, try again.'; }
  keep.disabled = false; say.focus();
}
function list0() {
  said.replaceChildren(...comments.slice().reverse().map(c => {
    const li = make('li'); li.append(make('small', `${mmss(c.clock)}: ${c.action}`), make('p', c.text)); if (c.answer) li.append(make('p', c.answer, 'answer'));
    li.onclick = () => { follow(false); go(false); seek(start0[beatOf(c.step)]); choose(); }; return li;
  }));
}
// The match does not take a started comment to another action, but a click does. The page moves there first.
const choose = () => setTimeout(() => { pinned = say.value && game && beats.length ? beats[beat] : null; draft(); draw(); });
// Looking back stops the following. The match goes on meanwhile.
['feed', 'marks'].forEach(id => $(id).addEventListener('click', e => { if (e.target.closest('li,button')) { follow(false); go(false); choose(); } }, true));
['back', 'next'].forEach(id => $(id).addEventListener('click', () => { follow(false); choose(); }, true));
$('at').addEventListener('input', () => { follow(false); go(false); choose(); }, true);
goLive.onclick = () => { follow(true); if (game && beats.length) { now = start0[lastBeat()]; go(true); } };
// The end of what is known is not the end of the match.
start = function () { now = beats.length ? start0[lastBeat()] : 0; draw(); };

function take(data) {
  if (data.match !== id0) {
    id0 = data.match; pinned = null; follow(true);
    game = { ...data.head, live: true, steps: data.steps }; current = {}; league = {}; // No list of matches here.
    ({ beats, raw } = direct(game)); showMatch(game); league = null; redraft();
  } else {
    const at = beat, part = beats.length ? now - start0[beat] : 0;
    game.players = data.head.players; game.steps.push(...data.steps); game.finished = !!data.now.finished;
    ({ beats, raw } = direct(game)); start0 = [0]; beats.forEach((b, n) => start0.push(start0[n] + b.time));
    booked = beats.flatMap((b, n) => (b.cards || []).map(c => [n, ...c])); rows.on = -1;
    const scroll = $('feed').scrollTop; feed(); $('feed').scrollTop = scroll;
    now = beats.length ? Math.min(start0[at] + Math.min(part, beats[Math.min(at, lastBeat())].time), total()) : 0;
    if (live && beats.length) {
      // Three actions behind is close enough. More than that would only grow.
      if (at < lastBeat() - 3) now = start0[lastBeat() - 3];
      if (now < total()) go(true); else draw();
    } else draw();
  }
}
async function poll() {
  try {
    const data = await (await fetch(`live?match=${encodeURIComponent(id0)}&from=${game ? game.steps.length : 0}`)).json();
    if (!data.match) $('blank').textContent = 'Ready. The match appears here once it kicks off against Mike Bassett or Ted Lasso.';
    else {
      state = data.now || {};
      if (data.head && (data.match !== id0 || data.steps.length || !!state.finished !== !!game.finished)) take(data);
      if (data.comments.length !== comments.length || data.comments.some((c, k) => c.answer !== comments[k].answer)) { comments = data.comments; list0(); }
      const manager = state.team === 'Home' ? game.homeManager : state.team === 'Away' ? game.awayManager : 'Human';
      const gaffer = manager && manager !== 'Human' && manager !== 'Ultra Hard';
      $('summary').textContent = state.finished ? 'Full time' : !state.open ? 'The match was closed' : data.age > 5 ? 'The game is paused or closed'
        : !state.waiting ? 'Playing' : gaffer ? `${manager}'s turn` : `Your turn: ${(state.instruction || '').replace(/<[^>]+>/g, '')}`;
    }
  } catch (e) { $('summary').textContent = 'The page lost its server'; console.error(e); }
  setTimeout(poll, 1000);
}
$('keep').checked = false; follow(true); setSpeed(2); poll();
