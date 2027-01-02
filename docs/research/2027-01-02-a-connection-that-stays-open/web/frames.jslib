// "unwind": the program goes on after Main, as a game of Unity does.
mergeInto(LibraryManager.library, {
  Frames: function (f) { setInterval(function () { {{{ makeDynCall("v", "f") }}}(); }, 16); throw "unwind"; }
});
