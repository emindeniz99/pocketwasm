// calls SEED N FOLDER: random calls of POSIX on a few names, and what each says. The same source runs on Linux and as a program of WASI, and both have to print the same.
#include <dirent.h>
#include <errno.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/stat.h>
#include <unistd.h>
static unsigned seed; static unsigned r(unsigned n) { seed = seed * 1103515245 + 12345; return (seed >> 12) % n; }
static const char *said(void) {
	switch (errno) { case ENOENT: return "ENOENT"; case EEXIST: return "EEXIST"; case ENOTDIR: return "ENOTDIR"; case EISDIR: return "EISDIR"; case ENOTEMPTY: return "ENOTEMPTY"; case EINVAL: return "EINVAL"; case EBADF: return "EBADF"; case ENAMETOOLONG: return "ENAMETOOLONG"; case EBUSY: return "EBUSY"; }
	static char b[20]; snprintf(b, 20, "E%d", errno); return b;
}
static const char *root; static char paths[2][300];
static const char *path(int i) {
	static const char *parts[] = { "a", "b", "c", "d", "a", "b", "", ".", ".." };
	char *p = paths[i]; int n = r(3) + 1, deep = 0; strcpy(p, root);
	for (int k = 0; k < n; k++) { int w = r(r(4) ? 6 : 9); if (w == 8 && !deep) w = 0; if (k == 0 || k == n - 1) w = r(6); /* what stands at the end is in Tests.cs */ deep += w < 6 ? 1 : w == 8 ? -1 : 0; strcat(p, "/"); strcat(p, parts[w]); }
	return p;
}
static int cmp(const void *a, const void *b) { return strcmp(*(char **)a, *(char **)b); }
static void list(const char *p) {
	DIR *d = opendir(p); if (!d) { printf("%s", said()); return; }
	char *all[200]; int n = 0; struct dirent *e; while ((e = readdir(d)) && n < 200) { char b[300]; snprintf(b, 300, "%s%s", e->d_name, e->d_type == DT_DIR ? "/" : ""); all[n++] = strdup(b); }
	closedir(d); qsort(all, n, sizeof *all, cmp); for (int i = 0; i < n; i++) { printf("%s ", all[i]); free(all[i]); }
}
static void walk(const char *p) {
	struct stat s; if (stat(p, &s)) { printf(" %s?%s", p + strlen(root), said()); return; }
	if (!S_ISDIR(s.st_mode)) { int f = open(p, O_RDONLY); unsigned h = 0; char b[4096]; long n, all = 0; while ((n = read(f, b, 4096)) > 0) { for (long i = 0; i < n; i++) h = h * 31 + b[i]; all += n; } close(f); printf(" %s:%ld:%ld:%x", p + strlen(root), (long)s.st_size, all, h); return; }
	printf(" %s/", p + strlen(root)); DIR *d = opendir(p); char *all[200]; int n = 0; struct dirent *e; while ((e = readdir(d)) && n < 200) if (strcmp(e->d_name, ".") && strcmp(e->d_name, "..")) { char b[600]; snprintf(b, 600, "%s/%s", p, e->d_name); all[n++] = strdup(b); }
	closedir(d); qsort(all, n, sizeof *all, cmp); for (int i = 0; i < n; i++) { walk(all[i]); free(all[i]); }
}
int main(int count, char **a) {
	seed = atoi(a[1]); int n = atoi(a[2]), files[6]; root = a[3]; for (int i = 0; i < 6; i++) files[i] = -1;
	static char b[20000];
	for (int i = 0; i < n; i++) {
		int w = r(22), k = r(6), f = files[k]; long v = 0; errno = 0; printf("%d ", i);
		if (w < 3) { const char *p = path(0); v = mkdir(p, 0777); printf("mkdir %s", p + strlen(root)); }
		else if (w == 3) { const char *p = path(0); v = rmdir(p); printf("rmdir %s", p + strlen(root)); }
		else if (w == 4) { const char *p = path(0); v = unlink(p); printf("unlink %s", p + strlen(root)); }
		else if (w < 7) { const char *p = path(0), *q = path(1); v = rename(p, q); printf("rename %s %s", p + strlen(root), q + strlen(root)); }
		else if (w < 11) { int how[] = { O_RDONLY, O_RDWR | O_CREAT, O_RDWR | O_CREAT | O_TRUNC, O_WRONLY | O_CREAT | O_APPEND, O_RDWR | O_CREAT | O_EXCL, O_RDWR, O_RDONLY | O_DIRECTORY }; int h = r(7); const char *p = path(0); if (f >= 0) close(f); files[k] = v = open(p, how[h], 0666); if (v >= 0) v = 0; printf("open %d %s how %d", k, p + strlen(root), h); }
		else if (w < 14) { int l = r(3) ? r(500) : r(20000); memset(b, 'a' + r(26), l); v = write(f, b, l); printf("write %d %d", k, l); }
		else if (w == 14) { int l = r(9000); v = read(f, b, l); unsigned h = 0; for (long j = 0; j < v; j++) h = h * 31 + b[j]; printf("read %d %d %x", k, l, h); }
		else if (w == 15) { int how = r(3); long to = (int)r(30000) - (how ? 15000 : 0); v = lseek(f, to, how); printf("lseek %d %ld %d", k, to, how); struct stat s; if (f >= 0 && !fstat(f, &s) && S_ISDIR(s.st_mode)) v = errno = 0; }
		else if (w == 16) { long to = r(40000); v = ftruncate(f, to); printf("ftruncate %d %ld", k, to); }
		else if (w == 17) { v = close(f); files[k] = -1; printf("close %d", k); }
		else if (w == 18) { long at = r(30000); int l = r(3000); memset(b, 'A' + r(26), l); struct stat s; int is = f >= 0 && fcntl(f, F_GETFL) & O_APPEND; v = is ? 0 : pwrite(f, b, l, at); printf("pwrite %d %d %ld", k, l, at); }
		else if (w == 19) { long at = r(40000); v = pread(f, b, 3000, at); unsigned h = 0; for (long j = 0; j < v; j++) h = h * 31 + b[j]; printf("pread %d %ld %x", k, at, h); }
		else if (w == 20) { const char *p = path(0); struct stat s; v = stat(p, &s); printf("stat %s %s %ld", p + strlen(root), v ? "" : S_ISDIR(s.st_mode) ? "folder" : "file", v || S_ISDIR(s.st_mode) ? 0 : (long)s.st_size); }
		else { const char *p = path(0); printf("list %s ", p + strlen(root)); list(p); v = 0; }
		printf(" = %ld %s\n", v, v >= 0 ? "" : (w > 10 && w < 20) || w == 5 || w == 6 ? "fails" : said());
		if (i % 10 == 9 || i == n - 1) { printf("all"); walk(root); printf("\n"); }
	}
	return 0;
}
