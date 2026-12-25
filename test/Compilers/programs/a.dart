class Node { final int key; Node? left, right; Node(this.key); }
Node insert(Node? n, int key) { if (n == null) return Node(key); if (key < n.key) { n.left = insert(n.left, key); } else { n.right = insert(n.right, key); } return n; }
int sum(Node? n) => n == null ? 0 : n.key + sum(n.left) + sum(n.right);
int tree(int n) { Node? root; var x = 12345; for (var i = 0; i < n; i++) { x = (x * 1103515245 + 12345) & 0x7fffffff; root = insert(root, x % 100000); } return sum(root); }
int texts(int n) { final m = <String, int>{}; for (var i = 0; i < n; i++) { final k = 'item${i % 97}'; m[k] = (m[k] ?? 0) + k.length; } var s = 0; for (final k in m.keys.toList()..sort()) { s += m[k]! * k.codeUnitAt(k.length - 1); } return s; }
int lists(int n) { final g = <int, List<int>>{}; for (final x in List.generate(n, (i) => (i + 1) * 2).where((x) => x % 3 == 0)) { (g[x % 10] ??= []).add(x); } var s = 0; for (final v in g.values) { s += v.length * v.first; } try { s += [1][n]; } catch (e) { s += 7; } return s; }
void main() { print('${tree(20000)} ${texts(20000)} ${lists(20000)}'); }
