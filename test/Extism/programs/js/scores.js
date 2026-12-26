// The plugin of ../rust/src/lib.rs in JavaScript.
const { player } = Host.getFunctions();

function greet() {
  const name = Host.inputString();
  console.log("greet " + name);
  const answer = Memory.find(player(Memory.fromString(name).offset)).readString();
  Host.outputString((Config.get("greeting") || "Hello") + ", " + answer + "!");
}

function add() {
  const sum = Number(Var.getString("sum") || 0) + Number(Host.inputString());
  Var.set("sum", String(sum));
  Host.outputString(String(sum));
}

function fail() {
  throw new Error("no number: " + Host.inputString());
}

function words() {
  const counts = new Map();
  for (const word of Host.inputString().split(" ")) counts.set(word, (counts.get(word) || 0) + 1);
  const all = [...counts].sort((a, b) => b[1] - a[1] || (a[0] < b[0] ? -1 : 1));
  Host.outputString(all.map(([word, count]) => word + " " + count).join("\n"));
}

module.exports = { greet, add, fail, words };
