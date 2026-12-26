#!/usr/bin/env python3
"""find_code.py FILE OLD NEW: puts NEW where OLD stands in a file of C#, and fails unless OLD stands there once.

OLD is code, not text: blanks, line breaks, comments and a comma before a closing brace do not count, so it is found however the file is formatted. At its end a line such as #if may be cut short. Other scripts import find and replace.
A piece of a string that OLD cuts in the middle is looked for as it is, because no formatter changes that.
"""
import functools
import re
import sys

# A comment, a line of the preprocessor, a string (with $ and braces: up to its end, one string inside of a brace allowed), a character, a word or number, an operator.
TOKEN = re.compile(r"""
    (?P<skip> \s+ | //[^\n]* | /\*.*?\*/ )
  | (?P<line> (?<![^\n]) [ \t]* \#[^\n]* )
  | \$@"(?:[^"]|"")*" | @\$"(?:[^"]|"")*" | @"(?:[^"]|"")*"
  | \$"(?:\{\{|\}\}|\{(?:[^{}"]|"(?:[^"\\\n]|\\.)*")*\}|[^"\\{\n]|\\.)*"
  | "(?:[^"\\\n]|\\.)*" | '(?:[^'\\\n]|\\.)+'
  | \w+
  | <<= | >>= | \?\?= | => | == | != | <= | >= | && | \|\| | \+\+ | -- | \+= | -= | \*= | /= | %= | &= | \|= | \^= | \?\? | \?\. | << | >> | ::
  | .
""", re.X | re.S)


@functools.lru_cache(maxsize=256)
def tokens(code):
    """The words of the code and where each begins and ends."""
    words, places = [], []
    # Lines of the preprocessor come first: the blanks before one must not take it.
    at = 0
    while at < len(code):
        begins = at == 0 or code[at - 1] == "\n"
        m = re.compile(r"[ \t]*#[^\n]*").match(code, at) if begins else None
        if m:
            words.append(" ".join(m[0].split()))
        else:
            m = re.compile(r"\n|[^\S\n]+").match(code, at) or TOKEN.match(code, at)
            if m[0].isspace() or m.re is TOKEN and m.lastgroup == "skip":
                at = m.end()
                continue
            if m[0] == "}" and words and words[-1] == ",":
                words.pop()
                places.pop()
            words.append(m[0])
        places.append((m.end() - len(m[0].lstrip()), m.end()))
        at = m.end()
    return words, places


def find(code, old):
    """All places where old stands: from where to where."""
    words, places = tokens(code)
    wanted, _ = tokens(old)
    if wanted:
        n, last = len(wanted) - 1, wanted[-1]
        found = []
        for i in range(len(words) - n):
            if words[i:i + n] == wanted[:-1]:
                start, end = places[i + n]
                if words[i + n] == last:
                    found.append((places[i][0], end))
                elif last.startswith("#") and code.startswith(last, start):
                    found.append((places[i][0], start + len(last)))
        if found:
            return found
    return [(m.start(), m.end()) for m in re.finditer(re.escape(old), code)]


def replace(code, old, new, once=True):
    """The code with new for old. once: old has to stand there exactly once; else its first place counts."""
    found = find(code, old)
    if not found or once and len(found) > 1:
        raise ValueError("stands there %d times: %s" % (len(found), old))
    start, end = found[0]
    return code[:start] + new + code[end:]


if __name__ == "__main__":
    if len(sys.argv) != 4:
        sys.exit(__doc__)
    with open(sys.argv[1], encoding="utf-8") as f:
        text = f.read()
    try:
        text = replace(text, sys.argv[2], sys.argv[3])
    except ValueError as e:
        sys.exit("%s: %s" % (sys.argv[1], e))
    with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
