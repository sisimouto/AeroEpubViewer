var dictPanel = null;
var dictBody = null;
var dictToken = 0;
var dictLastText = "";
var dictLastTime = 0;
var dictStyleLoaded = false;
var dictAnchorX = 0;
var dictAnchorY = 0;

function DictString(name) {
    try {
        if (typeof stringNameList !== "undefined" && stringNameList[name] !== undefined)
            return GetStringByName(name);
    } catch (e) { }
    return name;
}

function DictEscape(text) {
    if (text === null || text === undefined) return "";
    return String(text)
        .replace(/&/g, "&amp;")
        .replace(/</g, "&lt;")
        .replace(/>/g, "&gt;")
        .replace(/"/g, "&quot;")
        .replace(/'/g, "&#39;");
}

function DictEnsurePanel() {
    if (dictPanel) return dictPanel;
    dictPanel = document.getElementById("dictPanel");
    dictBody = document.getElementById("dictPanelBody");
    var title = document.getElementById("dictPanelTitle");
    var close = document.getElementById("dictPanelClose");
    if (title) title.innerHTML = DictEscape(DictString("Dictionary"));
    if (close) close.onclick = function () { document.HideDict(); };
    // 字典面板內的滾輪只捲動釋義，不要冒泡成翻頁。
    dictPanel.addEventListener("wheel", DictStopWheel, { passive: false });
    dictPanel.addEventListener("mousewheel", DictStopWheel, { passive: false });
    return dictPanel;
}

function DictStopWheel(e) {
    e.stopPropagation();
    if (!dictBody) return;
    var canScroll = dictBody.scrollHeight > dictBody.clientHeight + 1;
    if (!canScroll) {
        if (e.preventDefault) e.preventDefault();
        return;
    }
    var dy = e.deltaY;
    if (typeof dy !== "number" || dy === 0)
        dy = typeof e.wheelDelta === "number" ? -e.wheelDelta : 0;
    var atTop = dictBody.scrollTop <= 0;
    var atBottom = dictBody.scrollTop + dictBody.clientHeight >= dictBody.scrollHeight - 1;
    if ((dy < 0 && atTop) || (dy > 0 && atBottom)) {
        if (e.preventDefault) e.preventDefault();
    }
}

function DictSetBody(html) {
    DictEnsurePanel();
    if (!dictBody) return;
    dictBody.innerHTML = html;
    dictBody.scrollTop = 0;
    // 等瀏覽器完成排版後再依實際高度重新定位，太低就改放到選取位置上方。
    setTimeout(function () { DictPlace(dictAnchorX, dictAnchorY); }, 0);
}

function DictPlace(x, y) {
    if (!dictPanel) return;
    var margin = 8;
    var gap = 14;
    var w = dictPanel.offsetWidth || 420;
    var h = dictPanel.offsetHeight || 200;
    var left = (x || 0) + gap;
    var top = (y || 0) + gap;
    if (left + w > window.innerWidth - margin) left = window.innerWidth - w - margin;
    if (left < margin) left = margin;
    // 游標下方放不下就改放上方；兩邊都放不下時夾在可視範圍內。
    if (top + h > window.innerHeight - margin) top = (y || 0) - h - gap;
    if (top < margin) top = margin;
    if (top + h > window.innerHeight - margin) top = window.innerHeight - h - margin;
    dictPanel.style.left = left + "px";
    dictPanel.style.top = top + "px";
}

function DictLoadStyle() {
    if (dictStyleLoaded) return;
    var xhr = new XMLHttpRequest();
    xhr.open("GET", "aeroepub://domain/app/Dict/style", true);
    xhr.onreadystatechange = function () {
        if (xhr.readyState !== 4) return;
        // 字典還在建立索引時會拿到空白內容，下次查詢再試。
        var css = xhr.responseText || "";
        if (xhr.status !== 200 || !css.replace(/\s+/g, "")) return;
        dictStyleLoaded = true;
        var style = document.createElement("style");
        style.innerHTML = css;
        document.head.appendChild(style);
    };
    xhr.send();
}

document.ShowDictionary = function (text, x, y, fromSelection) {
    if (fromSelection && document.userSettings && document.userSettings.dictSelection === false)
        return;
    if (document.HideTranslate) document.HideTranslate();

    text = String(text || "").replace(/\s+/g, " ").replace(/^\s+|\s+$/g, "");
    if (!text) return;
    if (text.length > 200) text = text.substr(0, 200);

    var now = Date.now();
    if (fromSelection && text === dictLastText && now - dictLastTime < 1200) return;
    dictLastText = text;
    dictLastTime = now;

    var token = ++dictToken;
    DictEnsurePanel();
    dictPanel.className = "dict-theme-" + (document.theme && document.theme.name ? document.theme.name : "default");
    // 字典字級跟隨書本設定，與正文一致。
    var fontSize = (document.userSettings && document.userSettings.bookFontSize) || 26;
    dictPanel.style.fontSize = fontSize + "px";
    dictPanel.style.width = Math.max(360, Math.min(720, Math.round(fontSize * 22))) + "px";
    dictAnchorX = x || 0;
    dictAnchorY = y || 0;
    dictPanel.style.display = "flex";
    DictSetBody('<div class="dict-loading">' + DictEscape(DictString("DictLoading")) + '</div>');
    DictPlace(dictAnchorX, dictAnchorY);
    DictLoadStyle();
    DictRequest(text, token, 0);
};

document.HideDict = function () {
    dictToken++;
    if (dictPanel) dictPanel.style.display = "none";
};

function DictRequest(text, token, attempt) {
    if (token !== dictToken) return;
    var xhr = new XMLHttpRequest();
    xhr.open("GET", "aeroepub://domain/app/Dict/query?q=" + encodeURIComponent(text), true);
    xhr.onreadystatechange = function () {
        if (xhr.readyState !== 4) return;
        if (token !== dictToken) return;

        if (xhr.status !== 200 || !xhr.responseText) {
            DictSetBody('<div class="dict-state">' + DictEscape(DictString("DictError")) + '</div>');
            return;
        }

        var data;
        try { data = JSON.parse(xhr.responseText); }
        catch (e) {
            DictSetBody('<div class="dict-state">' + DictEscape(DictString("DictError")) + '</div>');
            return;
        }

        if (data.status === "loading" || data.status === "idle") {
            if (attempt > 90) {
                DictSetBody('<div class="dict-state">' + DictEscape(DictString("DictNotReady")) + '</div>');
                return;
            }
            var msg = DictString("DictPreparing");
            if (data.totalDicts > 0)
                msg += " (" + (data.loadedDicts || 0) + "/" + data.totalDicts + ")";
            DictSetBody('<div class="dict-loading">' + DictEscape(msg) + '</div>');
            setTimeout(function () { DictRequest(text, token, attempt + 1); }, 800);
            return;
        }

        DictRender(data);
    };
    xhr.send();
}

function DictRender(data) {
    if (data.status === "ok" && data.entries && data.entries.length) {
        if (!dictStyleLoaded) DictLoadStyle();
        var html = "";
        for (var i = 0; i < data.entries.length; i++) {
            var e = data.entries[i];
            html += '<div class="dict-entry">';
            html += '<div class="dict-entry-head">';
            if (e.dict) html += '<span class="dict-entry-dict">' + DictEscape(e.dict) + '</span>';
            html += '<span class="dict-entry-term" lang="ja">' + DictEscape(e.term || "") + '</span>';
            if (e.reading && e.reading !== e.term)
                html += '<span class="dict-entry-reading" lang="ja">' + DictEscape(e.reading) + '</span>';
            html += '</div>';
            html += '<div class="dict-def">' + (e.html || "") + '</div>';
            html += '</div>';
        }
        if (document.ShowTranslate && dictLastText)
            html += '<div class="dict-actions"><button onclick="DictTranslateCurrent()">' +
                DictEscape(DictString("Translate")) + '</button></div>';
        DictSetBody(html);
        return;
    }

    if (data.status === "nodir") {
        DictSetBody('<div class="dict-state">' + DictEscape(DictString("DictNoDir")) +
            '<div class="dict-state-path">' + DictEscape(data.path || "") + '</div></div>');
        return;
    }
    if (data.status === "empty") {
        DictSetBody('<div class="dict-state">' + DictEscape(DictString("DictEmpty")) +
            '<div class="dict-state-path">' + DictEscape(data.path || "") + '</div></div>');
        return;
    }
    if (data.status === "error") {
        DictSetBody('<div class="dict-state">' + DictEscape(DictString("DictError")) +
            (data.detail ? '<div class="dict-state-path">' + DictEscape(data.detail) + '</div>' : '') +
            '</div>');
        return;
    }

    DictSetBody('<div class="dict-state">' + DictEscape(DictString("DictNoResult")) +
        (data.text ? '：' + DictEscape(data.text) : '') + '</div>');
}

// 從字典面板直接翻譯目前選取的句子。
function DictTranslateCurrent() {
    var text = dictLastText;
    if (!text || !document.ShowTranslate) return;
    var x = 100, y = 100;
    if (dictPanel) {
        var r = dictPanel.getBoundingClientRect();
        x = r.right;
        y = r.top;
    }
    document.ShowTranslate(text, x, y, false);
}

// 右鍵選單的「查字典」：從 frame 內的選取取得文字與位置。
function LookupSelection() {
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
    if (text && text.replace(/\s+/g, "")) document.ShowDictionary(text, x, y, false);
}

document.addEventListener("keydown", function (e) {
    if (e.key === "Escape" && dictPanel && dictPanel.style.display === "block")
        document.HideDict();
});
