import java.nio.file.Path;
import java.util.function.Function;
import run.endive.runtime.*;
import run.endive.wasm.*;

/** With the classes that endive.sh made ahead, pocketwasm.Engine. */
class Endive implements Compare.Runtime {
  public Compare.Engine open(Path wasm) throws Exception {
    var made = (CompiledModule) Class.forName("pocketwasm.Engine").getConstructor().newInstance();
    var instance = Instance.builder(made.wasmModule()).withMachineFactory(made.machineFactory()).withStart(false).build();
    instance.export("_initialize").apply();
    ExportFunction room = instance.export("room"), ask = instance.export("ask");
    Memory memory = instance.memory();
    return question -> {
      memory.write((int) room.apply(question.length)[0], question);
      int at = (int) ask.apply(question.length)[0];
      return memory.readBytes(at + 4, memory.readInt(at));
    };
  }
}
