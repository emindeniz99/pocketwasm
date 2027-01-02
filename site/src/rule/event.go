package export_guest_event_event

import (
	"strconv"
	garden "wit_component/guest_garden_garden"
	windows "wit_component/guest_windows_windows"
)

var price int32

func OnEvent() {
	// Few coins? Pay less.
	price = 120
	if garden.Coins() < 1000 {
		price = 60
	}
	offer := windows.Open("offer", false)
	windows.Fill(offer,
		[]string{"title", "picture", "count", "text", "time", "buy"},
		[]string{"Spring flowers", "tulip", "×3", "3 tulips for you", "Today", strconv.Itoa(int(price))})
}

func OnWindow(window int32, part string) {
	if part == "buy" && garden.Pay(price) {
		garden.Give("tulip", 3)
	}
}
