# The trial without a hand: what GitHub's machines and rented phones could do

2027-01-02. The [trial](../../unity/MAC.md) runs on a Mac with phones, by [one command](../../unity/Trial/phones.py), and [known.txt](../../unity/Trial/known.txt) says what each version of Unity has to show. This page keeps what was found out about the next step, so that nobody has to look again: the same on machines of others, each week and by itself. **Nothing of it is built, and nothing was run.** What was only read says so by its link.

## Unity on GitHub's Linux machines

**Ready images are there for the newest patch of each line that we support.** They are [unityci/editor](https://hub.docker.com/r/unityci/editor/tags) with `linux-il2cpp`, `android` and `ios`. On this day, with the size before it is unpacked:

| Line | Newest patch | Image of | linux-il2cpp | android | ios |
|---|---|---|---:|---:|---:|
| 2021.3 | 2021.3.45f2 | version 3 alone | 4.1 GB | 6.1 | 4.4 |
| 2022.3 | 2022.3.62f3 | 3 and 4 | 5.0 | 6.6 | 5.5 |
| 6000.0 | 6000.0.85f2 | 3 and 4 | 5.4 | 6.9 | 5.4 |
| 6000.3 | 6000.3.31f1 | version 4 alone | 5.2 | 8.1 | 5.2 |
| 6000.6 | 6000.6.12f1 | version 4 alone | 5.2 | 7.7 | 5.7 |
| 6000.7 | 6000.7.1f1 | version 4 alone | 5.3 | 8.5 | 5.7 |

- **The names changed from `-3` to `-4` in November 2026,** so who asks for `ubuntu-6000.3.31f1-linux-il2cpp-3` finds nothing. A script has to take the highest number that is there. Those of 2026-12-17 came on the day of the patch. Betas have none.
- **Two addresses that answer without a key:** [Unity's list](https://services.api.unity.com/unity/editor/release/v1/releases?limit=1&version=6000.3&order=RELEASE_DATE_DESC) has `version`, `stream` and `releaseDate`, and [Docker Hub](https://hub.docker.com/v2/repositories/unityci/editor/tags?name=6000.3.31f1-linux-il2cpp) has the tags with `digest`. Use the image by its digest: it gets the password of the licence.
- **IL2CPP for Linux needs a package,** `com.unity.toolchain.linux-x86_64`, which Unity 6000 [takes by itself](https://docs.unity.com/en-us/engine/6000.0/manual/programming-environment/scripting-backends/il2cpp/linux-il2cpp-crosscompiler) when one chooses Linux. Whether 2021.3 and 2022.3 do so without a window was not tried.
- **The part `events` needs a picture:** it waits for the end of a frame and copies the screen. So the player runs with a screen that is none, `xvfb-run`, which the images have, and with OpenGL by the processor, and not with `-batchmode -nographics`.
- **What it would show:** requests of Unity with its own curl, as on Android. For known.txt that is a place of its own, `Linux`, and no line has it yet.

**The licence.** [games.yml](../../.github/workflows/games.yml) builds with a free Personal one. The action that it uses reads a number out of that licence, asks Unity for it at the start [up to five times](https://github.com/game-ci/unity-builder/blob/v5.0.1/dist/platforms/ubuntu/steps/activate.sh) and gives it back at the end. How many machines may have a Personal licence at once stands nowhere that I found: Unity's rule of [two computers](https://support.unity.com/hc/en-us/articles/4402049280276-I-would-like-to-have-more-than-two-activations-on-my-license-What-can-I-do) is for the paid ones. **So one at a time, `max-parallel: 1`, and in one `concurrency` group with *games*.** A licence that was refused can be told from a fault of ours: the folder `Library` of the project is not there, because Unity never opened it.

**A green run for a release** has to be one of all lines. A run by hand with one version has the same name, so the release must ask for more than green.

## iOS in the simulator

- **The machines:** `macos-26` and `xcode-27` have a chip of Apple, 3 processors, 7 GB of memory and 14 GB of disk, and are [free for a public repository](https://docs.github.com/en/actions/reference/runners/github-hosted-runners). `xcode-27` is [macOS 27 with Xcode 27](https://github.blog/changelog/2026-10-15-xcode-27-runner-image-generally-available). 14 GB are little for the editor with iOS and a build.
- **Unity makes an app for it on such a chip since 2022.3** ([Unity's note](https://issuetracker.unity3d.com/issues/ios-simulator-sdk-is-missing-arm64-architecture-support)), by `PlayerSettings.iOS.simulatorSdkArchitecture`. 2021.3 makes one for Intel alone. Simulators for Intel were [not to be had for iOS 27](https://developer.apple.com/forums/thread/832551) in the betas of Xcode 27.
- **How the project comes to the Mac is the open question.** An Xcode project of Unity has Unity's libraries in it. Whoever is logged in at GitHub and may read the repository [can load an artifact](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/download-workflow-artifacts), and here that is everybody, also for a life of one day. Our rule is that nothing with Unity's code is published, so a plain artifact is out. Clean is the Mac that does all of it, with the editor for macOS and the licence. An artifact that only the next job can open, with a key in the environment of `main`, would spare it the editor; Unity's terms were not read for that.
- **What it can say:** it has Apple's network code and the kernel of macOS. So `pieces-held`, `cut-is-whole`, `reset-is-shutdown`, `packet-9-kb` and `packet-lost` may show there, and [phones.py](../../unity/Trial/phones.py) runs it already, on the Mac at home. That run says whether the simulator shows what the iPad shows. It cannot say: speed, memory, the question for the network at home, an app in the background.

## Android in an emulator

`android-emulator-runner` starts one on Linux machines of GitHub, [with KVM](https://github.com/ReactiveCircus/android-emulator-runner), for x86_64. The image for Android has 6 to 8.5 GB before it is unpacked, and built player and emulator have to be on one machine, for a player may not go into an artifact. No measured time was found. It comes last: the Moto shows the same and more, and curl is there on Linux too.

## Real phones without a person

| | Free | Then | iPhone | What was found |
|---|---|---|---|---|
| [Firebase Test Lab](https://firebase.google.com/docs/test-lab/usage-quotas-pricing) | 5 runs a day on real phones, and with an account that pays 30 minutes a day | $5 an hour | [yes](https://firebase.google.com/docs/test-lab/ios/run-xctest), as an XCTest. It signs the app anew with its own certificate | needs a Google account, and for iOS a small test around our app, which has none |
| [AWS Device Farm](https://aws.amazon.com/device-farm/pricing) | 1,000 minutes, once | $0.17 a minute | yes | needs an account that pays |
| [BrowserStack](https://www.browserstack.com/press/browserstack-announces-its-open-source-program-to-drive-community-innovation) | for open source, when they say yes, as of 2018 | not looked up | yes | today's terms were not found |

One run a week on two phones, 30 minutes each, is 4.3 hours a month. At Firebase that costs nothing when each phone has a day of its own, and some $11 when both run on one day. At AWS it is some $44. The trial with only `known-faults` takes a minute or two, and then it is free or nearly so everywhere. **Firebase first,** Android before iOS.

**The Mac at home as a runner of GitHub: no.** GitHub says that such machines "should almost never be used for public repositories", because [anybody can open a pull request and take the machine](https://docs.github.com/en/actions/reference/security/secure-use).

## What to build, in this order

1. `unity.yml`: the trial as a player for Linux, one line of Unity first. It makes the project in a job without a secret, for nothing of Unity is in it, and builds and runs it in the environment `unity`.
2. One issue that writes itself when a run is red, or when Unity's list has a line that nobody tried, such as 6000.8. The same issue each time.
3. The simulator, when the Mac at home has said what it shows.
4. Firebase with `known-faults` alone.
