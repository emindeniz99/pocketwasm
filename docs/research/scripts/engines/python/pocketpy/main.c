// Runs the script that comes as input.
#include <stdio.h>
#include <stdlib.h>
#include "pocketpy.h"

int main(void) {
  size_t size = 0, room = 1 << 16;
  char *text = malloc(room);
  for (size_t n; (n = fread(text + size, 1, room - size - 1, stdin)) > 0;) {
    size += n;
    if (room - size < 2) text = realloc(text, room *= 2);
  }
  text[size] = 0;
  setvbuf(stdout, 0, _IONBF, 0);
  py_initialize();
  if (!py_exec(text, "game", EXEC_MODE, NULL)) py_printexc();
  fflush(stdout);
  return 0;
}
