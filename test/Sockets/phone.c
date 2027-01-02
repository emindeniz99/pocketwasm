// What phones do in another way than Linux, for the tests of src/PocketWasm/Sockets.cs: docs/research/2027-01-02-what-the-phones-found.md. Each of these was a fault of ours that only a phone showed. phone.sh puts it below the program.
// Android: the phone has the name localhost, and the answer for it is the address of its network card. Apple: a send after a reset says "shut down"; a socket for UDP sends 9216 bytes before one asks for more room, and one with room takes a packet that is too large and loses it.
#define _GNU_SOURCE
#include <dlfcn.h>
#include <errno.h>
#include <netdb.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/types.h>
#include <unistd.h>

#define REAL(name) __typeof__(&name) real = (__typeof__(&name))dlsym(RTLD_NEXT, #name)
#define IS(fd) ((unsigned)(fd) < 65536 && room[fd])

// Of a socket for UDP: how much it may send in one packet. 0: another socket.
static int room[65536];

int gethostname(char *name, size_t length) { strncpy(name, "localhost", length); return 0; }
int getaddrinfo(const char *name, const char *service, const struct addrinfo *hints, struct addrinfo **found) {
	REAL(getaddrinfo);
	return real(name && !strcmp(name, "localhost") ? "192.0.2.1" : name, service, hints, found);
}
int socket(int domain, int type, int protocol) {
	REAL(socket);
	int fd = real(domain, type, protocol);
	if (fd >= 0 && fd < 65536) room[fd] = (type & 15) == SOCK_DGRAM ? 9216 : 0;
	return fd;
}
int setsockopt(int fd, int level, int name, const void *value, socklen_t length) {
	REAL(setsockopt);
	if (IS(fd) && level == SOL_SOCKET && name == SO_SNDBUF) room[fd] = *(const int *)value;
	return real(fd, level, name, value, length);
}
int getsockopt(int fd, int level, int name, void *value, socklen_t *length) {
	REAL(getsockopt);
	if (!IS(fd) || level != SOL_SOCKET || name != SO_SNDBUF) return real(fd, level, name, value, length);
	*(int *)value = room[fd]; *length = sizeof(int);
	return 0;
}
// 0: the packet goes its way. 1: nobody will see it, and the program hears that it went. -1: it is too large.
static int packet(int fd, size_t count) {
	if (!IS(fd)) return 0;
	if (count > (size_t)room[fd]) { errno = EMSGSIZE; return -1; }
	return count > 65507;
}
static ssize_t sent(ssize_t r) { if (r < 0 && errno == ECONNRESET) errno = EPIPE; return r; }
ssize_t sendto(int fd, const void *bytes, size_t count, int flags, const struct sockaddr *to, socklen_t length) {
	REAL(sendto);
	int p = packet(fd, count);
	return p < 0 ? -1 : p ? (ssize_t)count : sent(real(fd, bytes, count, flags, to, length));
}
ssize_t send(int fd, const void *bytes, size_t count, int flags) {
	REAL(send);
	int p = packet(fd, count);
	return p < 0 ? -1 : p ? (ssize_t)count : sent(real(fd, bytes, count, flags));
}
ssize_t sendmsg(int fd, const struct msghdr *m, int flags) {
	REAL(sendmsg);
	size_t count = 0;
	for (size_t i = 0; i < m->msg_iovlen; i++) count += m->msg_iov[i].iov_len;
	int p = packet(fd, count);
	return p < 0 ? -1 : p ? (ssize_t)count : sent(real(fd, m, flags));
}
