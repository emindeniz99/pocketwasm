// words.js in Java, for TeaVM.
import java.util.*;

public class Words {
    static int number(String text) {
        if (!text.matches("[0-9]+")) throw new IllegalArgumentException("no number: " + text);
        return Integer.parseInt(text);
    }

    public static void main(String[] args) {
        Map<String, Integer> counts = new HashMap<>();
        long x = 1;
        for (int i = 0; i < 20000; i++) {
            x = x * 16807 % 2147483647;
            counts.merge("w" + x % 500, 1, Integer::sum);
        }
        List<Map.Entry<String, Integer>> all = new ArrayList<>(counts.entrySet());
        all.sort((a, b) -> !a.getValue().equals(b.getValue()) ? b.getValue() - a.getValue() : a.getKey().compareTo(b.getKey()));
        for (Map.Entry<String, Integer> e : all.subList(0, 3)) System.out.println(e.getKey() + " " + e.getValue());
        int hash = 0;
        for (Map.Entry<String, Integer> e : all) hash = (hash * 31 + e.getValue() * e.getKey().length()) % 1000003;
        System.out.println(all.size() + " words, hash " + hash);
        try {
            System.out.println(number("12") + number("30"));
            System.out.println(number("12x"));
        } catch (IllegalArgumentException e) {
            System.out.println(e.getMessage());
        }
        System.out.println("Grüße ✓");
    }
}
