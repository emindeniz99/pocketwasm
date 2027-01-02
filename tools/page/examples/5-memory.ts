// Too much memory
// A script gets 64 MB here. The next piece is an error,
// and the memory of the game is safe.
const pieces: Uint8Array[] = []
while (true) {
  pieces.push(new Uint8Array(16 * 1024 * 1024))
  console.log(`${pieces.length * 16} MB`)
}
