# words.js in Python.
def number(text):
    if not text.isdigit():
        raise ValueError("no number: " + text)
    return int(text)


counts = {}
x = 1
for i in range(20000):
    x = x * 16807 % 2147483647
    word = "w" + str(x % 500)
    counts[word] = counts.get(word, 0) + 1
ordered = sorted(counts.items(), key=lambda e: (-e[1], e[0]))
for word, count in ordered[:3]:
    print(word, count)
hash = 0
for word, count in ordered:
    hash = (hash * 31 + count * len(word)) % 1000003
print(f"{len(ordered)} words, hash {hash}")
try:
    print(number("12") + number("30"))
    print(number("12x"))
except ValueError as e:
    print(e)
print("Grüße ✓")
