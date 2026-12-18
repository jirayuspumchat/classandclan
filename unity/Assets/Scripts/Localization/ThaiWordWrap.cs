using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace ClassAndClan.Localization
{
    /// <summary>
    /// แทรกจุดตัดคำที่มองไม่เห็น (U+200B) ระหว่างคำภาษาไทยอัตโนมัติในระดับการแสดงผล
    /// เพื่อป้องกันไม่ให้ตัวจัดข้อความของ Unity ตัดบรรทัดกลางคำไทย (เช่น "แล\nะ")
    /// โดยไม่ไปแตะข้อความดิบในข้อมูลเกม ระบบค้นหา หรือไฟล์แปล
    /// </summary>
    public static class ThaiWordWrap
    {
        public const char Zwsp = '\u200B';
        const string DictResourcePath = "Data/thai_words";
        const int MaxCacheEntries = 4096;
        const int InfCost = 1_000_000_000;

        static HashSet<string> s_dict;
        static int s_maxWordLen;
        static bool s_dictLoaded;
        static readonly Dictionary<string, string> s_cache = new Dictionary<string, string>(512);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_dict = null;
            s_maxWordLen = 0;
            s_dictLoaded = false;
            s_cache.Clear();
        }

        /// <summary>โหลดพจนานุกรมคำไทยจาก Resources/Data/thai_words.txt (เรียกอัตโนมัติครั้งแรกที่มีข้อความไทย)</summary>
        static void EnsureDictionary()
        {
            if (s_dictLoaded) return;
            s_dictLoaded = true;
            s_dict = new HashSet<string>(StringComparer.Ordinal);
            s_maxWordLen = 0;

            var asset = Resources.Load<TextAsset>(DictResourcePath);
            if (asset == null || string.IsNullOrEmpty(asset.text)) return;
            LoadDictionaryText(asset.text);
        }

        /// <summary>โหลดคำเข้าพจนานุกรมจากข้อความ (แยกคำด้วยบรรทัด) ใช้ได้ทั้งตอนรันและใน Editor test</summary>
        internal static void LoadDictionaryText(string text)
        {
            if (s_dict == null) s_dict = new HashSet<string>(StringComparer.Ordinal);
            s_dictLoaded = true;
            if (string.IsNullOrEmpty(text)) return;

            int len = text.Length;
            int start = 0;
            for (int i = 0; i <= len; i++)
            {
                if (i < len && text[i] != '\n' && text[i] != '\r') continue;
                int wLen = i - start;
                if (wLen >= 2)
                {
                    string w = text.Substring(start, wLen);
                    s_dict.Add(w);
                    if (wLen > s_maxWordLen) s_maxWordLen = wLen;
                }
                start = i + 1;
            }
        }

        /// <summary>ลบจุดตัดคำที่มองไม่เห็น (U+200B) ออกจากข้อความ</summary>
        public static string Strip(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf(Zwsp) < 0) return text;
            return text.Replace("\u200B", "");
        }

        /// <summary>
        /// แทรก U+200B ระหว่างคำไทยในข้อความ โดยคงแท็ก rich text (&lt;...&gt;), ตัวแปร ({0}),
        /// ช่องว่าง, เครื่องหมายวรรคตอน และจุดตัดคำที่กำหนดไว้เองอยู่ครบ
        /// </summary>
        public static string Wrap(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length <= 3) return text;
            if (!ContainsThaiLetter(text)) return text;
            // ข้อความที่มี U+200B กำหนดไว้เองแล้ว (เช่น ป้ายสั้นที่จูนมือ) ให้คงตามเดิมและไม่แทรกซ้ำ
            if (text.IndexOf(Zwsp) >= 0) return text;

            if (s_cache.TryGetValue(text, out var cached)) return cached;

            EnsureDictionary();
            string wrapped = SegmentAll(text);

            if (s_cache.Count >= MaxCacheEntries) s_cache.Clear();
            s_cache[text] = wrapped;
            return wrapped;
        }

        /// <summary>
        /// ผูก Label/TextElement ให้ข้อความทุกครั้ง (ทั้งตอนสร้าง ก่อนแปะลงหน้า และเมื่อแก้ .text ทีหลัง)
        /// ผ่านการแทรกจุดตัดคำไทยอัตโนมัติ
        /// </summary>
        public static void Attach(TextElement element)
        {
            if (element == null) return;
            ApplyToElement(element);
            element.RegisterCallback<AttachToPanelEvent>(OnAttachToPanel);
            ((INotifyValueChanged<string>)element).RegisterValueChangedCallback(OnTextChanged);
        }

        static void OnAttachToPanel(AttachToPanelEvent evt)
        {
            if (evt.target is TextElement el) ApplyToElement(el);
        }

        static void OnTextChanged(ChangeEvent<string> evt)
        {
            if (evt.target is TextElement el)
            {
                string wrapped = Wrap(evt.newValue);
                if (!ReferenceEquals(wrapped, evt.newValue) && !string.Equals(wrapped, evt.newValue, StringComparison.Ordinal))
                    ((INotifyValueChanged<string>)el).SetValueWithoutNotify(wrapped);
            }
        }

        static void ApplyToElement(TextElement el)
        {
            string cur = el.text;
            string wrapped = Wrap(cur);
            if (!ReferenceEquals(wrapped, cur) && !string.Equals(wrapped, cur, StringComparison.Ordinal))
                ((INotifyValueChanged<string>)el).SetValueWithoutNotify(wrapped);
        }

        static string SegmentAll(string text)
        {
            int n = text.Length;
            var sb = new StringBuilder(n + n / 4);
            bool modified = false;
            int i = 0;

            while (i < n)
            {
                char c = text[i];

                // ข้ามแท็ก rich text เช่น <b>, </u>, <alpha=#00>, <color=#fff>
                if (c == '<')
                {
                    int close = FindTagClose(text, i);
                    if (close > i)
                    {
                        sb.Append(text, i, close - i + 1);
                        i = close + 1;
                        continue;
                    }
                }

                // ข้าม placeholder รูปแบบ {0}, {1} กรณีเรียกก่อน Format
                if (c == '{')
                {
                    int close = FindPlaceholderClose(text, i);
                    if (close > i)
                    {
                        sb.Append(text, i, close - i + 1);
                        i = close + 1;
                        continue;
                    }
                }

                if (IsThaiLetter(c))
                {
                    int runStart = i;
                    while (i < n && IsThaiLetter(text[i])) i++;
                    if (AppendSegmentedRun(sb, text, runStart, i))
                        modified = true;
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return modified ? sb.ToString() : text;
        }

        static int FindTagClose(string s, int start)
        {
            int n = s.Length;
            for (int j = start + 1; j < n && j - start <= 32; j++)
            {
                char ch = s[j];
                if (ch == '>') return j;
                if (ch == '<' || ch == '\n' || ch == '\r') return -1;
            }
            return -1;
        }

        static int FindPlaceholderClose(string s, int start)
        {
            int n = s.Length;
            for (int j = start + 1; j < n && j - start <= 12; j++)
            {
                char ch = s[j];
                if (ch == '}') return j > start + 1 ? j : -1;
                if (!char.IsLetterOrDigit(ch) && ch != ':' && ch != '_' && ch != '.' && ch != ',' && ch != '-') return -1;
            }
            return -1;
        }

        /// <summary>ตัดช่วงอักษรไทยต่อเนื่อง [start, end) ด้วย DP (พจนานุกรม + กฎกลุ่มอักขระไทย TCC)</summary>
        static bool AppendSegmentedRun(StringBuilder sb, string text, int start, int end)
        {
            int len = end - start;
            if (len <= 3)
            {
                sb.Append(text, start, len);
                return false;
            }

            // 1. หาตำแหน่งที่อนุญาตให้ตัดได้ตามหลักอักขรวิธีไทย (ห้ามตัดก่อนสระ/วรรณยุกต์ หลังสระนำ/ไม้หันอากาศ หรือก่อนตัวการันต์)
            var canBreak = new bool[len + 1];
            canBreak[0] = true;
            canBreak[len] = true;
            for (int i = 1; i < len; i++)
            {
                char prev = text[start + i - 1];
                char cur = text[start + i];
                if (IsCombiningOrFollowingVowel(cur)) continue;
                if (IsLeadingVowel(prev) || prev == '\u0E31') continue; // สระนำ เ แ โ ใ ไ หรือ ั
                if (IsConsonant(cur))
                {
                    if (i + 1 < len && text[start + i + 1] == '\u0E4C') continue; // ตัวการันต์ เช่น ร์ ต์ ย์
                    if (i + 2 < len && (text[start + i + 1] == '\u0E34' || text[start + i + 1] == '\u0E38')
                        && text[start + i + 2] == '\u0E4C') continue; // เช่น ธิ์ ทิ์ พันธุ์
                }
                canBreak[i] = true;
            }

            // 2. Dynamic Programming หาการแบ่งคำที่ใช้จำนวนคำน้อยที่สุด (เท่ากันเลือกคำหน้ายาวกว่า)
            var dp = new int[len + 1];
            var nextPos = new int[len + 1];
            var isOov = new bool[len + 1];
            for (int i = 0; i < len; i++)
            {
                dp[i] = InfCost;
                nextPos[i] = len;
            }
            dp[len] = 0;

            bool hasDict = s_dict != null && s_dict.Count > 0 && s_maxWordLen >= 2;

            for (int i = len - 1; i >= 0; i--)
            {
                if (!canBreak[i]) continue;
                int best = InfCost;
                int bestJ = -1;
                bool bestOov = false;

                if (hasDict)
                {
                    int lim = Math.Min(len, i + s_maxWordLen);
                    for (int j = i + 2; j <= lim; j++)
                    {
                        if (!canBreak[j] || dp[j] >= InfCost) continue;
                        if (s_dict.Contains(text.Substring(start + i, j - i)))
                        {
                            int cost = 1000 + dp[j];
                            if (cost < best || (cost == best && j > bestJ))
                            {
                                best = cost;
                                bestJ = j;
                                bestOov = false;
                            }
                        }
                    }
                }

                // กรณีคำไม่อยู่ในพจนานุกรม (เช่น ชื่อที่ผู้เล่นตั้งเอง): เดินทีละกลุ่มอักขระไทย (TCC)
                int oovJ = i + 1;
                while (oovJ < len && !canBreak[oovJ]) oovJ++;
                if (dp[oovJ] < InfCost)
                {
                    int oovCost = 5000 + (oovJ - i) * 10 + dp[oovJ];
                    if (oovCost < best)
                    {
                        best = oovCost;
                        bestJ = oovJ;
                        bestOov = true;
                    }
                }

                dp[i] = best;
                nextPos[i] = bestJ > i ? bestJ : len;
                isOov[i] = bestOov;
            }

            // 3. รวมกลุ่มคำ และรวม OOV ที่ติดกัน (สูงสุด 12 ตัวอักษร) เพื่อไม่ให้ชื่อเฉพาะแตกเป็นตัว ๆ
            var segStarts = new List<int>(16);
            var segEnds = new List<int>(16);
            int pos = 0;
            while (pos < len)
            {
                int nxt = nextPos[pos];
                if (nxt <= pos) nxt = len;
                if (isOov[pos])
                {
                    int segEnd = nxt;
                    while (segEnd < len && isOov[segEnd] && (segEnd - pos) < 12)
                    {
                        int nn = nextPos[segEnd];
                        if (nn <= segEnd) break;
                        segEnd = nn;
                    }
                    segStarts.Add(pos);
                    segEnds.Add(segEnd);
                    pos = segEnd;
                }
                else
                {
                    segStarts.Add(pos);
                    segEnds.Add(nxt);
                    pos = nxt;
                }
            }

            // 4. กันพยัญชนะเดี่ยว 1 ตัวหลุดเป็นคำโดด (เช่น คำทับศัพท์ "ส|เต๊ก" -> "สเต๊ก", "ฮู้|ด" -> "ฮู้ด")
            for (int k = 0; k < segStarts.Count && segStarts.Count > 1;)
            {
                if (segEnds[k] - segStarts[k] == 1)
                {
                    if (k == 0)
                    {
                        segStarts[1] = segStarts[0];
                        segStarts.RemoveAt(0);
                        segEnds.RemoveAt(0);
                    }
                    else
                    {
                        segEnds[k - 1] = segEnds[k];
                        segStarts.RemoveAt(k);
                        segEnds.RemoveAt(k);
                    }
                }
                else
                {
                    k++;
                }
            }

            if (segStarts.Count <= 1)
            {
                sb.Append(text, start, len);
                return false;
            }

            for (int k = 0; k < segStarts.Count; k++)
            {
                if (k > 0) sb.Append(Zwsp);
                sb.Append(text, start + segStarts[k], segEnds[k] - segStarts[k]);
            }
            return true;
        }

        static bool ContainsThaiLetter(string s)
        {
            for (int i = 0; i < s.Length; i++)
                if (IsThaiLetter(s[i])) return true;
            return false;
        }

        // อักษรไทยที่ใช้ประกอบคำ (ไม่รวม ฯ U+0E2F, ฿ U+0E3F, ๆ U+0E46, เลขไทย U+0E50-0E59)
        static bool IsThaiLetter(char c) =>
            (c >= '\u0E01' && c <= '\u0E2E') ||
            (c >= '\u0E30' && c <= '\u0E3A') ||
            (c >= '\u0E40' && c <= '\u0E45') ||
            (c >= '\u0E47' && c <= '\u0E4E');

        static bool IsConsonant(char c) => c >= '\u0E01' && c <= '\u0E2E';

        static bool IsLeadingVowel(char c) => c >= '\u0E40' && c <= '\u0E44';

        static bool IsCombiningOrFollowingVowel(char c) =>
            c == '\u0E30' || c == '\u0E31' || c == '\u0E32' || c == '\u0E33' ||
            (c >= '\u0E34' && c <= '\u0E3A') || c == '\u0E45' ||
            (c >= '\u0E47' && c <= '\u0E4E');
    }
}
