import java.util.jar.JarFile;
import org.objectweb.asm.*;
import org.objectweb.asm.commons.CodeSizeEvaluator;

/** Methods JAR: whether the JVM compiles each method that Maven made of engine.wasm. It leaves those of 8,000 bytes and more to its interpreter without a word, and then a script takes ten times as long. One may be longer: a copy of 8 KB, written out, that Endive does not cut and that runs seldom. */
class Methods {
  static int count;
  static final java.util.List<String> longer = new java.util.ArrayList<>();

  public static void main(String[] a) throws Exception {
    try (var jar = new JarFile(a[0])) {
      for (var file : java.util.Collections.list(jar.entries())) {
        if (!file.getName().startsWith("pocketwasm/EngineMachine")) continue;
        new ClassReader(jar.getInputStream(file)).accept(new ClassVisitor(Opcodes.ASM9) {
          @Override public MethodVisitor visitMethod(int access, String method, String type, String signature, String[] exceptions) {
            return new CodeSizeEvaluator(null) {
              @Override public void visitEnd() { count++; if (getMinSize() >= 8000) longer.add(method + " " + getMinSize()); }
            };
          }
        }, 0);
      }
    }
    System.out.println(count + " methods, and those of 8,000 bytes and more are " + longer);
    System.exit(count > 1000 && longer.size() < 2 ? 0 : 1);
  }
}
