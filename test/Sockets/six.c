// For a machine without IPv6, such as a small container: sockets of version 6 are those of version 4 below, with ::1 for 127.0.0.1. So all that our code and .NET do with addresses of 22 bytes runs there too. clang -shared -fPIC six.c -o six.so -ldl, and LD_PRELOAD.
#define _GNU_SOURCE
#include <arpa/inet.h>
#include <dlfcn.h>
#include <netinet/in.h>
#include <string.h>
#include <sys/socket.h>
#include <unistd.h>

static char isSix[65536];
#define REAL(name) __typeof__(&name) real = (__typeof__(&name))dlsym(RTLD_NEXT, #name)
#define SIX(fd) ((unsigned)(fd) < sizeof isSix && isSix[fd])

static const struct sockaddr *down(int fd, const struct sockaddr *a, socklen_t *length, struct sockaddr_in *to) {
	if (!SIX(fd) || !a || a->sa_family != AF_INET6) return a;
	const struct sockaddr_in6 *from = (const void *)a;
	const unsigned char *b = from->sin6_addr.s6_addr;
	memset(to, 0, sizeof *to);
	to->sin_family = AF_INET; to->sin_port = from->sin6_port;
	if (b[0] == 0x20) to->sin_addr.s_addr = inet_addr("192.0.2.1");
	else if (b[15]) to->sin_addr.s_addr = inet_addr("127.0.0.1");
	*length = sizeof *to;
	return (void *)to;
}
static void up(int fd, struct sockaddr *a, socklen_t *length) {
	if (!SIX(fd) || !a || !length || a->sa_family != AF_INET || *length < sizeof(struct sockaddr_in)) return;
	struct sockaddr_in from = *(struct sockaddr_in *)a;
	struct sockaddr_in6 to = {.sin6_family = AF_INET6, .sin6_port = from.sin_port};
	to.sin6_addr.s6_addr[15] = from.sin_addr.s_addr != 0;
	memcpy(a, &to, sizeof to);
	*length = sizeof to;
}
int socket(int domain, int type, int protocol) {
	REAL(socket);
	int fd = real(domain == AF_INET6 ? AF_INET : domain, type, protocol);
	if (fd >= 0 && fd < sizeof isSix) isSix[fd] = domain == AF_INET6;
	return fd;
}
int bind(int fd, const struct sockaddr *a, socklen_t length) { REAL(bind); struct sockaddr_in to; a = down(fd, a, &length, &to); return real(fd, a, length); }
int connect(int fd, const struct sockaddr *a, socklen_t length) { REAL(connect); struct sockaddr_in to; a = down(fd, a, &length, &to); return real(fd, a, length); }
int getsockname(int fd, struct sockaddr *a, socklen_t *length) { REAL(getsockname); int r = real(fd, a, length); if (!r) up(fd, a, length); return r; }
int getpeername(int fd, struct sockaddr *a, socklen_t *length) { REAL(getpeername); int r = real(fd, a, length); if (!r) up(fd, a, length); return r; }
static int known(int from, int fd, struct sockaddr *a, socklen_t *length) { if (fd >= 0 && fd < sizeof isSix) { isSix[fd] = SIX(from); up(from, a, length); } return fd; }
int accept(int fd, struct sockaddr *a, socklen_t *length) { REAL(accept); return known(fd, real(fd, a, length), a, length); }
int accept4(int fd, struct sockaddr *a, socklen_t *length, int flags) { REAL(accept4); return known(fd, real(fd, a, length, flags), a, length); }
ssize_t sendto(int fd, const void *bytes, size_t count, int flags, const struct sockaddr *a, socklen_t length) { REAL(sendto); struct sockaddr_in to; a = down(fd, a, &length, &to); return real(fd, bytes, count, flags, a, length); }
ssize_t recvfrom(int fd, void *bytes, size_t room, int flags, struct sockaddr *a, socklen_t *length) { REAL(recvfrom); ssize_t r = real(fd, bytes, room, flags, a, length); if (r >= 0) up(fd, a, length); return r; }
ssize_t sendmsg(int fd, const struct msghdr *m, int flags) {
	REAL(sendmsg);
	struct msghdr copy = *m; struct sockaddr_in to;
	copy.msg_name = (void *)down(fd, m->msg_name, &copy.msg_namelen, &to);
	return real(fd, &copy, flags);
}
ssize_t recvmsg(int fd, struct msghdr *m, int flags) {
	REAL(recvmsg);
	ssize_t r = real(fd, m, flags);
	if (r >= 0 && m->msg_name && m->msg_namelen) up(fd, m->msg_name, &m->msg_namelen);
	return r;
}
// The number of hops has an option in both, and the others of version 6 say nothing here.
int setsockopt(int fd, int level, int name, const void *value, socklen_t length) {
	REAL(setsockopt);
	if (!SIX(fd) || level != IPPROTO_IPV6) return real(fd, level, name, value, length);
	return name == IPV6_UNICAST_HOPS ? real(fd, IPPROTO_IP, IP_TTL, value, length) : 0;
}
int getsockopt(int fd, int level, int name, void *value, socklen_t *length) {
	REAL(getsockopt);
	if (!SIX(fd) || level != IPPROTO_IPV6) return real(fd, level, name, value, length);
	return real(fd, IPPROTO_IP, IP_TTL, value, length);
}
