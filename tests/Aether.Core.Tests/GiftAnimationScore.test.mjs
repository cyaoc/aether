// Run with: node --test tests/Aether.Core.Tests/GiftAnimationScore.test.mjs
// The 送礼动画页's score plays a run as far as Core has picked its batches (#450): a run of one batch plays the notes it always
// did, and a later batch of the same scene keeps the accompaniment going, with the close only once nothing follows.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const pages = new URL('../../src/Aether.Core/Pages/gift-animation/', import.meta.url);
const source = ['whale', 'ocean', 'garden', 'tree', 'score', 'timeline'].map(name => readFileSync(new URL(name + '.js', pages), 'utf8')).join('\n')
  + readFileSync(new URL('../../docs/design/gift-animation/mixed.js', import.meta.url), 'utf8');

// The page's scripts and the design package's replays, with an audio context that records the output fade, perform recording
// each note it is handed that still rings, one handed again with another length in place of the note it rings on as, and the
// frames of a run played at 30 FPS.
function score() {
  const fade = [], played = [];
  const node = () => ({
    connect: () => node(),
    gain: {
      setValueAtTime: (value, at) => fade.push({ value, at }),
      linearRampToValueAtTime: (value, at) => fade.push({ value, at }),
      cancelScheduledValues: at => fade.splice(0, fade.length, ...fade.filter(event => event.at < at)),
      cancelAndHoldAtTime: () => {},
    },
  });
  const ctx = { currentTime: 0, createGain: node, destination: node() };
  const page = vm.createContext({});
  vm.runInContext(source, page);
  const noteId = vm.runInContext('noteId', page);
  page.perform = (_, output, notes, zero, speed, offset) => {
    for (const n of notes.filter(n => offset - n.at < n.length)) {
      const again = played.findIndex(p => noteId(p) === noteId(n) && p.length !== n.length);
      if (again < 0) played.push(n);
      else played[again] = n;
    }
  };
  let head = 0;
  return {
    fade, played, page, ctx,
    // A run with its first batch of this tier, as the page arranges it.
    open(tier, names) {
      const run = page.arrange();
      run.begin(tier, names);
      return run;
    },
    play(band, until) {
      for (; head < until; head += 1 / 30) {
        ctx.currentTime = head;
        band.advance(head);
      }
    },
    concert: run => page.concert(ctx, run.timeline.scenes),
  };
}

const sorted = notes => Array.from(notes, n => [n.at, n.part, n.key, n.gain, n.length, n.pan].join()).sort();
const names = count => Array.from({ length: count }, (_, i) => '观众' + i);
const lengths = vm.runInContext('lengths', score().page);

test('a run of one batch plays the notes it always did, and closes only once told nothing follows', () => {
  for (const tier of [30, 40, 50, 60]) {
    const s = score(), run = s.open(tier, names(1)), scene = run.timeline.scenes[0], band = s.concert(run);
    s.play(band, scene.shown);
    assert.ok(s.played.every(n => n.at < scene.shown + .15), 'played past its lit name before knowing it is the last ' + tier);
    run.last();
    s.play(band, scene.end);
    assert.deepEqual(sorted(s.played), sorted(s.page.musician()(scene)), 'notes of ' + tier);
    assert.deepEqual(s.fade.at(-1), { value: 0, at: lengths[tier] });
  }
});

test('a later batch of the same scene keeps the accompaniment going to the new end, where the run closes once', () => {
  const s = score(), run = s.open(30, names(10)), scene = run.timeline.scenes[0], band = s.concert(run);
  s.play(band, scene.shown);
  run.batch(30, names(3));
  s.play(band, scene.pages[1].shown);
  run.last();
  s.play(band, scene.end);
  assert.equal(scene.end, 9.5);
  assert.deepEqual(s.fade.at(-1), { value: 0, at: 9.5 });
  // The cello holds every bar's downbeat, from the first through the batch turned in until the last second.
  for (let bar = .12; bar < scene.end - 1; bar += 2.5)
    assert.ok(s.played.some(n => n.part === 'cello' && Math.abs(n.at - bar) < 1e-9), 'silent bar at ' + bar);
  const cadence = s.played.filter(n => n.part === 'key' && n.key === 62 && n.at > 1);
  assert.equal(cadence.length, 1);
  assert.ok(Math.abs(cadence[0].at - (4.19 + 4.5)) < 1e-9, 'the close follows the last batch');
  assert.equal(new Set(sorted(s.played)).size, s.played.length, 'a note played twice');
});

// The batches the design package's Core hands the player for a replay, arranged ahead as the demo plays it, and the calls that
// handed them over, in order.
function handed(page, mode) {
  const run = page.arrange(), calls = [];
  page.mode = mode;
  page.player = Object.fromEntries(['begin', 'follow', 'batch', 'last'].map(name =>
    [name, (...args) => (calls.push([name, ...args]), run[name](...args))]));
  vm.runInContext('mixedShow(mode,player)', page);
  return { scenes: run.timeline.scenes, calls };
}

// The same calls as the gift animation page gets them at 30 FPS: each later batch, or last, once the frame reaching the batch
// before is lit; a run's music stops on the frame its timeline ends, and the next run's starts on its first frame.
function asThePagePlays(s, calls) {
  const run = s.page.arrange(), at = k => k / 30;
  let band, page, k = -1;
  const playTo = moment => {
    while (at(k) < moment) {
      s.ctx.currentTime = at(++k);
      band?.advance(at(k));
      if (band && !run.timeline.scenes.at(-1).open && at(k) >= run.timeline.total) band = band.stop();
    }
  };
  for (const [name, ...args] of calls) {
    playTo(name === 'begin' ? args[2] : name === 'follow' ? run.timeline.total + args[2] : page.shown);
    page = run[name](...args) ?? page;
    if (name !== 'begin' && name !== 'follow') continue;
    s.ctx.currentTime = page.start;
    band = s.page.concert(s.ctx, run.timeline.scenes, { offset: page.start });
  }
  playTo(run.timeline.total);
}

const key = n => [n.at.toFixed(6), n.part, n.key, n.gain, n.length.toFixed(6), n.pan].join();

// What the page cannot know before a batch is lit, so plays as if nothing follows: a lone name of 花开为你 or 蝶恋星月 begins its
// close's accompaniment 2.5 s before the scene would end, before the name is lit. 星海鲸梦's cello at its name waits for the answer,
// and the notes a 星愿之树 begins before its name is lit ring on past its end once the answer links it to the next scene.
function unknowable(scene, n) {
  const lone = scene.pages.length === 1 && scene.pages[0].names.length === 1;
  return scene.linked && n.at < scene.shown && lone && scene.tier < 50 && n.at >= scene.start + lengths[scene.tier] - 2.5;
}

// The design package's replays (#451): the same batches handed over batch by batch play the notes the whole run arranged ahead
// does, but for what the page cannot know yet, and a run following another 2.7 s after it ends keeps its beat.
for (const mode of ['original', 'relay', 'peaks', 'in order'])
  test('batches handed over as they are lit play the notes of the run arranged ahead: ' + mode, () => {
    const s = score(), { scenes, calls } = handed(score().page, mode);
    asThePagePlays(s, calls);
    const whole = scenes.flatMap(s.page.musician()), played = new Set(s.played.map(key)), heard = new Set(whole.map(key));
    const sceneOf = n => scenes.findLast(scene => scene.start <= n.at);
    for (const n of [...whole.filter(n => !played.has(key(n))), ...s.played.filter(n => !heard.has(key(n)))])
      assert.ok(unknowable(sceneOf(n), n), mode + ' differs at ' + key(n));
    if (mode !== 'relay') return;
    // The whale opens a run of its own on the bars of the run before, not on bars of its own.
    assert.ok(s.played.some(n => n.part === 'cello' && n.key <= 45 && Math.abs(n.at - 35.62) < 1e-9));
    assert.ok(!s.played.some(n => n.part === 'cello' && Math.abs(n.at - 34.12) < 1e-9));
  });

// What the fixed lines over a batch's names follow is settled as the batch is added (addPage in timeline.js), so no frame goes
// through the batches before it again: whether any so far has several names, the most rows any takes in portrait, and the
// batch those lines were last rewritten with, as their wording changes and, in portrait, as their height does too.
const banner = page => [page.joint, page.rows, page.rewrote.index, page.rewroteTall.index];

test('a batch knows the fixed lines over its names as it is added', () => {
  const run = score().page.arrange(), one = run.begin(30, names(1));
  assert.deepEqual(banner(one), [false, 1, 0, 0]);
  assert.deepEqual(banner(run.batch(30, names(7))), [true, 4, 1, 1]);
  assert.deepEqual(banner(run.batch(30, names(2))), [true, 4, 1, 1]);
  assert.deepEqual(banner(run.batch(30, names(9))), [true, 5, 1, 3]);
  assert.deepEqual(banner(one), [false, 1, 0, 0]);
});

for (const mode of ['original', 'relay', 'peaks', 'in order'])
  test('each batch of a replay knows what going through the batches before it tells: ' + mode, () => {
    for (const { pages } of handed(score().page, mode).scenes) {
      // As the player found them on every frame: the lines so far, and how far back they have been the same.
      const lines = k => [pages.slice(0, k + 1).some(p => p.names.length > 1),
        Math.max(...pages.slice(0, k + 1).map(p => p.names.length <= 3 ? p.names.length : Math.ceil(p.names.length / 2)))];
      const since = (k, same) => k && same(lines(k - 1), lines(k)) ? since(k - 1, same) : k;
      for (const [k, page] of pages.entries())
        assert.deepEqual(banner(page), [...lines(k), since(k, (a, b) => a[0] === b[0]), since(k, (a, b) => a.join() === b.join())], mode + ' batch ' + k);
    }
  });

// Until Core has answered the batch lit last, a run plays no further than where that batch's names are still lit, however late
// a frame comes: to where they would leave if nothing follows, or to where the next batch would begin to scatter them, 0.55 s
// before it turns in, whichever is first.
test('a run plays no further than its lit names until its last batch is answered', () => {
  const page = score().page, near = (at, expected) => assert.ok(Math.abs(at - expected) < 1e-9, at + ' is not ' + expected);
  const solo = page.arrange();
  solo.begin(30, names(1));
  near(page.playable(solo.timeline), 4.13);
  solo.last();
  near(page.playable(solo.timeline), 5);
  const several = page.arrange();
  several.begin(30, names(10));
  near(page.playable(several.timeline), 3.14 + 2.1 - .55);
  several.batch(30, names(3));
  near(page.playable(several.timeline), 5.64 + 2.1 - .55);
  several.batch(40, names(1));
  near(page.playable(several.timeline), several.timeline.scenes[1].start + 5.11);
});

// A run opening within the score's rest of the one before goes on with its beat, on its timeline. The run before has ended and
// its music with it: the concert the new run starts with plays none of its notes, though its last bell would ring on for a
// second yet. Joined again midway, the same concert still takes up the run's own notes where they ring.
test('a run that follows another keeps its beat and sounds none of the notes of the run before', () => {
  const s = score(), run = s.open(60, names(1)), tree = run.timeline.scenes[0];
  run.last();
  const flower = run.follow(30, names(1), .1).scene;
  run.last();
  const enter = s.page.musician(), rings = (n, at) => n.at < at && n.at + n.length > at;
  assert.ok(enter(tree).some(n => rings(n, flower.start)), 'nothing of the tree rings into the flower');
  const own = enter(flower);
  s.ctx.currentTime = flower.start;
  s.page.concert(s.ctx, run.timeline.scenes, { offset: flower.start }).advance(flower.end);
  assert.deepEqual(sorted(s.played), sorted(own));
  // The tree's bars, 2.5 s apart from 0.12 s, not bars of its own from 9.22 s.
  assert.ok(s.played.filter(n => n.part === 'cello' && n.key <= 45).every(n => Math.abs((n.at - .12) / 2.5 - Math.round((n.at - .12) / 2.5)) < 1e-9));
  const midway = flower.shown + 1;
  s.played.length = 0;
  s.page.concert(s.ctx, run.timeline.scenes, { offset: midway }).advance(midway);
  assert.ok(s.played.some(n => rings(n, midway)), 'the flower does not ring on where it is joined');
  assert.ok(s.played.every(n => n.at >= flower.start), 'the tree sounds again');
});
