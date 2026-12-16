// Run with: node --test tests/Aether.Core.Tests/GiftAnimationScore.test.mjs
// The 送礼动画页's score plays a run as far as Core has picked its batches (#450): a run of one batch plays the notes it always
// did, and a later batch of the same scene keeps the accompaniment going, with the close only once nothing follows.
import test from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import vm from 'node:vm';

const pages = new URL('../../src/Aether.Core/Pages/gift-animation/', import.meta.url);
const source = ['whale', 'ocean', 'garden', 'tree', 'score', 'timeline'].map(name => readFileSync(new URL(name + '.js', pages), 'utf8')).join('\n');

// The page's scripts with an audio context that records the output fade, perform recording each note it is handed, and the
// frames of a run played at 30 FPS.
function score() {
  const fade = [], played = [];
  const node = () => ({
    connect: () => node(),
    gain: {
      setValueAtTime: (value, at) => fade.push({ value, at }),
      linearRampToValueAtTime: (value, at) => fade.push({ value, at }),
      cancelScheduledValues: at => fade.splice(0, fade.length, ...fade.filter(event => event.at < at)),
    },
  });
  const ctx = { currentTime: 0, createGain: node, destination: node() };
  const page = vm.createContext({});
  vm.runInContext(source, page);
  page.perform = (_, output, notes) => played.push(...notes);
  let head = 0;
  return {
    fade, played, page,
    // A run's scene with its first batch, open until it is told nothing follows, as the page holds it.
    open(tier, names) {
      const scene = page.openScene(tier, 0);
      this.add(scene, names);
      return scene;
    },
    add(scene, names) {
      page.addPage(scene, names);
      page.closeScene(scene, false);
      scene.open = true;
    },
    play(band, until) {
      for (; head < until; head += 1 / 30) {
        ctx.currentTime = head;
        band.advance(head);
      }
    },
    concert: scene => page.concert(ctx, [scene]),
  };
}

const sorted = notes => Array.from(notes, n => [n.at, n.part, n.key, n.gain, n.length, n.pan].join()).sort();
const names = count => Array.from({ length: count }, (_, i) => '观众' + i);

test('a run of one batch plays the notes it always did, and closes only once told nothing follows', () => {
  for (const tier of [30, 40, 50, 60]) {
    const s = score(), scene = s.open(tier, names(1)), band = s.concert(scene);
    s.play(band, scene.shown);
    assert.ok(s.played.every(n => n.at < scene.shown + .15), 'played past its lit name before knowing it is the last ' + tier);
    scene.open = false;
    s.play(band, scene.end);
    assert.deepEqual(sorted(s.played), sorted(s.page.musician()(scene)), 'notes of ' + tier);
    assert.deepEqual(s.fade.at(-1), { value: 0, at: { 30: 5, 40: 6, 50: 8, 60: 9 }[tier] });
  }
});

test('a later batch of the same scene keeps the accompaniment going to the new end, where the run closes once', () => {
  const s = score(), scene = s.open(30, names(10)), band = s.concert(scene);
  s.play(band, scene.shown);
  s.add(scene, names(3));
  s.play(band, scene.pages[1].shown);
  scene.open = false;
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
