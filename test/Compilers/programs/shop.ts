// A shop that fails when somebody buys nothing.
class Offer {
  constructor(public price: i32, public count: i32) {}
}

function each(o: Offer): i32 {
  return o.price /
    o.count; // here
}

function pick(list: Offer[], i: i32): Offer {
  return list[i];
}

export function buy(i: i32): i32 {
  const list = [new Offer(6, 2), new Offer(9, 0)];
  return each(pick(list, i));
}
