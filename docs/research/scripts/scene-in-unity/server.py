# server.py PORT: sends a file of 5 MB, 1 KB twice in a second, and says when each request began and ended, and how much went out.
import http.server, sys, time

start = time.time()


class Slow(http.server.BaseHTTPRequestHandler):
    def do_GET(self):
        def say(text):
            print("%7.1f s %s %s" % (time.time() - start, self.path, text), flush=True)

        say("asked for")
        self.send_response(200)
        self.send_header("Content-Length", "5000000")
        self.end_headers()
        sent = 0
        try:
            while sent < 5000000:
                self.wfile.write(b"x" * 1000)
                sent += 1000
                time.sleep(0.5)
            say("all of it went out")
        except OSError as e:
            say("the other side is gone after %d bytes: %s" % (sent, type(e).__name__))

    def log_message(self, *_):
        pass


http.server.ThreadingHTTPServer(("127.0.0.1", int(sys.argv[1])), Slow).serve_forever()
