#pragma once
#include <stdbool.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <math.h>
#include <ctype.h>
#include <limits.h>
#include <errno.h>
#include <assert.h>
#include <inttypes.h>
#include <time.h>
#include <stdarg.h>
#include <fcntl.h>
#include <unistd.h>
typedef int korp_tid; typedef int korp_mutex; typedef int korp_cond; typedef int korp_thread; typedef int korp_rwlock; typedef int korp_sem; typedef int os_file_handle; typedef void *os_dir_stream; typedef int os_raw_file_handle; typedef int bh_socket_t;
#define BH_APPLET_PRESERVED_STACK_SIZE 4096
#define BH_THREAD_DEFAULT_PRIORITY 0
#define os_thread_local_attribute
#define OS_THREAD_MUTEX_INITIALIZER 0
#define os_getpagesize() 65536
static inline os_file_handle os_get_invalid_handle(void) { return -1; }
#include <poll.h>
typedef struct pollfd os_poll_file_handle; typedef nfds_t os_nfds_t;
typedef struct { int x; } os_timespec_dummy;
#define UINT32_MAX_ UINT32_MAX
