// Watermelon Save - WebGL localStorage backend.
// NOTE: 抖音小游戏 / 部分打包环境会把模块包在 "use strict" 里，
// 此时 "this" 在库函数内是 undefined，原来用 this.prefix 会抛
// "Cannot set properties of undefined (setting 'prefix')" 并导致引擎 quit。
// 因此这里改用 $ 前缀的 library symbol 保存 prefix，不再依赖 this。
mergeInto(LibraryManager.library, {
    $WatermelonSaveState: {
        prefix: ""
    },

    init__deps: ["$WatermelonSaveState"],
    init: function(gamePrefix) {
        WatermelonSaveState.prefix = UTF8ToString(gamePrefix);
    },

    load__deps: ["$WatermelonSaveState"],
    load: function(keyName) {
        var keyString = UTF8ToString(keyName);
        var prefixedKey = WatermelonSaveState.prefix + "_" + keyString;
        var storedString = "";

        if (localStorage.getItem(prefixedKey) !== null) {
            storedString = localStorage.getItem(prefixedKey);

            var bufferSize = lengthBytesUTF8(storedString) + 1;
            var buffer = _malloc(bufferSize);
            stringToUTF8(storedString, buffer, bufferSize);

            return buffer;
        }

        return 0;
    },

    save__deps: ["$WatermelonSaveState"],
    save: function(keyName, data) {
        var prefixedKey = WatermelonSaveState.prefix + "_" + UTF8ToString(keyName);
        localStorage.setItem(prefixedKey, UTF8ToString(data));
    },

    deleteItem__deps: ["$WatermelonSaveState"],
    deleteItem: function(keyName) {
        var prefixedKey = WatermelonSaveState.prefix + "_" + UTF8ToString(keyName);
        localStorage.removeItem(prefixedKey);
    }
});
