// TLS 1.2 of BearSSL 0.6 in WebAssembly, over the sockets of ../Sockets.cs. It asks again and again in place of waiting for a frame, so the time is the work and the answer of a server beside it.
#include <bearssl.h>
#include <string.h>
#define DOOR(name) __attribute__((import_module("sockets"), import_name(name))) extern
DOOR("send") int net_send(int, const void *, int);
DOOR("receive") int net_receive(int, void *, int);
#include "anchors.h"
#define OUT(name) __attribute__((export_name(name)))
static br_ssl_client_context client;
static br_x509_minimal_context x509;
static br_sslio_context io;
static unsigned char buffer[BR_SSL_BUFSIZE_BIDI], data[1 << 16];
static int is = 0;
static int get(void *c, unsigned char *b, size_t n) { int r; while ((r = net_receive(is, b, n)) == -1); return r > 0 ? r : -1; }
static int put(void *c, const unsigned char *b, size_t n) { int r; while ((r = net_send(is, b, n)) == -1); return r > 0 ? r : -1; }

// aes: 0 takes ChaCha20, 1 AES with GCM. 0 or the error of BearSSL.
OUT("open") int open(int socket, int aes, int entropy) {
  static const uint16_t cha[] = { BR_TLS_ECDHE_ECDSA_WITH_CHACHA20_POLY1305_SHA256, BR_TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256 },
                        gcm[] = { BR_TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256, BR_TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256 };
  is = socket;
  br_ssl_client_init_full(&client, &x509, TAs, TAs_NUM);
  br_x509_minimal_set_time(&x509, 740000, 0); // a day of 2026
  br_ssl_engine_set_suites(&client.eng, aes ? gcm : cha, 2);
  br_ssl_engine_set_buffer(&client.eng, buffer, sizeof buffer, 1);
  br_ssl_engine_inject_entropy(&client.eng, &entropy, sizeof entropy); // a trial: no secret at all
  br_ssl_client_reset(&client, "localhost", 0);
  br_sslio_init(&io, &client.eng, get, 0, put, 0);
  br_sslio_flush(&io);
  return br_ssl_engine_last_error(&client.eng);
}
// Sends so many KB and reads them again. How many bytes differ.
OUT("echo") int echo(int kb) {
  int wrong = 0;
  for (int i = 0; i < kb; i += 16) {
    memset(data, i, 32768);
    br_sslio_write_all(&io, data, 16384); br_sslio_flush(&io);
    if (br_sslio_read_all(&io, data + 16384, 16384) < 0) return -br_ssl_engine_last_error(&client.eng);
    wrong += memcmp(data, data + 16384, 16384) != 0;
  }
  return wrong;
}
