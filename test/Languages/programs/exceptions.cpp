#include <cstdio>
#include <exception>
#include <stdexcept>
#include <string>
struct A { virtual ~A() {} int a = 1; }; struct B { virtual ~B() {} int b = 2; }; struct C : A, B { int c = 3; };
struct D { const char *n; ~D() { printf("~%s ", n); } };
int depth(int n) { D d{"d"}; if (n == 0) throw C(); return depth(n - 1) + 1; }
int main() {
  try { depth(2); } catch (std::exception &) { puts("no"); } catch (B &b) { printf("B %d %d\n", b.b, std::uncaught_exceptions()); }
  try { try { throw std::runtime_error("one"); } catch (std::exception &e) { printf("%s ", e.what()); throw; } } catch (std::runtime_error &e) { printf("again %s\n", e.what()); }
  try { try { throw 5; } catch (int i) { D d{"x"}; throw std::string("two") + std::to_string(i); } } catch (std::string &s) { puts(s.c_str()); }
  std::exception_ptr p; try { throw 7.5; } catch (...) { p = std::current_exception(); } try { std::rethrow_exception(p); } catch (double d) { printf("%g\n", d); }
  int n = 0; for (int i = 0; i < 1000; i++) try { if (i % 2) throw i; n++; } catch (int k) { n += k; } printf("%d\n", n);
  try { throw 1; } catch (int) { try { throw 2; } catch (int) {} try { throw; } catch (int i) { printf("the first %d\n", i); } }
}
