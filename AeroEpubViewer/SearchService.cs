using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using System.Xml;
using AeroEpub;
namespace AeroEpubViewer
{
    class SearchService
    {
        /// <summary>一次搜尋的全部狀態。舊的搜尋不會污染新的結果。</summary>
        sealed class Job
        {
            public string Word;
            public Thread Thread;
            public readonly CancellationTokenSource Cancel = new CancellationTokenSource();
            public readonly List<DocRange> Matches = new List<DocRange>();
            public volatile bool Done;

            public int MatchPos;
            public string CurrentHref;
            public XmlNode StartNode;
            public int StartOffset;

            public void Add(DocRange range)
            {
                lock (Matches) Matches.Add(range);
            }
        }

        static readonly object sync = new object();
        static Job current;

        public static void Stop()
        {
            lock (sync) StopCurrent();
        }
        public static void Start(string word)
        {
            lock (sync)
            {
                StopCurrent();
                if (string.IsNullOrEmpty(word)) return;

                Job job = new Job { Word = word };
                job.Thread = new Thread(() => SearchWorker(job)) { IsBackground = true };
                current = job;
                job.Thread.Start();
            }
        }
        /// <summary>要求目前的搜尋停止並等它結束；換書時舊搜尋不可再讀取書籍資料。</summary>
        static void StopCurrent()
        {
            if (current == null) return;
            current.Cancel.Cancel();
            current.Thread.Join();
            current.Cancel.Dispose();
            current = null;
        }
        public static string GetResult(int count)
        {
            Job job;
            lock (sync) job = current;
            if (job == null) return "{\"cmd\":\"Stop\",\"list\":[]}";

            // 先讀 Done 再取結果，回報 Stop 時才不會漏掉最後幾筆。
            string cmd = job.Done ? "Stop" : "Wait";
            string arr = "[]";
            lock (job.Matches)
            {
                if (count < job.Matches.Count)
                    arr = "[" + string.Join(",", job.Matches.Skip(count).Select(m => m.ToJSON())) + "]";
            }
            return $"{{\"cmd\":\"{cmd}\",\"list\":{arr}}}";
        }
        static void SearchWorker(Job job)
        {
            try
            {
                CancellationToken token = job.Cancel.Token;
                foreach (Itemref a in Program.epub.spine)
                {
                    token.ThrowIfCancellationRequested();
                    if (!a.linear) continue;
                    job.CurrentHref = a.href;
                    var text = (a.item.GetFile() as TextEpubFileEntry).text;
                    if (text != null)
                        SearchDoc(job, text);
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception e)
            {
                // 背景執行緒的未處理例外會讓整個行程結束。
                Log.log("[Error]Search " + e);
            }
            finally
            {
                job.Done = true;
            }
        }
        static void SearchDoc(Job job, string text)
        {
            try
            {
                var xml = Xhtml.Load(text);
                SearchNode(job, xml.GetElementsByTagName("body")[0]);
            }
            catch (XmlException)
            { Log.log("[Error]XML Error"); }

        }
        static void SearchNode(Job job, XmlNode node)
        {
            job.Cancel.Token.ThrowIfCancellationRequested();
            if (node.NodeType == XmlNodeType.Element)
            {
                switch (node.Name)
                {
                    case "p":
                    case "div":
                        foreach (XmlNode a in node.ChildNodes)
                            SearchNode(job, a);
                        job.MatchPos = 0;
                        break;
                    case "ruby":
                        foreach (XmlNode a in node.ChildNodes)
                        {
                            if (a.Name == "rt")
                            {
                                foreach (XmlNode b in a.ChildNodes)
                                {
                                    if (b.NodeType == XmlNodeType.Text)
                                    {
                                        string t = b.InnerText;
                                        var i = t.IndexOf(job.Word, StringComparison.Ordinal);
                                        if (i >= 0)
                                            job.Add(new DocRange(b, i, b, i + job.Word.Length, job.CurrentHref));
                                    }
                                }

                            }
                            else { SearchNode(job, a); }
                        }
                        break;
                    default:
                        foreach (XmlNode a in node.ChildNodes)
                            SearchNode(job, a);
                        break;

                }
            }
            else if (node.NodeType == XmlNodeType.Text)
            {
                int i = 0;
                string s = node.Value;
                for (; i < s.Length; i++)
                {
                    if (job.Word[job.MatchPos] == s[i])
                    {
                        if (job.MatchPos == 0)
                        {
                            job.StartNode = node;
                            job.StartOffset = i;
                        }
                        job.MatchPos++;
                        if (job.MatchPos == job.Word.Length)
                        {
                            job.Add(new DocRange(job.StartNode, job.StartOffset, node, i, job.CurrentHref));
                            job.MatchPos = 0;
                        }
                    }
                    else { job.MatchPos = 0; }
                }

            }

        }
    }


}
