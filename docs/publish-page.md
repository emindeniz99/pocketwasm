# Publish the website

For the maintainer. [site](../site/README.md) makes the front page and the guides, [tools/page](../tools/page/README.md) the pages to try it, and the workflow [page.yml](../.github/workflows/page.yml) puts all of it on GitHub Pages. It runs by itself when a push to `main` changes something of the website. The first time was 2026-12-31: [the page](https://emindeniz99.github.io/pocketwasm/).

## Once, in the settings of the repository

1. A private repository needs a paid plan of GitHub for Pages, such as Pro. **The page is public all the same,** and its link to the code leads nowhere for others until the repository is public.
2. *Settings > Pages > Build and deployment > Source*: choose **GitHub Actions**.
3. *Settings > Environments > github-pages > Deployment branches and tags*: only `main` may be there. When the environment is not there yet, make one with this name.
4. If you want a second look before each change of the page: in the same place, tick *Required reviewers* and add yourself.

The workflow *page* needs no secret and no other setting.

## Publish

Push to `main`. The rest goes by itself:

1. **Plan:** each slow part gets a key, made of the files that go into it: the games that Unity builds, the engine for the browser, and the event panel. [made.sh](../.github/made.sh) has the lists.
2. **Build:** a part whose key an earlier run built already is taken from there. The others are built at the same time. Unity takes some 12 minutes, each other part two, and a new text or script on the page needs none of them.
3. **Website:** one job puts all of it together.
4. **Test:** browsers play it at the same time. One of them was there before this version.
5. **Publish,** when all tests are right.

When Unity fails, the page takes the newest build of the games that there is, and the run stays red. So a new sentence in a guide does not wait for Unity. The tests play that build, and nothing goes online when it does not fit.

It does not wait for `check`, which tries the engine: the tests here play the engine in a browser. A push that changes only tests, research or other workflows starts nothing. When one run is still going, the next one waits, and of several only the newest runs. The page of a run says under *plan* what it took and what it built.

By hand: *Actions > page > Run workflow*, on `main`. When one test failed for a reason that is not ours, *Re-run failed jobs* plays only that one again, with the folder that is there.

Afterwards open the address on a phone. Press *Play it*, pull the price, and run the script.

A visitor who was there before can see the old page for ten minutes, for Pages lets browsers keep each file so long, and that cannot be changed. It is the whole old page and never half of each: [site/README.md](../site/README.md#names-of-files) says how. The workflow takes the files of the last three versions from the website itself, and when it cannot, *NOT KEPT* stands under the job *website*, and it goes on.

## The games made of scripts

The page links to [games](../unity/script-games.md) and to [an event demo](../tools/page/README.md#change-a-game-that-is-in-the-store) that Unity built, both as one build. **The build is not in git:** it is a file in the release `demo-build`, a preview that is no version of the engine. **Each build stays there,** and its name has its key, `games-KEY.zip`. So an older commit finds its own build again when it is published once more. Files with a day in their name are from before 2027-01-02. The pages around the games, the scripts and the editor come from the repository at each run, and need no new build. **A build from before the event demo has no `pages.json`,** and the page then says nothing of the demo.

**GitHub builds it** when the C# of the games or of the engine changed, or Unity itself: the workflow [games.yml](../.github/workflows/games.yml), which *page* calls.

1. Once: *Settings > Environments*, make one with the name `unity`, and let only `main` use it. It needs three secrets of one Unity account, all of the same: `UNITY_LICENSE`, the text of the file `Unity_lic.ulf`, which is in `/Library/Application Support/Unity` on a Mac, `UNITY_EMAIL` and `UNITY_PASSWORD`. A free Personal licence will do. An account that logs in with Google or Apple needs a password of its own first.
2. Nothing more. *Actions > games > Run workflow* builds it by hand.

**Or on a computer with Unity** and its WebGL module: [this list](../unity/MAC.md#the-build-for-the-demo-page), which also says what to look at in the editor and on phones. Then:

1. Zip what is inside of the folder, with `index.html` and `pages.json` at the top: `cd ~/demo-page/web && zip -qr -X ../games.zip .`
2. **Look that no folder of yours is in it.** Unity writes the path of its own into the build, 16 times in messages of its C++, and `DemoBuild.cs` takes it out. `strings` and `grep` over the unpacked files find no `/Applications/Unity`.
3. Give it its name: `mv games.zip games-KEY.zip`, with the key that `.github/made.sh key games` says for the commit that it was built from, on Linux, or the page of a run under *plan*.
4. `gh release upload demo-build games-KEY.zip`. Never overwrite a file that is there. A release that is gone: `gh release create demo-build --prerelease --latest=false --title "Build of the demo page" --notes "The games of the demo page, built by Unity. No version of PocketWasm." games-KEY.zip`.
5. Start the workflow *page*.

## The button for a server

*Run it on a server too* is on the page as soon as the variable `SERVER` of the repository has the address of a Worker: [publish-server.md](publish-server.md).

## Take it back

| You want | |
|---|---|
| the page of before | revert the commit on `main`: the page before comes by itself, with the games of that commit. *Re-run all jobs* on an older run of `page` also builds its commit anew, for as long as GitHub offers it |
| no page | *Settings > Pages*, the menu with three dots beside the address, *Unpublish site*. The next run of the workflow publishes again |
| no page, and none by mistake | after that, *Actions > page*, the menu with three dots, *Disable workflow* |

What visitors shared are addresses with the script in them. They work again as soon as the page is there under the same address. Nothing of theirs is stored anywhere, so there is nothing to delete.
