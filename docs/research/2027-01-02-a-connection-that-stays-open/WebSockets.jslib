// A trial: the browser's WebSocket for WebSockets.cs. Each thing that happened is [what, bytes], with the numbers of the enum What.
mergeInto(LibraryManager.library, {
  $Connections: { list: [null] },
  ConnectionOpen__deps: ["$Connections"],
  ConnectionOpen: function (url, protocols) {
    var came = [], names = UTF8ToString(protocols), bytes = function (t) { return new TextEncoder().encode(t); }, one = { came: came };
    try {
      var s = one.socket = names ? new WebSocket(UTF8ToString(url), names.split(",")) : new WebSocket(UTF8ToString(url));
      s.binaryType = "arraybuffer";
      s.onopen = function () { came.push([1, bytes(s.protocol)]); };
      s.onmessage = function (e) { came.push(typeof e.data === "string" ? [2, bytes(e.data)] : [3, new Uint8Array(e.data)]); };
      // 1006: the browser says no more than that it is gone.
      s.onclose = function (e) { came.push(e.code === 1006 ? [5, bytes("lost")] : [4, bytes(String.fromCharCode(1, 1) + e.reason)]); var b = came[came.length - 1][1]; if (e.code !== 1006) { b[0] = e.code >> 8; b[1] = e.code; } };
    } catch (e) { came.push([5, bytes(String(e))]); }
    return Connections.list.push(one) - 1;
  },
  ConnectionNext__deps: ["$Connections"],
  ConnectionNext: function (number, into, room) {
    var came = Connections.list[number].came, first = came[0];
    if (!first) return 0;
    if (first[1].length <= room) { came.shift(); HEAPU8.set(first[1], into >>> 0); }
    return first[0] * 16777216 + first[1].length;
  },
  ConnectionSend__deps: ["$Connections"],
  ConnectionSend: function (number, what, at, length) {
    var s = Connections.list[number].socket, b = HEAPU8.slice(at >>> 0, (at >>> 0) + length);
    if (what && s.readyState === 1) s.send(what === 2 ? new TextDecoder().decode(b) : b);
    return s.bufferedAmount;
  },
  ConnectionClose__deps: ["$Connections"],
  ConnectionClose: function (number, code, reason) { var s = Connections.list[number].socket; if (s) s.close(code, UTF8ToString(reason)); }
});
