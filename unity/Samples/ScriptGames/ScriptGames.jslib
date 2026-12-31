// What the game says goes to the page around it: a function scriptGames(kind, text) of the page, if there is one.
mergeInto(LibraryManager.library, {
  ScriptGamesTell: function (kind, text) {
    if (window.scriptGames) window.scriptGames(UTF8ToString(kind), UTF8ToString(text));
  },
});
