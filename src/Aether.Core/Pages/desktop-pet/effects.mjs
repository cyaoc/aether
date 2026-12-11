// The shows' effects (design package README 7.1), drawn by code on the 桌宠页's canvas, as the board draws them.
import { FOOT, H, PAGE, SETTLE, ease, fanWay, k01, seeded } from './engine.mjs';
import { SANS } from '../gift-board/paint.mjs';

// Effects drawn behind her (glows, rays, focus lines, rings on the ground, speed lines); the rest go in front. (seamGlow: the
// light of a blind box glows out around the box from behind her, so it does not whiten the box itself.)
export const BACK = new Set(['halo', 'rays', 'burst', 'spot', 'shockwave', 'speed', 'spray', 'pillar', 'cloudSea', 'lightStairs', 'wake', 'skyFireworks', 'stepGlow', 'seamGlow']);

/** A little gift box at x, y, b its half side, turned by rot: the gifts the shows fly in, and those the chest game throws. */
export const giftBox = (g, x, y, b, rot = 0) => { g.save(); g.translate(x, y); g.rotate(rot); g.fillStyle = '#FF9EB8'; g.strokeStyle = '#4A2E2A'; g.lineWidth = 1.5; g.beginPath(); g.roundRect(-b, -b, 2 * b, 2 * b, b * 0.3); g.fill(); g.stroke();
  g.fillStyle = '#E8454F'; g.fillRect(-b * 0.2, -b, b * 0.4, 2 * b); g.fillRect(-b, -b * 0.2, 2 * b, b * 0.4); g.beginPath(); g.ellipse(-b * 0.45, -b - b * 0.28, b * 0.42, b * 0.28, -0.5, 0, Math.PI * 2); g.ellipse(b * 0.45, -b - b * 0.28, b * 0.42, b * 0.28, 0.5, 0, Math.PI * 2); g.fill(); g.restore(); };

// A four-pointed sparkle of radius rad at x, y (the 账单卡's too).
export const drawStar = (g, x, y, rad, color, a = 1) => { g.save(); g.globalAlpha = a; g.fillStyle = color; g.beginPath(); for (let i = 0; i < 8; i++) { const ang = i * Math.PI / 4, rr = i % 2 ? rad * 0.32 : rad; g.lineTo(x + Math.cos(ang) * rr, y + Math.sin(ang) * rr); } g.closePath(); g.fill(); g.restore(); };

/** Draws effect `f`, `[type, from ms, ...]`, of state `st` around `her` box for `pet`: its trail is where the glowing sprite
 * has just been, and its castle the picture the castle's effects go by. */
export function drawFx(g, f, st, her, now, pet) {
  const [type, from] = f, t = st._t == null ? now - from : st._t - from;
  if (t == null || t < 0) return;
  const head = { x: her.x + her.w / 2, y: her.y + her.h * 0.2 };
  // manga symbols sit at the upper left of her head, away from her face and from the bubble on the right
  const headL = { x: her.x + her.w * 0.14, y: her.y + her.h * 0.06 }, at = (fx, fy) => ({ x: her.x + her.w * fx, y: her.y + her.h * fy });
  const life = (u, inn, hold, out) => u < 0 ? 0 : u < inn ? ease(u / inn) : u < inn + hold ? 1 : Math.max(0, 1 - (u - inn - hold) / out);
  const r = seeded(type.length * 97 + Math.floor(from));
  const glow = a => `rgba(${st.glow || '255,236,170'},${a})`;
  const star = (x, y, rad, color, a) => drawStar(g, x, y, rad, color, a);
  const heart = (x, y, s, a) => { g.save(); g.globalAlpha = a; g.fillStyle = '#FF7FA8'; g.beginPath(); g.moveTo(x, y + s * 0.3); g.bezierCurveTo(x, y, x - s * 0.5, y, x - s * 0.5, y + s * 0.3); g.bezierCurveTo(x - s * 0.5, y + s * 0.6, x, y + s * 0.8, x, y + s); g.bezierCurveTo(x, y + s * 0.8, x + s * 0.5, y + s * 0.6, x + s * 0.5, y + s * 0.3); g.bezierCurveTo(x + s * 0.5, y, x, y, x, y + s * 0.3); g.fill(); g.restore(); };
  // a manga symbol ch, px tall, outlined in white, at the origin
  const glyph = (ch, px, color) => { g.font = `900 ${px}px ${SANS}`; g.textAlign = 'center'; g.lineWidth = 6; g.strokeStyle = '#fff'; g.strokeText(ch, 0, 0); g.fillStyle = color; g.fillText(ch, 0, 0); };
  // a little flame at (x, y), s its size: an orange tongue and a yellow one in it
  const flame = (x, y, s) => { for (const [r, col] of [[s, '#FF6A2B'], [s * 0.55, '#FFD45E']]) { g.fillStyle = col; g.beginPath(); g.moveTo(x, y - 18 * r); g.quadraticCurveTo(x + 9 * r, y - 4 * r, x, y + 6 * r); g.quadraticCurveTo(x - 9 * r, y - 4 * r, x, y - 18 * r); g.fill(); } };
  // one of her props at her scale, turned by rot about (x, y): its middle, or px of its width from its left
  const prop = (im, x, y, rot, px = 0.5) => { const s = H / pet.art.anchor; g.save(); g.translate(x, y); g.rotate(rot); g.drawImage(im, -im.width * s * px, -im.height * s / 2, im.width * s, im.height * s); g.restore(); };
  switch (type) {
    case 'fanFx': drawFanFx(g, f[2], t, f[3], f.slice(4), her, { star, heart, r, life, glyph }); break;
    // Her frizzed hair smoothed by the sprite's magic (smooth): stars gather and circle her head (at f[2], f[3]), brightening,
    // for f[4] before its last pat lands; then a soft glow blooms over it and they fall down her hair as glitter.
    case 'hairMagic': {
      const c = at(f[2], f[3]), u = t - f[4];
      if (u > SETTLE) break;
      const bloom = u < 0 ? 0.25 * t / f[4] : life(u, 120, 200, 650) + 0.25 * (1 - k01(u, 0, 120));
      if (bloom) { const gr = g.createRadialGradient(c.x, c.y, 6, c.x, c.y, 105); gr.addColorStop(0, `rgba(255,250,244,${0.75 * bloom})`); gr.addColorStop(0.5, `rgba(255,214,236,${0.35 * bloom})`); gr.addColorStop(1, 'rgba(255,214,236,0)'); g.fillStyle = gr; g.fillRect(c.x - 105, c.y - 105, 210, 210); }
      for (let i = 0; i < 18; i++) {
        const a0 = i / 18 * Math.PI * 2 + t / 380, tw = 0.65 + 0.35 * Math.sin(t / 70 + i * 1.7), col = ['#fff', '#FFD6EC', '#FFE9A8'][i % 3];
        if (u < 0) { const k = t / f[4]; star(c.x + Math.cos(a0) * (92 - 26 * k), c.y + Math.sin(a0) * (68 - 18 * k), (5 + 5 * k) * tw, col, 0.35 + 0.65 * k); }
        else { const k = u / SETTLE; star(c.x + Math.cos(a0) * 66 + 6 * Math.sin(u / 160 + i), c.y + Math.sin(a0) * 50 + 150 * k * k + 30 * k, 10 * tw * (1 - 0.5 * k), col, 1 - k * k); }
      }
      break;
    }
    case 'hearts': for (let i = 0; i < f[2]; i++) { const d = i * 180, u = t - d; if (u < 0 || u > 1400) continue; heart(head.x + (r() - 0.5) * 120, head.y - u * 0.09, 16 + r() * 8, 1 - u / 1400); } break;
    case 'sparkles': for (let i = 0; i < 10; i++) { const a = r() * Math.PI * 2, d = 60 + r() * 90, u = t - r() * 400; if (u < 0 || u > 1200) continue; star(head.x + Math.cos(a) * d, head.y + 30 + Math.sin(a) * d * 0.7, 9 + r() * 7, r() < 0.5 ? '#FFE27A' : '#fff', Math.sin(Math.PI * u / 1200)); } break;
    case 'confetti': { if (t > 2600) break; const colors = ['#FF7FA8', '#FFD45E', '#7FD3FF', '#B9F28A', '#fff']; for (let i = 0; i < 40; i++) { const vx = (r() - 0.5) * 0.5, vy = -0.55 - r() * 0.35, u = t; const x = FOOT.x + vx * u, y = FOOT.y - H * 0.6 + vy * u + 0.00045 * u * u; g.save(); g.globalAlpha = 1 - k01(u, 1800, 2600); g.fillStyle = colors[i % 5]; g.translate(x, y); g.rotate(u / 200 + i); g.fillRect(-4, -2, 8, 4); g.restore(); } break; }
    case 'goldConfetti': { const u = (t % 2400); for (let i = 0; i < 30; i++) { const x = r() * PAGE.w, y = -20 + ((u * (0.12 + r() * 0.1) + r() * 600) % 680); g.save(); g.fillStyle = r() < 0.6 ? '#FFD45E' : '#fff'; g.translate(x, y); g.rotate(u / 300 + i); g.fillRect(-4, -2, 8, 4); g.restore(); } break; }
    case 'ring': { if (t > 900) break; g.save(); g.globalAlpha = 1 - t / 900; g.strokeStyle = '#FFD45E'; g.lineWidth = 6 * (1 - t / 900) + 1; g.beginPath(); g.ellipse(FOOT.x, her.y + 10, 30 + t * 0.12, 12 + t * 0.04, 0, 0, Math.PI * 2); g.stroke(); g.restore(); break; }
    case 'beam': { if (t > 900) break; const bx = her.x + her.w * 0.45, by = her.y + her.h * 0.5; g.save(); g.globalAlpha = Math.sin(Math.PI * t / 900) * 0.85; const gr = g.createLinearGradient(bx, by, bx, by - 260); gr.addColorStop(0, glow(1)); gr.addColorStop(1, glow(0)); g.fillStyle = gr; g.beginPath(); g.moveTo(bx - 18, by); g.lineTo(bx - 70, by - 260); g.lineTo(bx + 70, by - 260); g.lineTo(bx + 18, by); g.fill(); g.restore(); for (let i = 0; i < 6; i++) star(bx + (r() - 0.5) * 100, by - 60 - r() * 160, 8, '#fff', Math.sin(Math.PI * t / 900)); break; }
    case 'puff': { if (t > 900) break; const bx = her.x + her.w * 0.45, by = her.y + her.h * 0.45; for (let i = 0; i < 5; i++) { g.save(); g.globalAlpha = 0.55 * (1 - t / 900); g.fillStyle = '#9A9AA6'; g.beginPath(); g.arc(bx + (i - 2) * 14, by - t * 0.06 - (i % 2) * 10, 10 + t * 0.02, 0, Math.PI * 2); g.fill(); g.restore(); } break; }
    case 'flash': { if (t > 450) break; const p = f[3] || { x: FOOT.x, y: FOOT.y - H * 0.5 }; g.save(); g.globalAlpha = (1 - t / 450) * 0.9; const rad = 60 + t * 0.5 * f[2]; const gr = g.createRadialGradient(p.x, p.y - 60, 0, p.x, p.y - 60, rad); gr.addColorStop(0, '#fff'); gr.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = gr; g.beginPath(); g.arc(p.x, p.y - 60, rad, 0, Math.PI * 2); g.fill(); g.restore(); break; }
    case 'seaBubbles': for (let i = 0; i < 10; i++) { const u = (t + i * 260) % 2600; g.save(); g.globalAlpha = 0.7 * (1 - u / 2600); g.strokeStyle = '#BFEAFF'; g.lineWidth = 2; g.beginPath(); g.arc(FOOT.x + (r() - 0.5) * 260, FOOT.y - 20 - u * 0.14, 4 + r() * 6, 0, Math.PI * 2); g.stroke(); g.restore(); } break;
    case 'gulls': for (let i = 0; i < 3; i++) { const u = t - i * 300; if (u < 0) continue; const x = PAGE.w + 20 - u * 0.16, y = 120 + i * 40 + 6 * Math.sin(u / 200); g.save(); g.strokeStyle = '#fff'; g.lineWidth = 3; g.beginPath(); g.moveTo(x - 12, y - 4 * Math.sin(u / 120)); g.quadraticCurveTo(x - 6, y - 8, x, y); g.quadraticCurveTo(x + 6, y - 8, x + 12, y - 4 * Math.sin(u / 120)); g.stroke(); g.restore(); } break;
    case 'rainbowSparkles': if (t < 8500) for (let i = 0; i < 10; i++) { const u = (t + i * 300) % 1500; star(40 + r() * 400, 30 + r() * 320, 7 + r() * 6, ['#FFE27A', '#FFB3D1', '#B7E4FF', '#fff'][i % 4], Math.sin(Math.PI * u / 1500)); } break;
    case 'gateGlow': { if (t > 1800) break; const p = f[2]; g.save(); g.globalAlpha = Math.sin(Math.PI * Math.min(t, 1500) / 1500) * 0.7; const gr = g.createRadialGradient(p.x, p.y - 20, 0, p.x, p.y - 20, 70); gr.addColorStop(0, glow(1)); gr.addColorStop(1, glow(0)); g.fillStyle = gr; g.beginPath(); g.arc(p.x, p.y - 20, 70, 0, Math.PI * 2); g.fill(); g.restore(); break; }
    case 'trail': for (const q of pet.trail) { const age = (performance.now() - q.rt) / 420; star(q.x + 18 * Math.sin(q.rt), q.y + 14 * Math.cos(q.rt * 1.3), 9 * (1 - age) + 3, ['#FFE27A', '#FFB3D1', '#fff'][Math.floor(q.rt) % 3], 1 - age); } break;
    case 'notes': for (let i = 0; i < 4; i++) { const u = (t + i * 500) % 2000; g.save(); g.globalAlpha = Math.sin(Math.PI * u / 2000); g.fillStyle = '#7C6CF0'; g.font = `700 22px ${SANS}`; g.fillText(i % 2 ? '♪' : '♫', head.x + 50 + i * 8 + 10 * Math.sin(u / 300), head.y - u * 0.05); g.restore(); } break;

    // ---- manga symbols
    case 'bang': {
      const a = life(t, 140, 700, 200); if (!a) break;
      const s = t < 140 ? 0.4 + 0.75 * ease(t / 140) : 1 + 0.15 * Math.max(0, 1 - (t - 140) / 160);
      g.save(); g.globalAlpha = a; g.translate(headL.x - 14, headL.y - 4); g.rotate(-0.2); g.scale(s, s);
      glyph('!', 34, '#FF5A6E');
      g.strokeStyle = '#FF5A6E'; g.lineWidth = 3;
      for (const k of [-1, 0, 1]) { const ang = -Math.PI / 2 + k * 0.6 - 0.2; g.beginPath(); g.moveTo(Math.cos(ang) * 26, Math.sin(ang) * 26 - 10); g.lineTo(Math.cos(ang) * 36, Math.sin(ang) * 36 - 10); g.stroke(); }
      g.restore(); break;
    }
    case 'sweat': {
      const per = f[2] || 1e9, u = t % per; if (u > 900) break;
      const p = u / 900, x = headL.x - 6, y = headL.y + 18 + 22 * ease(p);
      g.save(); g.globalAlpha = 1 - k01(p, 0.6, 1); g.fillStyle = '#9ADCFF'; g.strokeStyle = '#4A9BD1'; g.lineWidth = 1.5;
      g.beginPath(); g.moveTo(x, y - 12); g.quadraticCurveTo(x + 8, y, x, y + 6); g.quadraticCurveTo(x - 8, y, x, y - 12); g.fill(); g.stroke();
      g.fillStyle = '#fff'; g.beginPath(); g.arc(x - 2, y - 1, 1.8, 0, Math.PI * 2); g.fill(); g.restore(); break;
    }
    case 'anger': {
      const a = life(t, 120, f[2] || 1000, 200); if (!a) break;
      g.save(); g.globalAlpha = a; g.translate(headL.x, headL.y + 6); g.scale(1 + 0.15 * Math.sin(t / 70), 1 + 0.15 * Math.sin(t / 70));
      g.strokeStyle = '#E8454F'; g.lineWidth = 4; g.lineCap = 'round';
      for (let i = 0; i < 4; i++) { g.rotate(Math.PI / 2); g.beginPath(); g.arc(9, 9, 7, Math.PI, Math.PI * 1.5); g.stroke(); }
      g.restore(); break;
    }
    case 'gloom': {
      const a = 0.4 * life(t, 300, f[2] || 1e9, 300); if (!a) break;
      g.save(); g.globalAlpha = a; g.strokeStyle = '#4B4F80'; g.lineWidth = 3;
      for (let i = 0; i < 7; i++) { const x = her.x + her.w * (0.2 + i * 0.1), y0 = her.y - 6 + (i % 2) * 6; g.beginPath(); g.moveTo(x, y0); g.lineTo(x, y0 + her.h * (0.14 + 0.04 * Math.sin(i * 2.1 + now / 400))); g.stroke(); }
      g.restore(); break;
    }
    case 'rain': {
      const a = life(t, 400, f[2] || 1e9, 400); if (!a) break;
      const cx = her.x + her.w * 0.3, cy = her.y - 34;
      g.save(); g.globalAlpha = a * 0.9; g.fillStyle = '#8A8FB0';
      for (const [dx, dy, rr] of [[-14, 2, 11], [0, -5, 14], [15, 2, 11]]) { g.beginPath(); g.arc(cx + dx, cy + dy, rr, 0, Math.PI * 2); g.fill(); }
      g.strokeStyle = '#9ADCFF'; g.lineWidth = 2;
      for (let i = 0; i < 4; i++) { const u = (now + i * 230) % 700 / 700, x = cx - 14 + i * 9; g.globalAlpha = a * (1 - u); g.beginPath(); g.moveTo(x, cy + 12 + u * 26); g.lineTo(x - 2, cy + 20 + u * 26); g.stroke(); }
      g.restore(); break;
    }
    case 'dots': {
      const per = f[2] || 6000, u = t % per; if (u > 2600) break;
      g.save(); g.fillStyle = '#5C5F7A';
      for (let i = 0; i < 3; i++) { g.globalAlpha = life(u - i * 350, 120, 2000 - i * 350, 300); g.beginPath(); g.arc(headL.x - 26 + i * 12, headL.y - 4, 3.5, 0, Math.PI * 2); g.fill(); }
      g.restore(); break;
    }
    case 'sigh': {
      const per = f[2] || 7000, u = (t + 3000) % per; if (u > 1200) break;
      const p = u / 1200, x = her.x + her.w * 0.18 - 30 * p, y = her.y + her.h * 0.3 - 10 * p;
      g.save(); g.globalAlpha = 0.6 * (1 - p); g.fillStyle = '#fff'; g.strokeStyle = '#B8BCD0'; g.lineWidth = 1.5;
      for (const [dx, rr] of [[0, 7], [8, 5], [-8, 5]]) { g.beginPath(); g.arc(x + dx * (1 + p), y, rr * (1 + p * 0.8), 0, Math.PI * 2); g.fill(); g.stroke(); }
      g.restore(); break;
    }
    // The hot pot's steam (f[2]: the middle of its rim): thin soft wisps rising from either half and drifting outwards,
    // away from her face, so they never cloud it.
    case 'potSteam': {
      const p = f[2];
      g.save(); g.fillStyle = '#fff';
      for (let i = 0; i < 6; i++) {
        const u = (t + i * 380) % 2300 / 2300, side = i % 2 ? 1 : -1, x = p.x + side * (22 + 14 * (i % 3) + u * 34) + 4 * Math.sin(t / 300 + i), y = p.y - 6 - u * 70;
        g.globalAlpha = 0.32 * Math.sin(Math.PI * u) * k01(t, 0, 600); g.beginPath(); g.ellipse(x, y, 6 + u * 9, 4 + u * 6, 0, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    // The chili burning: little flames flickering on the top of her head (out of her mouth they rose over her face), with
    // the steam puffing at its sides, for as long as she fans her mouth.
    case 'flame': {
      const p = at(0.5, 0.02);
      g.save();
      for (let i = 0; i < 3; i++) {
        const u = (t + i * 160) % 480 / 480, x = p.x + (i - 1) * 16 + 3 * Math.sin(t / 50 + i), y = p.y - u * 10, s = (i === 1 ? 1.5 : 1.1) * (1 - 0.3 * u) * (0.85 + 0.15 * Math.sin(t / 40 + i));
        g.globalAlpha = 0.9 * (1 - u);
        flame(x, y, s);
      }
      g.restore(); break;
    }
    case 'steam': {
      const dur = f[2] || 1500; if (t > dur) break;
      g.save(); g.fillStyle = '#fff';
      for (let i = 0; i < 4; i++) {
        const u = (t + i * 250) % 1000 / 1000, side = i % 2 ? 1 : -1, x = head.x + side * (her.w * 0.32 + u * 10), y = her.y + 4 - u * 28;
        g.globalAlpha = 0.75 * (1 - u) * (1 - k01(t, dur - 300, dur)); g.beginPath(); g.arc(x, y, 5 + u * 6, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    case 'dizzy': {
      const a = life(t, 200, f[2] || 1500, 300); if (!a) break;
      const c = f[3] ? at(...f[3]) : { x: head.x, y: her.y + her.h * 0.04 };
      for (let i = 0; i < 3; i++) { const ang = now / 260 + i * Math.PI * 2 / 3; star(c.x + Math.cos(ang) * 34, c.y + Math.sin(ang) * 8, 7, '#FFD45E', a * (0.6 + 0.4 * Math.sin(ang))); }
      break;
    }
    case 'tears': {
      const dur = f[2] || 1500; if (t > dur) break;
      g.save(); g.fillStyle = '#9ADCFF';
      for (let i = 0; i < 6; i++) {
        const u = (t + i * 160) % 480, side = i % 2 ? 1 : -1, x = head.x + side * (her.w * 0.18 + u * 0.12), y = head.y + 6 - u * 0.08 + 0.0006 * u * u;
        g.globalAlpha = 1 - u / 480; g.beginPath(); g.arc(x, y, 3.5, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    case 'shock': {
      if (t > 360) break;
      g.save(); g.globalAlpha = 1 - t / 360; g.strokeStyle = '#5C5F7A'; g.lineWidth = 2.5; g.lineCap = 'round';
      for (let i = 0; i < 9; i++) {
        const ang = Math.PI * (1.05 + i * 0.11), r0 = her.w * 0.42 + t * 0.04;
        g.beginPath(); g.moveTo(head.x + Math.cos(ang) * r0, head.y + Math.sin(ang) * r0 * 0.9); g.lineTo(head.x + Math.cos(ang) * (r0 + 12), head.y + Math.sin(ang) * (r0 + 12) * 0.9); g.stroke();
      }
      g.restore(); break;
    }
    case 'brokenNote': {
      if (t > 900) break;
      const sep = 6 * k01(t, 200, 600), x = her.x + her.w * 0.82, y = her.y + her.h * 0.14 - 10 * ease(k01(t, 0, 200));
      g.save(); g.globalAlpha = 1 - k01(t, 600, 900); g.font = `700 30px ${SANS}`; g.fillStyle = '#7C6CF0';
      for (const side of [-1, 1]) { g.save(); g.beginPath(); g.rect(side < 0 ? x - 20 : x, y - 40, 20, 50); g.clip(); g.fillText('♪', x - 9 + side * sep, y - side * sep * 0.5); g.restore(); }
      g.strokeStyle = '#E8454F'; g.lineWidth = 2.5; g.beginPath(); g.moveTo(x - 4, y - 28); g.lineTo(x + 3, y - 18); g.lineTo(x - 3, y - 10); g.lineTo(x + 4, y); g.stroke();
      g.restore(); break;
    }
    // ---- impacts and motion
    case 'impact': {
      if (t > 450) break;
      // f[2]: fractions of the pose she is in now, or a point on the page fixed when it landed (it stays where the blow hit)
      const p = f[2]?.x != null ? f[2] : f[2] ? at(...f[2]) : { x: st.x, y: st.y - 8 }, s = ease(k01(t, 0, 110)) * (1 - 0.3 * k01(t, 110, 450));
      g.save(); g.globalAlpha = 1 - k01(t, 250, 450); g.translate(p.x, p.y); g.scale(s, s); g.fillStyle = '#FFE27A'; g.strokeStyle = '#FF8A3D'; g.lineWidth = 3;
      g.beginPath(); for (let i = 0; i < 16; i++) { const ang = i * Math.PI / 8, rr = i % 2 ? 9 : 24 + (i % 4) * 3; g.lineTo(Math.cos(ang) * rr, Math.sin(ang) * rr); } g.closePath(); g.fill(); g.stroke();
      g.restore(); break;
    }
    // a palm strike's pale blue rings, two bursting one after the other from the point it hit (f[2], on the page)
    case 'aura': {
      if (t > 700) break;
      const p = f[2];
      g.save();
      for (let k = 0; k < 2; k++) {
        const u = (t - k * 150) / 520; if (u < 0 || u > 1) continue;
        const r0 = (k ? 16 : 24) + (k ? 44 : 64) * ease(u);
        g.globalAlpha = 0.85 * (1 - u); g.strokeStyle = '#9CCFFF'; g.lineWidth = 6 * (1 - u) + 1.5;
        g.beginPath(); g.ellipse(p.x, p.y, r0 * 0.8, r0, 0, 0, Math.PI * 2); g.stroke();
        g.globalAlpha = 0.35 * (1 - u); g.fillStyle = '#E4F2FF'; g.beginPath(); g.ellipse(p.x, p.y, r0 * 0.5, r0 * 0.62, 0, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    // something she drops (f[2]: 'lens', 'cap' or 'bug'; f[3]: where it pops from, f[4]: the ground, f[5]: [picked up, in
    // the sprite's arm], f[6]: its paw): it pops out in an arc, lies on the ground (a lens glinting, a caterpillar
    // crawling), and rises into the sprite's arm, where its drawing takes over
    case 'item': {
      const [kind, p0, p1, [up, took], paw] = f.slice(2), U = up - from, T = took - from; if (t > T) break;
      let x, y, rot = 0;
      // a lens or a cap pops up out in an arc; a caterpillar just falls off her hand
      // (the caterpillar is flung sideways off her hand first and then falls: falling straight it slid down her face as she
      // crouched)
      if (t < 500) { const u = t / 500, hop = kind === 'bug' ? 8 : kind === 'cap' ? 90 : 70, ux = kind === 'bug' ? 1 - (1 - u) ** 3 : u;
        x = p0.x + (p1.x - p0.x) * ux; y = p0.y + (p1.y - p0.y) * u * (kind === 'bug' ? u : 1) - hop * Math.sin(Math.PI * u); if (kind === 'cap') rot = 2 * Math.PI * ease(u); }
      else if (t < U) { x = p1.x + (kind === 'bug' ? 8 * Math.sin((t - 500) / 500) : 0); y = p1.y; }
      else { const u = ease((t - U) / (T - U)); x = p1.x + (paw.x - p1.x) * u; y = p1.y + (paw.y - p1.y) * u; }
      if (kind === 'cap') prop(pet.props.cap, x, y, rot);
      else if (kind === 'bug') {
        g.save(); g.lineWidth = 1.5; g.strokeStyle = '#4E7A1E';
        for (let i = 3; i >= 0; i--) { const bx = x + i * 7, by = y - 5 - (t >= 500 && t < U ? 3 * Math.max(0, Math.sin((t - 500) / 180 + i)) : 0); g.fillStyle = i ? '#A6D84E' : '#B9E46A'; g.beginPath(); g.arc(bx, by, i ? 5 : 6.5, 0, Math.PI * 2); g.fill(); g.stroke(); }
        g.fillStyle = '#2B2B2B'; g.beginPath(); g.arc(x - 2, y - 7, 1.3, 0, Math.PI * 2); g.arc(x + 2, y - 7, 1.3, 0, Math.PI * 2); g.fill(); g.restore();
      } else {
        const lying = t >= 500 && t < U;
        g.save(); g.fillStyle = '#CDB8F4'; g.strokeStyle = '#8D6FC9'; g.lineWidth = 1.5;
        g.beginPath(); g.ellipse(x, y, 6, lying ? 3.5 : 6, 0, 0, Math.PI * 2); g.fill(); g.stroke(); g.restore();
        if (lying && (t - 500) % 700 < 350) star(x + 2, y - 3, 7 * Math.sin(Math.PI * ((t - 500) % 700) / 350), '#fff', 0.95);
      }
      break;
    }
    // the thrown fan (f[2]: her throwing hand, f[3]: her catching hand, f[4]: ms): once round her, over her head first,
    // spinning, a trail of flames behind it
    case 'fanFly': {
      const D = f[4]; if (t > D) break;
      const c0 = { x: st.x, y: her.y + her.h * 0.45 }, rx = her.w * 0.95, ry = her.h * 0.42;   // (ry: over her hair, under her bubble)
      // once round from where it left her hand to where she catches it (both at her left: their angles straddle ±π, so the
      // difference is taken the short way and a whole turn added; over her head first, the angle growing)
      const a0 = Math.atan2(f[2].y - c0.y, f[2].x - c0.x), d = Math.atan2(f[3].y - c0.y, f[3].x - c0.x) - a0, a1 = a0 + 2 * Math.PI + (d - 2 * Math.PI * Math.round(d / (2 * Math.PI)));
      const pos = u => { const a = a0 + (a1 - a0) * u, e = { x: c0.x + Math.cos(a) * rx, y: c0.y + Math.sin(a) * ry };
        const w0 = Math.max(0, 1 - u / 0.15), w1 = Math.max(0, 1 - (1 - u) / 0.15), p = w0 ? f[2] : f[3], w = Math.max(w0, w1);
        return { x: e.x + (p.x - e.x) * w * w, y: e.y + (p.y - e.y) * w * w }; };
      const u = t / D;
      for (let i = 6; i >= 1; i--) { const q = pos(Math.max(0, u - i * 0.025)); g.save(); g.globalAlpha = 0.7 * (1 - i / 7); g.fillStyle = i % 2 ? '#FF6A2B' : '#FFD45E'; g.beginPath(); g.arc(q.x, q.y, 9 - i, 0, Math.PI * 2); g.fill(); g.restore(); }
      const q = pos(u); prop(pet.props.fan, q.x, q.y, t / 70);
      break;
    }
    // little flames flickering at a point (f[2]) for f[3] ms, dying down at the end; f[4]: how big (1)
    case 'fireAt': {
      const dur = f[3]; if (t > dur) break;
      const p = f[2], k = (1 - k01(t, dur - 250, dur)) * (f[4] || 1);
      g.save();
      for (let i = 0; i < 3; i++) {
        const v = (t + i * 160) % 480 / 480, x = p.x + (i - 1) * 7 + 2 * Math.sin(t / 50 + i), y = p.y - v * 8, s = k * (i === 1 ? 1.1 : 0.8) * (1 - 0.3 * v) * (0.85 + 0.15 * Math.sin(t / 40 + i));
        g.globalAlpha = 0.9 * (1 - v);
        flame(x, y, s);
      }
      g.restore(); break;
    }
    // blowing: little white puffs of air from f[2] to f[3] for f[4] ms ('puff' is the blind box's grey smoke)
    case 'blowAir': {
      const dur = f[4]; if (t > dur) break;
      g.save(); g.fillStyle = '#fff';
      for (let i = 0; i < 5; i++) { const v = (t + i * 120) % 600 / 600, x = f[2].x + (f[3].x - f[2].x) * v, y = f[2].y + (f[3].y - f[2].y) * v + 3 * Math.sin(v * 9 + i);
        g.globalAlpha = 0.85 * Math.sin(Math.PI * v); g.beginPath(); g.arc(x, y, 3 + 4 * v, 0, Math.PI * 2); g.fill(); }
      g.restore(); break;
    }
    // a thin wisp of smoke rising from a point (f[2]) for f[3] ms
    case 'smoke': {
      const dur = f[3]; if (t > dur) break;
      g.save(); g.fillStyle = '#8A8A92';
      for (let i = 0; i < 4; i++) { const v = (t + i * 300) % 1200 / 1200, x = f[2].x + 6 * Math.sin(v * 6 + i), y = f[2].y - v * 46;
        g.globalAlpha = 0.45 * (1 - v) * (1 - k01(t, dur - 400, dur)); g.beginPath(); g.arc(x, y, 3 + v * 7, 0, Math.PI * 2); g.fill(); }
      g.restore(); break;
    }
    // ice pillars round her (f[2]: [from her feet in her heights, how tall in her heights]), shooting up one after the
    // other, gleaming; gone by f[3] (melting), or shattered at f[4] (shards flying out)
    case 'pillars': {
      const end = f[3] - from, smash = f[4] == null ? null : f[4] - from; if (t > (smash ?? end) + 650) break;
      f[2].forEach(([dx, hh], i) => {
        const x = FOOT.x + dx * H, h = hh * H * ease(k01(t, i * 90, i * 90 + 260)), w = 0.11 * H;
        if (smash != null && t >= smash) {
          const u = (t - smash) / 650;
          for (let j = 0; j < 5; j++) { const ang = -Math.PI / 2 + (j - 2) * 0.55 + (dx > 0 ? 0.3 : -0.3), d = 90 * u;
            g.save(); g.globalAlpha = 1 - u; g.translate(x + Math.cos(ang) * d, FOOT.y - hh * H * 0.5 + Math.sin(ang) * d + 120 * u * u); g.rotate(u * 6 + j);
            g.fillStyle = '#CFEFFF'; g.strokeStyle = '#7CC4F0'; g.lineWidth = 1.5; g.beginPath(); g.moveTo(0, -9); g.lineTo(6, 0); g.lineTo(0, 9); g.lineTo(-6, 0); g.closePath(); g.fill(); g.stroke(); g.restore(); }
          return;
        }
        const a = 1 - k01(t, end - 400, end); if (h <= 1 || a <= 0) return;
        const gr = g.createLinearGradient(x - w / 2, 0, x + w / 2, 0); gr.addColorStop(0, '#E9F8FF'); gr.addColorStop(0.5, '#A8DDF8'); gr.addColorStop(1, '#D6F0FF');
        g.save(); g.globalAlpha = 0.92 * a; g.fillStyle = gr; g.strokeStyle = '#6FB8E6'; g.lineWidth = 2;
        g.beginPath(); g.moveTo(x - w / 2, FOOT.y); g.lineTo(x - w / 2, FOOT.y - h + w * 0.6); g.lineTo(x, FOOT.y - h); g.lineTo(x + w / 2, FOOT.y - h + w * 0.6); g.lineTo(x + w / 2, FOOT.y); g.closePath(); g.fill(); g.stroke();
        g.globalAlpha = 0.7 * a * (0.6 + 0.4 * Math.sin(now / 300 + i)); g.strokeStyle = '#fff'; g.lineWidth = 2.5; g.beginPath(); g.moveTo(x - w * 0.22, FOOT.y - 6); g.lineTo(x - w * 0.22, FOOT.y - h + w * 0.8); g.stroke();
        g.restore();
      });
      break;
    }
    // blue butterflies fluttering out of the pot (f[2]) and round her; the first settles on her fingertip (f[3]) at f[4]
    // and stays, the others fly off upward; all gone by f[5]
    case 'butterflies': {
      const end = f[5] - from, land = f[4] - from; if (t > end) break;
      // round her skirt, clear of her face (her silver crown fills the top of her drawing: its middle is her face)
      const c0 = { x: st.x, y: her.y + her.h * 0.74 };
      const fly = (x, y, flap, a) => { g.save(); g.globalAlpha = a; g.translate(x, y); const w = 0.35 + 0.65 * Math.abs(Math.sin(flap));
        g.fillStyle = '#7CC0FF'; g.strokeStyle = '#3D7FD9'; g.lineWidth = 1.2;
        for (const sx of [-1, 1]) { g.beginPath(); g.ellipse(sx * 6 * w, -3, 7 * w, 6, sx * 0.4, 0, Math.PI * 2); g.fill(); g.stroke(); g.beginPath(); g.ellipse(sx * 4 * w, 4, 4.5 * w, 4, -sx * 0.4, 0, Math.PI * 2); g.fill(); g.stroke(); }
        g.fillStyle = '#2E3A5C'; g.fillRect(-1, -6, 2, 12); g.restore(); };
      for (let i = 0; i < 5; i++) {
        const t0 = i * 140, v = t - t0; if (v < 0) continue;
        const out = ease(k01(v, 0, 500)), ang = v / 700 + i * 1.3, orbit = { x: c0.x + Math.cos(ang) * her.w * (0.9 + 0.15 * i), y: c0.y + Math.sin(ang * 1.3) * her.h * 0.14 };
        let x = f[2].x + (orbit.x - f[2].x) * out, y = f[2].y + (orbit.y - f[2].y) * out, a = 1;
        if (i === 0 && t >= land - 500) { const u = ease(k01(t, land - 500, land)); x += (f[3].x - x) * u; y += (f[3].y - 6 - y) * u; }
        else if (i && t >= land) { const u = k01(t, land, land + 900); y -= 160 * u; a = 1 - u; }
        fly(x, y, i === 0 && t >= land ? now / 260 : now / 55 + i, a * (1 - k01(t, end - 300, end)));
      }
      break;
    }
    // a shot from the muzzle (f[2]): a flash there, and a pink energy bolt streaking off the page's left edge
    case 'bolt': {
      const x = f[2].x - t * 1.4, tail = Math.min(46, f[2].x - x); if (x < -60) break;   // its trail never reaches back past the muzzle
      if (t < 160) { g.save(); g.globalAlpha = 1 - t / 160; g.fillStyle = '#FFB3D6'; g.beginPath(); g.arc(f[2].x, f[2].y, 10 + t * 0.05, 0, Math.PI * 2); g.fill(); g.restore(); star(f[2].x, f[2].y, 14 * (1 - t / 160), '#fff', 1); }
      if (tail > 2) { const gr = g.createLinearGradient(x, 0, x + tail, 0); gr.addColorStop(0, '#FF5FA2'); gr.addColorStop(1, 'rgba(255,95,162,0)');
        g.save(); g.fillStyle = gr; g.beginPath(); g.ellipse(x + tail / 2, f[2].y, tail / 2, 5, 0, 0, Math.PI * 2); g.fill(); g.fillStyle = '#fff'; g.beginPath(); g.ellipse(x + 4, f[2].y, 6, 3, 0, 0, Math.PI * 2); g.fill(); g.restore(); }
      break;
    }
    // the gun spun on her fingertip (f[2]) until f[4][0], flown up off the page until f[4][1], falling onto her head (f[3])
    // until f[4][2]
    case 'gunTrick': {
      const [s1, s2, s3] = f[4].map(v => v - from); if (t > s3) break;
      let x, y, rot;
      if (t < s1) { x = f[2].x; y = f[2].y; rot = t / 45; }
      else if (t < s2) { const u = (t - s1) / (s2 - s1); x = f[2].x + 30 * u; y = f[2].y - (f[2].y + 80) * ease(u); rot = t / 30; }
      else { const u = (t - s2) / (s3 - s2); x = f[3].x; y = -80 + (f[3].y + 80) * u * u; rot = t / 40; }
      prop(pet.props.gun, x, y, rot, 0.3);   // (about its grip)
      break;
    }
    // a green light arrow forming in the empty groove (f[2]: its rear, f[3]: its front) and, from f[4], shot off the left edge
    case 'arrow': {
      const R = f[4] - from, len = Math.hypot(f[3].x - f[2].x, f[3].y - f[2].y), ux = (f[3].x - f[2].x) / len, uy = (f[3].y - f[2].y) / len;
      let tail, head;
      if (t < R) { const u = ease(k01(t, 0, 500)); tail = f[2]; head = { x: f[2].x + ux * len * u, y: f[2].y + uy * len * u }; }
      else { const d = (t - R) * 2.4; head = { x: f[3].x + ux * d, y: f[3].y + uy * d }; tail = { x: head.x - ux * len, y: head.y - uy * len }; if (Math.max(head.x, tail.x) < -60) break; }
      g.save(); g.lineCap = 'round';
      g.globalAlpha = 0.45; g.strokeStyle = '#B6FF9E'; g.lineWidth = 12; g.beginPath(); g.moveTo(tail.x, tail.y); g.lineTo(head.x, head.y); g.stroke();
      g.globalAlpha = 1; g.strokeStyle = '#E9FFE0'; g.lineWidth = 4; g.beginPath(); g.moveTo(tail.x, tail.y); g.lineTo(head.x, head.y); g.stroke();
      g.fillStyle = '#7CFF6A'; g.beginPath(); g.moveTo(head.x + ux * 12, head.y + uy * 12); g.lineTo(head.x - uy * 7, head.y + ux * 7); g.lineTo(head.x + uy * 7, head.y - ux * 7); g.closePath(); g.fill();
      if (t >= R) { g.globalAlpha = 0.5 * (1 - k01(t, R, R + 500)); g.strokeStyle = '#B6FF9E'; g.lineWidth = 3; g.beginPath(); g.moveTo(tail.x, tail.y); g.lineTo(f[3].x, f[3].y); g.stroke(); }
      g.restore(); break;
    }
    case 'dust': {
      if (t > 600) break;
      const p = f[4] || (f[2] ? at(...f[2]) : { x: st.x, y: st.y }), n = f[3] || 4;
      g.save(); g.fillStyle = '#EDE3D2'; g.strokeStyle = '#CBBFA9'; g.lineWidth = 1.2;
      for (let i = 0; i < n; i++) { const side = i % 2 ? 1 : -1, d = (14 + i * 8) * ease(t / 600); g.globalAlpha = 0.85 * (1 - t / 600); g.beginPath(); g.arc(p.x + side * d, p.y - 4 - i * 2 - t * 0.01, 6 + i * 1.5 + t * 0.008, 0, Math.PI * 2); g.fill(); g.stroke(); }
      g.restore(); break;
    }
    case 'speed': {
      const a = life(t, 200, f[2] || 1e9, 200); if (!a) break;
      g.save(); g.strokeStyle = '#fff'; g.lineCap = 'round';
      for (let i = 0; i < 7; i++) { const y = her.y + her.h * (0.3 + i * 0.09), u = (now * 0.9 + i * 137) % 260, x = her.x + her.w * 0.7 + u; g.globalAlpha = a * 0.7 * (1 - u / 260); g.lineWidth = 2 + i % 2; g.beginPath(); g.moveTo(x, y); g.lineTo(x + 30 + (i % 3) * 14, y); g.stroke(); }
      g.restore(); break;
    }
    case 'shakeMarks': {
      if (t > (f[4] || 1200)) break;
      const p = at(f[2], f[3]);
      g.save(); g.strokeStyle = '#5C5F7A'; g.lineWidth = 2.5; g.lineCap = 'round'; g.globalAlpha = Math.floor(t / 90) % 2 ? 0.9 : 0.4;
      for (const side of [-1, 1]) for (let i = 0; i < 2; i++) { g.beginPath(); g.arc(p.x, p.y, 22 + i * 8, side < 0 ? Math.PI * 0.8 : -Math.PI * 0.2, side < 0 ? Math.PI * 1.2 : Math.PI * 0.2); g.stroke(); }
      g.restore(); break;
    }
    // ---- light
    case 'burst': {
      const a = 0.45 * life(t, 80, f[2] || 500, 300); if (!a) break;
      const c = { x: st.x, y: her.y + her.h * 0.4 };
      g.save(); g.globalAlpha = a; g.fillStyle = '#fff';
      for (let i = 0; i < 36; i++) {
        const ang = i / 36 * Math.PI * 2 + r() * 0.05, r0 = 150 + r() * 60, w = 0.012 + r() * 0.01;
        g.beginPath(); g.moveTo(c.x + Math.cos(ang - w) * 420, c.y + Math.sin(ang - w) * 420); g.lineTo(c.x + Math.cos(ang) * r0, c.y + Math.sin(ang) * r0); g.lineTo(c.x + Math.cos(ang + w) * 420, c.y + Math.sin(ang + w) * 420); g.fill();
      }
      g.restore(); break;
    }
    case 'rays': {
      const a = life(t, 300, f[2] || 1500, 400) * (f[3] || 0.45); if (!a) break;
      const c = f[4] || { x: st.x, y: her.y + her.h * 0.35 }; g.save(); g.globalAlpha = a; g.translate(c.x, c.y); g.rotate(now / 3000);
      const gr = g.createRadialGradient(0, 0, 20, 0, 0, 260); gr.addColorStop(0, glow(0.95)); gr.addColorStop(1, glow(0)); g.fillStyle = gr;
      for (let i = 0; i < 12; i++) { g.rotate(Math.PI / 6); g.beginPath(); g.moveTo(0, 0); g.lineTo(260, -26); g.lineTo(260, 26); g.closePath(); g.fill(); }
      g.restore(); break;
    }
    case 'halo': {
      const a = life(t, 300, f[2] || 1500, 500) * (f[3] || 0.5); if (!a) break;
      const c = { x: st.x, y: her.y + her.h * 0.45 }, rad = her.h * 0.75, gr = g.createRadialGradient(c.x, c.y, 0, c.x, c.y, rad);
      gr.addColorStop(0, glow(0.9)); gr.addColorStop(0.5, glow(0.35)); gr.addColorStop(1, glow(0));
      g.save(); g.globalAlpha = a; g.fillStyle = gr; g.beginPath(); g.arc(c.x, c.y, rad, 0, Math.PI * 2); g.fill(); g.restore(); break;
    }
    case 'spot': {
      const a = life(t, 250, f[2] || 2000, 400) * 0.5; if (!a) break;
      const x = st.x, gr = g.createLinearGradient(0, 0, 0, st.y); gr.addColorStop(0, 'rgba(255,250,230,0.1)'); gr.addColorStop(1, 'rgba(255,250,230,0.85)');
      g.save(); g.globalAlpha = a; g.fillStyle = gr;
      g.beginPath(); g.moveTo(x - 30, 0); g.lineTo(x + 30, 0); g.lineTo(x + her.w * 0.75, st.y + 6); g.lineTo(x - her.w * 0.75, st.y + 6); g.closePath(); g.fill();
      g.beginPath(); g.ellipse(x, st.y, her.w * 0.75, 12, 0, 0, Math.PI * 2); g.fill(); g.restore(); break;
    }
    case 'shockwave': {
      if (t > 650) break;
      const p = ease(t / 650);
      const c = f[3] || { x: st.x, y: st.y - 2 };
      g.save(); g.globalAlpha = 0.9 * (1 - p); g.strokeStyle = f[2] || glow(1); g.lineWidth = 5 * (1 - p) + 1;
      g.beginPath(); g.ellipse(c.x, c.y, 30 + 150 * p, 8 + 34 * p, 0, 0, Math.PI * 2); g.stroke(); g.restore(); break;
    }
    case 'glint': {
      if (t > 600) break;
      const p = at(f[2], f[3]), s = Math.sin(Math.PI * t / 600);
      g.save(); g.globalAlpha = s; g.translate(p.x, p.y); g.rotate(t / 400); g.fillStyle = '#fff';
      g.beginPath(); for (let i = 0; i < 8; i++) { const ang = i * Math.PI / 4, rr = i % 2 ? 2.5 : 14 * s; g.lineTo(Math.cos(ang) * rr, Math.sin(ang) * rr); } g.closePath(); g.fill(); g.restore(); break;
    }
    case 'spark': {
      if (t > 700) break;
      const p = at(f[2], f[3]), n = f[4] || 8;
      for (let i = 0; i < n; i++) {
        const u = t - i * 30; if (u < 0) continue;
        const ang = i / n * Math.PI * 2 + 0.3, d = 8 + 46 * (1 - (1 - Math.min(1, u / 500)) ** 3);
        star(p.x + Math.cos(ang) * d, p.y + Math.sin(ang) * d, 7 * (1 - u / 700) + 2, i % 2 ? glow(1) : '#fff', 1 - k01(u, 300, 700));
      }
      break;
    }
    case 'starRing': {
      const a = life(t, 200, f[2] || 1800, 300); if (!a) break;
      for (let i = 0; i < 6; i++) { const ang = now / 300 + i * Math.PI / 3, s = Math.sin(ang); star(st.x + Math.cos(ang) * her.w * 0.7, her.y + her.h * 0.55 + s * 14, 6 + 2 * s, i % 2 ? glow(1) : '#fff', a * (0.5 + 0.5 * s)); }
      break;
    }

    // ---- the tiers' own shows (README 3, 7.1)
    // a small gift box flies in from the edge of the page along an arc into her arms and turns into a ring of stars
    case 'giftArc': case 'giftStack': {
      const hands = at(0.5, 0.58), n = type === 'giftStack' ? 5 : 1;
      for (let i = 0; i < n; i++) {
        const side = i % 2 ? -1 : 1, u = t - i * 240; if (u < 0) continue;
        const from = { x: side > 0 ? PAGE.w + 20 : -20, y: her.y + 30 }, ctl = { x: side > 0 ? PAGE.w - 50 : 50, y: her.y - 120 }, p = Math.min(1, u / 600), q = 1 - p;
        if (u < 600) { const x = q * q * from.x + 2 * q * p * ctl.x + p * p * hands.x, y = q * q * from.y + 2 * q * p * ctl.y + p * p * (hands.y - i * 6); giftBox(g, x, y, 12, u / 200); }
        else if (u < 850) for (let j = 0; j < 8; j++) { const ang = j * Math.PI / 4, d = 10 + (u - 600) * 0.12; star(hands.x + Math.cos(ang) * d, hands.y - i * 6 + Math.sin(ang) * d, 6, j % 2 ? glow(1) : '#FFB3D1', 1 - (u - 600) / 250); }
      }
      break;
    }
    // the gift box drops from about one of her heights above her head to just over it, where her in-between frames
    // (giftIn) take it on into her hands
    case 'boxDrop': {
      if (t > 900) break;
      const top = at(0.5, -0.06), p = t / 900, y = top.y - H * 0.9 * (1 - p * p);
      g.save(); g.globalAlpha = 0.5; g.strokeStyle = '#E8454F'; g.lineWidth = 3; g.beginPath(); g.moveTo(top.x - 8, y - 30); g.quadraticCurveTo(top.x + 10 * Math.sin(t / 90), y - 70, top.x + 4, y - 110); g.stroke(); g.restore();
      giftBox(g, top.x, y, 20, Math.sin(t / 160) * 0.2); break;
    }
    // the blind box's seams leak the colour of what is inside before it opens
    case 'seamGlow': {
      const a = life(t, 200, (f[2] || 1200) - 400, 200); if (!a) break;
      const c = f[3] === 'shake' ? at(0.83, 0.44) : at(0.4, 0.5), rad = 34 + 6 * Math.sin(t / 70);
      g.save(); g.globalCompositeOperation = 'lighter'; g.globalAlpha = a; const gr = g.createRadialGradient(c.x, c.y, 0, c.x, c.y, rad); gr.addColorStop(0, glow(0.9)); gr.addColorStop(1, glow(0)); g.fillStyle = gr; g.beginPath(); g.arc(c.x, c.y, rad, 0, Math.PI * 2); g.fill();
      g.strokeStyle = glow(0.9); g.lineWidth = 2; for (let i = 0; i < 6; i++) { const ang = i * Math.PI / 3 + t / 300; g.beginPath(); g.moveTo(c.x + Math.cos(ang) * 14, c.y + Math.sin(ang) * 14); g.lineTo(c.x + Math.cos(ang) * (rad + 14), c.y + Math.sin(ang) * (rad + 14)); g.stroke(); }
      g.restore(); break;
    }
    // a beam of light from the top of the page down to a point (her, a gift on the ground, the box in her hands)
    case 'pillar': {
      const dur = f[2] || 1200, a = life(t, 150, dur - 450, 300); if (!a) break;
      const box = f[4] === 'box', x = f[3] ?? (box ? at(0.4, 0.5).x : st.x), y = box ? at(0.4, 0.5).y : f[4] ?? st.y, w = f[5] || 90;
      const gr = g.createLinearGradient(x - w / 2, 0, x + w / 2, 0); gr.addColorStop(0, glow(0)); gr.addColorStop(0.5, glow(0.75)); gr.addColorStop(1, glow(0));
      g.save(); g.globalCompositeOperation = 'lighter'; g.globalAlpha = a; g.fillStyle = gr; g.fillRect(x - w / 2, 0, w, y);
      g.fillStyle = 'rgba(255,255,255,0.55)'; g.fillRect(x - w * 0.08, 0, w * 0.16, y);
      g.beginPath(); g.ellipse(x, y, w * 0.7, w * 0.16, 0, 0, Math.PI * 2); g.fillStyle = glow(0.6); g.fill(); g.restore(); break;
    }
    // a big star rises out of the opened box to the upper page, where the fountain bursts from it
    case 'bigStar': {
      if (t > 1050) break;
      const from = at(0.4, 0.5), p = ease(Math.min(1, t / 1000)), x = from.x + (FOOT.x - from.x) * p, y = from.y + (200 - from.y) * p;
      g.save(); g.globalCompositeOperation = 'lighter'; const gr = g.createRadialGradient(x, y, 0, x, y, 60); gr.addColorStop(0, glow(0.9)); gr.addColorStop(1, glow(0)); g.fillStyle = gr; g.beginPath(); g.arc(x, y, 60, 0, Math.PI * 2); g.fill(); g.restore();
      star(x, y, 22 + 6 * Math.sin(t / 80), '#fff', 1); break;
    }
    // stars, hearts and little gifts thrown up to the top of the page, falling back down all over it
    case 'fountain': {
      const dur = f[2] || 2000; if (t > dur) break;
      const c = f[3];
      for (let i = 0; i < 26; i++) {
        const u = t - i * 18; if (u < 0) continue;
        const vx = (r() - 0.5) * 0.55, vy = -0.75 - r() * 0.45, kind = i % 3, x = c.x + vx * u, y = c.y + vy * u + 0.0007 * u * u, a = 1 - k01(t, dur - 500, dur);
        if (kind === 0) star(x, y, 9 + r() * 6, i % 2 ? glow(1) : '#fff', a);
        else if (kind === 1) heart(x, y, 14 + r() * 6, a);
        else { g.save(); g.globalAlpha = a; giftBox(g, x, y, 9, u / 200); g.restore(); }
      }
      break;
    }
    // the governor's gold: the page's edges glow the whole show
    case 'edgeGlow': {
      const dur = f[2] || 15000, a = life(t, 500, dur - 1200, 700) * (0.75 + 0.25 * Math.sin(now / 300)); if (!a) break;
      g.save(); g.globalCompositeOperation = 'lighter'; g.globalAlpha = a;
      for (const [x0, y0, x1, y1, rx, ry, rw, rh] of [[0, 0, 0, 44, 0, 0, PAGE.w, 44], [0, PAGE.h, 0, PAGE.h - 44, 0, PAGE.h - 44, PAGE.w, 44], [0, 0, 40, 0, 0, 0, 40, PAGE.h], [PAGE.w, 0, PAGE.w - 40, 0, PAGE.w - 40, 0, 40, PAGE.h]]) {
        const gr = g.createLinearGradient(x0, y0, x1, y1); gr.addColorStop(0, glow(0.9)); gr.addColorStop(1, glow(0)); g.fillStyle = gr; g.fillRect(rx, ry, rw, rh);
      }
      g.restore(); break;
    }
    // a band of puffy gold-and-white clouds rolls in from both sides for the flagship to ride on
    case 'cloudSea': {
      const dur = f[2], y = f[3], inn = ease(Math.min(1, t / 1200)), out = 1 - k01(t, dur - 600, dur); if (t > dur) break;
      g.save(); g.globalAlpha = out;
      for (let i = 0; i < 18; i++) {
        const side = i % 2 ? 1 : -1, k = Math.floor(i / 2) / 8, x = PAGE.w / 2 + side * (PAGE.w / 2 + 60 - (PAGE.w / 2 + 40) * inn * (1 - k * 0.9)), cy = y + 14 * Math.sin(i * 1.7 + now / 700), rad = 30 + (i * 37 % 16);
        const gr = g.createRadialGradient(x - rad * 0.3, cy - rad * 0.4, 2, x, cy, rad); gr.addColorStop(0, '#FFFDF4'); gr.addColorStop(0.7, '#FFE9B0'); gr.addColorStop(1, glow(0.2));
        g.fillStyle = gr; g.beginPath(); g.arc(x, cy, rad, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    // a stair of light from where she stands up to the bow deck, step by step
    case 'lightStairs': {
      const dur = f[2], a0 = f[3], a1 = f[4], a = life(t, 100, dur - 400, 300); if (!a) break;
      for (let i = 0; i < 6; i++) {
        const u = (i + 0.5) / 6, x = a0.x + (a1.x - a0.x) * u, y = a0.y + (a1.y - a0.y) * u, on = a * k01(t, i * 60, i * 60 + 160);
        g.save(); g.globalCompositeOperation = 'lighter'; g.globalAlpha = on; g.fillStyle = glow(0.85); g.beginPath(); g.ellipse(x, y, 34, 8, 0, 0, Math.PI * 2); g.fill();
        g.fillStyle = 'rgba(255,255,255,0.8)'; g.beginPath(); g.ellipse(x, y - 1, 20, 3, 0, 0, Math.PI * 2); g.fill(); g.restore();
      }
      break;
    }
    // fireworks going up into the sky one after another: [delay, x, y, colour]
    case 'skyFireworks': for (const [d, x, y, col] of f[2]) {
      const u = t - d; if (u < 0 || u > 1700) continue;
      if (u < 350) { const p = u / 350, yy = PAGE.h * 0.55 + (y - PAGE.h * 0.55) * (1 - (1 - p) ** 2); g.save(); g.fillStyle = col; g.globalAlpha = 0.9; g.beginPath(); g.arc(x, yy, 3, 0, Math.PI * 2); g.fill(); g.restore(); continue; }
      const v = u - 350, R = 70 * (1 - (1 - Math.min(1, v / 700)) ** 3), a = 1 - k01(v, 600, 1350);
      if (v < 160) { g.save(); g.globalCompositeOperation = 'lighter'; g.globalAlpha = 1 - v / 160; const gr = g.createRadialGradient(x, y, 0, x, y, 60); gr.addColorStop(0, '#fff'); gr.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = gr; g.beginPath(); g.arc(x, y, 60, 0, Math.PI * 2); g.fill(); g.restore(); }
      for (let j = 0; j < 24; j++) { const ang = j * Math.PI / 12, px = x + Math.cos(ang) * R, py = y + Math.sin(ang) * R + 0.00005 * v * v;
        g.save(); g.globalAlpha = a; g.strokeStyle = col; g.lineWidth = 2; g.beginPath(); g.moveTo(x + Math.cos(ang) * R * 0.75, y + Math.sin(ang) * R * 0.75 + 0.00004 * v * v); g.lineTo(px, py); g.stroke(); g.restore(); if (j % 3 === 0) star(px, py, 5, '#fff', a); }
    } break;
    // the gold wake the flagship leaves across the page, breaking into falling sparks
    case 'wake': {
      const dur = f[2], [p0, p1, p2] = f[3]; if (t > dur) break;
      const shown = Math.min(1, t / 2000), fade = 1 - k01(t, dur - 1000, dur), q = u => ({ x: (1 - u) ** 2 * p0.x + 2 * (1 - u) * u * p1.x + u * u * p2.x, y: (1 - u) ** 2 * p0.y + 2 * (1 - u) * u * p1.y + u * u * p2.y });
      g.save(); g.globalCompositeOperation = 'lighter'; g.globalAlpha = 0.55 * fade; g.strokeStyle = glow(1); g.lineWidth = 16; g.lineCap = 'round'; g.beginPath();
      for (let u = 0; u <= shown + 1e-6; u += 0.04) { const pt = q(u); u ? g.lineTo(pt.x, pt.y) : g.moveTo(pt.x, pt.y); } g.stroke(); g.restore();
      for (let i = 0; i < 18; i++) { const u = r() * shown, pt = q(u), age = (t - u * 2000) / 1000; if (age < 0) continue; star(pt.x + 10 * Math.sin(i + age * 3), pt.y + age * 60, 5, i % 2 ? glow(1) : '#fff', fade * Math.max(0, 1 - age / 1.6)); }
      break;
    }
    // the castle's steps light up one by one under her as she walks up
    case 'stepGlow': {
      const dur = f[2] || 3000; if (t > dur + 600) break;
      const gate = st.castle && { x: st.castle.x, y: st.castle.y + pet.castle.closed.height * st.castle.s * 0.18 };
      if (!gate) break;
      for (let i = 0; i < 8; i++) {
        const u = i / 8, x = FOOT.x + (gate.x - FOOT.x) * u, y = FOOT.y + (gate.y - FOOT.y) * u, on = k01(t, u * dur, u * dur + 200) * (1 - k01(t, dur, dur + 600));
        g.save(); g.globalCompositeOperation = 'lighter'; g.globalAlpha = on * 0.8; g.fillStyle = glow(0.9); g.beginPath(); g.ellipse(x, y, 30 * (1 - u * 0.6), 7 * (1 - u * 0.6), 0, 0, Math.PI * 2); g.fill(); g.restore();
      }
      break;
    }
    // pink stars twinkle up from the castle's tower tips while she waves from the gate
    case 'towerSparkles': {
      const dur = f[2] || 1600; if (t > dur || !st.castle) break;
      const c = st.castle, w = pet.castle.closed.width * c.s, h = pet.castle.closed.height * c.s;
      for (let i = 0; i < 14; i++) { const u = (t + i * 140) % 900, x = c.x + (r() - 0.5) * w * 0.7, y = c.y - h * 0.42 + r() * h * 0.25 - u * 0.05; star(x, y, 6 + r() * 5, i % 2 ? glow(1) : '#fff', Math.sin(Math.PI * u / 900)); }
      break;
    }
    // ---- things
    case 'anchors': {
      if (t > (f[2] || 2400)) break;
      for (let i = 0; i < 5; i++) {
        const u = (t + i * 420) % 2100, x = st.x + (r() - 0.5) * 240, y = st.y - 30 - u * 0.15;
        if (f[3] === 'hearts') { heart(x, y, 16, 0.85 * Math.sin(Math.PI * u / 2100)); continue; }
        g.save(); g.globalAlpha = 0.85 * Math.sin(Math.PI * u / 2100); g.translate(x, y); g.rotate(0.3 * Math.sin(u / 300)); g.strokeStyle = '#F4C542'; g.lineWidth = 2.5; g.lineCap = 'round';
        g.beginPath(); g.moveTo(0, -9); g.lineTo(0, 8); g.moveTo(-5, -5); g.lineTo(5, -5); g.moveTo(-8, 3); g.quadraticCurveTo(0, 13, 8, 3); g.stroke(); g.beginPath(); g.arc(0, -11, 2.5, 0, Math.PI * 2); g.stroke(); g.restore();
      }
      break;
    }
    case 'splash': {
      if (t > 700) break;
      g.save(); g.fillStyle = '#BFEAFF';
      for (let i = 0; i < 10; i++) { const vx = (r() - 0.5) * 0.5, vy = -0.35 - r() * 0.3; g.globalAlpha = 1 - t / 700; g.beginPath(); g.arc(st.x + vx * t, st.y - 6 + vy * t + 0.0011 * t * t, 3 + r() * 2.5, 0, Math.PI * 2); g.fill(); }
      g.restore(); break;
    }
    case 'petals': {
      const dur = f[2] || 3000; if (t > dur) break;
      for (let i = 0; i < 16; i++) {
        const u = (t + r() * 3000) % 3000, x = r() * PAGE.w + 30 * Math.sin(u / 400 + i), y = -20 + u * 0.22;
        g.save(); g.globalAlpha = Math.min(1, (dur - t) / 400); g.translate(x, y); g.rotate(u / 300 + i); g.fillStyle = i % 3 ? '#FFB3C8' : '#FF8FAE'; g.beginPath(); g.ellipse(0, 0, 6, 3.5, 0, 0, Math.PI * 2); g.fill(); g.restore();
      }
      break;
    }
    case 'leaf': {
      if (t > 2400) break;
      const p = t / 2400, x = PAGE.w + 20 - (PAGE.w + 40) * p, y = st.y - 20 - 18 * Math.abs(Math.sin(p * Math.PI * 3));
      g.save(); g.translate(x, y); g.rotate(-p * 12); g.fillStyle = '#C49A5A'; g.strokeStyle = '#8A6A3A'; g.lineWidth = 1.5;
      g.beginPath(); g.ellipse(0, 0, 10, 5, 0, 0, Math.PI * 2); g.fill(); g.stroke(); g.beginPath(); g.moveTo(-10, 0); g.lineTo(10, 0); g.stroke(); g.restore(); break;
    }
    // ---- snow
    case 'snow': {
      const a = life(t, 500, (f[2] || 5000) - 1000, 500); if (!a) break;
      g.save(); g.fillStyle = '#fff';
      for (let i = 0; i < 40; i++) {
        const fall = 0.04 + r() * 0.05, x0 = r() * PAGE.w, y = (r() * PAGE.h + t * fall) % (PAGE.h + 20) - 10;
        g.globalAlpha = a * (0.5 + 0.5 * r()); g.beginPath(); g.arc(x0 + 12 * Math.sin(t / 700 + i), y, 1.5 + r() * 2.5, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    case 'spray': {
      if (t > (f[2] || 3000)) break;
      g.save(); g.fillStyle = '#fff';
      for (let i = 0; i < 14; i++) {
        const u = (t + i * 70) % 600 / 600, x = her.x + her.w * 0.85 + u * 60 + (i % 4) * 4, y = st.y - 6 - 120 * u * (1 - u) * (0.6 + (i % 3) * 0.2);
        g.globalAlpha = 0.85 * (1 - u); g.beginPath(); g.arc(x, y, 2 + u * 4, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    case 'snowBurst': {
      if (t > 800) break;
      const p = at(0.45, 0.8);
      g.save(); g.fillStyle = '#fff'; g.strokeStyle = '#D6E6F5'; g.lineWidth = 1.5;
      for (let i = 0; i < 12; i++) {
        const ang = Math.PI * (1.05 + i / 11 * 0.9), dd = 20 + 70 * ease(Math.min(1, t / 500));
        g.globalAlpha = 1 - k01(t, 400, 800); g.beginPath(); g.arc(p.x + Math.cos(ang) * dd, p.y + Math.sin(ang) * dd * 0.7, 8 + 6 * (i % 3), 0, Math.PI * 2); g.fill(); g.stroke();
      }
      g.restore(); break;
    }
    case 'snowShake': {
      if (t > (f[2] || 2000)) break;
      g.save(); g.fillStyle = '#fff';
      for (let i = 0; i < 10; i++) {
        const u = (t + i * 90) % 500, side = i % 2 ? 1 : -1, x = head.x + side * (her.w * 0.25 + u * 0.15), y = her.y + her.h * (0.15 + (i % 4) * 0.08) - u * 0.05 + 0.0005 * u * u;
        g.globalAlpha = 1 - u / 500; g.beginPath(); g.arc(x, y, 3 + i % 3, 0, Math.PI * 2); g.fill();
      }
      g.restore(); break;
    }
    case 'z': for (let i = 0; i < 3; i++) { const u = (now + i * 900) % 2700; g.save(); g.globalAlpha = Math.sin(Math.PI * u / 2700); g.fillStyle = '#C9D6FF'; g.font = `700 ${16 + i * 5}px ${SANS}`; g.fillText('Z', her.x + her.w * 0.75 + u * 0.02, her.y + 10 - u * 0.035); g.restore(); } break;
  }
}

// The 直播 daily's own effects (['fanFx', from, kind, p, ...more], t since from): at a 捧场大哥 (p, on the page) or on her.
function drawFanFx(g, kind, t, p, more, her, { star, heart, r, life, glyph }) {
  const gold = ['#FFF6B0', '#FFE27A', '#fff'];   // the shooting star's sparkles
  switch (kind) {
    case 'starTrail': {   // sparkles left along the shooting star's way in
      const [F, inn] = more;
      for (let i = 1; i <= 8; i++) {
        const u = t - i * 55; if (u < 0 || u > inn) continue;
        const { x, y } = fanWay(F, u / inn);
        star(x, y, 9 - i * 0.8, gold[i % 3], (1 - i / 9) * (1 - k01(t, inn, inn + 300)));
      }
      break;
    }
    case 'stardust':   // flung out of its points: sparkles bursting out round its upper half and floating up, twinkling
      for (let i = 0; i < 12; i++) {
        const u = t - i * 45; if (u < 0 || u > 1300) continue;
        const q = u / 1300, ang = Math.PI * (1.05 + 0.9 * i / 11), d = 26 + 46 * ease(Math.min(1, u / 500));
        star(p.x + Math.cos(ang) * d, p.y + Math.sin(ang) * d * 0.8 - 30 * q, (6 + r() * 5) * (0.75 + 0.25 * Math.sin(u / 70 + i)), gold[i % 3], 1 - q * q);
      }
      break;
    case 'candyBoom': {   // a puff, and little wrapped candies flying out to its sides and over it, slowing down
      if (t > 1500) break;
      if (t < 260) { g.save(); g.globalAlpha = 1 - t / 260; g.fillStyle = '#FFE1EE'; g.beginPath(); g.arc(p.x, p.y, 20 + t * 0.12, 0, Math.PI * 2); g.fill(); g.restore(); }
      const cols = ['#FF7FA8', '#FFD45E', '#7FD3FF', '#B9F28A', '#C9A7FF'];
      for (let i = 0; i < 14; i++) {
        const a = (150 + 240 * i / 13) * Math.PI / 180 + r() * 0.15, d = (60 + r() * 30) * (1 - (1 - Math.min(1, t / 900)) ** 2), x = p.x + Math.cos(a) * d, y = p.y + Math.sin(a) * d * 0.8 - 0.02 * t;
        g.save(); g.globalAlpha = life(t, 0, 1000, 500); g.translate(x, y); g.rotate(t / 160 + i); g.fillStyle = cols[i % 5];
        g.beginPath(); g.ellipse(0, 0, 5, 4, 0, 0, Math.PI * 2); g.fill();
        for (const s of [-1, 1]) { g.beginPath(); g.moveTo(s * 4, 0); g.lineTo(s * 9, -3); g.lineTo(s * 9, 3); g.closePath(); g.fill(); }
        g.restore();
      }
      break;
    }
    case 'mark': {   // a ? or a ! by its head
      const [ch, span] = more, a = life(t, 0, span - 200, 200); if (!a) break;
      const s = t < 120 ? 0.5 + 0.5 * ease(t / 120) : 1;
      g.save(); g.globalAlpha = a; g.translate(p.x, p.y); g.scale(s, s); glyph(ch, 30, ch === '!' ? '#FF5A6E' : '#7C6CF0'); g.restore();
      break;
    }
    case 'pant':   // out of breath: little puffs from its mouth
      for (let i = 0; i < 3; i++) { const u = (t + i * 280) % 840; if (t > 900) break; g.save(); g.globalAlpha = 0.8 * (1 - u / 840); g.fillStyle = '#fff'; g.beginPath(); g.arc(p.x + u * 0.03, p.y - u * 0.025, 4 + u * 0.008, 0, Math.PI * 2); g.fill(); g.restore(); }
      break;
    case 'ledHeart': {   // its light strip's glow drawing a heart of dots under it (it sits at the page's top), bursting into sparkles
      if (t > 1700) break;
      const a = t < 1100 ? 1 : 1 - k01(t, 1100, 1300), n = 16;
      for (let i = 0; i < n; i++) {
        if (t < i * 35) continue;
        const th = i / n * Math.PI * 2, hx = 16 * Math.sin(th) ** 3, hy = -(13 * Math.cos(th) - 5 * Math.cos(2 * th) - 2 * Math.cos(3 * th) - Math.cos(4 * th));
        g.save(); g.globalAlpha = a; g.fillStyle = i % 2 ? '#FFB3D9' : '#D9B8FF'; g.shadowColor = '#FF8FC8'; g.shadowBlur = 8;
        g.beginPath(); g.arc(p.x + hx * 1.6, p.y + 62 + hy * 1.6, 3.2, 0, Math.PI * 2); g.fill(); g.restore();
      }
      // once it is whole it bursts into sparkles, out from it
      for (let i = 0; i < 10; i++) {
        const u = t - 1100; if (u < 0) break;
        const ang = i / 10 * Math.PI * 2, d = 28 + 0.06 * u;
        star(p.x + Math.cos(ang) * d, p.y + 58 + Math.sin(ang) * d * 0.8 - 0.02 * u, 6, ['#FFB3D9', '#D9B8FF', '#fff'][i % 3], 1 - k01(u, 200, 600));
      }
      break;
    }
    case 'planet': {   // a little ringed planet drifts up to the kitten's paw, is batted off in a curve into the arc's middle and bursts into a star
      if (t > 1700) break;
      const v = ease(k01(t, 450, 900)), fly = t < 450 ? { x: p.x + 60 - 54 * ease(t / 450), y: p.y + 30 - 72 * ease(t / 450) } : { x: p.x + 6 - 96 * v, y: p.y - 42 + 100 * v - 50 * Math.sin(Math.PI * v) };
      if (t < 900) {
        g.save(); g.globalAlpha = k01(t, 0, 150); g.translate(fly.x, fly.y); g.rotate(-0.35);
        g.strokeStyle = '#FFD6EC'; g.lineWidth = 3; g.beginPath(); g.ellipse(0, 0, 17, 5, 0, Math.PI, Math.PI * 2); g.stroke();
        const gr = g.createLinearGradient(-10, -10, 10, 10); gr.addColorStop(0, '#9FD8FF'); gr.addColorStop(1, '#FFA8D6');
        g.fillStyle = gr; g.beginPath(); g.arc(0, 0, 10, 0, Math.PI * 2); g.fill();
        g.beginPath(); g.ellipse(0, 0, 17, 5, 0, 0, Math.PI); g.stroke(); g.restore();
      } else {
        const u = t - 900, a = life(u, 0, 400, 400);
        for (let i = 0; i < 10; i++) { const ang = i / 10 * Math.PI * 2, d = 8 + u * 0.07; star(fly.x + Math.cos(ang) * d, fly.y + Math.sin(ang) * d, 6, ['#FFD6EC', '#9FD8FF', '#fff'][i % 3], a); }
        star(fly.x, fly.y, 14 * (1 - u / 800) + 4, '#fff', a);
      }
      break;
    }
    case 'heartBubbles':   // heart-shaped bubbles rising out of the top of its tower
      for (let i = 0; i < 6; i++) {
        const u = t - i * 140; if (u < 0 || u > 1400) continue;
        const x = p.x + 8 * Math.sin(u / 180 + i * 2), y = p.y - u * 0.08, s = 10 + i % 3 * 3;
        const a = life(u, 0, 900, 500);   // (heart sets its own alpha: it fades with the shine)
        heart(x, y - s, s, 0.55 * a); g.save(); g.globalAlpha = 0.9 * a; g.strokeStyle = '#fff'; g.lineWidth = 1.5; g.beginPath(); g.arc(x - s * 0.2, y - s * 0.6, s * 0.12, 0, Math.PI * 2); g.stroke(); g.restore();
      }
      break;
    case 'lantern': {   // the lantern brightening, warm specks of light rising from it
      if (t > 1500) break;
      const a = life(t, 0, 1000, 500);
      g.save(); g.globalAlpha = 0.7 * a * (0.8 + 0.2 * Math.sin(t / 90)); const gr = g.createRadialGradient(p.x, p.y, 2, p.x, p.y, 34); gr.addColorStop(0, 'rgba(255,214,140,0.9)'); gr.addColorStop(1, 'rgba(255,170,90,0)'); g.fillStyle = gr; g.fillRect(p.x - 34, p.y - 34, 68, 68); g.restore();
      for (let i = 0; i < 8; i++) { const u = t - i * 120; if (u < 0 || u > 1100) continue; g.save(); g.globalAlpha = a * (1 - u / 1100); g.fillStyle = i % 2 ? '#FFD98A' : '#FFB86B'; g.beginPath(); g.arc(p.x + (r() - 0.5) * 40 + 6 * Math.sin(u / 150 + i), p.y - 10 - u * 0.06, 2.5, 0, Math.PI * 2); g.fill(); g.restore(); }
      break;
    }
    case 'mosaic': {   // the frozen picture breaking into blocks over her face and here and there on her
      const [span] = more; if (t > span) break;
      const B = 14, rr = seeded(Math.floor(t / 180) + 7), cols = ['#3A2A2E', '#F3D3C2', '#E8B9A8', '#2B2B33', '#C9A08F', '#FFFFFF'];
      g.save(); g.globalAlpha = 0.85;
      for (let y = her.y + her.h * 0.08; y < her.y + her.h * 0.42; y += B) for (let x = her.x + her.w * 0.2; x < her.x + her.w * 0.8; x += B) if (rr() < 0.4) { g.fillStyle = cols[Math.floor(rr() * cols.length)]; g.fillRect(Math.round(x), Math.round(y), B, B); }
      for (let i = 0; i < 6; i++) { g.fillStyle = cols[Math.floor(rr() * cols.length)]; g.fillRect(her.x + rr() * her.w, her.y + her.h * (0.45 + rr() * 0.5), B, B); }
      g.restore(); break;
    }
    case 'loading': {   // the buffering wheel over her, as on a frozen stream
      const [span] = more; if (t > span) break;
      const c = { x: her.x + her.w / 2, y: her.y + her.h * 0.55 };
      g.save(); g.globalAlpha = k01(t, 0, 200); g.fillStyle = 'rgba(30,30,40,0.6)'; g.beginPath(); g.arc(c.x, c.y, 42, 0, Math.PI * 2); g.fill();
      for (let i = 0; i < 8; i++) { const a = i / 8 * Math.PI * 2 + Math.floor(t / 110) * Math.PI / 4; g.globalAlpha = k01(t, 0, 200) * (0.25 + 0.75 * i / 7); g.fillStyle = '#fff'; g.beginPath(); g.arc(c.x + Math.cos(a) * 26, c.y + Math.sin(a) * 26, 6, 0, Math.PI * 2); g.fill(); }
      g.restore(); break;
    }
    case 'snap': {   // a camera flash at a fan: a screenshot
      if (t > 300) break;
      g.save(); g.globalAlpha = 1 - t / 300; const gr = g.createRadialGradient(p.x, p.y, 0, p.x, p.y, 46); gr.addColorStop(0, 'rgba(255,255,255,1)'); gr.addColorStop(1, 'rgba(255,255,255,0)'); g.fillStyle = gr; g.fillRect(p.x - 46, p.y - 46, 92, 92);
      g.strokeStyle = '#fff'; g.lineWidth = 3; for (let i = 0; i < 4; i++) { const a = i * Math.PI / 2 + Math.PI / 4; g.beginPath(); g.moveTo(p.x + Math.cos(a) * 26, p.y + Math.sin(a) * 26); g.lineTo(p.x + Math.cos(a) * 40, p.y + Math.sin(a) * 40); g.stroke(); }
      g.restore(); break;
    }
    case 'poof': {   // the fox's disguise going: a puff of smoke over it, thickest at 200 ms, and sparkles
      if (t > 800) break;
      const a = t < 200 ? ease(t / 200) : 1 - k01(t, 200, 800);
      for (let i = 0; i < 7; i++) {
        const ang = i / 7 * Math.PI * 2 + 0.4, d = 14 + 22 * ease(k01(t, 0, 500)), rad = 20 + 10 * ease(k01(t, 0, 300)) - 6 * k01(t, 400, 800);
        g.save(); g.globalAlpha = 0.92 * a; g.fillStyle = i % 2 ? '#F4F0F7' : '#FFFFFF'; g.strokeStyle = '#D9D2E3'; g.lineWidth = 1.5;
        g.beginPath(); g.arc(p.x + Math.cos(ang) * d, p.y + Math.sin(ang) * d * 0.8, rad, 0, Math.PI * 2); g.fill(); g.stroke(); g.restore();
      }
      g.save(); g.globalAlpha = 0.95 * a; g.fillStyle = '#fff'; g.beginPath(); g.arc(p.x, p.y, 30, 0, Math.PI * 2); g.fill(); g.restore();
      if (t > 200) for (let i = 0; i < 6; i++) { const ang = i / 6 * Math.PI * 2, d = 40 + (t - 200) * 0.06; star(p.x + Math.cos(ang) * d, p.y + Math.sin(ang) * d, 7, ['#FFD6EC', '#FFE27A', '#fff'][i % 3], 1 - k01(t, 300, 800)); }
      break;
    }
  }
}
