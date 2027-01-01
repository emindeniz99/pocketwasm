import java.nio.file.Path;
import org.graalvm.polyglot.*;
import org.graalvm.polyglot.io.ByteSequence;

class Graal implements Compare.Runtime {
  public Compare.Engine open(Path wasm) throws Exception {
    var context = Context.newBuilder("wasm").option("engine.WarnInterpreterOnly", "false").build();
    System.out.println("GraalWasm runs on: " + context.getEngine().getImplementationName());
    Value instance = context.eval(Source.newBuilder("wasm", wasm.toFile()).build()).newInstance(), exports = instance.getMember("exports");
    exports.invokeMember("_initialize");
    Value room = exports.getMember("room"), ask = exports.getMember("ask"), memory = exports.getMember("memory");
    return question -> {
      int to = room.execute(question.length).asInt();
      for (int i = 0; i < question.length; i++) memory.writeBufferByte(to + i, question[i]);
      int at = ask.execute(question.length).asInt();
      byte[] answer = new byte[memory.readBufferInt(java.nio.ByteOrder.LITTLE_ENDIAN, at)];
      memory.readBuffer(at + 4, answer, 0, answer.length);
      return answer;
    };
  }
}
