// node tools/check-board.mjs [port]: every change of pose in every event (each ending of a blind box too) and daily action
// (in from standing, out back to it), and whether the board has a way across it: in-between frames, a cut written in
// CUT, or a route through them.
// Prints how many go each way and every change with no way across. server.mjs must be running on the port (8820).
// The 直播 daily's fans (#429) too: each change of a fan's pose has its in-betweens (FANTRANS, either way round), or is
// a turn (it comes in sideways and faces the viewer: its flip changes, or FANCUT says so) or happens while it is not
// drawn (alpha 0).
// Event and daily names come from the board file and durations from the board itself (dc.start), so the check follows
// the board; an earlier copy with the durations written in kept checking the admiral at 7 s after it grew to 8.
import { execFileSync } from 'node:child_process';
import fs from 'node:fs';

const here = new URL('.', import.meta.url).pathname;
const port = process.argv[2] || 8820;
const board = fs.readFileSync(here + '../boards/DP-DesktopPet.dc.html', 'utf8');
const block = name => board.match(new RegExp(`const ${name} = \\{([\\s\\S]*?)\\};`))[1];
const events = [...block('EVENTS').matchAll(/'?([^\s',{}]+?)'?: \{ tier: '\w+', dur:/g)].map(m => m[1]);
// (and the ones given their own lines after it, DAILY.扭蛋 = ...)
const kinds = [...block('DAILY').matchAll(/(\S+): \[/g), ...block('SPORTS').matchAll(/^\s+(\S+): \{ ready:/gm), ...board.matchAll(/^DAILY\.(\S+) = /gm)].map(m => m[1]);
// the cos daily plays each costume of COS (#418): started without one it would only ever play the first
const costumes = [...board.matchAll(/^  (\S+): \{ steps:/gm)].map(m => m[1]);
// the fans' turns, written down (#429)
const fanCut = [...(board.match(/const FANCUT = new Set\(\[([\s\S]*?)\]\)/)?.[1] ?? '').matchAll(/'([^']+)'/g)].map(m => m[1]);

// Two effects of one name in drawFx: the switch only ever reaches the first (the cos daily's 'puff' drew the blind box's
// grey smoke over her face, #418).
{
  const body = board.slice(board.indexOf('  drawFx(g, f, st, her, now) {'));
  const fx = body.slice(0, body.indexOf('\n  }\n')), seen = {};
  for (const [, n] of fx.matchAll(/case '(\w+)':/g)) seen[n] = (seen[n] || 0) + 1;
  for (const [n, k] of Object.entries(seen)) if (k > 1) console.log(`effect '${n}' is defined ${k} times in drawFx: only the first draws`);
}

const js = `(() => {
  const FANCUT = new Set(${JSON.stringify(fanCut)}), pairs = {}, fanPairs = {}, EVENTS = ${JSON.stringify(events)}, KINDS = ${JSON.stringify(kinds)}, COSTUMES = ${JSON.stringify(costumes)};
  const walk = (fn, dur, where) => {
    let prev = 'idle';
    const fp = {};
    for (let t = 0; t <= dur + 20; t += 20) {
      const st = t > dur ? null : fn(t), p = st ? st.pose : 'idle';
      if (p !== prev) { pairs[prev + '>' + p] ??= where; prev = p; }
      for (const f of st?.fans || []) {
        if (!f) continue;
        const q = fp[f.key];
        if (q && q.pose !== f.pose) { const k = f.key + ':' + q.pose + '>' + f.pose; fanPairs[k] ??= { where, ok: q.flip !== f.flip ? 'turn' : !q.a || !f.a ? 'hidden' : null }; if (fanPairs[k].ok && !(q.flip !== f.flip || !q.a || !f.a)) fanPairs[k].ok = null; }
        fp[f.key] = { pose: f.pose, flip: f.flip, a: f.a };
      }
    }
  };
  for (const name of EVENTS) for (const opts of dc.eventVariants(name)) {
    dc.start(name, opts); walk(t => dc.eventState(name, t, { ...opts, seed: 0 }, 'x'), dc.cur.dur, name + (opts.result ? '·' + opts.result : ''));
  }
  for (const kind of KINDS) for (const costume of kind === 'cos' ? COSTUMES : [undefined]) for (const mishap of [false, true]) {
    const o = { kind, mishap, costume };
    // (the 直播 daily picks its order and whom the fox looks like by the show's seed: enough seeds that each fan is picked)
    for (const seed of kind === '直播' ? Array.from({ length: 40 }, (_, i) => i) : [0]) {
      dc.start('日常', o); walk(t => dc.daily(t, dc.base(), { ...o, seed }), dc.cur.dur, kind + (costume ? '·' + costume : '') + (mishap ? '·出事' : ''));
    }
  }
  dc.cur = null;
  const res = { events: EVENTS.length, daily: KINDS.length, changes: 0, tween: 0, cut: 0, none: [] };
  for (const [k, where] of Object.entries(pairs)) {
    const [a, b] = k.split('>'), r = dc.route(a, b); res.changes++;
    if (r == null) res.none.push(k + '（' + where + '）'); else if (r.length) res.tween++; else res.cut++;
  }
  res.fans = { changes: 0, tween: 0, turn: 0, hidden: 0, none: [] };
  for (const [k, { where, ok }] of Object.entries(fanPairs)) {
    const [f, ab] = k.split(':'), [a, b] = ab.split('>'); res.fans.changes++;
    if (dc.fanTweens[k] || dc.fanTweens[f + ':' + b + '>' + a]) res.fans.tween++; else if (ok || FANCUT.has(k)) res.fans[ok || 'turn']++; else res.fans.none.push(k + '（' + where + '）');
  }
  return res;
})()`;
const url = `http://localhost:${port}/render.html?board=DP-DesktopPet.dc.html`;
const res = JSON.parse(execFileSync('node', [here + 'cdp-eval.mjs', url, '6000', js], { encoding: 'utf8' }));
console.log(`${res.events} events, ${res.daily} daily actions: ${res.changes} changes of pose, ${res.tween} with in-betweens, ` +
  `${res.cut} cut as written, ${res.none.length} with no way across`);
for (const n of res.none) console.log('  no way: ' + n);
const F = res.fans;
console.log(`the 直播 fans: ${F.changes} changes of pose, ${F.tween} with in-betweens, ${F.turn} switched as written (turning round, the fox's poof), ${F.hidden} while not drawn, ${F.none.length} with none`);
for (const n of F.none) console.log('  fan none: ' + n);
process.exitCode = res.none.length || F.none.length ? 1 : 0;
