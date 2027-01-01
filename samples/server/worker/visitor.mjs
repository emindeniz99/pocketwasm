/** Whom a request counts for. Who has IPv6 has 2^64 addresses at home, and may ask from another one each time. The first half is the same in all of them: that one counts. */
export function visitor(address) {
  // IPv4, also written as IPv6.
  if (!address.includes(':') || address.includes('.')) return address.slice(address.lastIndexOf(':') + 1)
  // Of eight parts, :: stands for all that are 0.
  const [before, after] = address.toLowerCase().split('::').map(half => half.split(':').filter(Boolean))
  return [...before, ...after ? Array(Math.max(0, 8 - before.length - after.length)).fill('0') : [], ...after ?? []].slice(0, 4).map(part => part.replace(/^0+(?=.)/, '')).join(':')
}
