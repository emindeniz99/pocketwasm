// A program for test/run.sh: it writes a file and reads it again.
#include <stdio.h>

int main(void) {
	char text[100] = "";
	FILE *f = fopen("/words.txt", "w");
	if (!f) { perror("words.txt"); return 1; }
	fputs("written and read", f);
	fclose(f);
	f = fopen("/words.txt", "r");
	if (!f || !fgets(text, sizeof text, f)) { perror("words.txt"); return 1; }
	printf("c says hello world: %s\n", text);
	return 0;
}
