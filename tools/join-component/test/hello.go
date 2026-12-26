// A program for test/run.sh: it writes a file and reads it again.
package main

import (
	"fmt"
	"os"
	"strings"
)

func main() {
	if err := os.WriteFile("/words.txt", []byte("written and read"), 0o644); err != nil {
		panic(err)
	}
	text, err := os.ReadFile("/words.txt")
	if err != nil {
		panic(err)
	}
	fmt.Println("go says", strings.Join([]string{"hello", "world"}, " ")+":", string(text))
}
