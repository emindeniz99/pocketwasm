using ToolWorld.wit.Imports.test.tools.v1_0_0;

namespace ToolWorld.wit.Exports.test.tools.v1_0_0;

public class ShopExportsImpl : IShopExports
{
    public static List<IShopExports.Offer> Offers(List<string> items)
    {
        if (items.Contains(""))
            throw new WitException<string>("an item without a name", 0);
        var r = new List<IShopExports.Offer>();
        foreach (string name in items)
            if (IHostImports.Price(name) is uint price)
                r.Add(new IShopExports.Offer(name, price));
        return r;
    }
}
