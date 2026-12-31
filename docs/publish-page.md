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

The page links to [three games](../unity/script-games.md) that Unity built. **The build is not in git:** it is `games.zip` in the release `demo-build`, a preview that is no version of the engine. It is needed anew only when the C# of the games or of the engine changed, and not for a script.

1. Build it on a computer with Unity and its WebGL module: [the third part of this list](../unity/MAC.md#the-games-made-of-scripts). **Unity writes the path of its own folder into the build,** 16 times in messages of its C++. This in an editor script before the build takes it out: `PlayerSettings.SetAdditionalIl2CppArgs("--compiler-flags=-fmacro-prefix-map=" + EditorApplication.applicationContentsPath + "=Unity");`
2. Zip what is inside of the folder, with `index.html` at the top: `cd ~/script-games/web && zip -qr -X ../games.zip .`
3. The first time: `gh release create demo-build --prerelease --latest=false --title "Build of the demo page" --notes "The games of the demo page, built by Unity. No version of PocketWasm." games.zip`. Later: `gh release upload demo-build games.zip --clobber`.
4. Write the sum into `tools/page/games.sum`: `sha256sum games.zip > tools/page/games.sum`, on a Mac `shasum -a 256`. Commit it. The workflow takes no other file.
5. Publish as above.

## The button for a server

*Run it on a server too* is on the page as soon as the variable `SERVER` of the repository has the address of a Worker: [publish-server.md](publish-server.md).

## Take it back

| You want | |
|---|---|
| the page of before | revert the commit on `main`, wait for `check`, run the workflow again. *Re-run all jobs* on an older run of `page` also builds its commit anew, for as long as GitHub offers it |
| no page | *Settings > Pages*, the menu with three dots beside the address, *Unpublish site*. The next run of the workflow publishes again |
| no page, and none by mistake | after that, *Actions > page*, the menu with three dots, *Disable workflow* |

What visitors shared are addresses with the script in them. They work again as soon as the page is there under the same address. Nothing of theirs is stored anywhere, so there is nothing to delete.
