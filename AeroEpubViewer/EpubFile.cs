using System.Collections.Generic;
using System.IO;
using System;
using System.Collections;
using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Text;
using System.Xml;
namespace AeroEpub
{
    public class EpubFile
    {
        // .NET Framework 單一 byte[] 的實際上限（2 GiB 減 57 位元組），比 int.MaxValue 略小。
        const long MaxByteArrayLength = 2147483591L;
        public string filename;
        public string path;
        public List<EpubFileEntry> entries;
        TextEpubFileEntry _packageFile = null;
        XmlDocument _packageDocument = null;
        public TextEpubFileEntry packageFile
        {
            get
            {
                if (_packageFile == null)
                {
                    TextEpubFileEntry i = GetFile<TextEpubFileEntry>("META-INF/container.xml");
                    if (i == null) { throw new EpubErrorException("找不到 META-INF/container.xml"); }
                    XmlDocument container = LoadReported(i.fullName, i.text);
                    var pathNode = container.GetElementsByTagName("rootfile");
                    if (pathNode.Count == 0) throw new EpubErrorException(i.fullName + "\n沒有 <rootfile>");
                    string opf_path = (pathNode[0] as XmlElement).GetAttribute("full-path");
                    _packageFile = GetFile<TextEpubFileEntry>(opf_path);
                    if (_packageFile == null) { throw new EpubErrorException(i.fullName + "\n找不到 opf: " + opf_path); }
                }
                return _packageFile;
            }
        }
        XmlDocument packageDocument
        {
            get
            {
                if (_packageDocument == null)
                {
                    _packageDocument = LoadReported(packageFile.fullName, packageFile.text);
                }
                return _packageDocument;
            }
        }

        string idref;
        public MetaRecord uniqueIdentifier;

        public class MetaRecord
        {
            public string name;
            public string value;
            public string id;
            public List<MetaRecord> refines = new List<MetaRecord>();
            public MetaRecord(XmlElement e)
            {
                name = e.Name;
                value = e.InnerText;
                id = e.GetAttribute("id");
            }
            public MetaRecord() { }
            public void AddIfExist(XmlElement e, string property_name)
            {
                string t = e.GetAttribute(property_name);
                if (t != "")
                {
                    int pre = property_name.IndexOf(':');
                    if (pre > 0) { property_name = property_name.Substring(pre + 1); }
                    var a = new MetaRecord();
                    a.name = property_name;
                    a.value = t;
                    refines.Add(a);
                }
            }
            public MetaRecord GetRefines(string name)
            {
                foreach (var a in refines) { if (name == a.name) return a; }
                return null;
            }
        }
        string _version;
        public string version
        {
            get { if (_version == null) ReadMeta(); return _version; }
        }
        public string title
        {
            get { if (titleRecords == null) ReadMeta(); return titleRecords[0].value; }
        }
        public string language
        {
            get
            {
                if (languageRecords == null) ReadMeta();
                if (languageRecords.Count > 0)
                    return languageRecords[0].value;
                else
                    return xml_lang;
            }
        }
        public bool IsRtl
        {
            get { return spine.pageProgressionDirection == "rtl"; }
        }
        public bool IsFixedLayout()
        {
            if (meta == null) ReadMeta();
            foreach (var m in meta)
            {
                if (m.name == null || m.value == null) continue;
                string n = m.name.Trim();
                string v = m.value.Trim();
                if (n == "rendition:layout" && v.IndexOf("pre-paginated") >= 0) return true;
                if (n == "fixed-layout" && (v == "true" || v == "yes" || v == "1")) return true;
            }
            return false;
        }
        public bool ShouldDualPage()
        {
            if (IsFixedLayout()) return true;
            bool left = false, right = false;
            foreach (var i in spine)
            {
                if (!i.linear) continue;
                string p = i.properties ?? "";
                if (p.IndexOf("page-spread-left") >= 0) left = true;
                if (p.IndexOf("page-spread-right") >= 0) right = true;
            }
            return left && right;
        }

        public string xml_lang;
        public List<MetaRecord> titleRecords;
        public List<MetaRecord> creatorRecords;
        public List<MetaRecord> languageRecords;
        public List<MetaRecord> identifierRecords;
        public List<MetaRecord> otherRecords;
        public List<MetaRecord> meta;
        public string cover_img = "";
        Item _toc;
        public Item toc
        {
            get
            {
                if (_version == null) ReadMeta();
                return _toc;
            }
        }

        public void ReadMeta()
        {
            var packageNodes = packageDocument.GetElementsByTagName("package");
            if (packageNodes.Count == 0) throw new EpubErrorException(packageFile.fullName + "\n沒有 <package>");
            var packge_tag = packageNodes[0] as XmlElement;
            idref = packge_tag.GetAttribute("unique-identifier");
            _version = packge_tag.GetAttribute("version");
            xml_lang = packge_tag.GetAttribute("xml:lang");//bookwalker
            titleRecords = new List<MetaRecord>();
            creatorRecords = new List<MetaRecord>();
            languageRecords = new List<MetaRecord>();
            identifierRecords = new List<MetaRecord>();
            otherRecords = new List<MetaRecord>();
            meta = new List<MetaRecord>();
            switch (_version)
            {
                case "3.0": ReadMeta3(); break;
                default: ReadMeta2(); break;
            }
        }
        void ReadMeta2()
        {
            var f = packageDocument.GetElementsByTagName("metadata")[0] as XmlElement;
            foreach (XmlNode node in f.ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Element) continue;
                var e = (XmlElement)node;
                string n = e.Name;
                switch (n)
                {
                    case "dc:title":
                        {
                            var t = new MetaRecord(e);
                            t.AddIfExist(e, "opf:file-as");
                            titleRecords.Add(t);
                        }
                        break;
                    case "dc:creator":
                        {
                            var t = new MetaRecord(e);
                            t.AddIfExist(e, "opf:file-as");
                            t.AddIfExist(e, "opf:role");
                            creatorRecords.Add(t);
                        }
                        break;
                    case "dc:language":
                        {
                            var t = new MetaRecord(e);
                            languageRecords.Add(t);
                        }
                        break;
                    case "dc:identifier":
                        {
                            var t = new MetaRecord(e);
                            t.AddIfExist(e, "opf:scheme");
                            identifierRecords.Add(t);
                        }
                        break;
                    case "dc:contributor":
                        {
                            var t = new MetaRecord(e);
                            t.AddIfExist(e, "opf:file-as");
                            t.AddIfExist(e, "opf:role");
                            otherRecords.Add(t);
                        }
                        break;
                    case "dc:date":
                        {
                            var t = new MetaRecord(e);
                            t.AddIfExist(e, "opf:event");
                            otherRecords.Add(t);
                        }
                        break;
                    case "meta":
                        {
                            var t = new MetaRecord();
                            t.name = e.GetAttribute("name");
                            t.value = e.GetAttribute("content");
                            meta.Add(t);
                        }
                        break;
                    default:
                        {
                            var t = new MetaRecord(e);
                            otherRecords.Add(t);
                        }
                        break;
                }
            }
            foreach (var a in meta)
            {
                if (a.name == "cover")
                {
                    string id = a.value;
                    if (manifest.ContainsKey(id))
                    {
                        cover_img = manifest[id].href;
                    }
                    break;
                }
            }
            _toc = spine.toc;
        }
        void ReadMeta3()
        {
            var f = packageDocument.GetElementsByTagName("metadata")[0] as XmlElement;
            List<MetaRecord> primary = new List<MetaRecord>();
            foreach (XmlNode node in f.ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Element) continue;
                var e = (XmlElement)node;
                string n = e.Name;
                switch (n)
                {
                    case "dc:language":
                    case "dc:identifier":
                        {
                            var t = new MetaRecord(e);
                            primary.Add(t);
                        }
                        break;
                    case "meta":
                        {
                            string name = e.GetAttribute("name");
                            if (name != "")
                            {
                                var t = new MetaRecord();
                                t.name = name;
                                t.value = e.GetAttribute("content");
                                meta.Add(t);
                                continue;
                            }
                            string refines = e.GetAttribute("refines");
                            if (refines != "")
                            {
                                if (refines.StartsWith("#") && refines.Length > 1)
                                {
                                    string id = refines.Substring(1);
                                    var t = new MetaRecord(e);
                                    t.name = e.GetAttribute("property");
                                    t.AddIfExist(e, "scheme");
                                    foreach (var r in primary)
                                    { //要是refine在primary前面我可不管……
                                        if (r.id == id)
                                        {
                                            r.refines.Add(t);
                                            break;
                                        }
                                    }
                                    continue;
                                }
                            }
                            string property = e.GetAttribute("property");
                            if (property != "")
                            {
                                var t = new MetaRecord(e);
                                t.name = property;
                                meta.Add(t);
                                continue;
                            }
                        }
                        break;
                    default:
                        {
                            var t = new MetaRecord(e);
                            t.AddIfExist(e, "xml:lang");
                            t.AddIfExist(e, "dir");
                            primary.Add(t);
                        }
                        break;
                }
            }
            foreach (var a in primary)
            {
                switch (a.name)
                {
                    case "dc:title": titleRecords.Add(a); break;
                    case "dc:creator": creatorRecords.Add(a); break;
                    case "dc:identifier": identifierRecords.Add(a); break;
                    case "dc:language": languageRecords.Add(a); break;
                    default: otherRecords.Add(a); break;
                }
            }
            foreach (var a in identifierRecords)
            {
                if (idref == a.id) { uniqueIdentifier = a; break; }
            }
            foreach (var a in manifest)
            {
                switch (a.Value.properties)
                {
                    case "nav": _toc = a.Value; break;
                    case "cover-image": cover_img = a.Value.href; break;
                }
            }
            if (_toc == null) _toc = spine.toc;
            //check
            //if (dc_titles.Count == 0 || dc_identifier.Count == 0 || dc_language.Count == 0) { throw new EpubErrorException("Lack of some metadata."); }
        }
        Spine _spine;
        Dictionary<string, Item> _manifest;
        public Spine spine
        {
            get
            {
                if (_spine == null) ReadSpine();
                return _spine;
            }
        }
        public Dictionary<string, Item> manifest
        {
            get
            {
                if (_manifest == null) ReadSpine();
                return _manifest;
            }
        }


        void ReadSpine()
        {
            var f = packageDocument.GetElementsByTagName("manifest");
            if (f.Count == 0) throw new EpubErrorException(packageFile.fullName + "\n沒有 <manifest>");
            _manifest = new Dictionary<string, Item>();
            foreach (XmlNode node in f[0].ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Element) continue;
                var e = (XmlElement)node;
                if (e.Name != "item") continue;
                var i = new Item(e, this);
                if (i.id == "" || _manifest.ContainsKey(i.id))
                {
                    string loc = Locate(packageFile.fullName, packageFile.text, "id=\"" + i.id + "\"");
                    if (loc == null) loc = Locate(packageFile.fullName, packageFile.text, "id='" + i.id + "'");
                    throw new EpubErrorException((loc ?? packageFile.fullName) + "\nmanifest id 是空的或重複: \"" + i.id + "\"");
                }
                _manifest.Add(i.id, i);
            }
            foreach (var a in _manifest)
            {
                if (a.Value.href[0] != '/')
                {
                    string dir = Path.GetDirectoryName(packageFile.fullName);
                    if (dir != "")
                        a.Value.href = Path.GetDirectoryName(packageFile.fullName) + "/" + a.Value.href;
                }
            }
            var spines = packageDocument.GetElementsByTagName("spine");
            if (spines.Count == 0) throw new EpubErrorException(packageFile.fullName + "\n沒有 <spine>");
            var f2 = spines[0] as XmlElement;
            _spine = new Spine(f2, _manifest, packageFile);
        }

        public void DeleteEmpty()//只查一层……谁家epub也不会套几个文件夹
        {
            List<EpubFileEntry> tobedelete = new List<EpubFileEntry>();
            foreach (var item in entries)
            {
                if (item.fullName.EndsWith("/"))
                {
                    bool refered = false;
                    foreach (var item2 in entries)
                    {
                        if (item2.fullName != item.fullName && item2.fullName.StartsWith(item.fullName))
                        {
                            refered = true;
                            break;
                        }
                    }
                    if (!refered) tobedelete.Add(item);
                }

            }
            foreach (var a in tobedelete) entries.Remove(a);
        }

        public EpubFileEntry GetFile(string fullName)
        {
            foreach (var i in entries) if (i.fullName == fullName) return i;
            throw new EpubErrorException("Cannot find file by filename:" + fullName);
        }
        public T GetFile<T>(string fullName) where T : EpubFileEntry
        {
            EpubFileEntry r = null;
            foreach (var i in entries) if (i.fullName == fullName) r = i;
            if (r == null || r.GetType() != typeof(T)) return null;
            return (T)r;
        }
        public Item GetItem(string href)
        {

            foreach (var i in manifest) if (i.Value.href == href) return i.Value;
            return null;
        }
        public void Save(string path, FileMode fileMode = FileMode.Create)
        {
            string filepath = path;
            if (!path.EndsWith(".epub", StringComparison.OrdinalIgnoreCase))
            {
                filepath = Path.Combine(filepath, filename + ".epub");
            }
            using (FileStream zipToOpen = new FileStream(filepath, fileMode))
            {

                using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Create))
                {
                    foreach (var item in entries) { item.PutInto(archive); }
                }
            }
            Log.log("[Info]Saved " + filepath);
        }
        public EpubFile()
        {
            entries = new List<EpubFileEntry>();
            entries.Add(new EpubMIMETypeEntry());
        }
        public EpubFile(string path)
        {
            this.path = path;
            filename = Path.GetFileNameWithoutExtension(path);
            entries = new List<EpubFileEntry>();
            using (FileStream zipToOpen = new FileStream(path, FileMode.Open))
            {
                using (ZipArchive archive = new ZipArchive(zipToOpen, ZipArchiveMode.Read))
                {
                    foreach (var entry in archive.Entries)
                    {
                        string ext = Path.GetExtension(entry.Name).ToLower();
                        if (entry.FullName == "mimetype")
                        {
                            using (var stm = entry.Open())
                            using (StreamReader r = new StreamReader(stm))
                            {
                                string s = Util.Trim(r.ReadToEnd());
                                if (s != "application/epub+zip") throw new EpubErrorException("The mimetype of epub should be 'application/epub+zip'. Current:" + s);
                                var i = new EpubMIMETypeEntry();
                                entries.Insert(0, i);
                            }

                        }
                        else
                            switch (ext)
                            {
                                case ".xhtml":
                                case ".html":
                                case ".xml":
                                case ".css":
                                case ".opf":
                                case ".ncx":
                                case ".svg":
                                case ".js":

                                    using (var stm = entry.Open())
                                    using (StreamReader r = new StreamReader(stm))
                                    {
                                        string s = r.ReadToEnd();
                                        var i = new TextEpubFileEntry(entry.FullName, s);
                                        entries.Add(i);
                                    }
                                    break;
                                default:
                                    // byte[] 的實際上限比 int.MaxValue 小一點（2,147,483,591），
                                    // 超過就算通過舊檢查也配置不出來，因此先擋掉並給出明確訊息。
                                    if (entry.Length > MaxByteArrayLength)
                                        throw new EpubErrorException(entry.FullName + "\n檔案大小超過限制（單一檔案上限 2 GB）。");
                                    using (var stm = entry.Open())
                                    {
                                        byte[] d = new byte[entry.Length];
                                        // Stream.Read 允許回傳少於要求的位元組數，必須讀到填滿為止，
                                        // 否則大檔案可能只讀到一部分就當成完整內容。
                                        int offset = 0;
                                        while (offset < d.Length)
                                        {
                                            int read = stm.Read(d, offset, d.Length - offset);
                                            if (read <= 0)
                                                throw new EpubErrorException(entry.FullName + "\n檔案資料不完整（預期 " + d.Length + " 位元組，實際讀到 " + offset + " 位元組）。");
                                            offset += read;
                                        }
                                        var i = new EpubFileEntry(entry.FullName, d);
                                        entries.Add(i);
                                    }
                                    break;
                            }
                    }
                }
            }
            if (entries.Count == 0) throw new EpubErrorException("Cannot find files in epub");
            if (entries[0].GetType() != typeof(EpubMIMETypeEntry)) throw new EpubErrorException("Cannot find mimetype in epub");
        }

        public static XmlDocument LoadReported(string fullName, string text)
        {
            var doc = new XmlDocument();
            try { doc.LoadXml(text); }
            catch (XmlException ex)
            {
                throw new EpubErrorException(fullName + ":" + ex.LineNumber + ":" + ex.LinePosition + "\n" + LineText(text, ex.LineNumber) + "\n" + ex.Message);
            }
            return doc;
        }
        public static string Locate(string fullName, string text, string needle)
        {
            if (text == null || string.IsNullOrEmpty(needle)) return null;
            int i = text.IndexOf(needle);
            if (i < 0) return null;
            int line = 1;
            for (int c = 0; c < i; c++) if (text[c] == '\n') line++;
            return fullName + ":" + line + "\n" + LineText(text, line);
        }
        public static string LocatePath(string fullName, string text, string path)
        {
            if (string.IsNullOrEmpty(path)) return fullName;
            string cur = path.Replace('\\', '/');
            while (cur.Length > 0)
            {
                string hit = Locate(fullName, text, cur);
                if (hit != null) return hit;
                int s = cur.IndexOf('/');
                if (s < 0) break;
                cur = cur.Substring(s + 1);
            }
            return fullName + "\n" + path;
        }
        public static string DescribeMissingManifestId(string opfName, string opfText, string attrName, string id, Dictionary<string, Item> manifest)
        {
            string loc = Locate(opfName, opfText, attrName + "=\"" + id + "\"");
            if (loc == null) loc = Locate(opfName, opfText, attrName + "='" + id + "'");
            if (loc == null) loc = opfName + "\n" + attrName + "=\"" + id + "\"";
            var sb = new StringBuilder();
            sb.Append(loc);
            sb.Append("\n這裡的 ").Append(attrName).Append("=\"").Append(id).Append("\" 在 manifest 找不到相同的 id。");
            int shown = 0;
            int extra = 0;
            foreach (var kv in manifest)
            {
                if (!RelatedManifest(id, kv.Key, kv.Value.href)) continue;
                if (shown >= 12) { extra++; continue; }
                shown++;
                string itemLoc = Locate(opfName, opfText, "id=\"" + kv.Key + "\"");
                if (itemLoc == null) itemLoc = Locate(opfName, opfText, "id='" + kv.Key + "'");
                sb.Append("\n\n可能相關:\n");
                sb.Append(itemLoc ?? (opfName + " id=\"" + kv.Key + "\""));
                if (!string.IsNullOrEmpty(kv.Value.href))
                    sb.Append("\n壓縮檔內路徑: ").Append(kv.Value.href);
            }
            if (extra > 0) sb.Append("\n\n另外還有 ").Append(extra).Append(" 個相關項目沒有列完。");
            if (shown == 0) sb.Append("\nmanifest 裡沒有 href 或 id 接近這個值的項目。");
            return sb.ToString();
        }
        static bool RelatedManifest(string missingId, string itemId, string href)
        {
            if (string.IsNullOrEmpty(missingId)) return false;
            if (!string.IsNullOrEmpty(href) && href.IndexOf(missingId) >= 0) return true;
            if (!string.IsNullOrEmpty(itemId) && itemId.Length >= 3 && missingId.IndexOf(itemId) >= 0) return true;
            return false;
        }
        static string LineText(string text, int line)
        {
            if (text == null || line <= 0) return "";
            int cur = 1;
            int start = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '\n') continue;
                if (cur == line) return text.Substring(start, i - start).Trim('\r');
                cur++;
                start = i + 1;
            }
            if (cur == line) return text.Substring(start).Trim('\r');
            return "";
        }
    }
    public class Item
    {
        //http://idpf.org/epub/30/spec/epub30-publications.html#sec-item-elem
        public string href, id, mediaType;
        public string properties;
        //public string fallback, mediaOverlay;
        EpubFile belongTo;
        public Item(XmlElement e, EpubFile belongTo)
        {
            this.belongTo = belongTo;
            href = e.GetAttribute("href");//Will be Add opf path in ReadSpine()
            id = e.GetAttribute("id");
            mediaType = e.GetAttribute("media-type");
            properties = e.GetAttribute("properties");
        }
        public EpubFileEntry GetFile()
        {
            return belongTo.GetFile(Uri.UnescapeDataString(href));
        }
    }
    public class Spine : IEnumerable<Itemref>
    {
        //http://idpf.org/epub/30/spec/epub30-publications.html#sec-spine-elem
        List<Itemref> items = new List<Itemref>();
        public Item toc;//For EPUB2
        public string pageProgressionDirection;
        public string id;
        public Spine(XmlElement spine, Dictionary<string, Item> items, TextEpubFileEntry opf)
        {
            string toc = spine.GetAttribute("toc");
            string id = spine.GetAttribute("id");
            if (toc != "")
            {
                Item found;
                if (!items.TryGetValue(toc, out found))
                    throw new EpubErrorException(EpubFile.DescribeMissingManifestId(opf.fullName, opf.text, "toc", toc, items));
                this.toc = found;
            }
            pageProgressionDirection = spine.GetAttribute("page-progression-direction");
            foreach (XmlNode node in spine.ChildNodes)
            {
                if (node.NodeType != XmlNodeType.Element) continue;
                var e = node as XmlElement;
                if (e.Name != "itemref") continue;
                this.items.Add(new Itemref(e, items, opf));
            }
        }
        public int Count { get { return items.Count; } }
        public Itemref this[int index]
        {
            get
            {
                return items[index];
            }
        }

        public IEnumerator<Itemref> GetEnumerator()
        {
            return items.GetEnumerator();
        }
        IEnumerator IEnumerable.GetEnumerator()
        {
            return items.GetEnumerator();
        }

    }
    /// <summary>
    /// An itemref in  Spine that refers to item in Manifest. 
    /// </summary>
    public class Itemref
    {
        //http://idpf.org/epub/30/spec/epub30-publications.html#sec-itemref-elem
        public Item item;
        public string properties;
        public string id;
        public bool linear = true;
        public Itemref(XmlElement itemref, Dictionary<string, Item> items, TextEpubFileEntry opf)
        {
            string idref = itemref.GetAttribute("idref");
            Item found;
            if (!items.TryGetValue(idref, out found))
                throw new EpubErrorException(EpubFile.DescribeMissingManifestId(opf.fullName, opf.text, "idref", idref, items));
            this.item = found;
            properties = itemref.GetAttribute("properties");
            id = itemref.GetAttribute("id");
            if (itemref.GetAttribute("linear") == "no") linear = false;
        }
        public string href { get { return item.href; } }
        public override string ToString()
        {
            return href;
        }
    }


    public class TextEpubFileEntry : EpubFileEntry
    {
        public string text;

        public TextEpubFileEntry(string fullName, string data)
        {
            this.fullName = fullName;
            this.text = data;

        }
        public override void PutInto(ZipArchive zip)
        {
            var entry = zip.CreateEntry(fullName);
            using (StreamWriter writer = new StreamWriter(entry.Open()))
            {
                writer.Write(text);
            }

        }
        public override byte[] GetBytes()
        {
            return Encoding.UTF8.GetBytes(text);
        }
    }
    public class EpubFileEntry
    {
        public string fullName;
        byte[] data;
        public EpubFileEntry() { }
        public EpubFileEntry(string fullName, byte[] data)
        {
            this.fullName = fullName;
            this.data = data;

        }
        public virtual void PutInto(ZipArchive zip)
        {
            var entry = zip.CreateEntry(fullName);
            using (Stream stream = entry.Open())
            {
                stream.Write(data, 0, data.Length);
            }
        }
        public virtual byte[] GetBytes()
        {
            return data;
        }
    }
    public class EpubMIMETypeEntry : EpubFileEntry
    {
        public EpubMIMETypeEntry() { fullName = "mimetype"; }
        public override void PutInto(ZipArchive zip)
        {
            var entry = zip.CreateEntry("mimetype", CompressionLevel.NoCompression);

            using (StreamWriter writer = new StreamWriter(entry.Open()))
            {
                writer.Write("application/epub+zip");
            }

        }
        public override byte[] GetBytes()
        {
            return Encoding.UTF8.GetBytes("mimetype");
        }
    }

    public class EpubErrorException : System.Exception
    {
        public bool Fatal = true;
        public EpubErrorException(string s) : base(s) { }
        public EpubErrorException(string s, bool fatal) : base(s) { Fatal = fatal; }
    }

}