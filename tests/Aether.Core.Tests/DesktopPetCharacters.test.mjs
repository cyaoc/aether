// Run with: node --test tests/Aether.Core.Tests/DesktopPetCharacters.test.mjs
// Every character is drawn whole for the 桌宠 too (#343): her manifest's desktopPet section has every pose, drawing of her
// sprite and prop the 桌宠页 plays, every strip it names, and a way across every change of pose; CharacterTests checks every
// picture it names is there.
import test from 'node:test';
import assert from 'node:assert/strict';
import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { COS, DAILY, MOOD } from '../../src/Aether.Core/Pages/desktop-pet/engine.mjs';
import { gamePet } from './Support/DesktopPetGame.mjs';
import { NAME, ROUTES, STAR, STEP, VIEWERS, drive, frames, walk } from '../../scripts/desktop-pet/routes.mjs';

const pages = new URL('../../src/Aether.Core/Pages/', import.meta.url), read = path => JSON.parse(readFileSync(new URL(path, pages), 'utf8'));
const { shows } = read('desktop-pet/shows.json'), prankster = read('desktop-pet/prankster/prankster.json'), fans = read('desktop-pet/fans/fans.json');
// Her sprite's own pictures (the character's sprite section) by the names the shows give them.
const SINGLES = ['sIdle', 'sBlink', 'sHappy', 'sLook'];
// Each show the page plays with each of its 试演 variants, and a cos in each costume of COS (as the design package's
// tools/check-board.mjs plays the board's): its id and what it starts with.
const PLAYS = shows.filter(row => row.group !== MOOD).flatMap(row => row.tests.flatMap(variant => (row.id === 'cosplay' ? Object.keys(COS) : [undefined])
  .map(costume => [row.id, { result: variant, mishap: variant === 'Mishap', costume }])));

// Every state she can be in: each show the page plays from its start to its end (each blind box ending, each lottery step,
// each 日常小动作 with and without its mishap, each cos costume, woken up first), each 心情 for half a minute and a round of blind
// boxes she shakes.
// Her 桌宠页 stands in a box for each of her pictures (gamePet): any size will do for which poses and drawings she takes.
function everyState(character) {
  const engine = gamePet(character), states = [];
  for (const [show, { result, costume }] of PLAYS) {
    engine.testShow({ show, variant: result, nickname: '星河', costume });
    const { start, dur } = engine.cur = { ...engine.cur, pre: 1000, wakeLine: '' };
    for (let t = 0; t < 1000 + dur; t += 20) { engine.master.currentTime = start + t; states.push(engine.stateAt(engine.now())); }
  }
  for (const mood of ['happy', 'calm', 'bored', 'gloomy', 'sleepy']) for (let t = 0; t < 30000; t += 20) states.push(engine.idleState(t, mood, t));
  states.push(engine.roundState(0, { start: 0, arrivals: [0], wake: false }));
  return states;
}

// Her 桌宠页 with each of her in-betweens named by its transition, as loading her sheets gives the routes them.
function routing(character) {
  const pet = gamePet(character);
  pet.tweens = Object.fromEntries(Object.keys(character.desktopPet.transitions).map(pair => [pair, [pair, pair]]));
  return pet;
}

// Each change of pose in a show the page plays (each 试演 variant, each cos costume), from standing in and back out to it, with
// the first show it comes in.
function poseChanges(character) {
  const engine = gamePet(character), changes = {};
  for (const [show, opts] of PLAYS) {
    const poses = [...showPoses(engine, show, { ...opts, seed: 0 }), 'idle'];
    poses.slice(1).forEach((pose, i) => { if (pose !== poses[i]) changes[`${poses[i]}>${pose}`] ??= [show, opts.costume, opts.result].filter(Boolean).join('·'); });
  }
  return changes;
}

// The poses a show plays one after another, from standing in.
function showPoses(pet, show, opts) {
  const poses = ['idle'];
  pet.start(show, opts);
  for (let t = 0; t <= pet.cur.dur; t += 20) { const pose = pet.eventState(show, t, opts, 'x').pose; if (pose !== poses.at(-1)) poses.push(pose); }
  return poses;
}

// Each change of her pose and the 捣蛋鬼's (facing the same way: turning round it simply switches, its in-betweens drawn facing
// one way) on the chest game's routes, played on her page as the design package plays them on its board, with the first route
// it comes on.
async function gamePoseChanges(character) {
  const changes = { her: {}, its: {} };
  for (const [route, steps] of Object.entries(ROUTES)) {
    const pet = gamePet(character);
    let her = null, its = null;
    const clock = frames(0, t => { pet.master.currentTime = t; }, t => {
      const st = pet.stateAt(t), pk = pet.gl.pk;
      if (her && st.pose !== her) changes.her[`${her}>${st.pose}`] ??= route;
      if (pk && its && pk.pose !== its.pose && pk.flip === its.flip) changes.its[`${its.pose}>${pk.pose}`] ??= route;
      [her, its] = [st.pose, pk];
    });
    await walk(steps, drive(pet, clock.later, { NAME, STEP, VIEWERS, STAR }), clock);
  }
  return changes;
}

// The in-betweens her 桌宠页 plays as fan goes from one pose to another, as drawFan finds them (drawn faded out: nothing to
// draw on), or null.
const fanRoute = (pet, fan, from, to) => { const pvs = {}; for (const pose of [from, to]) pet.drawFan(null, { key: fan, pose, a: 0 }, pvs); return pvs[fan].tween; };

// Each change of a 捧场大哥's pose in a 直播 (each of 40 seeds, done and gone wrong: the fox looks like each of the others in
// some) as fan:from>to, the 直播 it first comes in, and whether it is ever seen (both drawings shown, facing the same way:
// turning round it simply switches, its in-betweens drawn facing one way), as the design package's tools/check-board.mjs
// plays the board's.
function fanChanges(character) {
  const pet = gamePet(character), changes = {};
  for (const mishap of [false, true]) for (let seed = 0; seed < 40; seed++) {
    const last = {}, end = DAILY.liveStream[0] + (mishap ? DAILY.liveStream[1] : 0);
    for (let t = 0; t <= end; t += 20) for (const f of pet.eventState('liveStream', t, { mishap, seed }, 'x').fans.filter(Boolean)) {
      const q = last[f.key], seen = q && q.flip === f.flip && q.a > 0 && f.a > 0;
      if (q && q.pose !== f.pose) (changes[`${f.key}:${q.pose}>${f.pose}`] ??= { where: `seed ${seed}${mishap ? '·Mishap' : ''}`, seen: false }).seen ||= seen;
      last[f.key] = f;
    }
  }
  return changes;
}

test('every picture prankster.json and fans.json name ships with the 桌宠页', () => {
  const pictures = (dir, b) => [...Object.values(b.sheets), ...Object.values(b.props ?? {}), ...Object.values(b.frames)].map(file => dir + file);
  for (const file of [...pictures('desktop-pet/prankster/', prankster), ...Object.values(fans).flatMap(b => pictures('desktop-pet/fans/', b))])
    assert.ok(existsSync(new URL(file, pages)), file);
});

test('fans.json names each 捧场大哥\'s cells, in-betweens and cuts by its own poses (the fox comes in disguise, drawn as another)', () => {
  for (const [fan, { sheets, poses, transitions, cuts, frames }] of Object.entries(fans)) {
    for (const [pose, [sheet, cell]] of Object.entries(poses)) assert.ok(sheets[sheet] && cell >= 0 && cell < 6, `${fan}:${pose}`);
    for (const [pair, strip] of Object.entries(transitions)) assert.ok(pair.split('>').every(pose => poses[pose]) && frames[strip], `${fan}:${pair}`);
    for (const pair of cuts) assert.ok(pair.split('>').every(pose => poses[pose] || pose === 'disguise'), `${fan}:${pair}`);
  }
});

test('each 捧场大哥 has a way across every change of its pose seen in a 直播: its in-betweens either way round, or a cut written down', () => {
  const character = read('characters/1/character.json'), pet = gamePet(character);
  const none = Object.entries(fanChanges(character)).filter(([key, { seen }]) => {
    const [fan, pair] = key.split(':');
    return seen && !fanRoute(pet, fan, ...pair.split('>')) && !fans[fan].cuts.includes(pair);
  });
  assert.deepEqual(none.map(([key, { where }]) => `${key}（${where}）`), []);
});

for (const folder of readdirSync(new URL('characters/', pages), { withFileTypes: true }).filter(entry => entry.isDirectory()).map(entry => entry.name)) {
  test(`character ${folder} has every pose, sprite drawing and prop the 桌宠页 plays`, () => {
    const character = read(`characters/${folder}/character.json`), art = character.desktopPet, states = everyState(character);
    for (const pose of new Set(states.map(st => st.pose))) assert.ok(art.sheets[art.poses[pose]?.[0]], `pose ${pose}`);
    for (const drawing of new Set(states.flatMap(st => [st.sprite, st.sView ?? 'v1']))) assert.ok(SINGLES.includes(drawing) || art.sprite[drawing] || art.spriteStrips[drawing], `sprite ${drawing}`);
    const props = { gift: ['giftbox', 'giftboxOpen', 'balloons'], castle: ['castleClosed', 'castleOpen'], ship: ['flagship'], admShip: ['admship'], emblem: ['emblem'], gacha: ['gacha', 'battery'], pop: ['plush'], table: ['table'], sofa: ['sofa'], ring: ['ringlight'] };
    for (const [thing, names] of Object.entries(props)) if (states.some(st => st[thing])) for (const prop of names) assert.ok(art.props[prop], `prop ${prop}`);
  });

  test(`character ${folder} has a way across every change of pose in a show: in-between frames, a cut or a route through them`, () => {
    const character = read(`characters/${folder}/character.json`), pet = routing(character);
    const none = Object.entries(poseChanges(character)).filter(([pair]) => pet.route(...pair.split('>')) === null).map(([pair, show]) => `${pair}（${show}）`);
    assert.deepEqual(none, []);
  });

  test(`character ${folder}'s 被反超 goes from startled to stomping by her standing, never by way of opening a blind box`, () => {
    const pet = routing(read(`characters/${folder}/character.json`)), poses = showPoses(pet, 'pkSwing', { result: 'Overtaken', seed: 0 });
    assert.deepEqual(poses, ['idle', 'surprised', 'idle', 'pout', 'idle']);
    assert.deepEqual(poses.slice(1).flatMap((pose, i) => pet.route(poses[i], pose)).filter(pair => pair.includes('Box')), []);
  });

  test(`character ${folder}'s 扭蛋 cut short before the capsule opens never goes on to open it: from none of its poses to any other show's is there a way through twisting it open, the plush or the empty halves`, () => {
    const character = read(`characters/${folder}/character.json`), pet = routing(character);
    const won = showPoses(pet, 'gacha', { mishap: false, seed: 0 }), lost = showPoses(pet, 'gacha', { mishap: true, seed: 0 });
    const before = won.slice(1, won.indexOf('gTwist') + 1), others = Object.keys(character.desktopPet.poses).filter(pose => pose === 'idle' || ![...won, ...lost].includes(pose));
    const through = before.flatMap(from => others.flatMap(to => (pet.route(from, to) ?? []).filter(pair => /gTwist|gHug|gEmpty/.test(pair)).map(pair => `${from}>${to}: ${pair}`)));
    assert.deepEqual([...new Set(through)], []);
  });

  test(`character ${folder} cut short at the table or on the sofa gets up through in-betweens only from grace, her bowl, sitting, lying with her phone, cheering and holding her nose: from eating, the chili, the 豆奶 or the phone on her face the new pose just comes in`, () => {
    const character = read(`characters/${folder}/character.json`), pet = routing(character), { table, sofa } = character.desktopPet.atProp;
    assert.deepEqual([...table, ...sofa].filter(pose => pet.route(pose, 'idle') !== null), ['hPray', 'hSit', 'mSit', 'mPlay', 'mWin', 'mOuch']);
  });

  test(`character ${folder} has a way across every change of pose on the 宝箱小游戏's routes, and the 捣蛋鬼 its in-betweens or a cut written down`, async () => {
    const character = read(`characters/${folder}/character.json`), changes = await gamePoseChanges(character), { cuts } = prankster;
    const pet = gamePet(character), none = Object.entries(changes.her).filter(([pair]) => pet.route(...pair.split('>')) === null);
    // (its in-betweens as the page plays them, pkRoute; a cut is written either way round, and knocked flying it always switches)
    const its = Object.entries(changes.its).filter(([pair]) => {
      const [from, to] = pair.split('>');
      return !pet.pkRoute(from, to) && !cuts.includes(pair) && !cuts.includes(`${to}>${from}`) && to !== 'knocked';
    });
    assert.deepEqual([...none, ...its].map(([pair, route]) => `${pair}（${route}）`), []);
  });

  test(`character ${folder}'s desktop pet strips and placings name her poses, drawings and frames`, () => {
    const art = read(`characters/${folder}/character.json`).desktopPet;
    assert.equal(typeof art.anchor, 'number');
    for (const [, [sheet, cell]] of Object.entries({ ...art.poses, ...art.sprite })) assert.ok(art.sheets[sheet] && cell >= 0 && cell < 6, sheet);
    for (const [pose, strip] of Object.entries(art.strips)) assert.ok(art.poses[pose] && art.frames[strip.f] && (!strip.f2 || art.frames[strip.f2]) && (strip.ms > 0 || (strip.loop ?? strip.once).length), pose);
    for (const [drawing, places] of Object.entries(art.signs)) assert.ok((art.sheets[drawing] || art.frames[drawing]) && places.every(place => place === null || place.length === 6), drawing);
    for (const [pair, strip] of Object.entries(art.transitions)) assert.ok(pair.split('>').every(pose => art.poses[pose]) && art.frames[strip], pair);
    for (const [drawing, [strip, ms]] of Object.entries(art.spriteStrips)) assert.ok((SINGLES.includes(drawing) || art.sprite[drawing] || /^v[1-3]$/.test(drawing)) && art.frames[strip] && ms > 0, drawing);
    for (const [pose, spot] of Object.entries(art.sameSpot)) assert.equal(art.poses[pose][0], art.poses[spot][0], pose);
    for (const [pose, dx] of Object.entries(art.body)) assert.ok(art.poses[pose] && typeof dx === 'number', pose);
    for (const pair of [...art.cuts, ...art.noWayThrough]) assert.ok(pair.split('>').every(pose => art.poses[pose]), pair);
    for (const sheet of art.fixed) assert.ok(art.sheets[sheet], sheet);
    for (const [prop, poses] of Object.entries(art.atProp)) assert.ok(art.props[prop] && poses.every(pose => art.poses[pose]), prop);
    for (const [prop, { sheet, at }] of Object.entries(art.propSpot)) assert.ok(art.props[prop] && art.fixed.includes(sheet) && at.length === 2 && at.every(Number.isFinite), prop);
    const { flagship, admship, castleClosed, gacha, hotpot } = art.points;
    for (const point of [flagship.deck, flagship.mast, admship.mast, ...admship.rig, castleClosed.gate, gacha.bay, gacha.outlet, gacha.hug, hotpot.pot, hotpot.give.her, hotpot.give.sprite, hotpot.tip]) assert.ok(point.length === 2 && point.every(Number.isFinite), 'points');
    assert.deepEqual([gacha.win.length, gacha.knob.length, typeof gacha.cell], [4, 3, 'number'], 'the 扭蛋 cabinet\'s window, knob and cell');
    // the cos daily's points are numbers and the poses of hers they were measured on
    const leaves = v => typeof v === 'object' ? Object.values(v).flatMap(leaves) : [v];
    for (const v of leaves(art.points.cos)) assert.ok(typeof v === 'string' ? art.poses[v] : Number.isFinite(v), `points.cos ${v}`);
  });
}
