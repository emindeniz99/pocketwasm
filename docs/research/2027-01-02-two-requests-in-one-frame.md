# Two requests in one frame: the second one waits

2027-01-02. In the trial of the package with Unity 6000.7.1f1 on an iPad, a program that asks for two things at once sometimes got the second one late. This page asks whose fault that is, with [an app of one file](2027-01-02-two-requests-in-one-frame/Pair.cs.txt) that has two plain `UnityWebRequest`s and nothing of PocketWasm.

**It is Unity's, and it costs nothing with a server that speaks HTTP/2.** With a server that speaks only HTTP/1.1, over https, Unity 6 on Android and Unity 6000.7 on iOS send requests to the same server one after the other as long as each needs a new connection: eight of 300 ms take 2.9 s in place of 0.7. No answer was wrong.

**The way out is one line:** `request.httpForcedVersion = HttpForcedVersion.HTTP1_1;`, which Unity has since 6000.3.12. Only for a server without HTTP/2.

The same day's second round, with four versions of Unity, [other servers](#which-server-and-which-unity), [the flag](#the-flag) and [a real server](#a-real-server), is below the first one.

## Over HTTP/1.1

The server is in the same app and answers after 300 ms. It counts as waiting when the second request reaches the server more than 150 ms after the first. Release builds with IL2CPP, each number over 3 to 8 starts of the app. The first 8 starts on the iPad were with the same program without its last part, the one over HTTP/2.

| The second one waited | iPad, 6000.7.1f1 | iPad, 6000.3.31f1 | Moto, 6000.7.1f1 | Moto, 6000.3.31f1 |
|---|---:|---:|---:|---:|
| http, both in one frame | 11 of 240 | 0 of 180 | 0 of 90 | 1 of 90 |
| http, the same after a quick request | 9 of 240 | 0 of 180 | 11 of 90 | 25 of 90 |
| http, the second one frame later | 0 of 240 | 0 of 180 | 0 of 90 | 0 of 90 |
| **https, both in one frame** | **240 of 240** | 0 of 180 | **90 of 90** | **90 of 90** |
| https, the same after a quick request | 240 of 240 | 0 of 180 | 90 of 90 | 90 of 90 |
| https, the second one frame later | 0 of 240 | 0 of 180 | 90 of 90 | 90 of 90 |

Both answers were there after 320 to 384 ms when nothing waited, and after 614 to 799 ms when the second one did. [All times](2027-01-02-two-requests-in-one-frame/all.txt).

- **On Android it is not new.** Unity 6000.3 does it there as 6000.7 does. New in 6000.7 is that it happens on iOS too.
- **One frame later is a way out on the iPad only.** On the Moto it did not help with https.

## Over HTTP/2

Two requests in one frame to a public test server on the internet that answers after a second, 10 pairs in each start, 3 starts. `curl` gets HTTP/2 from that server. What Unity spoke was not looked at.

| | Pairs | Second answer later than the first |
|---|---:|---:|
| iPad, 6000.7.1f1 | 30 | 0 |
| iPad, 6000.3.31f1 | 30 | 0 |
| Moto, 6000.7.1f1 | 30 | 0 |
| Moto, 6000.3.31f1 | 30 | 0 |

Both answers were there after 1.2 to 1.7 s, so none waited for the other, which would take more than 2 s. In 11 of the 120 pairs the app read its clock before Unity had told it of the second answer. These have a 0 in the list, and the app counts them as late. They are not: the app goes on only when both answers are there.

## Which server and which Unity

[The same app with more cases](2027-01-02-two-requests-in-one-frame/Servers.cs.txt), 3 starts of each, 60 pairs in each field, none failed. The number says how often the second request waited.

| Both in one frame, over https | iPad 2021.3.45f2 | 2022.3.62f3 | 6000.3.31f1 | 6000.7.1f1 | Moto 2021.3.45f2 | 2022.3.62f3 | 6000.3.31f1 | 6000.7.1f1 |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| **the same server** | 0 | 0 | 0 | **60** | 0 | 0 | **60** | **60** |
| the same, one frame later | 0 | 0 | 0 | 0 | 0 | 0 | 60 | 60 |
| two names, `127.0.0.1` and `localhost` | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| two ports | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |
| the same, and it keeps connections open | 0 | 0 | 0 | 60 | 0 | 0 | 60 | 60 |
| what Unity spoke with a server that can do all | HTTP/3, once 2 | HTTP/3 | HTTP/3 | HTTP/2 | HTTP/1.1 | HTTP/1.1 | HTTP/2 | HTTP/2 |

Over plain http nothing waited, but for 14 of 480 pairs that came right after a quick request.

- **Only the same server counts,** which is the same name and the same port.
- **Unity 2021.3 and 2022.3 do not have it.**

## The flag

Requests in one frame to the same https server with HTTP/1.1 and 300 ms, with [this app](2027-01-02-two-requests-in-one-frame/Flag.cs.txt), 20 times each. The time until all answers were there, the median in ms, with a server that closes each connection. One that keeps them open gives the same within 50 ms; there one round of 20 on the iPad with 6000.7 did not wait.

| | iPad, 6000.3.31f1 | iPad, 6000.7.1f1 | Moto, 6000.3.31f1 | Moto, 6000.7.1f1 |
|---|---:|---:|---:|---:|
| 2, as Unity does it | 367 | 650 | 752 | 735 |
| 2, `HTTP1_1` forced | 350 | 350 | 434 | 417 |
| 8, as Unity does it | 742 | 2,584 | 2,924 | 2,924 |
| 8, `HTTP1_1` forced | 749 | 450 | 744 | 701 |

Apple's code, which 6000.3 uses on the iPad, sends six at once and then the other two. curl with the flag sends all eight.

**What it costs with a server that speaks HTTP/2:** eight small requests to one on the internet, six times in each start, 2 starts. The first eight took 216 to 400 ms with the flag and 134 to 150 without, for each needs a connection of its own. The next ones took the same with and without. So the flag is no help there, and a small loss at the start.

**Where it is:** not in 6000.0 and older. The notes of 6000.3.12f1 name it first. On iOS with 6000.3 it changed nothing: Unity spoke HTTP/3 all the same, and nothing waits there. `HttpClient` has the same flag in `UnityHttpMessageHandler`, since 6000.5.

## A real server

The server in the app has a certificate of its own, so the app needs a `CertificateHandler`. That makes the wait look worse than it is in a game. With curl and a `CertificateHandler` Unity opened a new connection for nearly every request, also when the server kept the old one open.

Eight pairs in each of 2 starts to `sha256.badssl.com`, which speaks HTTP/1.1 only and was slow to open a connection that day, often seconds. Quick means that both answers were there within 400 ms, which needs a connection that is open already.

| Quick pairs of 16 | iPad, 6000.3.31f1 | iPad, 6000.7.1f1 | Moto, 6000.3.31f1 | Moto, 6000.7.1f1 |
|---|---:|---:|---:|---:|
| no `CertificateHandler` | 12, all but the first 2 | 12, all but the first 2 | 8, all but the first 3 to 5 | 8, all but the first 3 to 5 |
| with one | 16 | 0 | 0 | 0 |

- **A game with a usual certificate waits at the start only,** until as many connections are open as it has requests at once.
- **A `CertificateHandler` costs a new connection for each request** with curl. `UnityHttp` has none.

The rows with the flag came after the others in the same start and found open connections, so this server does not show what the flag does.

## Why

Read in the builds: Unity has curl 8.5 in 2021.3, 8.10 in 2022.3 and 8.23 in 6000.3 and 6000.7 on Android, and only the last two have HTTP/2 in it. On iOS it is Apple's `NSURLSession` up to 6000.3 and curl 8.23 in 6000.7. Unity's notes name the change for 6000.5, without a reason. The wait is where curl with HTTP/2 is.

Read in [curl 8.23](https://github.com/curl/curl/blob/curl-8_23_0/lib/url.c): with `CURLOPT_PIPEWAIT` a request waits while a connection to the same server is being opened, for it could carry both if it turns out to be HTTP/2. If it turns out to be HTTP/1.1, the one that waits is not woken then, but when the first request is done. A request that comes when the connection is already open and busy gets its own at once. That fits all rows: the handshake takes longer than a frame on the Moto and less than one on the iPad, and with `HTTP1_1` forced curl does not wait.

**Not seen:** that Unity sets this option. Its C++ is closed.

## What follows

- **`UnityHttp` stays as it is.** It hands each request to Unity when the program asks, and its `Before` can set the flag.
- **For a game:** a server or CDN with HTTP/2 needs nothing. With HTTP/1.1, set the flag.
- **The line "at once" of the trial stays as it is, and it can be wrong without a fault of ours.** It was so in 2 of 23 runs on the iPad with 6000.7.1f1, both times with WASI 0.3. To count it only when 0.2 and 0.3 differ would not help, for plain http waits now and then, and then one of the two differs from the other. What would help is the time at which `UnityHttp` sent each of them, and that is more than a few lines. So: when this line alone is wrong, run the part `network` again.
- **Nothing was reported to Unity.**

## Not tried

The flag with a real server and a cold start. Unity 6000.0, whose Android build has not been looked at, an iPhone, a Mac and a web page.

## To do it again

For the first round a new project with [this manifest](2027-01-02-two-requests-in-one-frame/manifest.json), `Pair.cs` in `Assets`, [`PairBuild.cs`](2027-01-02-two-requests-in-one-frame/PairBuild.cs.txt) in `Assets/Editor`, and a `link.xml` that keeps all of `Assembly-CSharp`. The certificate is not here, for it has a key in it:

```bash
openssl req -x509 -newkey rsa:2048 -nodes -days 30 -subj /CN=localhost -addext "subjectAltName=IP:127.0.0.1,DNS:localhost" -keyout key.pem -out cert.pem
openssl pkcs12 -export -legacy -inkey key.pem -in cert.pem -passout pass:test -out Assets/Resources/test.bytes
```

Then `-executeMethod PairBuild.Ios` or `PairBuild.Android`. For the second round [`Servers.cs`](2027-01-02-two-requests-in-one-frame/Servers.cs.txt) or [`Flag.cs`](2027-01-02-two-requests-in-one-frame/Flag.cs.txt) goes in the place of `Pair.cs`; 2021.3 has no `insecureHttpOption`, so there `PlayerSettings.iOS.allowHTTPDownload = true` stands in `PairBuild.cs`. Xcode projects of 2021.3 and 2022.3 need the scene life cycle added before they start on iOS 27. [All times of the second round](2027-01-02-two-requests-in-one-frame/second.txt).

The app writes `pair.txt` into its folder for data, and the last line is `END`.
