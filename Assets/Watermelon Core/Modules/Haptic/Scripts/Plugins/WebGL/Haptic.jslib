// Watermelon Haptic - WebGL vibration backend.
// NOTE: 抖音小游戏 / 部分打包环境会把模块包在 "use strict" 里，
// 此时库函数内的 "this" 是 undefined，原来用 this.patterns 会抛
// "Cannot set properties of undefined (setting 'patterns')"。
// 这里改用 $ 前缀的 library symbol 保存状态，不再依赖 this。
mergeInto(LibraryManager.library, {
    $HapticState: {
        patterns: {}
    },

    _Initialize__deps: ["$HapticState"],
    _Initialize: function() {
        HapticState.patterns = {};
    },

    _Play: function(duration) {
        if (navigator.vibrate) {
            navigator.vibrate(duration);
        }
    },

    _RegisterPattern__deps: ["$HapticState"],
    _RegisterPattern: function(idPtr, idLen, ptr, length) {
        var id = UTF8ToString(idPtr, idLen);

        var pattern = [];
        for (var i = 0; i < length; i++) {
            pattern.push(HEAP32[(ptr >> 2) + i]);
        }

        HapticState.patterns[id] = pattern;
    },

    _PlayPattern__deps: ["$HapticState"],
    _PlayPattern: function(idPtr, idLen) {
        var id = UTF8ToString(idPtr, idLen);

        var pattern = HapticState.patterns[id];
        if (pattern) {
            if (navigator.vibrate) {
                navigator.vibrate(pattern);
            }
        } else {
            console.error("Haptic pattern with ID '" + id + "' can't be found!");
        }
    }
});
