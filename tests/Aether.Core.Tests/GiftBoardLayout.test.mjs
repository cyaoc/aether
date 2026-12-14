// Run with: node --test tests/Aether.Core.Tests/GiftBoardLayout.test.mjs
import test from 'node:test';
import assert from 'node:assert/strict';
import { LAYOUT, RIM_RADIUS, fitLayout, inWindow, lapLength, listTop, rimBox, rimLength, rimPoint, scrolledY, slotGeometry, windowRows } from '../../src/Aether.Core/Pages/gift-board/layout.mjs';
import { SCROLL_PER_MS } from '../../src/Aether.Core/Pages/gift-board/motion.mjs';
import { seeded } from '../../src/Aether.Core/Pages/gift-board/paint.mjs';

const near = (actual, expected) => assert.ok(Math.abs(actual - expected) < 1e-9, `${actual} is not ${expected}`);

test('480 x 1000 is the recommended size: the mascot, the top three and six rows', () => {
  const layout = fitLayout(480, 1000, true);
  assert.deepEqual([layout.scale, layout.x, layout.top, layout.fit], [1, 0, 220, 6]);
});

test('switching the mascot off lifts the list and adds three rows to the same page', () => {
  const layout = fitLayout(480, 1000, false);
  assert.deepEqual([layout.scale, layout.top, layout.fit], [1, 8, 9]);
});

test('a wider page scales the whole board by its width and keeps the same rows', () => {
  const layout = fitLayout(600, 1250, true);
  assert.deepEqual([layout.scale, layout.x, layout.designHeight, layout.fit], [1.25, 0, 1000, 6]);
});

test('a page shorter than the minimum board scales it down by height and centres it', () => {
  const layout = fitLayout(480, 640, true);
  near(layout.scale, 640 / 820);
  assert.equal(layout.designHeight, 820);
  near(layout.x, (480 - 480 * (640 / 820)) / 2);
  assert.equal(layout.fit, 3);
});

test('without the mascot the same short page needs no scaling', () => {
  const layout = fitLayout(480, 640, false);
  assert.deepEqual([layout.scale, layout.x, layout.fit], [1, 0, 3]);
});

test('the top three and the rows share the columns and differ in size by rank', () => {
  const layout = fitLayout(480, 1000, true);
  const [first, second, third, row] = [0, 1, 2, 3].map(slot => slotGeometry(layout, slot));
  assert.deepEqual([first.y, second.y, third.y, row.y], [312, 422, 524, 636]);
  assert.deepEqual([first.h, second.h, third.h, row.h], [98, 90, 90, 50]);
  assert.deepEqual([first.ar, second.ar, third.ar, row.ar], [33, 30, 30, 19]);
  for (const g of [first, second, third, row]) assert.deepEqual([g.ax, g.nx, g.ix, g.cx], [140, 197, 376, 442]);
  assert.equal(LAYOUT.columns.rank, 54);
  // The first card's 总督 frame reaches about 47 right of the avatar's middle; the name starts 10 past it.
  assert.equal(first.nx - first.ax, 57);
  assert.equal(slotGeometry(layout, 4).y, row.y + 60);
});

test('a row copy that has scrolled out of the top for good comes back below its other copy', () => {
  const layout = fitLayout(480, 1000, true), lap = lapLength(13);
  assert.equal(lap, 840);
  assert.equal(scrolledY(layout, lap, 200, 636), 436);
  assert.equal(scrolledY(layout, lap, 500, 636), 1816);
  assert.equal(scrolledY(layout, lap, 500, 636 + lap), 976);
});

// Every pill and copy of a scrolling list of `rowCount` pills, `[pill, copy]`, at the y `scrolledY` puts it.
const placedRows = (layout, rowCount, scroll) => {
  const lap = lapLength(rowCount);
  return [0, 1].flatMap(copy => Array.from({ length: rowCount }, (_, pill) =>
    ({ row: [pill, copy], y: scrolledY(layout, lap, scroll, layout.rowsY + pill * LAYOUT.rowPitch + copy * lap) })));
};

// Scrolling lists on pages of all sizes, a pill or two longer than their window up to far longer, at random scrolls up to three laps
// (a board that has just got shorter scrolls on from where the longer one was), near the seams of their two copies, and where a
// pill meets the window's top or bottom edge or the copy brought back from the top exactly, a hair either side, and at the scroll
// the page's own steps of SCROLL_PER_MS × elapsed reach there, which rounds.
const scrollingLists = () => {
  const random = seeded('window'), lists = [], pitch = LAYOUT.rowPitch;
  for (let i = 0; i < 300; i++) {
    const layout = fitLayout(300 + 1700 * random(), 300 + 1700 * random(), random() < 0.5);
    const rowCount = layout.fit + 1 + Math.floor((i % 3 === 0 ? 2 : 60) * random()), lap = lapLength(rowCount);
    const seams = [lap - layout.viewHeight, lap - layout.viewHeight - pitch, lap - pitch, lap, 2 * lap - layout.viewHeight];
    const pill = () => pitch * Math.floor(2 * lap * random() / pitch);
    const edges = [pill(), pill() - layout.viewHeight, pill() + lap - layout.viewHeight].filter(edge => edge > 0);
    for (const scroll of [3 * lap * random(), lap * random(), ...seams.flatMap(seam => [seam - 0.5, seam + 0.5]),
      ...edges.flatMap(edge => [edge, edge * (1 + Number.EPSILON), edge * (1 - Number.EPSILON), SCROLL_PER_MS * Math.round(edge / SCROLL_PER_MS) % lap])])
      lists.push({ layout, rowCount, scroll });
  }
  return lists;
};

test('the window holds every pill a scrolling list shows or all but shows, from the top down, and with a row to spare every pill moving down one into it or out of it', () => {
  for (const { layout, rowCount, scroll } of scrollingLists()) {
    const placed = placedRows(layout, rowCount, scroll), key = ([pill, copy]) => pill + '/' + copy, where = `${rowCount} pills, fit ${layout.fit}, scroll ${scroll}`;
    const seen = windowRows(layout, rowCount, scroll, 0).map(key), { rowsY, viewHeight } = layout, pitch = LAYOUT.rowPitch;
    assert.ok(placed.some(({ y }) => inWindow(layout, y)), where);
    // The scene sums a pill's place another way, which can round a pill a hair outside the window here to just inside it there.
    for (const { row, y } of placed)
      if (y > rowsY - pitch - 1e-9 && y < rowsY + viewHeight + 1e-9) assert.ok(seen.includes(key(row)), `${key(row)} at ${y} is missing: ${where}`);
    const ys = seen.map(name => placed.find(({ row }) => key(row) === name).y).filter(y => inWindow(layout, y));
    assert.deepEqual(ys, [...ys].sort((a, b) => a - b), where);
    const roomier = windowRows(layout, rowCount, scroll, 1).map(key), yOf = (pill, copy) => placed.find(({ row }) => row[0] === pill && row[1] === copy).y;
    for (const { row: [pill, copy], y } of placed)
      if (inWindow(layout, y) || pill > 0 && inWindow(layout, yOf(pill - 1, copy))) assert.ok(roomier.includes(key([pill, copy])), `${key([pill, copy])} at ${y} is missing: ${where}`);
  }
});

test('the window holds about as many pills as fit the page however long the list', () => {
  const layout = fitLayout(480, 1000, true), lap = lapLength(5000);
  for (const scroll of [0, 1234.5, lap - layout.viewHeight + 10, lap - 1, lap + 99, 2.5 * lap]) {
    assert.ok(windowRows(layout, 5000, scroll, 0).length <= layout.fit + 3, String(scroll));
    assert.ok(windowRows(layout, 5000, scroll, 1).length <= layout.fit + 5, String(scroll));
  }
});

test('the only pill a row moving down one pill reaches from anywhere but a pitch above is the top of the list', () => {
  for (const { layout, rowCount, scroll } of scrollingLists()) {
    const placed = placedRows(layout, rowCount, scroll), top = listTop(layout, rowCount, scroll);
    const yOf = (pill, copy) => placed.find(({ row }) => row[0] === pill && row[1] === copy).y;
    for (const { row: [pill, copy], y } of placed)
      if (pill > 0 && Math.abs(y - yOf(pill - 1, copy) - LAYOUT.rowPitch) > 1e-6)
        assert.deepEqual(top, [pill, copy], `${rowCount} pills, fit ${layout.fit}, scroll ${scroll}`);
  }
});

test("the page's own scroll a hair from a pill: the list's top and the window's bottom row are where scrolledY puts them", () => {
  // Eight rows on 480 × 660 without the mascot, 5600 ms on: the second pill is the top of the list, 196.00000000000003 px scrolled.
  const short = fitLayout(480, 660, false);
  assert.deepEqual(listTop(short, 5, SCROLL_PER_MS * 5600), [1, 0]);
  // Fifteen rows on 480 × 1000 with her, 20800 ms on: the second copy's sixth pill is 1e-13 px inside the window's bottom.
  const tall = fitLayout(480, 1000, true);
  assert.ok(windowRows(tall, 12, SCROLL_PER_MS * 20800, 0).some(([pill, copy]) => pill === 5 && copy === 1));
  // Through an event there the row moving down from that pill is to be placed, though its new place sums to the edge of a row to spare.
  assert.ok(windowRows(tall, 12, SCROLL_PER_MS * 20800, 1).some(([pill, copy]) => pill === 6 && copy === 1));
});

test('a list that fits its page shows every pill once, from the top down', () => {
  const layout = fitLayout(480, 1000, true);
  assert.deepEqual(windowRows(layout, 4, 0, 1), [[0, 0], [1, 0], [2, 0], [3, 0]]);
  assert.equal(windowRows(layout, layout.fit, 777, 0).length, layout.fit);
});

test("the light runs round a card's rim from where the top edge leaves its left corner, clockwise and back", () => {
  const layout = fitLayout(480, 1000, true), box = rimBox(layout, 0), [x, y, w, h] = box, length = rimLength(box);
  // The first card drawn in by 1.2 on every side, with corners of 17.
  assert.deepEqual(box, [21.2, 313.2, 437.6, 95.6]);
  assert.equal(RIM_RADIUS, 17);
  assert.deepEqual(rimPoint(box, 0), [x + 17, y]);
  const back = rimPoint(box, length);
  near(back[0], x + 17);
  near(back[1], y);
  // A little past the start it is further right on the top edge, and a little before it, coming up the left side.
  assert.ok(rimPoint(box, 5)[0] > x + 17);
  assert.ok(rimPoint(box, -5)[0] < x + 17 && rimPoint(box, -5)[1] > y);
});

test("every point on a corner of the rim is 17 from that corner's centre", () => {
  const box = rimBox(fitLayout(480, 1000, true), 1), [x, y, w, h] = box, r = 17, q = Math.PI * r / 2;
  const straight = [w - 2 * r, h - 2 * r];
  const centres = [[x + w - r, y + r], [x + w - r, y + h - r], [x + r, y + h - r], [x + r, y + r]];
  let s = straight[0];
  centres.forEach(([cx, cy], corner) => {
    for (const along of [0.2, 0.5, 0.8]) {
      const [px, py] = rimPoint(box, s + along * q);
      near(Math.hypot(px - cx, py - cy), r);
    }
    s += q + straight[(corner + 1) % 2];
  });
});

test('walking the rim a pixel at a time never jumps', () => {
  for (const rank of [0, 1, 2]) {
    const box = rimBox(fitLayout(480, 1000, true), rank), length = rimLength(box);
    let last = rimPoint(box, 0);
    for (let s = 1; s <= Math.ceil(length); s++) {
      const point = rimPoint(box, s);
      assert.ok(Math.hypot(point[0] - last[0], point[1] - last[1]) <= 1.0001, `rank ${rank} at ${s}`);
      last = point;
    }
  }
});
