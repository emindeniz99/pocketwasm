// addresses.sh runs it: the server of each address as Java reads it.
import java.net.URL;
import java.nio.file.*;

class Addresses {
    @SuppressWarnings("deprecation")
    public static void main(String[] a) throws Exception {
        var r = new StringBuilder();
        for (String line : Files.readAllLines(Path.of(a[0]))) {
            try {
                var u = new URL(line.substring(0, line.lastIndexOf(' ')));
                r.append(u.getUserInfo() != null ? "a user" : u.getHost() + " " + (u.getPort() < 0 ? u.getDefaultPort() : u.getPort()));
            } catch (java.net.MalformedURLException e) {
                r.append("refused");
            }
            r.append('\n');
        }
        System.out.print(r);
    }
}
