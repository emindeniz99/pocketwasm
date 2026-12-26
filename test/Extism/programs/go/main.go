// The plugin of ../rust/src/lib.rs in Go.
package main

import (
	"fmt"
	"sort"
	"strconv"
	"strings"

	"github.com/extism/go-pdk"
)

//go:wasmimport extism:host/user player
func player(name uint64) uint64

//go:wasmexport greet
func greet() int32 {
	name := pdk.InputString()
	pdk.Log(pdk.LogInfo, "greet "+name)
	word, found := pdk.GetConfig("greeting")
	if !found {
		word = "Hello"
	}
	memory := pdk.AllocateString(name)
	defer memory.Free()
	answer := pdk.FindMemory(player(memory.Offset()))
	pdk.OutputString(word + ", " + string(answer.ReadBytes()) + "!")
	return 0
}

//go:wasmexport add
func add() int32 {
	points, err := strconv.Atoi(pdk.InputString())
	if err != nil {
		pdk.SetError(err)
		return 1
	}
	sum, _ := strconv.Atoi(string(pdk.GetVar("sum")))
	text := strconv.Itoa(sum + points)
	pdk.SetVar("sum", []byte(text))
	pdk.OutputString(text)
	return 0
}

//go:wasmexport fail
func fail() int32 {
	pdk.SetErrorString("no number: " + pdk.InputString())
	return 3
}

//go:wasmexport words
func words() int32 {
	counts := map[string]int{}
	for _, word := range strings.Split(pdk.InputString(), " ") {
		counts[word]++
	}
	all := make([]string, 0, len(counts))
	for word := range counts {
		all = append(all, word)
	}
	sort.Slice(all, func(i, j int) bool {
		if counts[all[i]] != counts[all[j]] {
			return counts[all[i]] > counts[all[j]]
		}
		return all[i] < all[j]
	})
	for i, word := range all {
		all[i] = fmt.Sprintf("%s %d", word, counts[word])
	}
	pdk.OutputString(strings.Join(all, "\n"))
	return 0
}

func main() {}
