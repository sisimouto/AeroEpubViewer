var nav = document.getElementById("nav");
document.navOn = false;
function NavSwitch() {
    if (document.navOn) {
        document.navOn = false;
        nav.classList.remove("navOpen");
        nav.style.animation = "navHide 0.5s ease 0s 1 ";

    } else {
        document.navOn = true;
        nav.classList.add("navOpen");
        nav.style.animation = "navDisplay 0.5s ease 0s 1";

    }
    nav.style.animationFillMode = "forwards";

}
function StopNavWheel(e) {
    e.stopPropagation();
}
nav.addEventListener("wheel", StopNavWheel, { passive: true });
nav.addEventListener("mousewheel", StopNavWheel, { passive: true });
document.menuOn = false;
var menu = document.getElementById("menu");

document.MenuSwitch = function () {
    if (document.menuOn || document.navOn) {
        document.MenuClose();
    } else {
        document.MenuOpen();
    }

};
document.MenuClose = function () {
    if (document.menuOn) {
        document.menuOn = false;
        menu.style.animation = "menuHide 0.5s ease 0s 1 ";
        menu.style.animationFillMode = "forwards";
    }
    if (document.navOn) { NavSwitch(); }
};
document.MenuOpen = function () {
    document.menuOn = true;
    menu.style.animation = "menuDisplay 0.5s ease 0s 1";
    menu.style.animationFillMode = "forwards";
};


//Right-click
var contextMenu = document.getElementById("context_menu");
var contextMenuOn = false;
var tempTargetElement = null;
document.ContextMenu = function (e, left, top, frame) {
    tempTargetElement = e;
    contextMenuOn = true;
    left = frame.offsetLeft + left;
    top = frame.offsetTop + top;
    contextMenu.style.left = left + "px";
    contextMenu.style.top = top + "px";
    contextMenu.style.display = "block";
    let inner = "<div onclick=\"InspectElement()\">" + GetStringByName("InspectElement")+"</div>";
    let selText = "";
    try {
        let doc = e && e.ownerDocument ? e.ownerDocument : window.document;
        let win = doc.defaultView || window;
        let sel = win.getSelection ? win.getSelection() : null;
        if (sel && sel.type == "Range") selText = sel.toString();
    } catch (err) { selText = ""; }
    if (selText && selText.replace(/\s+/g, "") != "")
        inner += "<div onclick=\"LookupSelection()\">" + GetStringByName("Lookup") + "</div>";
    if (selText && selText.replace(/\s+/g, "") != "")
        inner += "<div onclick=\"TranslateSelection()\">" + GetStringByName("Translate") + "</div>";
    let img = e;
    while (img && img.tagName) {
        let tag = img.tagName.toUpperCase();
        if (tag == "IMG") {
            inner += "<div onclick=\"CopyImage('" + img.src + "')\">" + GetStringByName("CopyImage")+"</div>";
            break;
        }
        if (tag == "IMAGE") {
            let href = img.getAttribute("href") || img.getAttribute("xlink:href") || "";
            inner += "<div onclick=\"CopyImage('" + ReferPath(frame.src, href) + "')\">" + GetStringByName("CopyImage")+"</div>";
            break;
        }
        if (tag == "CANVAS") {
            inner += "<div onclick=\"CopyCanvas()\">" + GetStringByName("CopyImage")+"</div>";
            break;
        }
        img = img.parentElement;
    }
    contextMenu.innerHTML = inner;
}
document.TryCloseContextMenu = function () {
    if (contextMenuOn) {
        contextMenu.style.display = "none";
        contextMenuOn = false;
        return true;
    }
    return false;
}