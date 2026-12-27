import AppKit; import WebKit
// A page in Apple's web view on a Mac, without a window to look at. Arguments: the page, seconds, the file of its log, what ends it.
let a = CommandLine.arguments; let app = NSApplication.shared; app.setActivationPolicy(.prohibited)
let busy = ProcessInfo.processInfo.beginActivity(options: [.userInitiated, .latencyCritical, .idleSystemSleepDisabled], reason: "test")
final class N: NSObject, WKNavigationDelegate { func webViewWebContentProcessDidTerminate(_ w: WKWebView) { print("THE PAGE'S PROCESS ENDED"); exit(2) }; func webView(_ w: WKWebView, didFail n: WKNavigation!, withError e: Error) { print("fail", e) } }
let n = N(), c = WKWebViewConfiguration(); c.websiteDataStore = .nonPersistent(); if #available(macOS 14.0, *) { c.preferences.inactiveSchedulingPolicy = .none }
let w = WKWebView(frame: NSRect(x: 0, y: 0, width: 960, height: 600), configuration: c); w.navigationDelegate = n
let win = NSWindow(contentRect: NSRect(x: -5000, y: -5000, width: 960, height: 600), styleMask: [.borderless], backing: .buffered, defer: false); win.contentView = w; win.orderBack(nil)
let quiet = NSSelectorFromString("_setWindowOcclusionDetectionEnabled:"); if w.responds(to: quiet) { typealias F = @convention(c) (AnyObject, Selector, Bool) -> Void; unsafeBitCast(w.method(for: quiet), to: F.self)(w, quiet, false); print("counts as seen") }
 w.load(URLRequest(url: URL(string: a[1])!))
let began = Date(); Timer.scheduledTimer(withTimeInterval: 1, repeats: true) { _ in let t = (try? String(contentsOfFile: a[3], encoding: .utf8)) ?? ""; let s = Int(Date().timeIntervalSince(began)); if t.range(of: a[4], options: .regularExpression) != nil { print("after \(s) s"); exit(0) }; if s > Int(a[2])! { print("time is over after \(s) s"); exit(1) } }
app.run()
