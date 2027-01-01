#!/usr/bin/env bash
# made.sh: the slow parts of the website, which page.yml builds only when something in them changed. A part has a key made of the files that go into it: the same files, the same key, and then the one that an earlier run made is taken.
# made.sh key PART: the key of panel, engine or games in this checkout.
# made.sh only PART: takes all other files out of the checkout. So a part is built from nothing but what its key knows, and a file that is missing in the list below stops the build, in place of leaving an old part online.
# made.sh find PART KEY: where it is already. For panel and engine the run of page.yml that made it, for games the file in the release demo-build. Nothing when it has to be built.
# made.sh -test: whether the keys change when they should, and only then.
set -euo pipefail
cd "$(dirname "$0")/.."

# What goes into each part, as git names files. ":!" takes something out again.
both=(.github/made.sh .github/tools.sh Directory.Build.props LICENSE THIRD-PARTY-NOTICES.md mise.toml mise.lock src ':!src/*.md')
panel=("${both[@]}" samples/scripts ':!samples/scripts/*.md' tools/scripts ':!tools/scripts/*.md' ':!tools/scripts/test' ':!tools/scripts/docs' ':!tools/scripts/scriptc')
engine=("${both[@]}" tools/page/engine tools/page/engine.mjs tools/run ':!tools/run/*.md' tools/typescript ':!tools/typescript/*.md' tools/scripts/panel/parts.mjs)

files() { local -n of="$1"; git ls-files -s -- "${of[@]}"; }
# How page.yml builds them, such as with --aot, belongs to the key too.
how() { grep -E 'tools/page/engine\.mjs -o|tools/scripts/panel/build\.mjs -o|workload install' .github/workflows/page.yml; }
short() { sha256sum | cut -c1-16; }
# The project that Unity opens is all that Unity sees, so its files are the key, with the lines that say which Unity builds it. Left out is what the page brings itself: the scripts of the games, and texts.
games() {
  local work; work="$(mktemp -d)"; tools/page/unity/make.sh "$work/project" > /dev/null
  { (cd "$work/project" && find . -type f ! -name '*.md' ! -name '*.md.meta' ! -path './Packages/*/Samples~/*' ! -path './Assets/Samples/ScriptGames/Resources/*.txt' -print0 | LC_ALL=C sort -z | xargs -0 sha256sum)
    grep -E 'unity-builder@|customImage:|buildMethod:' .github/workflows/games.yml; } | short
  rm -r "$work"
}

case "${1:-} ${2:-}" in
  "key games") games ;;
  "key panel" | "key engine") { files "$2"; how; } | short ;;
  "only panel" | "only engine") LC_ALL=C comm -23 <(git ls-files | LC_ALL=C sort) <(files "$2" | cut -f2 | LC_ALL=C sort) | tr '\n' '\0' | xargs -0 rm -f -- ;;
  "find games") gh api "repos/$GITHUB_REPOSITORY/releases/tags/demo-build" --jq ".assets[] | select(.name == \"games-$3.zip\") | .name" ;;
  "find panel" | "find engine")
    # Only from a run of page.yml on main: others could give a file this name too, such as one of a pull request.
    for run in $(gh api "repos/$GITHUB_REPOSITORY/actions/artifacts?name=$2-$3&per_page=20" --jq '.artifacts[] | select(.expired | not) | .workflow_run.id'); do
      gh api "repos/$GITHUB_REPOSITORY/actions/runs/$run" --jq 'select(.path == ".github/workflows/page.yml" and .head_branch == "main" and .head_repository.full_name == .repository.full_name and (.event == "push" or .event == "workflow_dispatch")) | .id'
    done | head -n 1 ;;
  "-test ")
    work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT; git worktree add -q --detach "$work/tree" HEAD; cp .github/made.sh "$work/tree/.github/"; cd "$work/tree"
    all() { git add -A; echo "$(.github/made.sh key panel) $(.github/made.sh key engine) $(.github/made.sh key games)"; }
    changes() { # FILE and which keys it changes
      local old new got=""; read -ra old <<< "$first"; echo "// changed" >> "$1"; read -ra new <<< "$(all)"; git checkout -q HEAD -- "$1" 2> /dev/null || rm "$1"
      [ "${old[0]}" = "${new[0]}" ] || got+=" panel"; [ "${old[1]}" = "${new[1]}" ] || got+=" engine"; [ "${old[2]}" = "${new[2]}" ] || got+=" games"
      [ "$got" = "${2:+ $2}" ] || { echo "WRONG $1 changes:$got, and not: $2"; exit 1; }
    }
    first="$(all)"; [ "$first" = "$(all)" ] || { echo "WRONG: two looks at the same files give two keys"; exit 1; }
    changes src/PocketWasm/Store.cs "panel engine games"; changes tools/scripts/csharp/Script.cs panel; changes samples/scripts/offer.ts panel; changes tools/page/engine/Game.cs engine
    changes unity/Samples/ScriptGames/SolidView.cs games; changes tools/page/unity/DemoPage.cs games
    for one in docs/use.md README.md site/src/front.css tools/page/page/page.js unity/Samples/ScriptGames/Resources/topple.js.txt unity/README.md test/Use/Program.cs CHANGELOG.md; do changes "$one" ""; done
    cd ..; git -C tree worktree remove --force "$work/tree"; echo "made.sh says what it should" ;;
  *) sed -n '2,6s/^# //p' "$0"; exit 2 ;;
esac
