// Draws the "Grey Wizard" as sprite strips. Usage: node tools/draw-grey-wizard.mjs [previewFile.png]
import { canvas, rect, round, dots, line, outline, save } from './sprites.mjs';

const W = 48, H = 40, X = 24;
const C = {
  line: '#23263a', robe: '#8b91a6', robeD: '#6b7188', robeL: '#a5abbe', hat: '#747b95', hatD: '#5a607a', band: '#474c63',
  beard: '#f5f4ef', beardD: '#d3d5dc', skin: '#f1c39b', skinD: '#dba57c', nose: '#e59f83', belt: '#7a4c2c', boot: '#4e3524',
  wood: '#93623a', woodD: '#6f4626', glow: '#c9f4ff', white: '#ffffff', amber: '#ffc53d', shadow: '#1a1d3055',
  pot: '#3a3e52', potL: '#565c78', brew: '#7be35f', brewL: '#c4ff9e', fire: '#ff8a3d', fireL: '#ffd75e',
};
const wave = (f, n, a) => Math.round(a * Math.sin(2 * Math.PI * f / n));

/** Hat, face and beard. y is the top of the face. */
function head(c, x, y, eyes = 'open', beard = 10) {
  for (let i = 0; i < beard; i++) { // beard, tapering to a point
    const w = i < 4 ? 10 : Math.max(2, 10 - (i - 3) * 1.5 | 0);
    rect(c, x - (w >> 1), y + 3 + i, w, 1, C.beard); c.set(x + (w >> 1) - 1, y + 3 + i, C.beardD);
  }
  dots(c, [[x - 2, y + 7], [x - 2, y + 8], [x + 1, y + 9], [x + 1, y + 10]].filter(([, yy]) => yy < y + beard), C.beardD);
  rect(c, x - 5, y, 10, 4, C.skin); rect(c, x - 5, y, 10, 1, C.skinD);
  rect(c, x - 6, y + 1, 1, 5, C.beard); rect(c, x + 5, y + 1, 1, 5, C.beardD); // long hair
  rect(c, x - 4, y + 1, 3, 1, C.beard); rect(c, x + 1, y + 1, 3, 1, C.beard); // bushy eyebrows
  if (eyes === 'open') dots(c, [[x - 3, y + 2], [x - 3, y + 3], [x + 2, y + 2], [x + 2, y + 3]], C.line);
  if (eyes === 'shut') { rect(c, x - 4, y + 3, 3, 1, C.line); rect(c, x + 1, y + 3, 3, 1, C.line); }
  if (eyes === 'down') { c.set(x - 3, y + 3, C.line); c.set(x + 2, y + 3, C.line); }
  if (eyes === 'x') for (const e of [x - 4, x + 1]) dots(c, [[e, y + 1], [e + 2, y + 1], [e + 1, y + 2], [e, y + 3], [e + 2, y + 3]], C.line);
  rect(c, x - 1, y + 2, 2, 3, C.nose);
  rect(c, x - 5, y + 5, 4, 1, C.beard); rect(c, x + 1, y + 5, 4, 1, C.beard);
  // pointed hat with a bent tip and a wide brim
  [[-1, 3], [-2, 5], [-3, 6], [-3, 7], [-4, 8], [-4, 9], [-5, 10], [-5, 10]].forEach(([dx, w], i) => {
    rect(c, x + dx, y - 9 + i, w, 1, C.hat); rect(c, x + dx + w - 2, y - 9 + i, 2, 1, C.hatD);
  });
  rect(c, x + 1, y - 11, 3, 1, C.hat); rect(c, x, y - 10, 3, 1, C.hat); c.set(x + 4, y - 10, C.hatD);
  rect(c, x - 5, y - 2, 10, 1, C.band);
  rect(c, x - 9, y - 1, 18, 1, C.hat); rect(c, x - 10, y, 4, 1, C.hatD); rect(c, x + 6, y, 4, 1, C.hatD);
}
function arm(c, points) { // sleeve through the points, hand at the last one
  for (let i = 1; i < points.length; i++) line(c, ...points[i - 1], ...points[i], C.robeL, 3);
  const [x, y] = points.at(-1);
  rect(c, x, y - 1, 3, 3, C.skin); c.set(x + 2, y + 1, C.skinD);
}
function staff(c, x, top, bottom, lit = true) {
  rect(c, x, top + 3, 2, bottom - top - 3, C.wood); rect(c, x + 1, top + 3, 1, bottom - top - 3, C.woodD);
  rect(c, x - 1, top, 1, 4, C.wood); rect(c, x + 2, top, 1, 4, C.woodD); // gnarled fork holding the light
  rect(c, x, top, 2, 3, lit ? C.glow : C.robeD); if (lit) c.set(x, top, C.white);
}
function standing(c, x, y = 0) { // robe and boots, feet at row 37
  rect(c, x - 6, 35 + y, 5, 3, C.boot); rect(c, x + 1, 35 + y, 5, 3, C.boot);
  for (let i = 0; i < 19; i++) {
    const h = 6 + (i / 6 | 0);
    rect(c, x - h, 17 + y + i, h * 2, 1, C.robe); rect(c, x + h - 2, 17 + y + i, 2, 1, C.robeD);
  }
  rect(c, x - 7, 27 + y, 14, 2, C.belt); rect(c, x - 1, 27 + y, 2, 2, C.amber);
  rect(c, x, 30 + y, 1, 6, C.robeD);
}
const spark = (c, x, y, big, col) => { c.set(x, y, C.white); if (big) dots(c, [[x - 1, y], [x + 1, y], [x, y - 1], [x, y + 1]], col); };

const idle = Array.from({ length: 16 }, (_, f) => {
  const c = canvas(W, H), y = wave(f, 16, 2) - 1;
  staff(c, X + 14, 7 + y, 33 + y);
  for (let i = 0; i < 11; i++) { const h = 6 + (i / 4 | 0); rect(c, X - h, 17 + y + i, h * 2, 1, C.robe); rect(c, X + h - 2, 17 + y + i, 2, 1, C.robeD); }
  // crossed legs
  rect(c, X - 11, 29 + y, 22, 3, C.robe); rect(c, X - 9, 27 + y, 18, 2, C.robe); rect(c, X - 9, 32 + y, 18, 1, C.robeD);
  line(c, X - 5, 31 + y, X + 3, 29 + y, C.robeD, 1);
  rect(c, X - 10, 31 + y, 4, 2, C.boot); rect(c, X + 6, 31 + y, 4, 2, C.boot);
  arm(c, [[X - 8, 19 + y], [X - 10, 23 + y], [X - 8, 27 + y]]);
  arm(c, [[X + 5, 19 + y], [X + 9, 22 + y], [X + 13, 23 + y]]);
  head(c, X, 13 + y, f === 12 || f === 13 ? 'shut' : 'open');
  outline(c, C.line);
  const s = 9 - y; // the shadow shrinks as he rises
  rect(c, X - 1 - s + 2, 38, s * 2 - 2, 1, C.shadow); rect(c, X - s + 3, 39, s * 2 - 6, 1, C.shadow);
  spark(c, X - 15, 12 + ((f * 2) % 16), f % 4 < 2, C.glow);
  return c;
});

const working = Array.from({ length: 12 }, (_, f) => {
  const c = canvas(W, H), a = 2 * Math.PI * f / 12, s = Math.round(7 * Math.cos(a)), d = Math.round(Math.sin(a));
  for (let i = 0; i < 12; i++) { const h = 6 + (i / 4 | 0); rect(c, X - h, 16 + i, h * 2, 1, C.robe); rect(c, X + h - 2, 16 + i, 2, 1, C.robeD); }
  const hx = X - 1 + Math.round(s * .8);
  head(c, X + Math.round(s / 6), 12, f % 12 === 9 ? 'shut' : 'down', 9);
  line(c, hx + 1, 14 + d, X + s, 26, C.wood, 2); // the stirring stick
  arm(c, [[X - 8, 18], [X - 9, 22], [hx - 1, 21 + d]]); arm(c, [[X + 5, 18], [X + 8, 21], [hx + 1, 18 + d]]);
  // cauldron
  round(c, X - 11, 27, 22, 9, C.pot); rect(c, X - 9, 36, 18, 1, C.pot); rect(c, X - 12, 25, 24, 3, C.potL);
  rect(c, X - 10, 25, 20, 2, C.brew); rect(c, X + s - 2, 25, 5, 1, C.brewL); rect(c, X - 9, 29, 2, 4, C.potL);
  outline(c, C.line);
  for (let i = 0; i < 6; i++) { const h = 1 + (i + f) % 3; rect(c, X - 9 + i * 3, 40 - h, 2, h, C.fire); c.set(X - 9 + i * 3 + f % 2, 39, C.fireL); }
  [[-15, 0], [14, 4], [-18, 7], [17, 9]].forEach(([dx, o]) => { // rising bubbles
    const y = 24 - ((f + o) % 12) * 2, big = y > 10;
    rect(c, X + dx, y, big ? 3 : 2, big ? 3 : 2, C.brew); c.set(X + dx, y, C.brewL);
  });
  return c;
});

const finished = Array.from({ length: 8 }, (_, f) => {
  const c = canvas(W, H), up = [0, 1, 2, 2, 2, 2, 1, 0][f];
  standing(c, X);
  staff(c, X + 14, 4 - up, 30 - up);
  arm(c, [[X - 8, 19], [X - 13, 17], [X - 16, 12 - up]]); arm(c, [[X + 5, 19], [X + 10, 18], [X + 13, 14 - up]]);
  head(c, X, 13, 'shut');
  outline(c, C.line);
  [[-2, 0], [2, 3], [5, 6], [6, 1], [-4, 5]].forEach(([dx, o]) => spark(c, X + 15 + dx, 3 + ((f + o) * 3) % 24, (f + o) % 2, C.glow));
  [[4, 6], [9, 28], [3, 22], [12, 3]].forEach(([x, y], i) => spark(c, x, y, (f + i) % 3 === 0, C.amber));
  return c;
});

const needsInput = Array.from({ length: 8 }, (_, f) => {
  const c = canvas(W, H), sc = f % 2, wv = [0, 2, 4, 2][f % 4];
  standing(c, X);
  head(c, X, 13, f === 6 ? 'shut' : 'open');
  arm(c, [[X - 8, 19], [X - 14, 17], [X - 10 + sc, 10 + sc]]); // scratching under the hat
  arm(c, [[X + 5, 19], [X + 11, 18], [X + 12 + wv, 10 + (wv > 2 ? 1 : 0)]]); // waving
  outline(c, C.line);
  const y = 3 + (f % 4 < 2 ? 0 : 1), q = [[1, 0], [2, 0], [3, 0], [0, 1], [4, 1], [4, 2], [3, 3], [2, 4], [2, 5], [2, 7]];
  for (const [x, yy] of q) for (let j = -1; j < 2; j++) for (let i = -1; i < 2; i++) c.set(3 + x + i, y + yy + j, C.line);
  dots(c, q.map(([x, yy]) => [3 + x, y + yy]), C.amber);
  return c;
});

/** Turns a drawing about its feet. Whole-pixel sampling keeps it crisp. */
function tilt(src, degrees, footX, footY) {
  const c = canvas(W, H), r = degrees * Math.PI / 180, cos = Math.cos(r), sin = Math.sin(r);
  for (let y = 0; y < H; y++) for (let x = 0; x < W; x++) {
    const dx = x - footX, dy = y - footY, sx = Math.round(X + dx * cos + dy * sin), sy = Math.round(38 - dx * sin + dy * cos);
    if (src.has(sx, sy)) c.d.set(src.d.subarray((sy * W + sx) * 4, (sy * W + sx) * 4 + 4), (y * W + x) * 4);
  }
  return c;
}
const falling = (eyes, armsUp) => {
  const c = canvas(W, H);
  standing(c, X);
  arm(c, armsUp ? [[X - 8, 19], [X - 11, 15], [X - 12, 11]] : [[X - 8, 19], [X - 9, 24], [X - 8, 27]]);
  arm(c, armsUp ? [[X + 5, 19], [X + 8, 15], [X + 10, 11]] : [[X + 5, 19], [X + 6, 24], [X + 5, 27]]);
  head(c, X, 13, eyes);
  outline(c, C.line);
  return c;
};
const down = falling('x', false);
const failed = [
  falling('open', true), tilt(falling('open', true), -8, 22, 38), tilt(falling('open', true), 20, 18, 38), tilt(falling('open', true), 48, 11, 36),
  tilt(falling('x', true), 75, 6, 32), tilt(down, 90, 4, 27), tilt(down, 90, 4, 29),
  ...Array.from({ length: 8 }, (_, f) => { // lying down, seeing stars
    const c = tilt(down, 90, 4, 29);
    for (let i = 0; i < 3; i++) {
      const a = 2 * Math.PI * (f / 8 + i / 3);
      spark(c, Math.round(31 + 9 * Math.cos(a)), Math.round(11 + 3 * Math.sin(a)), true, C.amber);
    }
    return c;
  }),
];

save('grey-wizard', 'Grey Wizard', {
  idle: { fps: 8, frames: idle },
  working: { fps: 10, frames: working },
  finished: { fps: 8, frames: finished },
  'needs-input': { fps: 7, frames: needsInput },
  failed: { fps: 9, frames: failed, loopFrom: 7 },
}, process.argv[2]);
