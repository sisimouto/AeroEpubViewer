var translatePanel = null;
var translateBody = null;
var translateToken = 0;
var translateAnchorX = 0;
var translateAnchorY = 0;
var translateLastText = "";
var translateLastTime = 0;

function TranslateString(name) {
    try {
        if (typeof stringNameList !== "undefined" && stringNameList[name] !== undefined)
            return GetStringByName(name);
    } catch (e) { }
    return name;
}

function TranslateEscape(text) {
    if (text === null || text === undefined) return "";
    return String(text)
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
}

function TranslateEnsurePanel() {
    if (translatePanel) return translatePanel;
    translatePanel = document.getElementById("translatePanel");
    translateBody = document.getElementById("translatePanelBody");
    var title = document.getElementById("translatePanelTitle");
    var close = document.getElementById("translatePanelClose");
    if (title) title.innerHTML = TranslateEscape(TranslateString("Translate"));
    if (close) close.onclick = function () { document.HideTranslate(); };
    translatePanel.addEventListener("wheel", TranslateStopWheel, { passive: false });
    translatePanel.addEventListener("mousewheel", TranslateStopWheel, { passive: false });
    return translatePanel;
}

function TranslateStopWheel(e) {
    e.stopPropagation();
    if (!translateBody) return;
    var canScroll = translateBody.scrollHeight > translateBody.clientHeight + 1;
    if (!canScroll) {
        if (e.preventDefault) e.preventDefault();
        return;
    }
    var dy = e.deltaY;
    if (typeof dy !== "number" || dy === 0)
        dy = typeof e.wheelDelta === "number" ? -e.wheelDelta : 0;
    var atTop = translateBody.scrollTop <= 0;
    var atBottom = translateBody.scrollTop + translateBody.clientHeight >= translateBody.scrollHeight - 1;
    if ((dy < 0 && atTop) || (dy > 0 && atBottom)) {
        if (e.preventDefault) e.preventDefault();
    }
}

function TranslateSetBody(html) {
    TranslateEnsurePanel();
    if (!translateBody) return;
    translateBody.innerHTML = html;
    translateBody.scrollTop = 0;
    setTimeout(function () { TranslatePlace(translateAnchorX, translateAnchorY); }, 0);
}

function TranslatePlace(x, y) {
    if (!translatePanel) return;
    var margin = 8;
    var gap = 14;
    var w = translatePanel.offsetWidth || 480;
    var h = translatePanel.offsetHeight || 200;
    var left = (x || 0) + gap;
    var top = (y || 0) + gap;
    if (left + w > window.innerWidth - margin) left = window.innerWidth - w - margin;
    if (left < margin) left = margin;
    if (top + h > window.innerHeight - margin) top = (y || 0) - h - gap;
    if (top < margin) top = margin;
    if (top + h > window.innerHeight - margin) top = window.innerHeight - h - margin;
    translatePanel.style.left = left + "px";
    translatePanel.style.top = top + "px";
}

document.ShowTranslate = function (text, x, y, fromSelection) {
    if (fromSelection && !(document.userSettings && document.userSettings.translateSelection === true))
        return;
    if (document.HideDict) document.HideDict();

    text = String(text || "").replace(/\s+/g, " ").replace(/^\s+|\s+$/g, "");
    if (!text) return;
    if (text.length > 2000) text = text.substr(0, 2000);

    var now = Date.now();
    if (fromSelection && text === translateLastText && now - translateLastTime < 1200) return;
    translateLastText = text;
    translateLastTime = now;

    var token = ++translateToken;
    TranslateEnsurePanel();
    translatePanel.className = "dict-theme-" + (document.theme && document.theme.name ? document.theme.name : "default");
    var fontSize = (document.userSettings && document.userSettings.bookFontSize) || 26;
    translatePanel.style.fontSize = fontSize + "px";
    translatePanel.style.width = Math.max(360, Math.min(720, Math.round(fontSize * 22))) + "px";
    translateAnchorX = x || 0;
    translateAnchorY = y || 0;
    translatePanel.style.display = "flex";

    TranslateSetBody(
        '<div class="translate-source" lang="ja">' + TranslateEscape(text) + '</div>' +
        '<div class="translate-state">' + TranslateEscape(TranslateString("Translating")) + '</div>');
    TranslateRequest(text, token);
};

document.HideTranslate = function () {
    translateToken++;
    if (translatePanel) translatePanel.style.display = "none";
};

function TranslateRequest(text, token) {
    if (token !== translateToken) return;
    var xhr = new XMLHttpRequest();
    xhr.open("GET", "aeroepub://domain/app/Translate/query?q=" + encodeURIComponent(text), true);
    xhr.onreadystatechange = function () {
        if (xhr.readyState !== 4) return;
        if (token !== translateToken) return;

        if (xhr.status !== 200 || !xhr.responseText) {
            TranslateRenderError(text, TranslateString("TranslateFailed"), "");
            return;
        }

        var data;
        try { data = JSON.parse(xhr.responseText); }
        catch (e) {
            TranslateRenderError(text, TranslateString("TranslateFailed"), "");
            return;
        }

        if (data.status === "ok") {
            TranslateSetBody(
                '<div class="translate-source" lang="ja">' + TranslateEscape(data.text || text) + '</div>' +
                '<div class="translate-result" lang="zh-Hans">' + TranslateEscape(data.translation || "") + '</div>');
            return;
        }
        if (data.status === "offline") {
            TranslateRenderError(data.text || text, TranslateString("TranslateOffline"), data.message || "");
            return;
        }
        if (data.status === "empty") {
            TranslateSetBody('<div class="translate-state">' + TranslateEscape(TranslateString("TranslateEmpty")) + '</div>');
            return;
        }
        TranslateRenderError(data.text || text, TranslateString("TranslateFailed"), data.message || "");
    };
    xhr.send();
}

function TranslateRenderError(source, title, detail) {
    var html = '<div class="translate-source" lang="ja">' + TranslateEscape(source) + '</div>';
    html += '<div class="translate-error">' + TranslateEscape(title) + '</div>';
    if (detail) html += '<div class="translate-hint">' + TranslateEscape(detail) + '</div>';
    TranslateSetBody(html);
}

// 右鍵選單的「翻譯」。
function TranslateSelection() {
    var el = tempTargetElement;
    var text = "";
    var x = 100, y = 100;
    if (el && el.ownerDocument) {
        var win = el.ownerDocument.defaultView || window;
        try {
            var sel = win.getSelection();
            if (sel && sel.type === "Range") text = sel.toString();
        } catch (e0) { }
        try {
            var r = el.getBoundingClientRect();
            var f = win.frameElement;
            var fr = f ? f.getBoundingClientRect() : { left: 0, top: 0 };
            x = (fr.left || 0) + (r ? r.left : 0);
            y = (fr.top || 0) + (r ? r.bottom : 0);
        } catch (e1) { }
    }
    document.TryCloseContextMenu();
    if (text && text.replace(/\s+/g, "")) {
        document.HideDict();
        document.ShowTranslate(text, x, y, false);
    }
}

document.addEventListener("keydown", function (e) {
    if (e.key === "Escape" && translatePanel && translatePanel.style.display === "flex")
        document.HideTranslate();
});
