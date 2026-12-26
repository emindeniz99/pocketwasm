// What a game does with a database: bench FILE (or :memory:). Prints milliseconds for each step.
#include "sqlite3.h"
#include <stdio.h>
#include <stdlib.h>
#include <time.h>

static sqlite3 *db;
static double now(void) { struct timespec t; clock_gettime(CLOCK_MONOTONIC, &t); return t.tv_sec * 1e3 + t.tv_nsec / 1e6; }
static void run(const char *sql) { char *e = 0; if (sqlite3_exec(db, sql, 0, 0, &e)) { printf("WRONG %s: %s\n", sql, e); exit(1); } }
static sqlite3_stmt *prepare(const char *sql) { sqlite3_stmt *s; if (sqlite3_prepare_v2(db, sql, -1, &s, 0)) { printf("WRONG %s: %s\n", sql, sqlite3_errmsg(db)); exit(1); } return s; }
static void step(const char *name, double since, long long result) { printf("%-44s %9.2f ms   %lld\n", name, now() - since, result); fflush(stdout); }

int main(int n, char **a) {
    double t = now();
    if (sqlite3_open(n > 1 ? a[1] : ":memory:", &db)) { printf("WRONG open: %s\n", sqlite3_errmsg(db)); return 1; }
    run("CREATE TABLE item(id INTEGER PRIMARY KEY, name TEXT, kind INTEGER, power REAL)");
    step("open, make a table", t, 0);

    t = now();
    run("BEGIN");
    sqlite3_stmt *s = prepare("INSERT INTO item VALUES(?,?,?,?)");
    for (int i = 1; i <= 10000; i++) {
        char name[32]; int length = snprintf(name, sizeof name, "sword %d", i * 7919 % 10007);
        sqlite3_bind_int(s, 1, i); sqlite3_bind_text(s, 2, name, length, SQLITE_TRANSIENT); sqlite3_bind_int(s, 3, i % 20); sqlite3_bind_double(s, 4, i * 0.5);
        sqlite3_step(s); sqlite3_reset(s);
    }
    sqlite3_finalize(s); run("COMMIT");
    step("write 10,000 rows in one transaction", t, sqlite3_total_changes(db));

    t = now(); run("CREATE INDEX by_name ON item(name)"); step("make an index", t, 0);

    t = now(); long long sum = 0; s = prepare("SELECT power FROM item WHERE id = ?");
    for (int i = 0; i < 1000; i++) { sqlite3_bind_int(s, 1, i * 37 % 10000 + 1); if (sqlite3_step(s) == SQLITE_ROW) sum += (long long)sqlite3_column_double(s, 0); sqlite3_reset(s); }
    sqlite3_finalize(s); step("1,000 lookups by number", t, sum);

    t = now(); sum = 0; s = prepare("SELECT id FROM item WHERE name = ?");
    for (int i = 0; i < 1000; i++) { char name[32]; int length = snprintf(name, sizeof name, "sword %d", i * 10); sqlite3_bind_text(s, 1, name, length, SQLITE_TRANSIENT); if (sqlite3_step(s) == SQLITE_ROW) sum += sqlite3_column_int(s, 0); sqlite3_reset(s); }
    sqlite3_finalize(s); step("1,000 lookups by name", t, sum);

    t = now(); sum = 0; s = prepare("SELECT kind, count(*), avg(power) FROM item GROUP BY kind ORDER BY 3 DESC");
    while (sqlite3_step(s) == SQLITE_ROW) sum += sqlite3_column_int(s, 1) * (long long)sqlite3_column_double(s, 2);
    sqlite3_finalize(s); step("group and average all 10,000 rows", t, sum);

    t = now(); s = prepare("SELECT count(*) FROM item WHERE name LIKE '%99%'"); sqlite3_step(s); sum = sqlite3_column_int(s, 0); sqlite3_finalize(s); step("look into the text of all rows", t, sum);

    t = now(); run("UPDATE item SET power = power + 1 WHERE kind = 3"); step("change 500 rows", t, sqlite3_changes(db));

    t = now(); s = prepare("INSERT INTO item(name, kind, power) VALUES('late', 1, 1)");
    for (int i = 0; i < 10; i++) { sqlite3_step(s); sqlite3_reset(s); }
    sqlite3_finalize(s); step("10 rows, each saved by itself", t, sqlite3_total_changes(db));

    s = prepare("PRAGMA integrity_check"); sqlite3_step(s); printf("integrity: %s, SQLite %s\n", sqlite3_column_text(s, 0), sqlite3_libversion()); sqlite3_finalize(s);
    return sqlite3_close(db);
}
