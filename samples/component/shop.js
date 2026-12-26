// The same plugin in JavaScript, without the news.
import { log, price } from 'game:shop/host@1.0.0';

export const shop = {
  offers(level) {
    log(`offers for level ${level}`);
    return [
      { name: 'sword', price: price('sword') ?? 10 * level, tags: ['sharp', 'new'] },
      { name: 'bread', price: price('bread') ?? 1, tags: [] },
    ];
  },
  buy(name, gold) {
    const its = price(name);
    if (its === undefined) return { tag: 'refused', val: `no ${name} here` };
    return its > gold ? { tag: 'refused', val: 'too little gold' } : { tag: 'sold', val: gold - its };
  },
};
