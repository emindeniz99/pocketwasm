// bank DATABASE JOURNAL N | bank DATABASE check: moves money between 50 accounts, one transaction after the other, and says each that is committed. check: the number of the last one, the sum, and what SQLite says of the file.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "sqlite3.h"
static sqlite3 *db;
static void run(const char *sql) { char *e = 0; if (sqlite3_exec(db, sql, 0, 0, &e)) { printf("error %s in %.40s\n", e, sql); fflush(stdout); exit(3); } }
static long long one(const char *sql, char *text) {
	sqlite3_stmt *s; long long r = -1;
	if (sqlite3_prepare_v2(db, sql, -1, &s, 0)) { printf("error %s in %.40s\n", sqlite3_errmsg(db), sql); exit(3); }
	if (sqlite3_step(s) == SQLITE_ROW) { r = sqlite3_column_int64(s, 0); if (text) snprintf(text, 200, "%s", (const char *)sqlite3_column_text(s, 0)); }
	sqlite3_finalize(s); return r;
}
int main(int count, char **a) {
	char text[200] = "";
	if (sqlite3_open_v2(a[1], &db, 6, count > 4 ? 0 : "unix-none")) { printf("error %s\n", sqlite3_errmsg(db)); return 3; }
	run("pragma locking_mode=exclusive; pragma synchronous=full");
	if (!strcmp(a[2], "check")) {
		one("pragma integrity_check", text);
		if (one("select count(*) from sqlite_master where name='account'", 0) == 0) { printf("0 5000 %s\n", text); return 0; }
		printf("%lld ", one("select coalesce(max(id),0) from move", 0)); printf("%lld %s\n", one("select coalesce(sum(money),5000) from account", 0), text);
		sqlite3_close(db); return 0;
	}
	char sql[400]; snprintf(sql, sizeof sql, "pragma journal_mode=%s", a[2]); one(sql, text);
	if (strcmp(text, a[2])) { printf("error journal %s\n", text); return 3; }
	run("begin; create table if not exists account(id integer primary key, money int); create table if not exists move(id integer primary key, note text); insert or ignore into account with recursive n(i) as (select 1 union all select i+1 from n where i<50) select i,100 from n; commit");
	int last = one("select coalesce(max(id),0) from move", 0);
	srand(last + 7);
	for (int i = last + 1; i <= last + atoi(a[3]); i++) {
		int from = rand() % 50 + 1, to = rand() % 50 + 1, n = rand() % 40;
		snprintf(sql, sizeof sql, "begin; update account set money=money-%d where id=%d; update account set money=money+%d where id=%d; insert into move values(%d, hex(zeroblob(%d))); %s commit", n, from, n, to, i, rand() % 3000, i % 5 ? "" : "delete from move where id < (select max(id) from move) - 3;");
		run(sql);
		printf("ok %d\n", i); fflush(stdout);
	}
	sqlite3_close(db);
	return 0;
}
