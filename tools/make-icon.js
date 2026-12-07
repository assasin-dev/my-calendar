// Draws a simple calendar icon (no dependencies) -> build/icon.png and build/icon.ico
const fs = require("fs"), zlib = require("zlib"), path = require("path");
const N = 256, px = Buffer.alloc(N * N * 4);
const put = (x, y, [r, g, b, a = 255]) => { const i = (y * N + x) * 4; px[i] = r; px[i+1] = g; px[i+2] = b; px[i+3] = a; };
const inRound = (x, y, x0, y0, x1, y1, r) => {
  if (x < x0 || x >= x1 || y < y0 || y >= y1) return false;
  const cx = Math.min(Math.max(x, x0 + r), x1 - r - 1), cy = Math.min(Math.max(y, y0 + r), y1 - r - 1);
  return (x - cx) ** 2 + (y - cy) ** 2 <= r * r;
};
for (let y = 0; y < N; y++) for (let x = 0; x < N; x++) {
  if (!inRound(x, y, 8, 8, 248, 248, 36)) continue;
  let c = [255, 255, 255];                                   // white page
  if (y < 78) c = [26, 115, 232];                            // blue header
  if (y >= 78) { const gx = (x - 40) % 52, gy = (y - 104) % 46;   // grid of day squares
    if (x >= 40 && x < 216 && y >= 104 && y < 230 && gx < 36 && gy < 30) c = (x > 148 && x < 192 && y > 150 && y < 196) ? [234, 67, 53] : [218, 220, 224]; }
  put(x, y, c);
}
const crcT = new Int32Array(256).map((_, n) => { for (let k = 0; k < 8; k++) n = n & 1 ? 0xEDB88320 ^ (n >>> 1) : n >>> 1; return n; });
const crc = (b) => { let c = -1; for (const v of b) c = crcT[(c ^ v) & 255] ^ (c >>> 8); return (c ^ -1) >>> 0; };
const chunk = (t, d) => { const len = Buffer.alloc(4); len.writeUInt32BE(d.length); const td = Buffer.concat([Buffer.from(t), d]); const c = Buffer.alloc(4); c.writeUInt32BE(crc(td)); return Buffer.concat([len, td, c]); };
const raw = Buffer.alloc((N * 4 + 1) * N);
for (let y = 0; y < N; y++) px.copy(raw, y * (N * 4 + 1) + 1, y * N * 4, (y + 1) * N * 4);
const ihdr = Buffer.alloc(13); ihdr.writeUInt32BE(N, 0); ihdr.writeUInt32BE(N, 4); ihdr[8] = 8; ihdr[9] = 6;
const png = Buffer.concat([Buffer.from([137,80,78,71,13,10,26,10]), chunk("IHDR", ihdr), chunk("IDAT", zlib.deflateSync(raw)), chunk("IEND", Buffer.alloc(0))]);
const hdr = Buffer.alloc(22); hdr.writeUInt16LE(1, 2); hdr.writeUInt16LE(1, 4);   // ICO with one embedded 256px PNG
hdr[6] = 0; hdr[7] = 0; hdr.writeUInt16LE(1, 10); hdr.writeUInt16LE(32, 12); hdr.writeUInt32LE(png.length, 14); hdr.writeUInt32LE(22, 18);
const out = path.join(__dirname, "..", "build");
fs.mkdirSync(out, { recursive: true });
fs.writeFileSync(path.join(out, "icon.png"), png);
fs.writeFileSync(path.join(out, "icon.ico"), Buffer.concat([hdr, png]));
console.log("icon written");
