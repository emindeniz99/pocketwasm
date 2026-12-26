// words.js in Dart.
int number(String text) => int.tryParse(text) ?? (throw ArgumentError('no number: $text'));

void main() {
  final counts = <String, int>{};
  var x = 1;
  for (var i = 0; i < 20000; i++) {
    x = x * 16807 % 2147483647;
    counts.update('w${x % 500}', (n) => n + 1, ifAbsent: () => 1);
  }
  final all = counts.entries.toList()
    ..sort((a, b) => a.value != b.value ? b.value - a.value : a.key.compareTo(b.key));
  for (final e in all.take(3)) print('${e.key} ${e.value}');
  final hash = all.fold(0, (h, e) => (h * 31 + e.value * e.key.length) % 1000003);
  print('${all.length} words, hash $hash');
  try {
    print(number('12') + number('30'));
    print(number('12x'));
  } on ArgumentError catch (e) {
    print(e.message);
  }
  print('Grüße ✓');
}
