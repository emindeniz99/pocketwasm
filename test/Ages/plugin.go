// The same as rust/src/lib.rs in Go: wit-bindgen makes the package guest_game_game from game.wit.
package main

import (
	"fmt"
	game "wit_component/guest_game_game"
)

//go:wasmexport play
func play() {
	if game.HasGift() {
		game.Gift(5)
	}
	game.Log(fmt.Sprintf("%d gold", game.Gold()))
	ada := game.Find("Ada")
	defer ada.Drop()
	if game.HeroHasFly() {
		game.Log(fmt.Sprintf("Ada flies to %d", ada.Fly(3)))
	} else {
		game.Log("Ada walks")
	}
	if game.HasBoss() {
		boss := game.Boss()
		defer boss.Drop()
		game.Log(fmt.Sprintf("%s has %d left", boss.Name(), boss.Hit(7)))
	} else {
		game.Log("no boss")
	}
	if game.HasOffersWithPictures() {
		for _, one := range game.OffersWithPictures() {
			game.Log(fmt.Sprintf("%s at %d with %s", one.Name, one.Price, one.Picture))
		}
	} else {
		for _, one := range game.Offers() {
			game.Log(fmt.Sprintf("%s at %d", one.Name, one.Price))
		}
	}
	if game.HasSell() {
		for _, thing := range []string{"sword", "hat"} {
			if sold := game.Sell(thing); sold.IsOk() {
				game.Log(sold.Ok())
			} else {
				game.Log(sold.Err())
			}
		}
	} else {
		game.Log("no market")
	}
	if game.HasDice() {
		game.Log(fmt.Sprintf("the dice say %d", game.Dice("roll")))
	} else {
		game.Log("no dice")
	}
	game.Log(fmt.Sprintf("%s has %d gold", ada.Name(), game.Gold()))
}

//go:wasmexport careless
func careless() { game.Gift(1) }
