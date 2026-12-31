using UnityEngine;

namespace PocketWasm.Samples
{
    /// <summary>Add it to an empty object and press Play: the Console shows an offer for three players. JavaScript chooses it (offer.js.txt), which JZ compiled to WebAssembly.</summary>
    public sealed class OfferSample : MonoBehaviour
    {
        static readonly string[] names =
        {
            "a handful of gems",
            "a bag of gems",
            "a chest of gems",
            "the welcome back",
        };

        void Start()
        {
            // For a module that comes from your server: Source = WasmSource.Url, Place = the address, and PublicKey, so that nobody else can change the prices.
            WasmBehaviour.Create(gameObject, Resources.Load<WasmFile>("offer")).Started += shop =>
            {
                Show(shop, "A beginner", 1, 200, 0);
                Show(shop, "Somebody who was away for nine days", 6, 500, 9);
                Show(shop, "Somebody without gold", 20, 5, 0);
            };
        }

        // The numbers of JavaScript are doubles.
        static void Show(WasmBehaviour shop, string who, double level, double gold, double days)
        {
            long offer = shop.Call("choose", Bits.Of(level), Bits.Of(gold), Bits.Of(days));
            int number = (int)Bits.Double(offer);
            Debug.Log(
                who
                    + ": "
                    + (
                        number < 0
                            ? "no offer"
                            : names[number] + " for " + Bits.Double(shop.Call("price", offer, Bits.Of(days))) + " gold"
                    )
            );
        }
    }
}
