import run.endive.compiler.MachineFactoryCompiler;
import run.endive.runtime.*;
import run.endive.wasm.Parser;
import run.endive.wasm.types.*;
import java.io.File;
import java.util.List;
class Server {
  static double best(Runnable r) { double b = 1e9; long t0 = System.nanoTime(); for (int i = 0; i < 60 && (i < 3 || System.nanoTime() - t0 < 2_000_000_000L); i++) { long t = System.nanoTime(); r.run(); b = Math.min(b, (System.nanoTime() - t) / 1e6); } return b; }
  public static void main(String[] a) {
    var say = new HostFunction("game", "say", FunctionType.of(List.of(ValType.I32, ValType.I32), List.of(ValType.I32)),
      (instance, args) -> { System.out.println("  the plugin says: " + instance.memory().readString((int) args[0], (int) args[1])); return new long[] {0}; });
    var plugin = Instance.builder(Parser.parse(new File(a[0]))).withImportValues(ImportValues.builder().addFunction(say).build()).build();
    System.out.println("  add(2, 3) = " + plugin.export("add").apply(2, 3)[0]);
    try { plugin.export("div").apply(1, 0); } catch (Exception e) { System.out.println("  div(1, 0): " + e.getMessage()); }
    for (String n : new String[] {"fib", "objects", "loop"}) for (boolean fast : new boolean[] {false, true}) {
      var m = Parser.parse(new File(a[1] + "/jz-" + n + ".wasm")); var iv = ImportValues.builder();
      for (int i = 0; i < m.importSection().importCount(); i++) { var im = m.importSection().getImport(i); System.out.println("  wants " + im.module() + "." + im.name()); }
      var b = Instance.builder(m); if (fast) b.withMachineFactory(MachineFactoryCompiler::compile); var x = b.build(); long[] r = new long[1];
      double ms = best(() -> r[0] = x.export("run").apply()[0]); System.out.printf("  %-8s %-11s %.1f ms, result %.0f%n", n, fast ? "compiled" : "interpreted", ms, Double.longBitsToDouble(r[0]));
    } } }
