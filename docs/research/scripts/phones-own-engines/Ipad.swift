// What iOS has for WebAssembly by itself: JavaScriptCore in the app, and a hidden WKWebView. Writes Documents/own.txt, whose last line is END.
import JavaScriptCore
import UIKit
import WebKit

let docs = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0].appendingPathComponent("own.txt")
var lines = ""
func say(_ line: String) { lines += line + "\n"; try? lines.write(to: docs, atomically: true, encoding: .utf8) }
func file(_ name: String) -> String { try! String(contentsOf: Bundle.main.bundleURL.appendingPathComponent("files/" + name), encoding: .utf8) }
func now() -> Double { CACurrentMediaTime() * 1000 }
func spread(_ what: String, _ all: [Double]) {
    let s = all.sorted()
    say(String(format: "%@: median %.4f ms, 95 of 100 below %.4f, longest %.3f, of %d", what, s[s.count / 2], s[s.count * 95 / 100], s.last!, s.count))
}

func core() {
    say("== JSContext in the app")
    let js = JSContext()!
    js.exceptionHandler = { _, e in say("THREW " + (e?.toString() ?? "")) }
    let app = JSValue(newObjectIn: js)!
    let clock: @convention(block) () -> Double = { now() }, line: @convention(block) (String) -> Void = { say($0) }, told: @convention(block) (Int32) -> Int32 = { $0 + 1 }
    app.setObject(clock, forKeyedSubscript: "now" as NSString); app.setObject(line, forKeyedSubscript: "say" as NSString); app.setObject(told, forKeyedSubscript: "told" as NSString)
    js.setObject(app, forKeyedSubscript: "app" as NSString)
    let there = js.evaluateScript("typeof WebAssembly")!.toString()!
    say("typeof WebAssembly: " + there)
    if there == "undefined" { return }
    js.evaluateScript(file("engine.js"))
    let from = now(); let answer = js.objectForKeyedSubscript("tiny")!.call(withArguments: [file("tiny.b64")])!
    say(String(format: "the small module compiles and says %d, %.2f ms", answer.toInt32(), now() - from))
    for (name, given) in [("add", [20, 22]), ("back", [1])] {
        let f = js.objectForKeyedSubscript(name)!; var each = [Double]()
        for _ in 0..<1000 { let from = now(); for _ in 0..<100 { _ = f.call(withArguments: given)!.toInt32() }; each.append((now() - from) / 100) }
        spread(name == "add" ? "the app calls add" : "the app calls back, which calls the app", each)
    }
    js.evaluateScript("inside()")
    js.objectForKeyedSubscript("programs")!.call(withArguments: [file("plain.b64"), file("quick.b64"), file("games.txt")])
}

final class Page: NSObject, WKScriptMessageHandler, WKNavigationDelegate {
    var web: WKWebView!, from = 0.0, each = [Double](), done: (() -> Void)?
    func open(_ view: UIView) {
        say("== a hidden WKWebView")
        let c = WKWebViewConfiguration(); c.userContentController.add(self, name: "told"); c.userContentController.add(self, name: "say")
        web = WKWebView(frame: CGRect(x: 0, y: 0, width: 10, height: 10), configuration: c); web.isHidden = true; web.navigationDelegate = self; view.addSubview(web)
        from = now(); web.loadHTMLString("<!doctype html><title>own</title>", baseURL: nil)
    }
    func webView(_ w: WKWebView, didFinish n: WKNavigation!) {
        say(String(format: "an empty page is there after %.0f ms", now() - from))
        // A page tells the app something only by a message, which has no answer.
        run("globalThis.app = { now: () => performance.now(), say: (x) => webkit.messageHandlers.say.postMessage(x), told: (n) => (webkit.messageHandlers.told.postMessage(n), n + 1) }; " + file("engine.js") + "; Object.assign(globalThis, { inside, programs, tiny }); typeof WebAssembly") { a in
            say("typeof WebAssembly: \(a)")
            self.run("tiny('" + file("tiny.b64") + "')") { a in say("the small module says \(a)"); self.answers() }
        }
    }
    func run(_ js: String, _ then: @escaping (Any) -> Void) { web.evaluateJavaScript(js) { a, e in if let e { say("THREW \(e)") }; then(a ?? "nothing") } }
    func answers() {
        if each.count == 1000 { spread("the app calls add and gets its answer", each); each = []; messages(); return }
        let from = now(); run("add(20, 22)") { _ in self.each.append(now() - from); self.answers() }
    }
    func messages() {
        if each.count == 1000 { spread("the app calls back, which sends the app a message", each); each = []; programs(); return }
        from = now(); web.evaluateJavaScript("back(1); 0", completionHandler: nil)
    }
    func userContentController(_ c: WKUserContentController, didReceive m: WKScriptMessage) {
        if m.name == "say" { say("\(m.body)") } else { each.append(now() - from); messages() }
    }
    func programs() {
        run("inside(); programs('" + file("plain.b64") + "', '" + file("quick.b64") + "', " + String(decoding: try! JSONEncoder().encode(file("games.txt")), as: UTF8.self) + "); 1") { _ in DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { say("END") } }
    }
}

let page = Page()
final class V: UIViewController {
    override func viewDidAppear(_ a: Bool) {
        UIApplication.shared.isIdleTimerDisabled = true
        say("\(UIDevice.current.systemName) \(UIDevice.current.systemVersion), " + (ProcessInfo.processInfo.isiOSAppOnMac ? "on a Mac" : UIDevice.current.model))
        DispatchQueue.main.asyncAfter(deadline: .now() + 1) { core(); page.open(self.view) }
    }
}
@objc(S) final class S: UIResponder, UIWindowSceneDelegate {
    var window: UIWindow?
    func scene(_ s: UIScene, willConnectTo e: UISceneSession, options o: UIScene.ConnectionOptions) { window = UIWindow(windowScene: s as! UIWindowScene); window!.rootViewController = V(); window!.makeKeyAndVisible() }
}
@objc(D) final class D: UIResponder, UIApplicationDelegate {
    func application(_ a: UIApplication, configurationForConnecting s: UISceneSession, options o: UIScene.ConnectionOptions) -> UISceneConfiguration { let c = UISceneConfiguration(name: nil, sessionRole: s.role); c.delegateClass = S.self; return c }
}
UIApplicationMain(CommandLine.argc, CommandLine.unsafeArgv, nil, NSStringFromClass(D.self))
