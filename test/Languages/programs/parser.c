// tree-sitter as a program that takes its grammars as libraries, for SideModules.cs: parse(language, text, length) gives the tree of a text. language is a pointer to the function of the grammar.
#include <stdlib.h>
#include <string.h>
#include <tree_sitter/api.h>

typedef const TSLanguage *(*Language)(void);

__attribute__((export_name("parse"))) char *parse(Language language, const char *text, int length) {
	TSParser *parser = ts_parser_new();
	if (!ts_parser_set_language(parser, language())) return 0;
	TSTree *tree = ts_parser_parse_string(parser, NULL, text, length);
	char *said = ts_node_string(ts_tree_root_node(tree));
	ts_tree_delete(tree);
	ts_parser_delete(parser);
	return said;
}
