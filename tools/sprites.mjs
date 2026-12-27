// Small pixel-drawing helpers shared by the character scripts.
import { deflateSync, crc32 } from 'node:zlib';
import { mkdirSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { join } from 'node:path';

export function canvas(w, h) {
  const d = new Uint8Array(w * h * 4);
  return { w, h, d,
    set(x, y, hex) {
      x = Math.round(x); y = Math.round(y);
      if (x < 0 || y < 0 || x >= w || y >= h) return;
      const n = parseInt(hex.slice(1, 7), 16), a = hex.length > 7 ? parseInt(hex.slice(7), 16) : 255; // #rrggbb or #rrggbbaa
      d.set([n >> 16, (n >> 8) & 255, n & 255, a], (y * w + x) * 4);
    },
    has: (x, y) => x >= 0 && y >= 0 && x < w && y < h && d[(y * w + x) * 4 + 3] > 0 };
}
function png({ w, h, d }) {
  const raw = Buffer.alloc((w * 4 + 1) * h);
  for (let y = 0; y < h; y++) Buffer.from(d.buffer, y * w * 4, w * 4).copy(raw, y * (w * 4 + 1) + 1);
  const chunk = (type, data) => {
    const body = Buffer.concat([Buffer.from(type), data]);
    const len = Buffer.alloc(4), crc = Buffer.alloc(4);
    len.writeUInt32BE(data.length); crc.writeUInt32BE(crc32(body));
    return Buffer.concat([len, body, crc]);
  };
  const head = Buffer.alloc(13);
  head.writeUInt32BE(w, 0); head.writeUInt32BE(h, 4); head[8] = 8; head[9] = 6;
  return Buffer.concat([Buffer.from([137, 80, 78, 71, 13, 10, 26, 10]), chunk('IHDR', head), chunk('IDAT', deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]);
}

export const rect = (c, x, y, w, h, col) => { for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) c.set(x + i, y + j, col); };
export const round = (c, x, y, w, h, col) => { rect(c, x + 1, y, w - 2, h, col); rect(c, x, y + 1, w, h - 2, col); };
export const dots = (c, list, col) => list.forEach(([x, y]) => c.set(x, y, col));
export function line(c, x0, y0, x1, y1, col, thick = 2) {
  const n = Math.max(Math.abs(x1 - x0), Math.abs(y1 - y0), 1);
  for (let i = 0; i <= n; i++) rect(c, Math.round(x0 + (x1 - x0) * i / n), Math.round(y0 + (y1 - y0) * i / n), thick, thick, col);
}
export function outline(c, col) {
  const add = [];
  for (let y = 0; y < c.h; y++) for (let x = 0; x < c.w; x++)
    if (!c.has(x, y) && (c.has(x - 1, y) || c.has(x + 1, y) || c.has(x, y - 1) || c.has(x, y + 1))) add.push([x, y]);
  dots(c, add, col);
}

/** Writes one strip per state plus character.json, and optionally a preview sheet of every state. */
export function save(id, name, states, preview) {
  const out = fileURLToPath(new URL(`../src/DeskPet/characters/${id}/`, import.meta.url));
  mkdirSync(out, { recursive: true });
  const { w: W, h: H } = states.idle.frames[0];
  const manifest = { name, frameWidth: W, frameHeight: H, pixelated: true, states: {} };
  for (const [state, { fps, frames, loopFrom }] of Object.entries(states)) {
    const strip = canvas(W * frames.length, H);
    frames.forEach((f, i) => { for (let y = 0; y < H; y++) strip.d.set(f.d.subarray(y * W * 4, (y + 1) * W * 4), (y * strip.w + i * W) * 4); });
    writeFileSync(join(out, state + '.png'), png(strip));
    manifest.states[state] = { file: state + '.png', fps, loopFrom };
  }
  writeFileSync(join(out, 'character.json'), JSON.stringify(manifest, null, 2) + '\n');
  if (!preview) return;

  const Z = 4, rows = Object.values(states), sheet = canvas(W * Z * 8, H * Z * rows.length);
  for (let y = 0; y < sheet.h; y++) for (let x = 0; x < sheet.w; x++) sheet.set(x, y, '#6f8f9c');
  rows.forEach(({ frames }, r) => { for (let i = 0; i < 8; i++) {
    const f = frames[Math.round(i * (frames.length - 1) / 7)];
    for (let y = 0; y < H * Z; y++) for (let x = 0; x < W * Z; x++) {
      const k = ((y / Z | 0) * W + (x / Z | 0)) * 4;
      if (f.d[k + 3]) sheet.d.set([f.d[k], f.d[k + 1], f.d[k + 2], 255], ((r * H * Z + y) * sheet.w + i * W * Z + x) * 4);
    } } });
  writeFileSync(preview, png(sheet));
}
