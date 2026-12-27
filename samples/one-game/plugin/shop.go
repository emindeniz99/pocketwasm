// The same as src/lib.rs in Go. wit-bindgen makes the package guest_game_game from game.wit.
package main

import (
	"fmt"
	game "wit_component/guest_game_game"
)

//go:wasmexport shop
func shop() {
	rarities := []string{"common", "rare", "epic"}
	for _, offer := range game.Offers() {
		if paid := game.Pay(offer.Price); paid.IsOk() {
			game.Log(fmt.Sprintf("bought %s (%s), %d gold left", offer.Name, rarities[offer.Rarity], game.Gold()))
		} else {
			game.Log(fmt.Sprintf("no %s: %s", offer.Name, paid.Err()))
		}
	}
	hero := game.Find("Ada").Some()
	defer hero.Drop()
	// The plugin stands still here until the player has answered.
	button := game.Ask(fmt.Sprintf("%s has %d points. Heal?", hero.Name(), hero.Hp()), []string{"yes", "no"})
	if button.IsSome() && button.Some() == 0 {
		game.Log(fmt.Sprintf("%s has %d points now", hero.Name(), hero.Heal(50)))
	}
}
