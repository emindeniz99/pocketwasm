<?php
// words.js in PHP.
function number(string $text): int {
    if (!ctype_digit($text)) throw new InvalidArgumentException("no number: $text");
    return (int)$text;
}

$counts = [];
$x = 1;
for ($i = 0; $i < 20000; $i++) {
    // Whole numbers have 32 bits here.
    $x = (int)fmod($x * 16807.0, 2147483647.0);
    $word = "w" . $x % 500;
    $counts[$word] = ($counts[$word] ?? 0) + 1;
}
uksort($counts, fn($a, $b) => $counts[$b] <=> $counts[$a] ?: strcmp($a, $b));
foreach (array_slice($counts, 0, 3) as $word => $count) echo "$word $count\n";
$hash = 0;
foreach ($counts as $word => $count) $hash = ($hash * 31 + $count * strlen($word)) % 1000003;
echo count($counts) . " words, hash $hash\n";
try {
    echo number("12") + number("30"), "\n";
    echo number("12x"), "\n";
} catch (InvalidArgumentException $e) {
    echo $e->getMessage(), "\n";
}
echo "Grüße ✓\n";
