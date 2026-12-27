mergeInto(LibraryManager.library, {
    // Unity's own copy buffer only reaches the browser's clipboard with Ctrl+C, not from a button of the game.
    BrowserCopy: function (text) {
        var copied = UTF8ToString(text);
        if (navigator.clipboard && navigator.clipboard.writeText) {
            navigator.clipboard.writeText(copied).catch(function (reason) {
                console.warn("The browser did not let the game copy the code: " + reason);
            });
        }
    },

    BrowserHoldsMouse: function () {
        return document.pointerLockElement ? 1 : 0;
    }
});
