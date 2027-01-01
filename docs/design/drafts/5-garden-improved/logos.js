// The logos 5 to 8, each on 64 by 64. mark(number, size, { one: '#33251b' }) makes one of a single colour; `hole` is the colour behind it.
const BLUE = '#2f6fe0', NIGHT = '#6f9dff', LEAF = '#2e9e4f', FACE = '#58c05a', GOLD = '#ffc94d', INK = '#22301f';
const pocket = (r, y, c, top = y) => `<path fill="${c}" d="M5 ${top}H${32 - r}A${r} ${r} 0 0 0 ${32 + r} ${top}H59V41A20 20 0 0 1 39 61H25A20 20 0 0 1 5 41z"/>`;
const eye = (x, y, w, h, c) => `<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${w / 2}" fill="${c}"/>`;
const body = {
  5: (o, blue, hole) => `<path fill="${o || LEAF}" d="M31 15C30.5 6 23 1 11.5 1.2 12 11 20 16.5 31 15z"/><path fill="${o || LEAF}" d="M33 15C33.5 6 41 1 52.5 1.2 52 11 44 16.5 33 15z"/><path fill="${o || FACE}" d="M10 ${o ? 34 : 44}V35.5a22 22 0 0 1 44 0V${o ? 34 : 44}${o ? 'C42 41 22 41 10 34' : ''}z"/>${eye(20, 23, 8, 11, o ? hole : INK)}${eye(36, 23, 8, 11, o ? hole : INK)}<path fill="${o || blue}" d="${o ? 'M4 37' : 'M4 34'}C15 45 49 45 60 ${o ? 37 : 34}V42A20 20 0 0 1 40 62H24A20 20 0 0 1 4 42z"/>`,
  6: (o, blue) => `<path fill="${o || LEAF}" d="M26.7 22h10.6V46H26.7z"/><path fill="${o || LEAF}" d="M31 25C31 11 22.5 2 8 2.4 8.500 17 18 26.500 31 25z"/><path fill="${o || LEAF}" d="M33 25C33 11 41.500 2 56 2.400 55.500 17 46 26.500 33 25z"/>${pocket(17, 27, o || blue)}`,
  7: (o, blue) => `<rect fill="${o || GOLD}" x="21.200" y="4.200" width="21.600" height="21.600" rx="4.200" transform="rotate(-12 32 15)"/>${pocket(16, 25, o || blue)}`,
  8: (o, blue, hole) => `<g transform="rotate(-9 32 22)"><rect fill="${o || GOLD}" x="15" y="4" width="34" height="38" rx="7"/>${eye(21.500, 14, 7, 11, o ? hole : INK)}${eye(35.500, 14, 7, 11, o ? hole : INK)}</g>${o ? `<path fill="none" stroke="${hole}" stroke-width="6" d="M4 31C15 42 49 42 60 31"/>` : ''}<path fill="${o || blue}" d="M4 ${o ? 33 : 31}C15 ${o ? 44 : 42} 49 ${o ? 44 : 42} 60 ${o ? 33 : 31}V41A20 20 0 0 1 40 61H24A20 20 0 0 1 4 41z"/>`,
};
const mark = (n, s, { one = '', hole = '#fff', dark = false } = {}) => `<svg xmlns="http://www.w3.org/2000/svg" width="${s}" height="${s}" viewBox="0 0 64 64" aria-hidden="true">${body[n](one, dark ? NIGHT : BLUE, hole)}</svg>`;
module.exports = { mark };
