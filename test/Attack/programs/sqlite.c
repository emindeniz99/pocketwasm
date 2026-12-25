// Reads a database of SQLite's own fuzz tests (test/fuzzdata*.db) from the standard input, runs each SQL text in it in a new database in memory, and prints a hash of all rows and messages.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "sqlite3.h"

static unsigned h; static int rows;
static void add(const char *s) { do h = (h ^ (unsigned char)*s) * 16777619u; while (*s++); }
static int row(void *p, int n, char **v, char **names) { rows++; for (int i = 0; i < n; i++) { add(names[i]); add(v[i] ? v[i] : "NULL"); } return rows > 2000; }
static int stop(void *p) { return ++*(int *)p > 200; }

int main(int argc, char **argv) {
	size_t size = 0, room = 1 << 22;
	unsigned char *file = sqlite3_malloc64(room);
	for (size_t got; (got = fread(file + size, 1, room - size, stdin)) > 0;) { size += got; if (size == room) file = sqlite3_realloc64(file, room *= 2); }
	int part = atoi(argv[1]), of = atoi(argv[2]);
	sqlite3 *all; sqlite3_stmt *each;
	if (sqlite3_open(":memory:", &all) || sqlite3_deserialize(all, "main", file, size, room, SQLITE_DESERIALIZE_FREEONCLOSE | SQLITE_DESERIALIZE_RESIZEABLE)) { printf("no database: %s\n", sqlite3_errmsg(all)); return 1; }
	if (sqlite3_prepare_v2(all, "SELECT sqlid, sqltext FROM xsql WHERE sqlid % ?1 = ?2 ORDER BY sqlid", -1, &each, 0)) { printf("no texts: %s\n", sqlite3_errmsg(all)); return 1; }
	sqlite3_bind_int(each, 1, of); sqlite3_bind_int(each, 2, part);
	while (sqlite3_step(each) == SQLITE_ROW) {
		sqlite3 *one; char *message = 0, *text = strndup((const char *)sqlite3_column_blob(each, 1), sqlite3_column_bytes(each, 1)); int steps = 0;
		sqlite3_open(":memory:", &one);
		sqlite3_limit(one, SQLITE_LIMIT_LENGTH, 100000); sqlite3_limit(one, SQLITE_LIMIT_VDBE_OP, 25000); sqlite3_progress_handler(one, 1000, stop, &steps);
		h = 2166136261u; rows = 0;
		int code = sqlite3_exec(one, text, row, 0, &message);
		if (message) add(message);
		printf("%d: %d %d %08x\n", sqlite3_column_int(each, 0), code, rows, h);
		sqlite3_free(message); sqlite3_close(one); free(text);
	}
	sqlite3_finalize(each); sqlite3_close(all);
	return 0;
}
