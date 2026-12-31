import java.nio.charset.StandardCharsets;
import java.util.List;
import java.util.function.BinaryOperator;
import java.util.function.Function;
import run.endive.runtime.*;
import run.endive.wasm.WasmModule;
import run.endive.wasm.types.FunctionType;
import run.endive.wasm.types.ValType;

/** The whole wrapper for Java. One object is for one thread at a time. game answers what a plugin or a script asks while it runs: a name and its arguments as JSON, and gives JSON. */
final class PocketWasm {
  private final ExportFunction room, ask;
  private final Memory memory;

  /** machine: null for Endive's interpreter, or what its compiler made of the module, once for all objects. */
  PocketWasm(WasmModule module, Function<Instance, Machine> machine, BinaryOperator<String> game) {
    var call = new HostFunction("game", "call", FunctionType.of(List.of(ValType.I32), List.of(ValType.I32)), (instance, a) -> {
      String[] question = said((int) a[0]).split("\n", 2);
      return new long[] {put(game.apply(question[0], question[1]).getBytes(StandardCharsets.UTF_8))};
    });
    var builder = Instance.builder(module).withStart(false).withImportValues(ImportValues.builder().addFunction(call).build());
    var instance = (machine == null ? builder : builder.withMachineFactory(machine)).build();
    memory = instance.memory();
    room = instance.export("room");
    ask = instance.export("ask");
    // Not there in a file that has started already.
    var exports = module.exportSection();
    for (int i = 0; i < exports.exportCount(); i++)
      if (exports.getExport(i).name().equals("_initialize")) instance.export("_initialize").apply();
  }

  private String said(int at) { return memory.readString(at + 4, memory.readInt(at)); }

  private int put(byte[] bytes) {
    memory.write((int) room.apply(bytes.length)[0], bytes);
    return bytes.length;
  }

  /** question: the bytes of a line of JSON and of the file behind it. */
  String ask(byte[] question) { return said((int) ask.apply(put(question))[0]); }

  int megabytes() { return memory.pages() >> 4; }
}
