// words.js in Go, for Go itself and for TinyGo.
package main

import (
	"fmt"
	"sort"
	"strconv"
)

func number(text string) int {
	n, err := strconv.Atoi(text)
	if err != nil {
		panic("no number: " + text)
	}
	return n
}

func main() {
	counts := map[string]int{}
	x := int64(1)
	for i := 0; i < 20000; i++ {
		x = x * 16807 % 2147483647
		counts["w"+strconv.Itoa(int(x%500))]++
	}
	words := make([]string, 0, len(counts))
	for word := range counts {
		words = append(words, word)
	}
	sort.Slice(words, func(i, j int) bool {
		a, b := words[i], words[j]
		if counts[a] != counts[b] {
			return counts[a] > counts[b]
		}
		return a < b
	})
	for _, word := range words[:3] {
		fmt.Println(word, counts[word])
	}
	hash := 0
	for _, word := range words {
		hash = (hash*31 + counts[word]*len(word)) % 1000003
	}
	fmt.Printf("%d words, hash %d\n", len(words), hash)
	func() {
		defer func() { fmt.Println(recover()) }()
		fmt.Println(number("12") + number("30"))
		fmt.Println(number("12x"))
	}()
	fmt.Println("Grüße ✓")
}
