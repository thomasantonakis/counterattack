'use strict';
// Follows the match that is being played, or shows an earlier one, on top of the replay page (Assets/Resources/CpuLeague/viewer.html).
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

// Which match: the newest one, or the one that was chosen. A match that kicks off later takes over from a chosen one.
const pick = $('league'), managers = ['Ted Lasso', 'Mike Bassett'], cpu = m => [m.homeManager, m.awayManager].map(n => n === 'The Gaffer' ? 'Mike Bassett' : n).find(n => n && n !== 'Human' && n !== 'Ultra Hard') || 'Other';
pick.hidden = false; pick.setAttribute('aria-label', 'Match'); pick.style.maxWidth = '100%';
let chosen = JSON.parse(sessionStorage.getItem('chosen') || 'null'), offered = '', turn = 0, timer = 0;
function choice(match, newest) { chosen = match ? { match, newest } : null; sessionStorage.setItem('chosen', JSON.stringify(chosen)); }
function offer(every) {
  const newest = every.length ? every[0].name : '', text = JSON.stringify(every);
  // A started comment is finished first.
  if (chosen && (!every.some(m => m.name === chosen.match) || chosen.newest !== newest && !say.value)) choice(null);
  if (text !== offered && document.activeElement !== pick || !offered) {
    offered = text;
    const day = n => new Date(+n.slice(0, 4), n.slice(4, 6) - 1, +n.slice(6, 8)).toLocaleDateString('en-GB', { day: 'numeric', month: 'short' });
    const line = m => `${day(m.name)}, ${m.name.slice(9, 11)}:${m.name.slice(11, 13)}: ${m.homeTeam} ${m.score[0]}–${m.score[1]} ${m.awayTeam}, ${m.finished ? 'full time' : `half ${m.half}, ${mmss(m.clock)}`}`;
    const names = [...managers, ...new Set(every.map(cpu).filter(n => !managers.includes(n)))];
    pick.replaceChildren(new Option('Newest match', ''), ...names.map(n => {
      const group = make('optgroup'), his = every.filter(m => cpu(m) === n); group.label = n;
      group.append(...his.map(m => new Option(line(m), m.name)));
      if (!his.length) { const none = new Option('No match yet', '-'); none.disabled = true; group.append(none); }
      return group;
    }));
  }
  pick.value = chosen ? chosen.match : '';
}
pick.onchange = () => { choice(pick.value, pick.options.length ? JSON.parse(offered)[0]?.name : ''); pick.blur(); poll(); };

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
const drafts = () => { const d = JSON.parse(sessionStorage.getItem('draft') || 'null'); return d && d.match ? { [d.match]: d } : d || {}; }; // It was one draft before.
const draft = () => { if (id0) sessionStorage.setItem('draft', JSON.stringify({ ...drafts(), [id0]: say.value && pinned ? { text: say.value, step: pinned.i } : undefined })); };
function redraft() {
  const d = drafts()[id0]; if (!d) return;
  say.value = d.text; follow(false); go(false); seek(start0[beatOf(d.step)]); choose();
}
say.onkeydown = e => { if (e.key === 'Enter' && !e.shiftKey) { e.preventDefault(); save0(); } };
keep.onclick = save0;
async function save0() {
  const b = subject(), text = say.value.trim(), match = id0; if (!b || !text) return;
  keep.disabled = true;
  try {
    const r = await fetch('comment', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ match, text, step: b.i, half: b.half, clock: b.clock, action: b.text, note: b.note, why: b.why, side: b.side }) });
    if (!r.ok) throw r.status;
    const saved = await r.json(); keep.disabled = false; if (match !== id0) { sessionStorage.setItem('draft', JSON.stringify({ ...drafts(), [match]: undefined })); return; }
    comments.push(saved); say.value = ''; pinned = null; draft(); trouble.textContent = ''; list0(); draw();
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
    id0 = data.match; pinned = null; say.value = ''; trouble.textContent = ''; comments = data.comments; list0(); follow(true);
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
  const mine = ++turn; clearTimeout(timer);
  try {
    const data = await (await fetch(`live?match=${encodeURIComponent(id0)}&from=${game ? game.steps.length : 0}&chosen=${encodeURIComponent(chosen ? chosen.match : id0 && say.value ? id0 : '')}`)).json();
    if (mine !== turn) return; // Another match was chosen meanwhile.
    offer(data.matches);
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
  } catch (e) { if (mine !== turn) return; $('summary').textContent = 'The page lost its server'; console.error(e); }
  timer = setTimeout(poll, 1000);
}
$('keep').checked = false; follow(true); setSpeed(2); poll();
