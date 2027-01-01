#!/usr/bin/env bash
# parts.sh: reads the names of changed files, a line for each, and says which jobs of check.yml they need. A name that it does not know needs all of them, so a new folder is safe without a line here.
# parts.sh -test: whether it says what it should.
set -euo pipefail

parts() {
  local name pages="" all=""
  while IFS= read -r name; do
    case "$name" in
      "") ;;
      # Texts that no test reads. The links and the index of research are looked at in each run.
      docs/research/*.md | docs/research/*.png | docs/research/*.jpg | docs/research/*.svg | docs/roadmap.md | docs/decisions.md | CHANGELOG.md | AGENTS.md | LICENSE) ;;
      .github/ISSUE_TEMPLATE/* | .github/pull_request_template.md | .github/workflows/page.yml | .github/workflows/long.yml | .github/workflows/release.yml | .github/workflows/server.yml | .github/workflows/games.yml | .github/made.sh) ;;
      # Pages that tests outside of the part pages play.
      docs/browser.md | docs/languages.md | docs/lua.md | docs/repairs.md | docs/sql.md) all=1 ;;
      docs/*/*) all=1 ;;
      docs/*.md | unity/*.md | README.md | CONTRIBUTING.md | SECURITY.md) pages=1 ;;
      site/* | test/Pages/* | test/ScriptGames/* | tools/page/* | tools/live/* | unity/Samples/ScriptGames/WebPage~/* | unity/Samples/ScriptGames/Resources/*.txt) pages=1 ;;
      *) all=1 ;;
    esac
  done
  if [ -n "$all" ]; then
    echo 'jobs=[{"name":"core and the official tests","parts":"core spec"},{"name":"components and WASI","parts":"components"},{"name":"hostile modules, modules as C#, and the pages","parts":"safety compiled pages"}]'
  elif [ -n "$pages" ]; then echo 'jobs=[{"name":"the pages","parts":"pages"}]'
  else echo 'jobs=[]'; fi
  echo "all=$all"
}

if [ "${1:-}" = -test ]; then
  is() { local want="$1" got; shift; got="$(printf '%s\n' "$@" | parts | sed -n 's/^jobs=//p' | grep -o '"parts":"[^"]*"' | cut -d'"' -f4 | tr '\n' ',' || true)"; [ "$got" = "$want" ] || { echo "WRONG $*: $got and not $want" >&2; exit 1; }; }
  every="core spec,components,safety compiled pages,"
  is "" docs/research/2026-12-31-one.md docs/research/README.md docs/research/one/board.jpg CHANGELOG.md docs/roadmap.md
  is "" ""
  is "pages," docs/use.md docs/research/2026-12-31-one.md
  is "pages," site/guides.mjs; is "pages," unity/README.md; is "pages," tools/page/page/page.js; is "pages," 'unity/Samples/ScriptGames/WebPage~/style.css'
  is "$every" src/PocketWasm/Store.cs CHANGELOG.md; is "$every" docs/use.md src/PocketWasm/Store.cs
  is "$every" docs/research/one/run.sh; is "$every" docs/lua.md; is "$every" tools/scripts/docs/programmer.md; is "$every" plugins/files/README.md
  is "$every" .github/workflows/check.yml; is "$every" .github/parts.sh; is "$every" mise.lock; is "$every" unity/Samples/ScriptGames/Stage.cs
  is "$every" a-new-folder/file.md; is "$every" everything
  echo "parts.sh says what it should"
else parts; fi
