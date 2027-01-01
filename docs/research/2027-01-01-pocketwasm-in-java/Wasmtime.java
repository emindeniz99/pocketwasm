import ai.tegmentum.wasmtime4j.*;
import ai.tegmentum.wasmtime4j.factory.WasmRuntimeFactory;
import java.nio.*;
import java.nio.file.*;

class Wasmtime implements Compare.Runtime {
  public Compare.Engine open(Path wasm) throws Exception {
    var runtime = WasmRuntimeFactory.create(RuntimeType.JNI);
    var engine = runtime.createEngine();
    var module = engine.compileModule(Files.readAllBytes(wasm));
    var instance = module.instantiate(engine.createStore());
    instance.callFunction("_initialize");
    WasmFunction room = instance.getFunction("room").get(), ask = instance.getFunction("ask").get();
    return question -> {
      int to = room.callI32ToI32(question.length);
      WasmMemory memory = instance.getMemory("memory").get();
      memory.writeBytes(to, question, 0, question.length);
      int at = ask.callI32ToI32(question.length);
      memory = instance.getMemory("memory").get();
      byte[] four = new byte[4];
      memory.readBytes(at, four, 0, 4);
      byte[] answer = new byte[ByteBuffer.wrap(four).order(ByteOrder.LITTLE_ENDIAN).getInt()];
      memory.readBytes(at + 4, answer, 0, answer.length);
      return answer;
    };
  }
}
