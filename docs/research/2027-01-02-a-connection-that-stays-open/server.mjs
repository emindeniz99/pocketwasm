// server.mjs: the other side of Run.cs, without a package. It prints its ports: TCP echo, UDP echo, WebSocket, WebSocket with TLS. KEY and CERT: files for the last one.
import { createServer } from "node:net";
import { createServer as http } from "node:http";
import { createServer as https } from "node:https";
import { createSocket } from "node:dgram";
import { createHash } from "node:crypto";
import { readFileSync } from "node:fs";

// Echo. A first letter "R" ends the connection with a reset, "S" reads nothing for a second.
const tcp = createServer({ allowHalfOpen: true, noDelay: true }, s => {
  s.on("error", () => {});
  s.once("data", d => {
    if (d[0] === 82) return s.resetAndDestroy();
    s.write(d);
    if (d[0] === 83) s.pause(), setTimeout(() => s.pipe(s), 1000); else s.pipe(s);
  });
});
const udp = createSocket("udp4"); udp.on("message", (m, from) => udp.send(m, from.port, from.address));

const frame = (kind, data, last = true) => {
  const n = data.length, head = n < 126 ? Buffer.from([0, n]) : n < 65536 ? Buffer.from([0, 126, n >> 8, n & 255]) : Buffer.from([0, 127, 0, 0, 0, 0, n >>> 24, n >> 16 & 255, n >> 8 & 255, n & 255]);
  head[0] = (last ? 128 : 0) | kind; return Buffer.concat([head, data]);
};
function upgrade(q, s) {
  const answer = createHash("sha1").update(q.headers["sec-websocket-key"] + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11").digest("base64"), names = (q.headers["sec-websocket-protocol"] ?? "").split(/, */);
  s.setNoDelay(true); s.on("error", () => {});
  s.write(`HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: ${answer}\r\n${names[0] ? `Sec-WebSocket-Protocol: ${names[0]}\r\n` : ""}\r\n`);
  s.write(frame(1, Buffer.from("hello, " + (q.headers["x-player"] ?? "you"))));
  let all = Buffer.alloc(0), parts = [], kind = 0, closed = false;
  s.on("data", d => {
    all = Buffer.concat([all, d]);
    for (;;) {
      if (all.length < 2) return;
      let n = all[1] & 127, at = 2;
      if (n === 126) { if (all.length < 4) return; n = all.readUInt16BE(2); at = 4; } else if (n === 127) { if (all.length < 10) return; n = Number(all.readBigUInt64BE(2)); at = 10; }
      if (all.length < at + 4 + n) return;
      if (!(all[1] & 128)) return s.destroy(); // a client has to mask
      const mask = all.subarray(at, at + 4), data = Buffer.from(all.subarray(at + 4, at + 4 + n)), now = all[0] & 15, last = all[0] & 128;
      for (let i = 0; i < n; i++) data[i] ^= mask[i & 3];
      all = all.subarray(at + 4 + n);
      if (now === 8) { s.end(closed ? undefined : frame(8, data)); return; }
      if (now >= 9) continue;
      if (now) kind = now; parts.push(data); if (!last) continue;
      const whole = Buffer.concat(parts), text = kind === 1 ? whole.toString() : ""; parts = [];
      if (text === "die") return s.destroy();
      if (text === "reset") return s.resetAndDestroy();
      if (text === "close") { closed = true; s.write(frame(8, Buffer.concat([Buffer.from([4001 >> 8, 4001 & 255]), Buffer.from("no more")]))); continue; }
      // In three parts with a ping between them.
      const third = Math.ceil(whole.length / 3);
      s.write(Buffer.concat([frame(kind, whole.subarray(0, third), false), frame(9, Buffer.from("?")), frame(0, whole.subarray(third, 2 * third), false), frame(0, whole.subarray(2 * third))]));
    }
  });
}
const ws = http().on("upgrade", upgrade), wss = process.env.KEY && https({ key: readFileSync(process.env.KEY), cert: readFileSync(process.env.CERT) }).on("upgrade", upgrade);
const on = s => new Promise(r => s.once("error", () => s.listen(0, "0.0.0.0", () => r(s.address().port))).listen(0, "::", () => r(s.address().port)));
await new Promise(r => udp.bind(0, r));
console.log(await on(tcp), udp.address().port, await on(ws), wss ? await on(wss) : 0);
