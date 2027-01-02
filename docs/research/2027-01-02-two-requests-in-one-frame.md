# Two requests in one frame: the second one waits

2027-01-02. In the trial of the package with Unity 6000.7.1f1 on an iPad, a program that asks for two things at once sometimes got the second one late. This page asks whose fault that is, with [an app of one file](2027-01-02-two-requests-in-one-frame/Pair.cs.txt) that has two plain `UnityWebRequest`s and nothing of PocketWasm.

**It is Unity's, and it costs nothing with a server that speaks HTTP/2.** With a server that speaks HTTP/1.1 over https, the second request of two in one frame is sent when the first answer is there. Two requests then take as long as one after the other. No request failed and no answer was wrong.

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

## Why: a guess

Unity 6000.7 sends with libcurl on iOS, where 6000.3 uses Apple's own network code. libcurl can let a second request wait until it knows whether the first connection can carry both, which HTTP/2 can. That fits all rows but it was not looked up in Unity: the handshake of https takes longer than a frame on the Moto and less than one on the iPad.

## What follows

- **`UnityHttp` stays as it is.** It hands each request to Unity when the program asks.
- **For a game:** a server or CDN with HTTP/2 needs nothing. With HTTP/1.1, ask for one file instead of two small ones.
- **The line "at once" of the trial stays as it is, and it can be wrong without a fault of ours.** It was so in 2 of 23 runs on the iPad with 6000.7.1f1, both times with WASI 0.3. To count it only when 0.2 and 0.3 differ would not help, for plain http waits now and then, and then one of the two differs from the other. What would help is the time at which `UnityHttp` sent each of them, and that is more than a few lines. So: when this line alone is wrong, run the part `network` again.
- **Nothing was reported to Unity.**

## Not tried

A server that keeps the connection open, for this one closes it after each answer. Three or more requests. The second request some frames later on Android. Unity 6000.0 and 2022.3, an iPhone, a Mac and a web page.

## To do it again

A new project with [this manifest](2027-01-02-two-requests-in-one-frame/manifest.json), `Pair.cs` in `Assets`, [`PairBuild.cs`](2027-01-02-two-requests-in-one-frame/PairBuild.cs.txt) in `Assets/Editor`, and a `link.xml` that keeps all of `Assembly-CSharp`. The certificate is not here, for it has a key in it:

```bash
openssl req -x509 -newkey rsa:2048 -nodes -days 30 -subj /CN=localhost -addext "subjectAltName=IP:127.0.0.1,DNS:localhost" -keyout key.pem -out cert.pem
openssl pkcs12 -export -legacy -inkey key.pem -in cert.pem -passout pass:test -out Assets/Resources/test.bytes
```

Then `-executeMethod PairBuild.Ios` or `PairBuild.Android`. The app writes `pair.txt` into its folder for data, and the last line is `END`.
