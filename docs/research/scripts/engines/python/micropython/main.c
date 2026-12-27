// Runs the script that comes as input.
#include <stdio.h>
#include <stdlib.h>
#include "port/micropython_embed.h"
#include "py/builtin.h"
#include "py/lexer.h"
#include "py/mperrno.h"
#include "py/runtime.h"
#include "py/stackctrl.h"

// There are no files.
static mp_obj_t open_none(size_t n, const mp_obj_t *a, mp_map_t *names) { mp_raise_OSError(MP_ENOENT); }
MP_DEFINE_CONST_FUN_OBJ_KW(mp_builtin_open_obj, 1, open_none);

mp_import_stat_t mp_import_stat(const char *path) { return MP_IMPORT_STAT_NO_EXIST; }
mp_lexer_t *mp_lexer_new_from_file(qstr name) { mp_raise_OSError(MP_ENOENT); }

// How much more memory one step may take: the limit of the store ends it.
size_t gc_get_max_new_split(void) { return 16 << 20; }

static char heap[256 * 1024];

int main(void) {
  size_t size = 0, room = 1 << 16;
  char *text = malloc(room);
  for (size_t n; (n = fread(text + size, 1, room - size - 1, stdin)) > 0;) {
    size += n;
    if (room - size < 2) text = realloc(text, room *= 2);
  }
  text[size] = 0;
  int top;
  mp_embed_init(heap, sizeof heap, &top);
  mp_stack_set_limit(256 * 1024);
  setvbuf(stdout, 0, _IONBF, 0);
  mp_embed_exec_str(text);
  return 0;
}
