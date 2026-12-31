# Publish the page to try it

For the maintainer. [tools/page](../tools/page/README.md) makes the page, and the workflow [page.yml](../.github/workflows/page.yml) puts it on GitHub Pages. It runs only when you start it, some four minutes. The first time was 2026-12-31: [the page](https://emindeniz99.github.io/pocketwasm/).

## Once, in the settings of the repository

1. A private repository needs a paid plan of GitHub for Pages, such as Pro. **The page is public all the same,** and its link to the code leads nowhere for others until the repository is public.
2. *Settings > Pages > Build and deployment > Source*: choose **GitHub Actions**.
3. *Settings > Environments > github-pages > Deployment branches and tags*: only `main` may be there. When the environment is not there yet, make one with this name.
4. If you want a second look before each change of the page: in the same place, tick *Required reviewers* and add yourself.

The workflow needs no secret and no other setting.

## Publish

1. Wait until `check` is green for the last commit of `main`. The workflow stops when it is not.
2. *Actions > page > Run workflow*, on `main`.
3. The run makes the folder, tries it in a browser, and publishes it. Its address then stands at the job *publish*, `https://NAME.github.io/pocketwasm/`.
4. Open the address on a phone. Run one example, and the endless loop.

A visitor who was there before can see the old page for some minutes, for Pages lets browsers keep files for a while. Reload when a new page does not start.

## The games made of scripts

The page links to [games](../unity/script-games.md) and to [an event demo](../tools/page/README.md#change-a-game-that-is-in-the-store) that Unity built, both as one build. **The build is not in git:** it is a file in the release `demo-build`, a preview that is no version of the engine. **Each build stays there under a name of its own,** with its day and the beginning of its sum, and `tools/page/games.sum` says which one a commit takes. So an older commit can be published again. It is needed anew only when the C# of the games or of the engine changed. The pages around them, the scripts and the editor come from the repository at each run. **A build from before the event demo has no `pages.json`,** and the page then says nothing of the demo.

1. Build it on a computer with Unity and its WebGL module: [this list](../unity/MAC.md#the-build-for-the-demo-page). **Unity writes the path of its own folder into the build,** 16 times in messages of its C++, and `DemoBuild.cs` takes it out. `strings` and `grep` over the unpacked files find no `/Applications/Unity`.
2. Zip what is inside of the folder, with `index.html` and `pages.json` at the top: `cd ~/demo-page/web && zip -qr -X ../games.zip .`
3. Give it its name: `name="games-$(date +%F)-$(sha256sum games.zip | cut -c1-8).zip" && mv games.zip "$name"`, on a Mac with `shasum -a 256`.
4. `gh release upload demo-build "$name"`. Never overwrite a file that is there. A release that is gone: `gh release create demo-build --prerelease --latest=false --title "Build of the demo page" --notes "The games of the demo page, built by Unity. No version of PocketWasm." "$name"`.
5. `sha256sum "$name" > tools/page/games.sum`, and commit it. The workflow takes no other file.
6. Publish as above.

## The button for a server

*Run it on a server too* is on the page as soon as the variable `SERVER` of the repository has the address of a Worker: [publish-server.md](publish-server.md).

## Take it back

| You want | |
|---|---|
| the page of before | revert the commit on `main`, wait for `check`, run the workflow again. It takes the games of that commit. *Re-run all jobs* on an older run of `page` also builds its commit anew, for as long as GitHub offers it |
| no page | *Settings > Pages*, the menu with three dots beside the address, *Unpublish site*. The next run of the workflow publishes again |
| no page, and none by mistake | after that, *Actions > page*, the menu with three dots, *Disable workflow* |

What visitors shared are addresses with the script in them. They work again as soon as the page is there under the same address. Nothing of theirs is stored anywhere, so there is nothing to delete.
