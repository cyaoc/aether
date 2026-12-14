// The board is one component, 480 design pixels wide; every number here is measured from its top-left corner (design package README, GB1).
export const LAYOUT = {
  width: 480,
  contentX: 20, contentWidth: 440,   // the top three and the rows share this column and the inner columns below
  columns: { rank: 54, avatar: 140, name: 197, gift: 376, count: 442 },
  rowHeight: 50, rowPitch: 60,
  mascotZone: 220,                   // room above the ribbon for the mascot; without her the list moves up into it
  zoneWithoutMascot: 8,
  minHeight: 820,                    // the mascot, the ribbon, the top three and three rows; a shorter page scales the board down
  minHeightWithoutMascot: 608,
  bannerCenter: 40, bannerWidth: 380, cardsY: 92, rowsY: 416, bottom: 12,
  fadeTop: 24, fadeBottom: 36        // a scrolling list fades out over this many pixels at its top and bottom
};
export const CARDS = [{ y: 0, h: 98 }, { y: 110, h: 90 }, { y: 212, h: 90 }];
export const TOP_COUNT = CARDS.length;

// Avatar radius, name size, icon size and count scale by rank: the first card, the other two cards, a row.
export const SIZES = [{ ar: 33, ns: 29, is: 46, cs: 1.05 }, { ar: 30, ns: 27, is: 42, cs: 0.95 }, { ar: 30, ns: 27, is: 42, cs: 0.95 }, { ar: 19, ns: 23, is: 34, cs: 0.84 }];

/** Lays the board out from the page's own size: the width sets the scale and the height sets how many rows fit. A page
 * shorter than the minimum board scales it down by its height and centres it. */
export function fitLayout(width, height, mascot) {
  const top = mascot ? LAYOUT.mascotZone : LAYOUT.zoneWithoutMascot;
  const scale = Math.min(width / LAYOUT.width, height / (mascot ? LAYOUT.minHeight : LAYOUT.minHeightWithoutMascot));
  const designHeight = height / scale, rowsY = top + LAYOUT.rowsY, viewHeight = designHeight - rowsY - LAYOUT.bottom;
  const fit = Math.max(1, Math.floor((viewHeight + LAYOUT.rowPitch - LAYOUT.rowHeight) / LAYOUT.rowPitch));
  return { width, height, mascot, scale, designHeight, x: (width - LAYOUT.width * scale) / 2, top, rowsY, viewHeight, fit };
}

/** Where a rank sits and how big its avatar, name, icon and count are; `tier` is the rank for the top three, 3 for a row. */
export function slotGeometry(layout, slot) {
  const { columns } = LAYOUT, tier = Math.min(slot, TOP_COUNT);
  const y = slot < TOP_COUNT ? layout.top + LAYOUT.cardsY + CARDS[slot].y : layout.rowsY + (slot - TOP_COUNT) * LAYOUT.rowPitch;
  const h = slot < TOP_COUNT ? CARDS[slot].h : LAYOUT.rowHeight, middle = y + h / 2;
  return { y, h, tier, ...SIZES[tier], ax: columns.avatar, ay: middle, nx: columns.name, ny: middle, ix: columns.gift, iy: middle, cx: columns.count, cy: middle };
}

/** The rows scroll in a loop of a lap that is all rows and one empty row; each row has two copies so the loop has no seam. */
export function lapLength(rowCount) {
  return (rowCount + 1) * LAYOUT.rowPitch;
}

/** Where the row copy at y (unscrolled) is once the list has scrolled by `scroll`: a copy that has left the top for good
 * comes back below the other one. */
export function scrolledY(layout, lap, scroll, y) {
  const moved = y - scroll;
  return moved < layout.rowsY - lap + layout.viewHeight ? moved + lap * 2 : moved;
}

/** Where a pill's copy stands in a scrolling list of `rowCount` pills scrolled by `scroll`; the pill may be the empty row. */
export function pillY(layout, rowCount, scroll, pill, copy) {
  const lap = lapLength(rowCount);
  return scrolledY(layout, lap, scroll, layout.rowsY + pill * LAYOUT.rowPitch + copy * lap);
}

/** Whether a scrolling list shows the row at y, counting in `more` rows beyond each edge: from a pitch above its top, where the row
 * is fading in, to its bottom. */
export const inWindow = (layout, y, more = 0) =>
  y > layout.rowsY - (1 + more) * LAYOUT.rowPitch && y < layout.rowsY + layout.viewHeight + more * LAYOUT.rowPitch;

/** The pills a list of `rowCount` pills scrolled by `scroll` shows, `more` to spare above and below, each `[pill, copy]`, from the
 * top down; a list that fits its page shows every pill once. */
export function windowRows(layout, rowCount, scroll, more) {
  if (rowCount <= layout.fit) return Array.from({ length: rowCount }, (_, pill) => [pill, 0]);
  const period = rowCount + 1, pitch = LAYOUT.rowPitch, shown = [];
  // The two copies lie end to end, position i at about rowsY + i × pitch − scroll, and one `scrolledY` brings back from the top as
  // position i + 2 (rowCount + 1); that finds the positions about the window. Each is decided by where pillY and inWindow put it,
  // with half a row to spare: the scene sums a place, or a row's place one pill on, another way, which can round a row on an edge
  // here to just inside it there. The scene's placement decides what shows. Every page fits three pills or more, so these positions
  // span less than both copies and one brought back from the top lands below the spare: they come from the top down, each once.
  const last = Math.ceil((scroll + layout.viewHeight) / pitch) + more;
  for (let i = Math.floor(scroll / pitch) - 1 - more; i <= last; i++) {
    const row = pillAt(i < 2 * period ? i : i - 2 * period, rowCount);
    if (row && inWindow(layout, pillY(layout, rowCount, scroll, ...row), more + 0.5)) shown.push(row);
  }
  return shown;
}

/** The pill and copy at the top of a scrolling list: the first position `scrolledY` has not brought back from the top, so the one it
 * puts above the position before. Through an event the row moving down one pill into it comes from the bottom of the list,
 * crossing the whole window. */
export function listTop(layout, rowCount, scroll) {
  const period = rowCount + 1, y = j => pillY(layout, rowCount, scroll, j % period, Math.floor(j / period));
  // scrolledY's bound for bringing a position back, as a position; one either side for where the two round apart.
  const bound = Math.ceil((scroll - lapLength(rowCount) + layout.viewHeight) / LAYOUT.rowPitch);
  for (let j = Math.max(1, bound - 1); j <= bound + 1; j++) if (y(j) < y(j - 1)) return pillAt(j, rowCount);
}

// The pill and copy at position j of the two copies laid end to end; nothing at an empty row or past both copies.
function pillAt(j, rowCount) {
  const period = rowCount + 1;
  return j >= 0 && j < 2 * period && j % period < rowCount ? [j % period, Math.floor(j / period)] : undefined;
}

/** Each row's slot: its rank counted from 0. */
export const slotsOf = rows => Object.fromEntries(rows.map((row, rank) => [row.id, rank]));

/** The same place `dy` design pixels lower. */
export const shiftedGeometry = (g, dy) => ({ ...g, y: g.y + dy, ay: g.ay + dy, ny: g.ny + dy, iy: g.iy + dy, cy: g.cy + dy });

/** Where the sprite floats: by the mascot's shoulder, the point measured on her (`giftBoard.shoulder`, y from the ribbon's top),
 * or on the ribbon's right end once she is switched off. */
export const spriteHome = (layout, giftBoard) => layout.mascot ? [giftBoard.shoulder.x, layout.top + giftBoard.shoulder.y] : [448, layout.top + 34];

// A card's rim, which the top three's flowing light runs along (design package README, 前三名流光).
export const RIM_RADIUS = 17;

/** The rim of a card `[x, y, w, h]`: the card drawn in by 1.2 on every side, with corners of RIM_RADIUS. */
export const rimOf = ([x, y, w, h]) => [x + 1.2, y + 1.2, w - 2.4, h - 2.4];

/** The rim of the card of `rank` on the board. */
export const rimBox = (layout, rank) => rimOf([LAYOUT.contentX, layout.top + LAYOUT.cardsY + CARDS[rank].y, LAYOUT.contentWidth, CARDS[rank].h]);

export const rimLength = ([, , w, h]) => 2 * (w + h - 4 * RIM_RADIUS) + 2 * Math.PI * RIM_RADIUS;

/** The point `s` along the rim, clockwise from where the top edge leaves its left corner; any `s` wraps round. */
export function rimPoint(box, s) {
  const [x, y, w, h] = box, r = RIM_RADIUS, a = w - 2 * r, b = h - 2 * r, q = Math.PI * r / 2, length = rimLength(box);
  const corner = (cx, cy, from, d) => [cx + r * Math.cos(from + d / r), cy + r * Math.sin(from + d / r)];
  s = ((s % length) + length) % length;
  if (s < a) return [x + r + s, y];
  s -= a;
  if (s < q) return corner(x + w - r, y + r, -Math.PI / 2, s);
  s -= q;
  if (s < b) return [x + w, y + r + s];
  s -= b;
  if (s < q) return corner(x + w - r, y + h - r, 0, s);
  s -= q;
  if (s < a) return [x + w - r - s, y + h];
  s -= a;
  if (s < q) return corner(x + r, y + h - r, Math.PI / 2, s);
  s -= q;
  if (s < b) return [x, y + h - r - s];
  return corner(x + r, y + r, Math.PI, s - b);
}
