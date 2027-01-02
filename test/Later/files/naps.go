// A plugin of a later day, in ordinary Go: it sleeps, and two of its goroutines too. It knows nothing of the game.
package main

import (
	"fmt"
	"time"
)

func main() {
	begin := time.Now()
	fmt.Println("good night")
	done := make(chan string)
	go func() { time.Sleep(120 * time.Millisecond); done <- "second" }()
	go func() { time.Sleep(60 * time.Millisecond); done <- "first" }()
	fmt.Println(<-done, <-done)
	time.Sleep(100 * time.Millisecond)
	slept := time.Since(begin)
	fmt.Println("good morning", slept > 215*time.Millisecond && slept < 10*time.Second)
}
