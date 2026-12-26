import 'dart:async';
import 'dart:convert';
import 'dart:math';
Future<int> slow(int n) async { await Future.delayed(Duration(milliseconds: 5)); if (n == 3) throw StateError('three'); return n * 2; }
void main() async {
  print([1.0, 0.1, -0.0, 1e21, 1.5e-7, 123456789012.5, double.nan, double.infinity, 1 / 3, 5e-324, 1.7976931348623157e308]);
  print('${3.14159.toStringAsFixed(2)} ${2.5.toStringAsFixed(0)} ${1234.5678.toStringAsPrecision(3)} ${0.00001234.toStringAsPrecision(2)} ${1234.5.toStringAsExponential()} ${1234.5.toStringAsExponential(1)} ${255.toRadixString(16)} ${(-255).toRadixString(2)}');
  print('${double.parse(' 1.5e3 ')} ${double.tryParse('x')} ${double.tryParse('1e')} ${double.parse('-Infinity')} ${double.parse('1e400')} ${double.tryParse('-2.5e999')} ${double.tryParse('1e4e4')} ${double.tryParse('.')} ${double.tryParse('1.2.3e999')}');
  print('${'Hello'.toUpperCase()} ${'a-b-c'.replaceAll('-', '+')} ${'abc'.replaceAll('', '.')} ${'a,b,c'.split(',')} ${'banana'.lastIndexOf('an')} ${'ab' * 3} ${'  x '.trim()}| ${'grüße 🎮'.length} ${'🎮'.runes.first} ${'abcdef'.replaceRange(1, 3, 'X')}');
  print(jsonEncode({'a': [1, 2.5, true, null, 'q"\n🎮'], 'b': {}})); print(jsonDecode('{"x":[1,2,{"y":"z\\u00e9"}]}'));
  print('${pow(2, 10)} ${sqrt(2)} ${sin(1).toStringAsFixed(6)} ${atan2(1, 2).toStringAsFixed(6)}');
  final b = StringBuffer('a'); b.write(1); b.writeCharCode(0x1F3AE); b.writeAll([1, 2], ','); print('$b ${b.length}');
  scheduleMicrotask(() => print('micro')); print('first');
  print(await Future.wait([slow(1), slow(2)])); try { await slow(3); } on StateError catch (e) { print('caught ${e.message}'); }
  var n = 0; Timer.periodic(Duration(milliseconds: 1), (t) { if (++n == 3) { t.cancel(); print('ticks $n'); } });
}
