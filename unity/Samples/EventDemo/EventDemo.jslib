// What the game says goes to the page around it: a function eventDemo(kind, text) of the page, if there is one.
mergeInto(LibraryManager.library, {
  EventDemoTell: function (kind, text) {
    if (window.eventDemo) window.eventDemo(UTF8ToString(kind), UTF8ToString(text));
  },
});
