// The screen of a game as an SVG, from what "look" gives. The shapes and colours are those of the sample Script Games, Thing.cs and StageView.cs.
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
    case "box": return `<rect x="${round(-w / 2)}" y="${round(-h / 2)}" width="${round(w)}" height="${round(h)}" rx="${round(Math.min(w, h, least / 5) * 0.22)}" ${fill}/>`;
    case "ring": return `<ellipse rx="${round(w * 0.41)}" ry="${round(h * 0.41)}" fill="none" stroke="${paint(t.color)}" stroke-width="${round(w * 0.16)}"/>`;
    case "triangle": return points([[0, 1], [0.98, -0.98], [-0.98, -0.98]]);
    case "diamond": return points([[0, 1], [1, 0], [0, -1], [-1, 0]]);
    case "star": return points(Array.from({ length: 10 }, (_, i) => { const far = i % 2 ? 0.45 : 0.98, a = i * Math.PI / 5; return [Math.sin(a) * far, Math.cos(a) * far]; }));
    default: return `<ellipse rx="${round(w / 2)}" ry="${round(h / 2)}" ${fill}${t.look === "glow" ? ' opacity="0.3"' : ""}/>`;
  }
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
  return `<svg xmlns="http://www.w3.org/2000/svg" viewBox="${-w / 2} ${-h / 2} ${w} ${h}" width="${round(w * 6)}" height="${round(h * 6)}" font-family="Arial, Liberation Sans, sans-serif" text-anchor="middle">\n<rect x="${-w / 2}" y="${-h / 2}" width="${w}" height="${h}" fill="${paint(screen.back)}"/>\n${all.join("\n")}\n</svg>\n`;
}
