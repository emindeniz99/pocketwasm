// A script that saves as a game would, for qjs --std (quickjs-ng 0.19.0, qjs-wasi.wasm): see by-hand.sh.
const { std, os } = globalThis;
for (let i = 0; i < 300; i++) {
  const text = JSON.stringify({ i, items: Array.from({ length: i * 7 }, (_, k) => "é" + k) });
  const f = std.open("save.new", "w"); f.puts(text); f.flush(); f.close();
  if (os.rename("save.new", "save.json") !== 0) throw Error("rename");
  const g = std.open("log.txt", "a"); g.puts("line " + i + "\n"); g.close();
  if (std.loadFile("save.json") !== text) throw Error("other bytes at " + i);
}
const lines = std.loadFile("log.txt").split("\n").length - 1;
const f = std.open("sparse", "w+"); f.seek(100000, std.SEEK_SET); f.puts("end"); f.seek(0, std.SEEK_SET); const first = f.getByte(); f.close();
print(lines, first, JSON.stringify(os.readdir(".")));
