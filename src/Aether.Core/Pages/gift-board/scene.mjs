// The Pixi scene of one board: the mascot, the ribbon, the top three cards, the pills and the sprite (design package GB1). It is
// built for a layout and a list of rows; every frame it is placed again from the clock, the scroll and the running event.
import { CARDS, LAYOUT, TOP_COUNT, inWindow, lapLength, listTop, scrolledY, shiftedGeometry, slotGeometry, slotsOf, spriteHome, windowRows } from './layout.mjs';
import { EVENTS, ambient, cardFlash, easeBack, easeInOut, entryMotion, flare, lerpGeometry, nameTurn, numeralPop, rowKind, twinkle, unfolded } from './motion.mjs';
import { Entry } from './entry.mjs';
import { PAD } from './paint.mjs';
import { canvasOf, k, out } from '../video/animations/toolkit.mjs';

// Once she is switched off, the sprite on the ribbon's end is drawn at this much of its size beside her.
const SPRITE_ON_RIBBON = 0.7;
// A name that is not taking its turn to scroll shows from its start.
const STILL_NAME = { offset: 0, alpha: 1 };
// Every shape goes with its geometry, which Pixi keeps once given `children` alone; the textures are the kit's, kept.
const DESTROYED = { children: true, context: true };

export class Scene {
  /** `rows` are the board's rows in rank order; `kit` is `{ textures, images, giftBoard }`, the last the current character's
   * gift board numbers. */
  constructor(kit, layout, rows) {
    Object.assign(this, { kit, layout, rows });
    this.slots = slotsOf(rows);
    this.rowCount = Math.max(0, rows.length - TOP_COUNT);
    this.lap = lapLength(this.rowCount);
    this.scrolls = this.rowCount > layout.fit;
    // How far each of the top three's names runs past its card, for their turns to scroll.
    this.nameOvers = rows.slice(0, TOP_COUNT).map(row => kit.textures.cardName(row.id, row.nickname).over);
    this.root = new PIXI.Container();
    this.root.position.set(layout.x, 0);
    this.root.scale.set(layout.scale);
    // Nothing of the board, its glow and star included, is drawn beyond its own rectangle, whatever the page around it.
    const board = new PIXI.Graphics().rect(0, 0, LAYOUT.width, layout.designHeight).fill(0xffffff);
    this.root.addChild(board);
    this.root.mask = board;
    this.buildMascot();
    this.buildPanel();
    this.buildEntries();
    this.sprite = new PIXI.Sprite(kit.textures.sprite);
    this.sprite.anchor.set(0.5);
    this.root.addChild(this.sprite);
  }

  buildMascot() {
    this.mascot = new PIXI.Container();
    this.root.addChild(this.mascot);
    if (!this.layout.mascot) return;
    const { textures, giftBoard } = this.kit;
    this.idle = this.pose(textures.idle, giftBoard.idleCut);
    this.cheer = this.pose(textures.cheer, giftBoard.cheerCut);
  }

  // The body is cut off at `cut` of the picture's height, which goes behind the ribbon.
  pose(texture, cut) {
    const sprite = new PIXI.Sprite(texture);
    sprite.anchor.set(0.5, cut);
    sprite.scale.set(this.kit.giftBoard.height / texture.height);
    this.mascot.addChild(sprite);
    return sprite;
  }

  buildPanel() {
    const { textures } = this.kit, { top } = this.layout;
    this.panel = new PIXI.Container();
    this.root.addChild(this.panel);
    const banner = new PIXI.Sprite(textures.banner);
    banner.anchor.set(0.5);
    banner.scale.set(LAYOUT.bannerWidth / textures.banner.width);
    banner.position.set(LAYOUT.width / 2, top + LAYOUT.bannerCenter);
    const title = new PIXI.Sprite(textures.title);
    title.anchor.set(0.5);
    title.position.set(LAYOUT.width / 2, top + LAYOUT.bannerCenter - 2);
    this.panel.addChild(banner, title);
    this.flares = [];
    this.numerals = [];
    this.cards = CARDS.map((card, rank) => this.addCard(card, rank));
    this.buildRows();
    this.topLayer = new PIXI.Container();
    this.topLayer.sortableChildren = true;
    this.panel.addChild(this.topLayer);
  }

  addCard(card, rank) {
    const { textures } = this.kit, container = new PIXI.Container();
    container.position.set(LAYOUT.contentX, this.layout.top + LAYOUT.cardsY + card.y);
    this.panel.addChild(container);
    const plate = new PIXI.Sprite(textures.cards[rank]);
    plate.position.set(-PAD, -PAD);
    // The same card again, added on top, lights the card up: it flashes as a row lands and flares gold for a new first place.
    const light = new PIXI.Sprite(textures.cards[rank]);
    light.position.set(-PAD, -PAD);
    light.blendMode = 'add';
    light.alpha = 0;
    const numeral = new PIXI.Sprite(textures.cardNumerals[rank]);
    numeral.anchor.set(0.37, 0.5);
    numeral.position.set(LAYOUT.columns.rank - LAYOUT.contentX, card.h / 2 + 2);
    container.addChild(plate, light, numeral);
    this.flares.push(light);
    this.numerals.push(numeral);
    if (rank === 0) this.decorateFirstCard(container);
    return container;
  }

  // The first card's four-pointed star blooms when someone takes first place.
  decorateFirstCard(container) {
    const { textures } = this.kit;
    this.star = new PIXI.Sprite(textures.star);
    this.star.anchor.set(0.5);
    this.star.blendMode = 'add';
    this.star.position.set(LAYOUT.contentWidth - 8, 6);
    this.star.scale.set(0.32);
    container.addChild(this.star);
  }

  // The pills' backing and rank numbers stay where the slots are; the rows' entries move over them. A list too long for the
  // page scrolls as two copies in a loop, behind a mask that fades its top and bottom. Only the pills in the window have a
  // backing, from a pool as big as the window has needed (placeSlotPlates).
  buildRows() {
    this.rowsLayer = new PIXI.Container();
    this.panel.addChild(this.rowsLayer);
    this.slotPlates = [];
    this.plateLayer = new PIXI.Container();
    this.entryRows = new PIXI.Container();
    this.rowsLayer.addChild(this.plateLayer, this.entryRows);
    if (this.scrolls) this.rowsLayer.mask = this.addFade();
  }

  addFade() {
    const { viewHeight, rowsY } = this.layout, height = viewHeight + 8;
    this.fadeTexture = PIXI.Texture.from(canvasOf(LAYOUT.width, Math.ceil(height), g => {
      const fade = g.createLinearGradient(0, 0, 0, height);
      fade.addColorStop(0, 'rgba(255,255,255,0)');
      fade.addColorStop(LAYOUT.fadeTop / height, '#fff');
      fade.addColorStop(1 - LAYOUT.fadeBottom / height, '#fff');
      fade.addColorStop(1, 'rgba(255,255,255,0)');
      g.fillStyle = fade;
      g.fillRect(0, 0, LAYOUT.width, height);
    }));
    const sprite = new PIXI.Sprite(this.fadeTexture);
    sprite.position.set(0, rowsY - 4);
    this.panel.addChild(sprite);
    return sprite;
  }

  // A row's entry is made when it is to be placed and destroyed when it no longer is (placeEntries), keyed by its row and copy.
  buildEntries() {
    this.entries = new Map();
  }

  /** Places everything for the clock `t`, the list scrolled by `scroll`, the running `event` (none between events), how long
   * ago a row landed in each of the top three's cards, `landedAgo`, and how long the names have been taking turns to scroll,
   * `nameClock`. Returns the climbing row's place, which the effects follow. */
  update(t, scroll, event, landedAgo, nameClock) {
    const frame = { t, scroll, event, u: event && t - event.startedAt, turn: nameTurn(this.nameOvers, nameClock) };
    // Through an event the rows that move go one pill down, so the window holds a row more above and below.
    frame.window = windowRows(this.layout, this.rowCount, scroll, event ? 1 : 0);
    this.placeSlotPlates(frame);
    this.cards.forEach((card, rank) => {
      card.visible = rank < this.rows.length;
      card.alpha = this.slotAlpha(rank, frame);
      this.numerals[rank].scale.set((rank === 0 ? 0.92 : 0.84) * numeralPop(landedAgo[rank]));
      if (rank > 0) this.flares[rank].alpha = cardFlash(landedAgo[rank]);
    });
    const riser = this.placeEntries(frame);
    this.placeFirstStar(frame);
    this.placeMascot(t, ambient(event, frame.u, t));
    return riser;
  }

  slotAlpha(slot, { event, u }) {
    return rowKind(event) === 'new' && slot === this.slots[event.id] ? unfolded(u) : 1;
  }

  rowY(pill, copy, scroll) {
    const y = this.layout.rowsY + pill * LAYOUT.rowPitch;
    return this.scrolls ? scrolledY(this.layout, this.lap, scroll, y + copy * this.lap) : y;
  }

  // Only the part of the scrolling list inside the page is placed; the rest waits out of sight.
  inSight(y) {
    return !this.scrolls || inWindow(this.layout, y);
  }

  // The pills in the window take the backings and rank numbers from the top down; the ones left over are hidden.
  placeSlotPlates(frame) {
    const { textures } = this.kit;
    while (this.slotPlates.length < frame.window.length) {
      const plate = new PIXI.Sprite(textures.row), numeral = new PIXI.Sprite();
      numeral.anchor.set(0.5);
      numeral.scale.set(0.9);
      this.plateLayer.addChild(plate, numeral);
      this.slotPlates.push({ plate, numeral });
    }
    this.slotPlates.forEach(({ plate, numeral }, i) => {
      if (i >= frame.window.length) {
        plate.visible = numeral.visible = false;
        return;
      }
      const [pill, copy] = frame.window[i], y = this.rowY(pill, copy, frame.scroll);
      numeral.texture = textures.rowNumeral(pill + TOP_COUNT + 1);
      plate.position.set(LAYOUT.contentX - PAD, y - PAD);
      numeral.position.set(LAYOUT.columns.rank, y + LAYOUT.rowHeight / 2 + 1);
      plate.visible = numeral.visible = this.inSight(y);
      plate.alpha = numeral.alpha = this.slotAlpha(pill + TOP_COUNT, frame);
    });
  }

  geometryAt(slot, copy, scroll) {
    const g = slotGeometry(this.layout, slot);
    return this.scrolls && slot >= TOP_COUNT ? shiftedGeometry(g, this.rowY(slot - TOP_COUNT, copy, scroll) - g.y) : g;
  }

  /** What an entry shows this frame, or nothing when it is out of sight: its geometry (between two slots while it moves), its
   * motion and how far it swings out. */
  placement(entry, frame) {
    const { event, u, scroll } = frame, id = entry.row.id, slot = this.slots[id], before = event?.slots[id];
    // The second copy of a row only exists among the pills.
    if (entry.copy > 0 && Math.min(slot, before ?? slot) < TOP_COUNT) return undefined;
    const to = this.geometryAt(slot, entry.copy, scroll), moving = before != null && before !== slot;
    const from = moving ? this.geometryAt(before, entry.copy, scroll) : to;
    const rising = id === event?.id, { g, arc } = moving ? this.slide(from, to, rising, frame) : { g: to, arc: 0 };
    if (g.tier === 3 && !this.inSight(g.y)) return undefined;
    const role = rising ? 'rising' : event && before === this.slots[event.id] ? 'overtaken' : 'other';
    return { g, from, to, moving, arc, motion: entryMotion(rowKind(event), role, u) };
  }

  // A row that changes place slides from its old slot to its new one, easing in its own way; the climber also swings out to the right.
  slide(from, to, rising, { event, u }) {
    const kind = rowKind(event), progress = k(...EVENTS[kind].move, u), ease = kind === 'new' ? out : rising ? easeBack : easeInOut;
    return { g: lerpGeometry(from, to, ease(progress)), arc: rising ? 14 * Math.sin(Math.PI * Math.min(1, progress)) : 0 };
  }

  /** The rows placed this frame, each `[slot, copy]`, by rank and a row's first copy before its second: the top three, the pills
   * in the window and, through an event on a scrolling list, the row it is about, the one a card gives up to the first pill and
   * the one moving to the top of the list from its bottom. */
  rowsToPlace({ window, event, scroll }) {
    const places = [...CARDS.map((_, slot) => [slot, 0]), ...window.map(([pill, copy]) => [pill + TOP_COUNT, copy])];
    if (event && this.scrolls) {
      const top = listTop(this.layout, this.rowCount, scroll);
      places.push([TOP_COUNT, 0], [this.slots[event.id], 0], [this.slots[event.id], 1]);
      if (top) places.push([top[0] + TOP_COUNT, top[1]]);
    }
    return places.filter(([slot]) => slot < this.rows.length).sort(([a, c], [b, d]) => a - b || c - d);
  }

  placeEntries(frame) {
    let riser, restack = false;
    const entries = new Map();
    for (const [slot, copy] of this.rowsToPlace(frame)) {
      const row = this.rows[slot], key = row.id + ' ' + copy;
      if (entries.has(key)) continue;
      let entry = this.entries.get(key);
      if (!entry) {
        entry = new Entry(row, copy, this.kit);
        this.topLayer.addChild(entry.container);
        restack = true;
      }
      entries.set(key, entry);
      const placement = this.placement(entry, frame);
      entry.container.visible = placement !== undefined;
      if (!placement) continue;
      // Pills in a scrolling list are masked, those moving one pill along included; the top three, the climber and the row a card
      // gives up are not.
      const crosses = placement.moving && (row.id === frame.event.id || frame.event.slots[row.id] < TOP_COUNT);
      const layer = this.scrolls && slot >= TOP_COUNT && !crosses ? this.entryRows : this.topLayer;
      if (entry.container.parent !== layer) {
        layer.addChild(entry.container);
        restack = true;
      }
      entry.apply(placement.g, placement.motion, placement.arc, frame.turn?.rank === slot ? frame.turn : STILL_NAME);
      if (row.id === frame.event?.id) riser ??= placement;
    }
    for (const [key, entry] of this.entries) if (!entries.has(key)) entry.container.destroy(DESTROYED);
    this.entries = entries;
    // An entry put in a layer lands on top of it, so the layers are stacked again as when every row had an entry: by rank, a row's
    // first copy under its second. Where two overlap, that decides which shows. Taken out and put back, not just put back: only that
    // has the top layer sort by zIndex again, which keeps the climber on top.
    if (restack) for (const { container } of entries.values()) container.parent.addChild(container.parent.removeChild(container));
    return riser;
  }

  placeFirstStar({ t, event, u }) {
    const { scale, rotation } = twinkle(t), level = event?.kind === 'top' ? flare(u) : 0;
    this.star.scale.set(scale + 0.7 * level);
    this.star.rotation = rotation;
    this.flares[0].alpha = 0.45 * level;
  }

  placeMascot(t, motion) {
    const { layout } = this, { textures, giftBoard } = this.kit, [homeX, homeY] = spriteHome(layout, giftBoard);
    // She breathes, 1 px up and down; the sprite floats and tilts a little, and floats less once the mascot is hidden.
    this.mascot.position.set(LAYOUT.width / 2, layout.top + 12 + motion.hop + Math.sin(t * 0.0021));
    if (this.idle) {
      this.idle.alpha = 1 - motion.cheer;
      this.cheer.alpha = motion.cheer;
    }
    this.sprite.texture = motion.happy ? textures.spriteHappy : motion.blink ? textures.spriteBlink : textures.sprite;
    this.sprite.position.set(homeX, homeY + (layout.mascot ? 6 * Math.sin(t * 0.0016) + motion.spriteHop : 2 * Math.sin(t * 0.0016)));
    this.sprite.rotation = 0.08 * Math.sin(t * 0.0011) + motion.sway;
    this.sprite.scale.set(giftBoard.spriteSize / textures.sprite.height * (layout.mascot ? 1 : SPRITE_ON_RIBBON) * (1 + 0.25 * motion.spritePulse));
  }

  destroy() {
    this.root.destroy(DESTROYED);
    this.fadeTexture?.destroy(true);
  }
}
