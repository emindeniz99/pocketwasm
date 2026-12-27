import { price } from "test:tools/host@1.0.0";

export const shop = {
  offers(items) {
    if (items.includes("")) throw "an item without a name";
    return items.map((name) => ({ name, price: price(name) })).filter((x) => x.price !== undefined);
  },
};
