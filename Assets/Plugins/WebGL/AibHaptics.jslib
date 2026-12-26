// Short vibrations in browsers that support them (Android; not iPhones or computers).
mergeInto(LibraryManager.library, {
  AibCanVibrate: function () {
    return navigator.vibrate && navigator.maxTouchPoints > 0 ? 1 : 0;
  },
  AibVibrate: function (first, pause, second) {
    if (navigator.vibrate) navigator.vibrate(second > 0 ? [first, pause, second] : [first]);
  },
});
