
var theme_default = new Object();
theme_default.name = "default";
theme_default.viewerStyle = "#nav,#menu,#context_menu{background:white;color:black;}.scrollBarChapterName {background:white;}";
theme_default.frameStyle = "body{background:white;color:black;}";
var warmColor = "";
var theme_warm = new Object();
function gen_theme_warm(_warmColor) {
    warmColor = _warmColor;
    theme_warm.name = "warm";
    theme_warm.viewerStyle = "body,#nav,#menu,#context_menu{background:{warm};color:black;}.scrollBarChapterName {background:{warm};}".replace(/{warm}/g, warmColor);
    theme_warm.frameStyle = "body{background:{warm};color:black;}".replace(/{warm}/g, warmColor);
}

var theme_dark = new Object();
theme_dark.name = "dark";
// 配色取自 Readest 的 Default 深色主題：底 #222222、字 #e0e0e0、強調 #77bbee，面板 #2f2f2f、邊框 #484848。
theme_dark.viewerStyle = "body{background:#222222;color:#e0e0e0;}"
    + "#nav,#menu,#context_menu,.popupFootnote{background:#2f2f2f;color:#e0e0e0;border-color:#484848;}"
    + ".scrollBarChapterName{background:#2f2f2f;}"
    + "#menu input,#menu select{background:#222222;color:#e0e0e0;border:1px solid #484848;}"
    + "#menu [onclick^='ApplyFontSize']{background:#484848!important;}"
    + "#nav a{color:#e0e0e0;}";
theme_dark.frameStyle = "body{background:#222222;color:#e0e0e0;}"
    + "a:link,a:visited,a:hover,a:active{color:#77bbee;}";

document.theme = theme_default;
var themeStyle = document.createElement("style");
document.head.appendChild(themeStyle);
var directionStyle = document.createElement('style');
document.head.appendChild(directionStyle);
var spreadStyle = document.createElement('style');
document.head.appendChild(spreadStyle);

function LoadUserSettings(json) {
    document.userSettings = json;
    document.getElementById("fontSizeInput").value = json.bookFontSize;
    document.getElementById("themeSelect").value = json.viewerTheme;
    SetTheme();
}