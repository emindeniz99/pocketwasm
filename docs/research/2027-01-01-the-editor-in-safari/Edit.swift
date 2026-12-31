import UIKit; import WebKit; import ObjectiveC
// A page in Apple's web view, with the keyboard of the system and no finger: a focus that a script sets opens it, and "type" goes through the same call as a key. Arguments: the address, the width of the view (0: the whole screen), light or dark.
let a = CommandLine.arguments, docs = FileManager.default.urls(for: .documentDirectory, in: .userDomainMask)[0]
func note(_ s: String) { let f = docs.appendingPathComponent("said.txt"); if !FileManager.default.fileExists(atPath: f.path) { FileManager.default.createFile(atPath: f.path, contents: nil) }; let w = try! FileHandle(forWritingTo: f); w.seekToEndOfFile(); w.write(Data((s + "\n").utf8)); try! w.close() }
typealias Focus = @convention(c) (Any, Selector, UnsafeRawPointer, Bool, Bool, UInt, Any?) -> Void
func openKeyboardForScripts() {
  guard let c = NSClassFromString("WKContentView") else { return note("no WKContentView") }
  let s = NSSelectorFromString("_elementDidFocus:userIsInteracting:blurPreviousNode:activityStateChanges:userObject:"); guard let m = class_getInstanceMethod(c, s) else { return note("no way to open the keyboard") }
  let old = unsafeBitCast(method_getImplementation(m), to: Focus.self); let b: @convention(block) (Any, UnsafeRawPointer, Bool, Bool, UInt, Any?) -> Void = { me, e, _, blur, changes, o in old(me, s, e, true, blur, changes, o) }
  method_setImplementation(m, imp_implementationWithBlock(b)) }
final class V: UIViewController, WKNavigationDelegate, WKUIDelegate, WKScriptMessageHandlerWithReply {
  var w: WKWebView!
  override func viewDidLoad() { view.backgroundColor = .black; UIApplication.shared.isIdleTimerDisabled = true; openKeyboardForScripts()
    let c = WKWebViewConfiguration(); c.websiteDataStore = .nonPersistent(); c.userContentController.addUserScript(WKUserScript(source: try! String(contentsOf: Bundle.main.bundleURL.appendingPathComponent("edit.js"), encoding: .utf8), injectionTime: .atDocumentEnd, forMainFrameOnly: true)); c.userContentController.addScriptMessageHandler(self, contentWorld: .page, name: "native")
    let wide = Double(a.count > 2 ? a[2] : "0") ?? 0; w = WKWebView(frame: view.bounds, configuration: c); if wide > 0 { w.translatesAutoresizingMaskIntoConstraints = false } else { w.autoresizingMask = [.flexibleWidth, .flexibleHeight] }
    w.navigationDelegate = self; w.uiDelegate = self; view.addSubview(w); if wide > 0 { NSLayoutConstraint.activate([w.widthAnchor.constraint(equalToConstant: wide), w.centerXAnchor.constraint(equalTo: view.centerXAnchor), w.topAnchor.constraint(equalTo: view.topAnchor), w.bottomAnchor.constraint(equalTo: view.bottomAnchor)]) }
    for n in [UIResponder.keyboardDidShowNotification, UIResponder.keyboardDidHideNotification] { NotificationCenter.default.addObserver(forName: n, object: nil, queue: .main) { x in note("KEYBOARD \(n == UIResponder.keyboardDidShowNotification ? "shown" : "hidden") \((x.userInfo?[UIResponder.keyboardFrameEndUserInfoKey] as? CGRect).map { "\(Int($0.width))x\(Int($0.height)) at \(Int($0.minY))" } ?? "")") } }
    for (n, s) in [(UIApplication.didEnterBackgroundNotification, "background"), (UIApplication.willEnterForegroundNotification, "foreground")] { NotificationCenter.default.addObserver(forName: n, object: nil, queue: .main) { _ in note("APP \(s)") } }
    DispatchQueue.main.asyncAfter(deadline: .now() + 0.5) { self.w.load(URLRequest(url: URL(string: a[1])!)) } }
  var inside: UIView? { w.scrollView.subviews.first { String(describing: type(of: $0)).contains("WKContentView") } }
  func userContentController(_ u: WKUserContentController, didReceive m: WKScriptMessage, replyHandler r: @escaping (Any?, String?) -> Void) {
    let q = m.body as? [String: Any] ?? [:], t = q["text"] as? String ?? ""
    switch q["do"] as? String { case "say": note(t); r(nil, nil)
    case "type": guard let k = inside as? UIKeyInput, inside!.isFirstResponder || w.isFirstResponder else { return r("nobody has the keyboard", nil) }; var all = Array(t); func next() { if all.isEmpty { return r("typed", nil) }; k.insertText(String(all.removeFirst())); DispatchQueue.main.asyncAfter(deadline: .now() + 0.06, execute: next) }; next()
    case "delete": guard let k = inside as? UIKeyInput else { return r(nil, nil) }; for _ in 0..<(q["n"] as? Int ?? 1) { k.deleteBackward() }; r(nil, nil)
    case "keys": let ok = inside?.becomeFirstResponder() ?? false; r("first responder \(ok) \(inside?.isFirstResponder ?? false)", nil)
    case "hide": view.endEditing(true); r(nil, nil)
    case "scroll": r("\(Int(w.scrollView.contentOffset.y)) zoom \(w.scrollView.zoomScale)", nil)
    default: r(nil, "what?") } }
  func webViewWebContentProcessDidTerminate(_ w: WKWebView) { note("THE PAGE ENDED: Apple took its process away"); w.reload() }
  func webView(_ w: WKWebView, didFail n: WKNavigation!, withError e: Error) { note("FAILED \(e.localizedDescription)") }
  func webView(_ w: WKWebView, didFailProvisionalNavigation n: WKNavigation!, withError e: Error) { note("FAILED \(e.localizedDescription)") } }
@objc(S) final class S: UIResponder, UIWindowSceneDelegate { var window: UIWindow?; func scene(_ s: UIScene, willConnectTo e: UISceneSession, options o: UIScene.ConnectionOptions) { window = UIWindow(windowScene: s as! UIWindowScene); if a.count > 3 { window!.overrideUserInterfaceStyle = a[3] == "light" ? .light : .dark }; window!.rootViewController = V(); window!.makeKeyAndVisible() } }
@objc(D) final class D: UIResponder, UIApplicationDelegate { func application(_ a: UIApplication, configurationForConnecting s: UISceneSession, options o: UIScene.ConnectionOptions) -> UISceneConfiguration { let c = UISceneConfiguration(name: nil, sessionRole: s.role); c.delegateClass = S.self; return c } }
UIApplicationMain(CommandLine.argc, CommandLine.unsafeArgv, nil, NSStringFromClass(D.self))
