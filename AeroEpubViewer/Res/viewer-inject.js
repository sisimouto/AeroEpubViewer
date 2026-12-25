var PD = this.parent.document;
function ElementWritingMode(el) {
    if (!el || !window.getComputedStyle) return "";
    try {
        var cs = window.getComputedStyle(el, null);
        return (cs.writingMode || "") + " " + (cs.getPropertyValue("writing-mode") || "");
    } catch (e) {
        return "";
    }
}
function PageIsVertical() {
    var els = [document.documentElement, document.body];
    var i, el;
    for (i = 0; i < els.length; i++) {
        el = els[i];
        if (!el || !el.classList) continue;
        if (el.classList.contains("vrtl")) return true;
    }
    // 有些書（例如由 KFX 轉出的 EPUB）不用 vrtl/hltr 類別，
    // 而是直接在 CSS 指定 writing-mode，因此再檢查實際算出的書寫方向。
    for (i = 0; i < els.length; i++) {
        if (/vertical/.test(ElementWritingMode(els[i]))) return true;
    }
    return false;
}
function IsImageOnlyDocument() {
    if (!document.body) return false;
    var images = document.body.querySelectorAll("img");
    var svgs = document.body.querySelectorAll("svg");
    if (images.length + svgs.length != 1) return false;
    return VisibleTextOnly() === "";
}
var pageVertical = PageIsVertical();
var pageIsPaged = (typeof PD.paged === "undefined") ? true : !!PD.paged;
var parentVertical = !!PD.directionVertical;
var pageAxisMismatch = !pageIsPaged && pageVertical !== parentVertical && !IsImageOnlyDocument();
var pageSelfScroll = pageAxisMismatch;
function ScrollSelfBy(delta) {
    if (!delta) return false;
    var se = document.scrollingElement || document.documentElement || document.body;
    if (!se) return false;
    var x0 = se.scrollLeft, y0 = se.scrollTop;
    if (pageVertical) se.scrollLeft = x0 - delta;
    else se.scrollTop = y0 + delta;
    return se.scrollTop !== y0 || se.scrollLeft !== x0;
}
function HandleSelfScrollKey(e) {
    var step = 48;
    var pageStep = Math.round(window.innerHeight * 0.8);
    var delta = 0;
    if (e.key === "ArrowDown") delta = step;
    else if (e.key === "ArrowUp") delta = -step;
    else if (e.key === "PageDown" || e.key === " ") delta = pageStep;
    else if (e.key === "PageUp") delta = -pageStep;
    else if (pageVertical && e.key === "ArrowLeft") delta = step;
    else if (pageVertical && e.key === "ArrowRight") delta = -step;
    else return false;
    if (!ScrollSelfBy(delta)) return false;
    if (e.preventDefault) e.preventDefault();
    if (e.stopPropagation) e.stopPropagation();
    return true;
}
function OnFrameWheel(e) {
    if (pageSelfScroll && ScrollSelfBy(e.deltaY || 0)) {
        if (e.preventDefault) e.preventDefault();
        if (e.stopPropagation) e.stopPropagation();
        if (PD.EnsureViewerFocus) PD.EnsureViewerFocus();
        return false;
    }
    if (e.preventDefault) e.preventDefault();
    if (e.stopPropagation) e.stopPropagation();
    PD.Wheel(e);
    if (PD.EnsureViewerFocus) PD.EnsureViewerFocus();
    return false;
}
window.addEventListener("wheel", OnFrameWheel, true);
document.addEventListener("wheel", OnFrameWheel, { passive: false, capture: true });
document.addEventListener("mousewheel", OnFrameWheel, { passive: false, capture: true });
window.onmousewheel = OnFrameWheel;
document.onmousewheel = OnFrameWheel;
document.addEventListener("keydown", function (e) {
    if (e.key === "Escape") {
        if (PD.HideDict) PD.HideDict();
        if (PD.HideTranslate) PD.HideTranslate();
    }
    if (pageSelfScroll && HandleSelfScrollKey(e)) return;
    PD.keydown(e);
});
document.addEventListener('contextmenu', event => event.preventDefault());

[].forEach.call(document.body.querySelectorAll('[href]'), function (a) {
    a.onclick = function () { Href(a); event.stopPropagation(); return false; }
});

var selectionFlag = false;
function DictLookupSelection(sel, e) {
    let text = "";
    try { text = sel.toString(); } catch (err) { return; }
    if (!text) return;
    if (text.replace(/\s+/g, "").length == 0) return;
    if (text.length > 60) return;

    let translateOn = !!(PD.userSettings && PD.userSettings.translateSelection === true && PD.ShowTranslate);
    let dictOn = !!(PD.ShowDictionary && !(PD.userSettings && PD.userSettings.dictSelection === false));
    if (!translateOn && !dictOn) return;

    let f = window.frameElement;
    let left = e.clientX;
    let top = e.clientY;
    if (f && f.getBoundingClientRect) {
        let r = f.getBoundingClientRect();
        left += (r.left || 0);
        top += (r.top || 0);
    }
    // 開啟「選字即翻譯」時以翻譯為主，避免兩個面板同時出現。
    if (translateOn) PD.ShowTranslate(text, left, top, true);
    else PD.ShowDictionary(text, left, top, true);
}
document.body.onmouseup = function (e) {
    if (e.button == 0)//left click
    {
        let tryclose = PD.TryCloseFootnote() || PD.TryCloseContextMenu();
        if (tryclose) return;
        let sel = window.getSelection();
        if (sel.type == 'Range') {
            selectionFlag = true;
            DictLookupSelection(sel, e);
            return;
        }
        if (selectionFlag) {
            selectionFlag = false;
            if (PD.HideDict) PD.HideDict();
            if (PD.HideTranslate) PD.HideTranslate();
            return;
        }

        if (PD.menuOn || PD.navOn) {
            PD.MenuClose();
        } else {
            let top = (window.frameElement ? (window.frameElement.offsetTop || 0) : 0) + e.clientY;
            if (top < PD.defaultView.innerHeight * 0.2)
                PD.MenuOpen();
        }

    } else
        if (e.button == 2)//right
        {
            PD.ContextMenu(e.target, e.pageX, e.pageY, window.frameElement);
        }

};
var fontSizeStyle = document.createElement("style");
fontSizeStyle.innerHTML = "html{font-size:" + PD.userSettings.bookFontSize + "px}";
document.head.appendChild(fontSizeStyle);
var style = document.createElement("style");
var pageDirection = (pageVertical ? PD.direction_rtl : PD.direction_default) || PD.direction;
style.innerHTML = pageDirection.injectStyle;
document.head.appendChild(style);
var themeStyle = document.createElement("style");
themeStyle.innerHTML = PD.theme.frameStyle;
document.head.appendChild(themeStyle);
if (pageAxisMismatch) {
    var axisStyle = document.createElement("style");
    axisStyle.innerHTML = "html,body{overflow:auto !important;}";
    document.head.appendChild(axisStyle);
}
FixImageOnlyPage();
document.addEventListener("touchstart", function (e) { PD.OnFrameTouchStart(e.touches[0].screenX, e.touches[0].screenY); });
document.addEventListener("touchend", function (e) { PD.OnFrameTouchEnd(); });
document.addEventListener("touchmove", function (e) { PD.OnFrameTouchMove(e.touches[0].screenX, e.touches[0].screenY); });
function AppendThemeQuery(url) {
    if (!url) return url;
    // 由 C# 產生的絕對網址（例如合成跨頁 SVG 的 <image>）已含正確路徑，
    // 這裡只負責附加 theme 與 cache-busting 參數，不重複加 "?"。
    if (url.indexOf("aeroepub://") === 0) {
        var q = url.indexOf("?");
        if (q >= 0) url = url.substring(0, q);
    }
    var sep = url.indexOf("?") >= 0 ? "&" : "?";
    return url + sep + PD.theme.name + "&g=" + (PD.bookGen || 0);
}
[].forEach.call(document.getElementsByTagName("img"), function (e) { e.src = AppendThemeQuery(e.src); });
[].forEach.call(document.getElementsByTagName("image"), function (e) {
    var href = e.getAttribute("xlink:href") || e.getAttribute("href") || "";
    if (!href) return;
    // 相對路徑需先轉絕對（瀏覽器自動解析），再附加參數
    if (href.indexOf("://") < 0) {
        var abs = new URL(href, document.baseURI || window.location.href).href;
        var next = AppendThemeQuery(abs);
    } else {
        var next = AppendThemeQuery(href);
    }
    e.setAttribute("xlink:href", next);
    e.setAttribute("href", next);
});

// SVG <image> 無法載入自訂 scheme，改用 <img> 標籤
// 只處理單一圖片的 SVG 頁面（固定版面 EPUB 常見結構）
var svgs = document.querySelectorAll("svg");
for (var i = 0; i < svgs.length; i++) {
    var images = svgs[i].querySelectorAll("image");
    if (images.length === 1 && images[0].parentElement === svgs[i]) {
        // 單一 <image> 直接在 <svg> 下
        var imgSrc = images[0].getAttribute("href") || images[0].getAttribute("xlink:href") || "";
        if (imgSrc && imgSrc.indexOf("aeroepub://") === 0) {
            var img = document.createElement("img");
            img.src = imgSrc;
            img.style.width = "100%";
            img.style.height = "100%";
            img.style.objectFit = "contain";
            img.style.display = "block";
            svgs[i].parentElement.replaceChild(img, svgs[i]);
        }
    }
}
function VisibleTextOnly() {
    let text = "";
    let walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT, {
        acceptNode: function (n) {
            let p = n.parentElement;
            if (!p) return NodeFilter.FILTER_REJECT;
            let tag = (p.tagName || "").toUpperCase();
            if (tag === "TITLE" || tag === "DESC" || tag === "SCRIPT" || tag === "STYLE" || tag === "RT") return NodeFilter.FILTER_REJECT;
            return NodeFilter.FILTER_ACCEPT;
        }
    }, false);
    while (walker.nextNode()) text += walker.currentNode.data;
    return text.replace(/\s+/g, "");
}
function FixImageOnlyPage() {
    let images = document.body.querySelectorAll("img");
    let svgs = document.body.querySelectorAll("svg");
    if (images.length + svgs.length != 1 || VisibleTextOnly() != "") return;
    // "meet" 會等比縮放並置中，SVG 因此不會填滿 iframe，
    // 左右各留下亞像素空隙，兩張配對頁並排時就會在接縫處露出底色。
    // "none" 讓 SVG 鋪滿整個 iframe，與 object-fit:fill 的圖片頁行為一致。
    var par = "none";
    [].forEach.call(svgs, function (s) { s.setAttribute("preserveAspectRatio", par); });
    var objPos = "center center";
    var fit = "fill";
    let style = document.createElement("style");
    style.innerHTML = "html,body,.main,div{width:100%!important;height:100%!important;min-width:0!important;min-height:0!important;margin:0!important;padding:0!important;overflow:hidden!important;background:transparent!important;writing-mode:horizontal-tb!important;-webkit-writing-mode:horizontal-tb!important;} img,svg{position:fixed!important;left:0!important;top:0!important;width:100%!important;height:100%!important;max-width:none!important;max-height:none!important;margin:0!important;padding:0!important;display:block!important;object-fit:" + fit + "!important;object-position:" + objPos + "!important;}";
    document.head.appendChild(style);
}
function Href(e) {
    if (e.getAttribute("epub:type") == "noteref") {
        let noteid = e.href.split('#')[1];
        let note = document.getElementById(noteid);
        PD.PopupFootnote(note.innerHTML, e.offsetLeft, e.offsetTop, this.frameElement);
        return false;
    }
    PD.MenuClose();
    PD.Link(e.href);

}
document.body.oncopy = PD.FrameOnCopy;
function ZoomSrc(e) {
    var n = e.target;
    while (n && n !== document) {
        var tag = (n.tagName || "").toUpperCase();
        if (tag === "IMG") {
            var src = n.currentSrc || n.src || "";
            if (src) return src;
        }
        if (tag === "IMAGE") {
            var href = n.getAttribute("href") || n.getAttribute("xlink:href") || "";
            if (href) return AppendThemeQuery(href);
        }
        if (tag === "CANVAS") {
            var left = n.getAttribute("data-left");
            var right = n.getAttribute("data-right");
            if (left && right) {
                var lw = parseFloat(n.getAttribute("data-lw"));
                var lh = parseFloat(n.getAttribute("data-lh"));
                var rw = parseFloat(n.getAttribute("data-rw"));
                var rh = parseFloat(n.getAttribute("data-rh"));
                if (!(lw > 0) || !(rw > 0)) {
                    var split = parseFloat(n.getAttribute("data-split"));
                    if (!(split > 0 && split < 1)) split = 0.5;
                    lw = (n.width || 1) * split;
                    rw = (n.width || 1) - lw;
                    lh = rh = n.height || 1;
                }
                return {
                    spread: true,
                    left: AppendThemeQuery(left),
                    right: AppendThemeQuery(right),
                    lw: lw, lh: lh, rw: rw, rh: rh
                };
            }
        }
        n = n.parentElement;
    }
    return null;
}
document.addEventListener("dblclick", function (e) {
    var src = ZoomSrc(e);
    if (!src) return;
    if (src.spread) {
        if (!PD.ZoomSpread) return;
    } else if (!PD.ZoomImage) return;
    if (e.preventDefault) e.preventDefault();
    if (e.stopPropagation) e.stopPropagation();
    if (src.spread) PD.ZoomSpread(src);
    else PD.ZoomImage(src);
}, true);