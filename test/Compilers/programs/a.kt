class Node(val key: Int, var left: Node? = null, var right: Node? = null)
fun insert(n: Node?, key: Int): Node { if (n == null) return Node(key); if (key < n.key) n.left = insert(n.left, key) else n.right = insert(n.right, key); return n }
fun sum(n: Node?): Int = if (n == null) 0 else n.key + sum(n.left) + sum(n.right)

@OptIn(kotlin.wasm.ExperimentalWasmInterop::class)
@WasmExport fun tree(n: Int): Int { var root: Node? = null; var x = 12345; for (i in 0 until n) { x = (x * 1103515245 + 12345) and 0x7fffffff; root = insert(root, x % 100000) }; return sum(root) }
@OptIn(kotlin.wasm.ExperimentalWasmInterop::class)
@WasmExport fun texts(n: Int): Int { val m = HashMap<String, Int>(); for (i in 0 until n) { val k = "item" + (i % 97); m[k] = (m[k] ?: 0) + k.length }; return m.entries.sortedBy { it.key }.sumOf { it.value * it.key.last().code } }
@OptIn(kotlin.wasm.ExperimentalWasmInterop::class)
@WasmExport fun lists(n: Int): Int = (1..n).map { it * 2 }.filter { it % 3 == 0 }.groupBy { it % 10 }.values.sumOf { it.size * it.first() } + (try { listOf(1)[n] } catch (e: IndexOutOfBoundsException) { 7 })
fun main() { println("hello from Kotlin " + listOf(3, 1, 2).sorted()) }
