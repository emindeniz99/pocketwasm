// lines.c: reads what qemu -d exec,nochain,page writes, one line for each instruction, and gives the first map of memory and how often each address ran.
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#define SIZE (1u << 22)
static unsigned long at[SIZE], times[SIZE];
int main(void)
{
    char line[4096];
    while (fgets(line, sizeof line, stdin))
    {
        char *p = strncmp(line, "Trace ", 6) ? 0 : strchr(line, '[');
        if (!p)
        {
            unsigned long a, b;
            if (sscanf(line, "%lx-%lx", &a, &b) == 2 && strstr(line, "r"))
                printf("map %s", line);
            continue;
        }
        p = strchr(p, '/');
        unsigned long pc = strtoul(p + 1, 0, 16), i = pc >> 2 & SIZE - 1;
        while (times[i] && at[i] != pc)
            i = i + 1 & SIZE - 1;
        at[i] = pc;
        times[i]++;
    }
    for (unsigned long i = 0; i < SIZE; i++)
        if (times[i])
            printf("%lx %lu\n", at[i], times[i]);
}
