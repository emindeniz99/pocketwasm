// The screen of a game as an SVG, from what "look" gives. The shapes and colours are those of the sample Script Games, Thing.cs and StageView.cs, and its world in 3D is there in flat sides with SolidWorld.cs's own eye, without grain and shadows.
const colors = { w: "ffffff", k: "1a1c2c", r: "e5484d", g: "4cc26b", b: "3b82f6", y: "ffd23f", o: "f7853b", v: "8b5cf6", p: "f472b6", n: "8a5a3b", s: "94a3b8", c: "38d6e8" };
const safe = text => String(text).replace(/[&<>"]/g, c => `&#${c.charCodeAt(0)};`);
// A game says what it likes, and this becomes a file that somebody opens: a color is one, and a number a number.
const paint = color => /^#[0-9a-f]{3,8}$/i.test(color) ? color : "#000000";
const round = n => Math.round(n * 100) / 100;

function colorOf(letter) {
  const c = colors[letter.toLowerCase()];
  return letter === letter.toLowerCase() ? "#" + c : "#" + c.match(/../g).map(two => Math.floor(parseInt(two, 16) * 5 / 8).toString(16).padStart(2, "0")).join("");
}

// All around 0, 0, with y down.
function shape(t, rows, least) {
  const w = t.width, h = t.height, fill = `fill="${paint(t.color)}"`, points = list => `<polygon ${fill} points="${list.map(([x, y]) => `${round(x * w / 2)},${round(-y * h / 2)}`).join(" ")}"/>`;
  if (t.corners) {
    // Colours that run into each other are their mean here.
    const k = +(t.scale ?? 1), list = t.corners.map(Number), mean = at => (t.colors ?? []).reduce((n, c) => n + parseInt(paint(c).slice(at, at + 2), 16), 0) / t.colors.length;
    const color = t.colors ? "#" + [1, 3, 5].map(at => hex(mean(at))).join("") : paint(t.color), alpha = t.alphas ? t.alphas.reduce((n, a) => n + +a, 0) / t.alphas.length : 1;
    return `<polygon fill="${color}" fill-opacity="${round(alpha)}" points="${list.map((v, i) => i % 2 ? "" : `${round(v * k)},${round(-list[i + 1] * k)}`).filter(Boolean).join(" ")}"/>`;
  }
  if (rows) {
    const one = w / rows[0].length, high = h / rows.length;
    let all = "";
    rows.forEach((row, y) => [...row].forEach((letter, x) => {
      if (letter !== "." && letter !== " ") all += `<rect x="${round(x * one - w / 2)}" y="${round(y * high - h / 2)}" width="${round(one * 1.03)}" height="${round(high * 1.03)}" fill="${colorOf(letter)}"/>`;
    }));
    return all;
  }
  switch (t.look) {
    case "": return "";
    case "sand":
    case "box": return `<rect x="${round(-w / 2)}" y="${round(-h / 2)}" width="${round(w)}" height="${round(h)}" rx="${round(Math.min(w, h, least / 5) * 0.22)}" ${fill}/>`;
    case "ring": return `<ellipse rx="${round(w * 0.41)}" ry="${round(h * 0.41)}" fill="none" stroke="${paint(t.color)}" stroke-width="${round(w * 0.16)}"/>`;
    case "triangle": return points([[0, 1], [0.98, -0.98], [-0.98, -0.98]]);
    case "diamond": return points([[0, 1], [1, 0], [0, -1], [-1, 0]]);
    case "star": return points(Array.from({ length: 10 }, (_, i) => { const far = i % 2 ? 0.45 : 0.98, a = i * Math.PI / 5; return [Math.sin(a) * far, Math.cos(a) * far]; }));
    default: return `<ellipse rx="${round(w / 2)}" ry="${round(h / 2)}" ${fill}${t.look === "glow" ? ' opacity="0.3"' : ""}/>`;
  }
}

const hex = n => Math.max(0, Math.min(255, Math.round(n))).toString(16).padStart(2, "0");

// The sides of a solid thing, each a list of places around its middle.
function sides(form, [w, h, d]) {
  const n = form === "box" ? 4 : 10, rings = { box: [[-1, 1], [1, 1]], cone: [[-1, 1], [1, 0.02]], barrel: [[-1, 0.78], [0, 1], [1, 0.78]], ball: [[-1, 0.1], [-0.7, 0.71], [0, 1], [0.7, 0.71], [1, 0.1]] };
  rings.rock = rings.ball;
  const all = (rings[form] ?? [[-1, 1], [1, 1]]).map(([y, part]) => Array.from({ length: n }, (_, i) => {
    const a = (i + 0.5) * 2 * Math.PI / n, far = form === "box" ? Math.SQRT2 : 1;
    return [Math.cos(a) * far * part * w / 2, y * h / 2, Math.sin(a) * far * part * d / 2];
  }));
  return [all[0], all.at(-1), ...all.slice(1).flatMap((ring, r) => ring.map((p, i) => [all[r][i], all[r][(i + 1) % n], ring[(i + 1) % n], p]))];
}

// The world as one sees it, from the back to the front. Half of the smaller side of the screen shows 0.3 metres at a distance of one.
function solids(world, w, h) {
  const [turn, tilt, far, high] = world.look.map(Number), t = turn * Math.PI / 180, u = tilt * Math.PI / 180, [s, c, up, level] = [Math.sin(t), Math.cos(t), Math.sin(u), Math.cos(u)];
  const eye = [s * level * far, up * far + high, -c * level * far], axes = [[c, 0, s], [-s * up, level, c * up], [-s * level, -up, c * level]], part = Math.min(w, h) / 2 / 0.3, dot = (a, b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2], all = [];
  for (const one of world.solids) {
    const [x, y, z, r] = one.turn.map(Number), k = +(one.scale ?? 1), at = one.at.map(Number), color = [1, 3, 5].map(i => parseInt(paint(one.color).slice(i, i + 2), 16));
    for (const side of sides(one.form, one.size.map(Number))) {
      const places = side.map(p => { const a = 2 * (y * p[2] - z * p[1]), b = 2 * (z * p[0] - x * p[2]), e = 2 * (x * p[1] - y * p[0]); return [p[0] + r * a + y * e - z * b, p[1] + r * b + z * a - x * e, p[2] + r * e + x * b - y * a].map((v, i) => v * k + at[i]); });
      const mid = [0, 1, 2].map(i => places.reduce((n, p) => n + p[i], 0) / places.length), [a, b, d] = places, m = [0, 1, 2].map(i => b[i] - a[i]), n = [0, 1, 2].map(i => d[i] - a[i]);
      let out = [m[1] * n[2] - m[2] * n[1], m[2] * n[0] - m[0] * n[2], m[0] * n[1] - m[1] * n[0]];
      const long = Math.hypot(...out) || 1, isIn = dot(out, mid.map((v, i) => v - at[i])) < 0;
      out = out.map(v => (isIn ? -v : v) / long);
      const seen = places.map(p => { const to = p.map((v, i) => v - eye[i]), away = dot(to, axes[2]); return [dot(to, axes[0]) * part / away, -dot(to, axes[1]) * part / away, away]; });
      if (dot(out, mid.map((v, i) => v - eye[i])) > 0 || seen.some(p => p[2] < 0.1)) continue;
      const light = 0.62 + 0.45 * Math.max(0, dot(out, [-0.45, 0.82, -0.37]));
      // What is fixed carries the rest, so it comes first, the lowest at the front.
      all.push([one.fixed ? 1e6 - at[1] : seen.reduce((n, p) => n + p[2], 0) / seen.length, `<polygon fill="#${color.map(v => hex(v * light)).join("")}"${one.kind === "glass" ? ' fill-opacity="0.45"' : ""} points="${seen.map(p => `${round(p[0])},${round(p[1])}`).join(" ")}"/>`]);
    }
  }
  return all.sort((a, b) => b[0] - a[0]).map(one => one[1]).join("\n");
}

export function draw(screen) {
  const w = +screen.width, h = +screen.height, all = [];
  // As Unity sorts them: by layer, then in the order in which they were made.
  for (const t of [...screen.things].sort((a, b) => a.layer - b.layer || a.id - b.id)) {
    const isText = t.look === "", words = t.words ? t.words.split("\n") : [];
    // On a picture a text is as large as there is room. A letter is about half as wide as high.
    const longest = Math.max(1, ...words.map(one => one.length)), size = isText ? t.height : Math.min(t.height * 0.45, t.width * 0.45, t.width * 0.88 / longest / 0.52);
    all.push(`<g transform="translate(${round(t.x)} ${round(-t.y)}) rotate(${round(-(t.angle ?? 0))})" opacity="${+(t.alpha ?? 1)}">${shape(t, screen.pictures[t.look], Math.min(w, h))}`
      + words.map((one, i) => `<text y="${round((i - (words.length - 1) / 2) * size * 1.15 + size * 0.35)}" font-size="${round(size)}" fill="${isText ? paint(t.color) : "#ffffff"}">${safe(one)}</text>`).join("") + "</g>");
  }
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${-w / 2} ${-h / 2} ${w} ${h}" width="${round(w * 6)}" height="${round(h * 6)}" font-family="Arial, Liberation Sans, sans-serif" text-anchor="middle">\n<rect x="${-w / 2}" y="${-h / 2}" width="${w}" height="${h}" fill="${paint(screen.world ? screen.world.sky[1] : screen.back)}"/>\n${screen.world ? solids(screen.world, w, h) + "\n" : ""}${all.join("\n")}\n</svg>\n`;
}
