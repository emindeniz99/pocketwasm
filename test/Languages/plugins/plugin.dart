import 'dart:math';

// A number of Dart has 64 bits: l in the types of C#.
@pragma('wasm:import', 'game.luck')
external int luck(int most);

@pragma('wasm:export', 'damage')
int damage(int attack, int armor) {
  final hits = [for (var i = 0; i < 3; i++) max(1, attack - armor + luck(6))];
  print('Treffer: ${hits.join(', ')}');
  return hits.reduce((a, b) => a + b);
}

void main() {}
