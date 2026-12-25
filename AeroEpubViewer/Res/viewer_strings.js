var langCodes = ["ja", "zh-TW", "zh-CN", "en"];
var currentLanguage = 0;
document.currentLanguage = 0;
document.uiLanguage = "ja";

var stringTable = [
    ["検査", "檢查", "检查", "Inspector"],
    ["イラスト チラ見", "速覽插圖", "速览插图", "Illustrations"],
    ["検索", "搜尋", "搜索", "Search"],
    ["書籍情報", "書籍資訊", "书籍信息", "Book Info"],
    ["画像をコピー", "複製圖片", "复制图片", "Copy Image"],
    ["要素検査", "檢查元素", "检查元素", "Inspect Element"],
    ["開く", "開檔", "打开", "Open"],
    ["画集", "畫冊", "画册", "Album"],
    ["字サイズ適用", "套用字級", "字号生效", "Apply size"],
    ["テーマ", "主題", "主题", "Theme"],
    ["閉じる", "關閉", "关闭", "Close"],
    ["スクロール", "滾動", "滚动", "Scroll"],
    ["ページ", "分頁", "分页", "Paginated"],
    ["単ページ", "單頁", "单页", "Single page"],
    ["見開き", "雙頁", "双页", "Two-page"],
    ["小さい画像を隠す", "隱藏小圖", "隐藏小图", "Hide Small Image"],
    ["挿絵", "插圖", "插图", "Illustrations"],
    ["クリックで拡大　ダブルクリックで本文　Esc で戻る", "點選放大　連點前往正文　Esc 返回", "点击放大　双击前往正文　Esc 返回", "Click to zoom  Double-click to jump  Esc back"],
    ["この本には閾値以上の挿絵がありません", "這本書沒有達到門檻的插圖", "这本书没有达到门槛的插图", "No illustrations above the size threshold"],
    ["← → 前後", "← → 鄰近", "← → 相邻", "← → Nearby"],
    ["このページへ", "前往此頁", "前往此页", "Go to page"],
    ["左右の余白で前後　ほかは戻る　ダブルクリックで本文", "左右空白換頁　其餘回到畫冊　連點前往正文", "左右空白换页　其余回到画册　双击前往正文", "Side margins turn pages  elsewhere back  double-click to jump"],
    ["開いています…", "開啟中…", "打开中…", "Opening…"],
    ["言語", "語言", "语言", "Language"],
    ["枚", "張", "张", ""],
    ["查字典", "查字典", "查字典", "Look up"],
    ["字典", "字典", "字典", "Dictionary"],
    ["查詢中…", "查詢中…", "查询中…", "Looking up…"],
    ["字典準備中…", "字典準備中…", "字典准备中…", "Preparing dictionary…"],
    ["查無結果", "查無結果", "查无结果", "No result"],
    ["字典目錄不存在", "字典目錄不存在", "字典目录不存在", "Dictionary folder not found"],
    ["字典目錄中沒有 zip 檔", "字典目錄中沒有 zip 檔", "字典目录中没有 zip 档", "No dictionary zip found"],
    ["字典發生錯誤", "字典發生錯誤", "字典发生错误", "Dictionary error"],
    ["字典尚未載入", "字典尚未載入", "字典尚未载入", "Dictionary not ready"],
    ["翻譯", "翻譯", "翻译", "Translate"],
    ["翻譯中…", "翻譯中…", "翻译中…", "Translating…"],
    ["翻譯失敗", "翻譯失敗", "翻译失败", "Translation failed"],
    ["無法連線到本機翻譯服務", "無法連線到本機翻譯服務", "无法连接到本机翻译服务", "Cannot reach local translator"],
    ["沒有可翻譯的文字", "沒有可翻譯的文字", "没有可翻译的文字", "Nothing to translate"],
    ["原文", "原文", "原文", "Original"],
    ["譯文", "譯文", "译文", "Translation"]
];

var stringLoadList = [
    ["string_inspector", 0],
    ["string_viewillu", 1],
    ["string_search", 2],
    ["string_bookinfo", 3],
    ["string_open", 6],
    ["string_album", 7],
    ["string_font_apply", 8],
    ["string_theme", 9],
    ["string_lang", 23]
];

var stringNameList = {
    CopyImage: 4,
    InspectElement: 5,
    Close: 10,
    Scroll: 11,
    Paged: 12,
    Single: 13,
    Dual: 14,
    HideSmall: 15,
    AlbumTitle: 16,
    AlbumHint: 17,
    AlbumEmpty: 18,
    Nearby: 19,
    GoPage: 20,
    LightboxHint: 21,
    Opening: 22,
    AlbumCount: 24,
    Lookup: 25,
    Dictionary: 26,
    DictLoading: 27,
    DictPreparing: 28,
    DictNoResult: 29,
    DictNoDir: 30,
    DictEmpty: 31,
    DictError: 32,
    DictNotReady: 33,
    Translate: 34,
    Translating: 35,
    TranslateFailed: 36,
    TranslateOffline: 37,
    TranslateEmpty: 38,
    TranslateOriginal: 39,
    TranslateResult: 40
};

function LangIndex(code) {
    if (!code) return 0;
    var i = langCodes.indexOf(code);
    return i >= 0 ? i : 0;
}
function LoadString() {
    stringLoadList.forEach(function (x) {
        var el = document.getElementById(x[0]);
        if (el) el.innerHTML = stringTable[x[1]][currentLanguage];
    });
    var closes = document.getElementsByClassName("sp_frame_close");
    for (var i = 0; i < closes.length; i++) closes[i].innerHTML = GetStringByName("Close");
    var mask = document.getElementById("openMask");
    if (mask) mask.innerHTML = GetStringByName("Opening");
    if (typeof UpdatePagedLabel === "function") UpdatePagedLabel();
}
function GetStringByName(name) {
    return stringTable[stringNameList[name]][currentLanguage];
}
function SetUiLanguage() {
    var sel = document.getElementById("langSelect");
    var code = sel ? sel.value : "ja";
    ApplyUiLanguage(code);
    if (typeof AppCall === "function") AppCall("aeroepub://domain/app/lang/" + code);
}
function ApplyUiLanguage(code) {
    currentLanguage = LangIndex(code);
    document.currentLanguage = currentLanguage;
    document.uiLanguage = langCodes[currentLanguage];
    var sel = document.getElementById("langSelect");
    if (sel) sel.value = langCodes[currentLanguage];
    LoadString();
}
LoadString();
