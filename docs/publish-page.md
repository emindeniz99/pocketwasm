# Publish the page to try it

For the maintainer. [tools/page](../tools/page/README.md) makes the page, and the workflow [page.yml](../.github/workflows/page.yml) puts it on GitHub Pages. It runs only when you start it. **Nobody has run it yet:** the first run is its first test.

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

## Take it back

| You want | |
|---|---|
| the page of before | revert the commit on `main`, wait for `check`, run the workflow again. *Re-run all jobs* on an older run of `page` also builds its commit anew, for as long as GitHub offers it |
| no page | *Settings > Pages*, the menu with three dots beside the address, *Unpublish site*. The next run of the workflow publishes again |
| no page, and none by mistake | after that, *Actions > page*, the menu with three dots, *Disable workflow* |

What visitors shared are addresses with the script in them. They work again as soon as the page is there under the same address. Nothing of theirs is stored anywhere, so there is nothing to delete.
