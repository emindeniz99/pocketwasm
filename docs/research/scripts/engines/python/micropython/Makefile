# make MICROPYTHON_TOP=...: the C files of MicroPython with their names, in ./micropython_embed, and the modules of manifest.py in build-embed/frozen_content.c.
EXTRA = modre modjson modrandom modbinascii modheapq
SRC_QSTR += $(EXTRA:%=extmod/%.c)
FROZEN_MANIFEST = manifest.py
MPY_LIB_DIR = $(MICROPYTHON_TOP)/lib/micropython-lib
include $(MICROPYTHON_TOP)/ports/embed/embed.mk
all: $(BUILD)/frozen_content.c
