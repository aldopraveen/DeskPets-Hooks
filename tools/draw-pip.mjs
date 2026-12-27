// Draws the starter character "Pip" as sprite strips. Usage: node tools/draw-pip.mjs [previewFile.png]
import { canvas, rect, round, dots, line, outline, save } from './sprites.mjs';

const S = 40;
const C = {
  line: '#1f2440', shell: '#f4efe6', shade: '#d5cbbd', face: '#2b3358', faceHi: '#3b4674',
  eye: '#8ff5e2', coral: '#ff7a66', coralD: '#d9574b', grey: '#8d93ab', laptop: '#5b6488', laptopHi: '#a9b3d6',
  green: '#5fe08a', amber: '#ffc53d', red: '#ff4d5e', blue: '#5db4ff', teal: '#4fd8c4', off: '#6b7190', tear: '#7cc8ff',
};

function eyes(c, kind, x, y) { // x,y: top-left of the 14x7 face screen
  const L = x + 3, R = x + 9;
  if (kind === 'open') { rect(c, L, y + 2, 2, 3, C.eye); rect(c, R, y + 2, 2, 3, C.eye); }
  if (kind === 'wide') { rect(c, L - 1, y + 1, 3, 4, C.eye); rect(c, R, y + 1, 3, 4, C.eye); c.set(L, y + 2, C.face); c.set(R + 1, y + 2, C.face); }
  if (kind === 'blink') { rect(c, L, y + 4, 2, 1, C.eye); rect(c, R, y + 4, 2, 1, C.eye); }
  if (kind === 'down') { rect(c, L, y + 4, 2, 2, C.eye); rect(c, R, y + 4, 2, 2, C.eye); }
  if (kind === 'happy') for (const e of [L - 1, R]) dots(c, [[e, y + 4], [e, y + 3], [e + 1, y + 2], [e + 2, y + 3], [e + 2, y + 4]], C.eye);
  if (kind === 'x') for (const e of [L - 1, R]) dots(c, [[e, y + 2], [e + 2, y + 2], [e + 1, y + 3], [e, y + 4], [e + 2, y + 4]], C.red);
}

/** p: y offset, head offset, squash, eyes, bulb colour, arms [left, right] as hand offsets from the shoulder, extras */
function pip(p) {
  const c = canvas(S, S);
  const y = p.y ?? 0, hx = p.hx ?? 0, hy = y + (p.hy ?? 0);
  // legs and feet
  const feet = 36 + Math.min(y, 0);
  rect(c, 16, 33 + y, 2, feet - 33 - y + 1, C.grey); rect(c, 22, 33 + y, 2, feet - 33 - y + 1, C.grey);
  round(c, 14, feet, 5, 2, C.coral); round(c, 21, feet, 5, 2, C.coral);
  // arms behind the body
  const [la, ra] = p.arms ?? [[-3, 5], [3, 5]];
  line(c, 13, 27 + y, 13 + la[0], 27 + y + la[1], C.grey); line(c, 25, 27 + y, 25 + ra[0], 27 + y + ra[1], C.grey);
  rect(c, 12 + la[0], 26 + y + la[1], 3, 3, C.coral); rect(c, 25 + ra[0], 26 + y + ra[1], 3, 3, C.coral);
  // body
  round(c, 14, 25 + y, 12, 9, C.shell); rect(c, 15, 32 + y, 10, 1, C.shade); rect(c, 24, 26 + y, 1, 6, C.shade);
  rect(c, 18, 28 + y, 4, 2, C.coral); c.set(21, 29 + y, C.coralD);
  // antenna
  const tip = p.tip ?? 0;
  line(c, 20 + hx, 11 + hy, 20 + hx + tip, 8 + hy, C.grey, 1);
  round(c, 18 + hx + tip, 5 + hy + Math.abs(tip), 4, 4, p.bulb); c.set(19 + hx + tip, 6 + hy + Math.abs(tip), '#ffffff');
  // head and ears
  round(c, 8 + hx, 15 + hy, 3, 6, C.coral); round(c, 29 + hx, 15 + hy, 3, 6, C.coral);
  round(c, 10 + hx, 11 + hy, 20, 14, C.shell); rect(c, 12 + hx, 23 + hy, 16, 1, C.shade); rect(c, 28 + hx, 13 + hy, 1, 10, C.shade);
  outline(c, C.line);
  round(c, 13 + hx, 14 + hy, 14, 8, C.face); rect(c, 14 + hx, 14 + hy, 5, 1, C.faceHi);
  eyes(c, p.eyes, 13 + hx, 14 + hy);
  if (p.eyes === 'happy') rect(c, 19 + hx, 20 + hy, 2, 1, C.eye);
  p.extra?.(c);
  return c;
}

const laptop = (hands) => (c) => {
  round(c, 11, 28, 18, 9, C.line); rect(c, 12, 29, 16, 7, C.laptop); rect(c, 12, 29, 16, 1, C.laptopHi);
  rect(c, 19, 32, 2, 2, C.teal);
  rect(c, 9, 36, 22, 2, C.line); rect(c, 10, 36, 20, 1, C.laptopHi);
  rect(c, 9, 33 - hands[0], 3, 3, C.coral); rect(c, 28, 33 - hands[1], 3, 3, C.coral);
};
const confetti = (f) => (c) => {
  const cols = [C.coral, C.amber, C.blue, C.green, C.teal];
  [[3, 4], [8, 12], [35, 6], [31, 1], [5, 22], [36, 20], [12, 1], [2, 14], [37, 13]].forEach(([x, y], i) => {
    const yy = (y + f * 4 + i) % 34;
    if (!c.has(x, yy) && !c.has(x + 1, yy)) rect(c, x, yy, 1 + (i + f) % 2, 1 + (i + f + 1) % 2, cols[i % cols.length]);
  });
};
const bang = (dy) => (c) => { // "!" beside the head
  rect(c, 2, 6 + dy, 5, 11, C.line); rect(c, 3, 7 + dy, 3, 5, C.amber); rect(c, 3, 14 + dy, 3, 2, C.amber);
};

const states = {
  idle: { fps: 4, frames: [0, 0, 0, 0, 1, 1, 1, 1, 0, 0, 0, 0, 1, 2, 1, 1].map((v) =>
    pip({ hy: v ? 1 : 0, eyes: v === 2 ? 'blink' : 'open', bulb: C.teal })) },
  working: { fps: 8, frames: [0, 1, 2, 3, 4, 5, 6, 7].map((f) =>
    pip({ hy: f % 4 < 2 ? 0 : 1, eyes: f === 5 ? 'blink' : 'down', bulb: f < 4 ? C.blue : C.off, extra: laptop([f % 2 * 2, (f + 1) % 2 * 2]) })) },
  finished: { fps: 10, frames: [1, 0, -3, -5, -5, -3, 0, 1].map((y, f) =>
    pip({ y: Math.min(y, 0), hy: y === 1 ? 1 : 0, eyes: 'happy', bulb: C.green,
      arms: y < 0 ? [[-9, -8], [9, -8]] : [[-8, -2], [8, -2]], extra: confetti(f) })) },
  'needs-input': { fps: 8, frames: [0, 1, 2, 1, 0, 1, 2, 1].map((v, f) =>
    pip({ hx: v === 2 ? 1 : 0, eyes: 'wide', bulb: f % 4 < 2 ? C.amber : C.off,
      arms: [[-3, 5], [[8, -8], [9, -6], [10, -3]][v]], extra: bang(f % 4 < 2 ? 0 : 1) })) },
  failed: { fps: 4, frames: [0, 1, 2, 3, 4, 5].map((f) =>
    pip({ hx: [0, 0, 1, 0, 0, -1][f], hy: 3, tip: 3, eyes: 'x', bulb: f % 3 ? C.off : C.red, arms: [[-2, 6], [2, 6]],
      extra: (c) => { const y = 12 + f * 2; rect(c, 33, y, 2, 3, C.tear); c.set(33, y - 1, C.tear); } })) },
};

save('pip', 'Pip the robot', states, process.argv[2]);
