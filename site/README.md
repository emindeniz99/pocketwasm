# The website

[emindeniz99.github.io/pocketwasm](https://emindeniz99.github.io/pocketwasm/): a front page, the guides with a menu and a search, and below them the page to write a script, the games made of scripts and the event demo, which [tools/page](../tools/page/README.md) makes. It is a folder of plain files. Nothing in it comes from another server, and nobody counts visitors.

You need Node 22 or newer and pnpm 12, in the root of the repository:

```sh
pnpm --dir site install --frozen-lockfile    # once
node site/build.mjs -o out/site --only       # the front page and the guides, in seconds
python3 -m http.server 8080 --bind 127.0.0.1 --directory out
```

The links begin with `/pocketwasm/`, so for a look at home build it with `BASE=/site/` in front, and open `http://127.0.0.1:8080/site/`. Without `--only` the whole site is there, with the running game and the engine: the options are those of [tools/page/build.mjs](../tools/page/README.md), and so is what it needs.

| Address | What | Where it comes from |
|---|---|---|
| `/` | the front page | `src/pages/index.astro`, its words in `src/words.mjs` |
| `/docs/NAME/` | the guides | the Markdown of this repository, `guides.mjs` says which |
| `/docs/NAME.md`, `/llms.txt`, `/llms-full.txt` | the same for AI agents, as plain Markdown | `sync.mjs` |
| `/play/`, `/events/`, `/game/` | the page with scripts and plugins, the event demo, the games | `src/pages`, and what runs on them from `tools/page` |
| `/panel/` | the panel for events | `tools/page` |

An address of before, `/#js=...`, goes to `/play/` with its script.

## A guide

**Each guide is written once, as Markdown in this repository.** `sync.mjs` makes the pages out of it at each build: links between guides lead to pages, and all others to GitHub. A new `.md` file needs a line in `guides.mjs`, in the menu with a short title and one sentence, or in the list of what is left out, with a reason. Otherwise `test/check.sh pages` fails. It also fails for a link or a heading that is not there.

## The look

| | |
|---|---|
| `public/look/look.css` | all colours, typefaces, corners and shadows, as variables. All pages have this file, also those of `tools/page` |
| `public/look/head.css` | what all pages have: the head, the sky and the hill, the foot, the slider, a game on the whole screen |
| `public/look/page.css` | buttons, fields, code, the white card and the phone, for the front page and the pages of `tools/page` |
| `public/look/light.js` | light or dark, before the first picture of a page, and the button for it. The browser remembers it |
| `src/head.mjs`, `src/band.mjs` | write the head, the sky, the hill and the foot for all pages, the guides and those of `tools/page` too. A new tab is one word there |
| `src/art.mjs` | all drawings, the logo and the mascot. Nothing else draws one |
| `src/front.css` | where things stand on the front page, and on the page for a wrong address |
| `src/docs` | Starlight in these colours |
| `public/pictures`, `logo`, `../docs/pictures` | pictures of the running demos, the logo as files, the two pictures of the README. `pictures.mjs` makes all that show the script of the front page, and `film.mjs` the film of the arena |

[DESIGN.md](DESIGN.md) says what each colour means, when the cube moves, and what not to do.

**A page with a tool** on a white card is `src/parts/Tool.astro`, with its words as properties.

**The front page only puts parts together.** What moves is in `src/parts`, and finds its place by names such as `data-live="pull"`, so another page can hold the same parts:

- `live.js`: a form that changes a script, and the running game of the event demo, in a frame, that gets this script letter for letter. Before the game is there, pictures of it follow the form. On a computer the game loads when all else is there. On a phone, on a slow or saving connection, and for somebody who wants no motion it waits for a button.
- `film.js`: a film without sound that runs while somebody sees it, and has a button that stops it. It is H.264, and VP9 for a browser without that. No animated AVIF: it stood still and black on an iPhone.
- `try.js`: a script in the real engine, in TypeScript or Lua, which loads when somebody presses *Run*, and on a server when the site was built with `--server`. What Lua needs loads when somebody runs Lua.

**The first script stands there in four languages,** the files of `src/rule`. What the form changes is the same in each, the game gets the TypeScript without its types, and [test/Rule](../test/Rule/run.sh) plays all of them. Their tabs are radio buttons, so they work without JavaScript. A new language is a file there, a line in `src/words.mjs` and two in `page.css`.

**Numbers and code on the front page come from the repository.** `src/words.mjs` looks for them in the README, in the guides and in the samples. When a sentence there is gone, the build stops and says which.

## Names of files

GitHub tells each browser to keep a file for ten minutes. On 2027-01-01 a new front page came to a phone that still had the old `look/head.css`, and it stood there without its layout. So now:

- **Each file that is no page has its content in its name:** `look.3f2a9c1b7d/head.css`, `kit.3f2a9c1b7d.json`. `names.mjs` does it as the last step of `build.mjs`, for a folder as a whole. In the sources all keeps its plain name. A file that is asked for by its plain name is not there, so a test finds it.
- **Pages keep their addresses,** and so do the texts for agents, `pictures/share.png` and what a home screen has.
- **The files of the last three versions stay online** (`--before`, `builds.json`), for a page that the browser kept or that somebody has open. When a page is older still and wants a file, it says that it has to be loaded again.

## Test

- `site/check.sh`: the list of guides, all links and anchors, the numbers. Ten seconds and no browser. It is a part of `test/check.sh pages`.
- `node site/links.mjs out/site`: the same for a whole folder.
- `node site/back.mjs out/site`: somebody who was there before the new version comes back, to each page.
- `node site/test.mjs out/site`: the folder in Chromium with [Playwright](https://playwright.dev): each page on a phone and a computer, light and dark, how strong the letters are, the way from each page through all tabs, with the same head at the same place everywhere, the button for light and dark, the game and its form, the game on the whole screen and on its side, what a phone needs for its home screen, the script, old addresses, the search, the page without JavaScript, and how much a first visit loads. A second folder behind it gets pictures.

**What no test here sees: Safari on an iPhone,** 26 and later. In the iPhone simulator or on a phone, each in light and in dark:

1. `/`, `/docs/scripts/`, `/events/`, `/game/`, `/play/` and a wrong address such as `/docs/none/`: the status bar and the ground behind the buttons below are the blue of the head, at the top, in the middle and at the end of the page, and do not change while one scrolls.
2. Pull the page down at its top and up at its end: blue both times, no white.
3. Press the button for light and dark, then go to another page: the bars follow at once, and no page shows the other colour first. Open the menu *All guides* in a guide and close it: the bars are blue again.
4. `/game/` and `/events/`: *Full screen*, turn the phone, turn it back, *Close*. The game fills the window, its picture is not stretched, and the page stands where it stood.
5. `/game/`: choose a game, *Share > Add to Home Screen*, and open it from there: it begins with that game, without the bar of the browser, and nothing is hidden behind the status bar.

## Another place

`BASE=/some/folder/` in front of `node site/build.mjs` builds the site for that address. Each one but `/pocketwasm/` is for a look, and its pages ask search engines to leave them alone. [How to publish](../docs/publish-page.md).
