# The rules of the stores

May a game download scripts and plugins? Ask the stores before you build on it; we are no lawyers, and no game with this engine has been through a review. As they stood on 2026-12-27:

- **Apple** lets an app download interpreted code when it does not change what the app is for, does not get around the security of the system, and opens no store for other apps ([license agreement](https://developer.apple.com/support/terms/apple-developer-program-license-agreement/), 3.3.1(B)). [Guideline 2.5.2](https://developer.apple.com/app-store/review/guidelines/#2.5.2) forbids code that "introduces or changes features or functionality of the app". As we read both, new events and rules for the same game are allowed, and another game is not.
- **Google Play** forbids downloaded machine code and `.dex` files, not what runs in an interpreter, as long as it breaks none of the other rules ([policy](https://support.google.com/googleplay/android-developer/answer/16559646)). WebAssembly that [a plugin makes on the phone](use.md#a-plugin-that-writes-code) runs in the same interpreter: no machine code comes into being.

**In a game that is in the store** you want a switch that takes a plugin back, and a check list before each release: [A live game](live-game.md).
