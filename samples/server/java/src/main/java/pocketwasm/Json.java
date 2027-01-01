package pocketwasm;

import java.lang.reflect.Array;
import java.math.BigDecimal;
import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/** The little JSON that PocketWasm.java needs, so that it wants no library for it. It reads what the engine wrote, and is no parser for what strangers send. */
final class Json {
  private final String text;
  private int at;

  private Json(String text) { this.text = text; }

  @SuppressWarnings("unchecked")
  static Map<String, Object> object(String text) { return (Map<String, Object>) new Json(text).value(); }

  @SuppressWarnings("unchecked")
  static List<Object> list(String text) { return (List<Object>) new Json(text).value(); }

  // A whole number becomes a Long, one with a point or an exponent a Double.
  private Object value() {
    char c = text.charAt(at);
    if (c == '"') return string();
    if (c == '{') {
      var all = new LinkedHashMap<String, Object>();
      for (at++; text.charAt(at) != '}'; ) {
        if (text.charAt(at) == ',') at++;
        String name = string();
        at++;
        all.put(name, value());
      }
      at++;
      return all;
    }
    if (c == '[') {
      var all = new ArrayList<>();
      for (at++; text.charAt(at) != ']'; ) {
        if (text.charAt(at) == ',') at++;
        all.add(value());
      }
      at++;
      return all;
    }
    int from = at;
    while (at < text.length() && ",]}".indexOf(text.charAt(at)) < 0) at++;
    String word = text.substring(from, at);
    switch (word) {
      case "null": return null;
      case "true": return true;
      case "false": return false;
      case "-0": return -0.0;
      default:
        try {
          return Long.valueOf(word);
        } catch (NumberFormatException e) {
          return Double.valueOf(word);
        }
    }
  }

  private String string() {
    var s = new StringBuilder();
    for (at++; ; at++) {
      char c = text.charAt(at);
      if (c == '"') break;
      if (c == '\\') {
        c = text.charAt(++at);
        int special = "bfnrt".indexOf(c);
        if (special >= 0) c = "\b\f\n\r\t".charAt(special);
        else if (c == 'u') {
          c = (char) Integer.parseInt(text.substring(at + 1, at + 5), 16);
          at += 4;
        }
      }
      s.append(c);
    }
    at++;
    return s.toString();
  }

  static String write(Object value) {
    var s = new StringBuilder();
    write(value, s, 0);
    return s.toString();
  }

  private static void write(Object value, StringBuilder s, int deep) {
    if (deep > 50) throw new IllegalArgumentException("a value for a script is more than 50 deep in itself");
    if (value == null || value instanceof Boolean || value instanceof Integer || value instanceof Long || value instanceof Short || value instanceof Byte) s.append(value);
    else if (value instanceof Double || value instanceof Float) {
      double number = ((Number) value).doubleValue();
      if (Double.isNaN(number) || Double.isInfinite(number)) throw new IllegalArgumentException(number + " has no JSON, so a script cannot get it");
      s.append(value);
    } else if (value instanceof BigDecimal) s.append(((BigDecimal) value).toPlainString());
    else if (value instanceof String) {
      s.append('"');
      for (char c : ((String) value).toCharArray())
        if (c == '"' || c == '\\') s.append('\\').append(c);
        else if (c < ' ') s.append(String.format("\\u%04x", (int) c));
        else s.append(c);
      s.append('"');
    } else if (value instanceof Map) {
      String between = "{";
      for (Map.Entry<?, ?> one : ((Map<?, ?>) value).entrySet()) {
        s.append(between);
        write((String) one.getKey(), s, deep);
        s.append(':');
        write(one.getValue(), s, deep + 1);
        between = ",";
      }
      s.append(between.equals("{") ? "{}" : "}");
    } else if (value instanceof Iterable) {
      String between = "[";
      for (Object one : (Iterable<?>) value) {
        s.append(between);
        write(one, s, deep + 1);
        between = ",";
      }
      s.append(between.equals("[") ? "[]" : "]");
    } else if (value.getClass().isArray()) {
      var all = new ArrayList<>();
      for (int i = 0; i < Array.getLength(value); i++) all.add(Array.get(value, i));
      write(all, s, deep);
    } else throw new IllegalArgumentException("a script cannot get a " + value.getClass().getName() + ": give a number, a text, a list or a Map");
  }
}
