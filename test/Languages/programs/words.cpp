// words.js in C++, with exceptions.
#include <algorithm>
#include <iostream>
#include <stdexcept>
#include <string>
#include <unordered_map>
#include <vector>

static int number(const std::string &text) {
	size_t end = 0;
	int n = std::stoi(text, &end);
	if (end != text.size()) throw std::runtime_error("no number: " + text);
	return n;
}

int main() {
	std::unordered_map<std::string, int> counts;
	long long x = 1;
	for (int i = 0; i < 20000; i++) {
		x = x * 16807 % 2147483647;
		counts["w" + std::to_string(x % 500)]++;
	}
	std::vector<std::pair<std::string, int>> all(counts.begin(), counts.end());
	std::sort(all.begin(), all.end(), [](auto &a, auto &b) { return a.second != b.second ? a.second > b.second : a.first < b.first; });
	for (int i = 0; i < 3; i++) std::cout << all[i].first << " " << all[i].second << "\n";
	int hash = 0;
	for (auto &[word, count] : all) hash = (hash * 31 + count * (int)word.size()) % 1000003;
	std::cout << all.size() << " words, hash " << hash << "\n";
	try {
		std::cout << number("12") + number("30") << "\n";
		std::cout << number("12x") << "\n";
	} catch (const std::exception &e) {
		std::cout << e.what() << "\n";
	}
	std::cout << "Grüße ✓" << std::endl;
}
