# words.js in Ruby.
def number(text)
  raise ArgumentError, "no number: #{text}" unless text.match?(/\A\d+\z/)
  text.to_i
end

counts = Hash.new(0)
x = 1
20000.times do
  x = x * 16807 % 2147483647
  counts["w#{x % 500}"] += 1
end
all = counts.sort_by { |word, count| [-count, word] }
all.first(3).each { |word, count| puts "#{word} #{count}" }
hash = all.reduce(0) { |h, (word, count)| (h * 31 + count * word.length) % 1000003 }
puts "#{all.length} words, hash #{hash}"
begin
  puts number("12") + number("30")
  puts number("12x")
rescue ArgumentError => e
  puts e.message
end
puts "Grüße ✓"
