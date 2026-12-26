import java.util.ArrayList;
import java.util.List;
import org.teavm.interop.Export;
import org.teavm.interop.Import;

public class Plugin {
    @Import(module = "game", name = "luck")
    static native int luck(int most);

    @Export(name = "damage")
    public static int damage(int attack, int armor) {
        List<String> hits = new ArrayList<>();
        int all = 0;
        for (int i = 0; i < 3; i++) {
            int hit = Math.max(1, attack - armor + luck(6));
            hits.add("" + hit);
            all += hit;
        }
        System.out.println("Treffer: " + String.join(", ", hits));
        return all;
    }

    public static void main(String[] args) {}
}
