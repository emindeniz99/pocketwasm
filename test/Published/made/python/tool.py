from componentize_py_types import Err
from wit.exports.test.tools_v1 import shop
from wit.imports.test.tools_v1 import host


@shop.guest
class Shop:
    def offers(self, items):
        if "" in items:
            raise Err("an item without a name")
        return [shop.Offer(name, price) for name in items if (price := host.price(name)) is not None]
