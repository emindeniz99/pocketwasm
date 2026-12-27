// What Android has for WebAssembly by itself: a hidden WebView, and androidx.javascriptengine. Writes to the log with the tag OWN, whose last line is END.
package org.wasmtest.own;

import android.app.Activity;
import android.os.*;
import android.util.Log;
import android.view.*;
import android.webkit.*;
import android.widget.FrameLayout;
import androidx.javascriptengine.*;
import java.nio.charset.StandardCharsets;
import java.util.*;
import java.util.concurrent.*;

public class Own extends Activity {
    WebView web;
    double from;
    volatile double arrived;
    double[] each = new double[1000], second = new double[1000];
    int at;

    static double now() { return SystemClock.elapsedRealtimeNanos() / 1e6; }
    static void say(String line) { Log.i("OWN", line); }
    String file(String name) {
        try (java.io.InputStream s = getAssets().open(name)) { return new String(s.readAllBytes(), StandardCharsets.UTF_8); } catch (Exception e) { throw new RuntimeException(e); }
    }
    static void spread(String what, double[] all) {
        double[] s = all.clone(); Arrays.sort(s); int n = s.length;
        say(String.format(Locale.ROOT, "%s: median %.4f ms, 95 of 100 below %.4f, longest %.3f, of %d", what, s[n / 2], s[n * 95 / 100], s[n - 1], n));
    }

    class Bridge {
        @JavascriptInterface public void say(String line) { Own.say(line); }
        @JavascriptInterface public int told(int n) { arrived = now(); return n + 1; }
    }

    @Override protected void onCreate(Bundle b) {
        super.onCreate(b);
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        FrameLayout all = new FrameLayout(this); setContentView(all);
        say("Android " + Build.VERSION.RELEASE + ", " + Build.MODEL + ", WebView " + WebView.getCurrentWebViewPackage().versionName);
        say("== a hidden WebView");
        double first = now();
        web = new WebView(this); web.setVisibility(View.INVISIBLE); all.addView(web, new FrameLayout.LayoutParams(10, 10));
        web.getSettings().setJavaScriptEnabled(true); web.addJavascriptInterface(new Bridge(), "bridge");
        web.setWebViewClient(new WebViewClient() {
            boolean been;
            @Override public void onPageFinished(WebView v, String url) {
                if (been) return; been = true;
                say(String.format(Locale.ROOT, "an empty page is there after %.0f ms", now() - first));
                run("globalThis.app = { now: () => performance.now(), say: (x) => bridge.say(x), told: (n) => bridge.told(n) }; " + file("engine.js") + "; Object.assign(globalThis, { inside, programs, tiny }); typeof WebAssembly", a -> {
                    say("typeof WebAssembly: " + a);
                    run("tiny('" + file("tiny.b64") + "')", x -> { say("the small module says " + x); at = 0; answers(); });
                });
            }
        });
        web.loadDataWithBaseURL(null, "<!doctype html><title>own</title>", "text/html", "utf-8", null);
    }

    void run(String js, ValueCallback<String> then) { web.evaluateJavascript(js, then); }
    void answers() {
        if (at == 1000) { spread("the app calls add and gets its answer", each); at = 0; calls(); return; }
        from = now(); run("add(20, 22)", a -> { each[at++] = now() - from; answers(); });
    }
    void calls() {
        if (at == 1000) {
            spread("the app calls back, until that has called the app", each); spread("the same, until the app has its answer", second);
            run("inside(); programs('" + file("plain.b64") + "', '" + file("quick.b64") + "', " + org.json.JSONObject.quote(file("games.txt")) + "); 1", a -> new Thread(this::sandbox).start());
            return;
        }
        from = now(); run("back(1)", a -> { each[at] = arrived - from; second[at++] = now() - from; calls(); });
    }

    void sandbox() {
        say("== androidx.javascriptengine 1.1.1");
        try {
            say("isSupported: " + JavaScriptSandbox.isSupported());
            if (!JavaScriptSandbox.isSupported()) return;
            double first = now(); JavaScriptSandbox box = JavaScriptSandbox.createConnectedInstanceAsync(this).get(20, TimeUnit.SECONDS);
            say(String.format(Locale.ROOT, "there after %.0f ms", now() - first));
            for (String one : new String[] { JavaScriptSandbox.JS_FEATURE_WASM_COMPILATION, JavaScriptSandbox.JS_FEATURE_MESSAGE_PORTS, JavaScriptSandbox.JS_FEATURE_PROMISE_RETURN, JavaScriptSandbox.JS_FEATURE_EVALUATE_WITHOUT_TRANSACTION_LIMIT }) say(one + ": " + box.isFeatureSupported(one));
            JavaScriptIsolate js = box.createIsolate();
            say("typeof WebAssembly: " + get(js, "typeof WebAssembly"));
            get(js, "const out = []; globalThis.port = null; globalThis.app = { now: typeof performance == 'undefined' ? () => Date.now() : () => performance.now(), say: (x) => out.push(x), told: (n) => { if (port) port.postMessage('x'); return n + 1; } }; " + file("engine.js") + "; Object.assign(globalThis, { inside, programs, tiny, out }); ''");
            say("the small module says " + get(js, "String(tiny('" + file("tiny.b64") + "'))"));
            for (int i = 0; i < 1000; i++) { double t = now(); get(js, "String(add(20, 22))"); each[i] = now() - t; }
            spread("the app calls add and gets its answer", each);
            if (box.isFeatureSupported(JavaScriptSandbox.JS_FEATURE_MESSAGE_PORTS)) {
                SynchronousQueue<Double> came = new SynchronousQueue<>();
                js.createMessageChannel("told", Executors.newSingleThreadExecutor(), m -> { try { came.put(now()); } catch (InterruptedException e) { } });
                get(js, "android.getNamedPort('told').then((p) => { globalThis.port = p; return 'yes'; })");
                for (int i = 0; i < 1000; i++) { double t = now(); js.evaluateJavaScriptAsync("String(back(1))"); each[i] = came.take() - t; }
                spread("the app calls back, which sends the app a message", each);
            }
            for (String line : get(js, "inside(); programs('" + file("plain.b64") + "', '" + file("quick.b64") + "', " + org.json.JSONObject.quote(file("games.txt")) + "); out.join('\\n')").split("\n")) say(line);
            box.close();
        } catch (Throwable e) { say("THREW " + e); }
        finally { say("END"); }
    }
    static String get(JavaScriptIsolate js, String text) throws Exception { return js.evaluateJavaScriptAsync(text).get(180, TimeUnit.SECONDS); }
}
