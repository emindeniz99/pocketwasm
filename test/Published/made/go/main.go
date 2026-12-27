package main

import (
	"made/gen/test/tools/host"
	"made/gen/test/tools/shop"

	"go.bytecodealliance.org/cm"
)

func init() {
	shop.Exports.Offers = func(items cm.List[string]) (r cm.Result[cm.List[shop.Offer], cm.List[shop.Offer], string]) {
		var offers []shop.Offer
		for _, name := range items.Slice() {
			if name == "" {
				r.SetErr("an item without a name")
				return
			}
			price := host.Price(name)
			if price := price.Some(); price != nil {
				offers = append(offers, shop.Offer{Name: name, Price: *price})
			}
		}
		r.SetOK(cm.ToList(offers))
		return
	}
}

func main() {}
