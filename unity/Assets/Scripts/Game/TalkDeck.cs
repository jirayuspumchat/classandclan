using System;
using System.Collections.Generic;
using System.Linq;

namespace ClassAndClan.Game
{
    /// <summary>โทนของหัวข้อคุย: กลาง (คุยทั่วไป) · หวาน (เรื่องรัก) · ร้อน (คำพูดทางลบ)</summary>
    public enum TalkTone { Neutral, Sweet, Hot }

    /// <summary>ตัวเลือกคุย 1 ใบในตารางรวม (หัวข้อคุยปกติ หัวข้อเรื่องรัก หรือคำพูดทางลบ)</summary>
    public sealed class TalkOption
    {
        public string Id;                              // หัวข้อคุย = id ของ TalkTopic · คำพูดทางลบ = "neg:" + id
        public TalkTone Tone;
        public SocialCatalog.TalkTopic Topic;          // null เมื่อเป็นคำพูดทางลบ
        public HostilityCatalog.NegTalkDef Neg;        // null เมื่อเป็นหัวข้อคุย
        public string Label => Topic != null ? Topic.Label() : Neg?.Label ?? "";
        public int Severity => Neg?.Severity ?? 0;
    }

    /// <summary>
    /// ชุดหัวข้อในหน้าคุย (ผู้ออกแบบสั่ง 2026-12-06): หัวข้อทั่วไป เรื่องรัก และคำพูดทางลบปนกันในตารางเดียว เลื่อนได้จนหมด
    /// ลำดับเป็น "สุ่มถ่วงน้ำหนัก" ทุกใบมีโอกาสขึ้นก่อน แต่แนวที่ผู้เล่นกดบ่อยช่วงหลัง ๆ มีแนวโน้มขึ้นมาก่อน
    /// - ความถี่จำแบบจางลง (ราว 15% ต่อสัปดาห์) ของที่เลิกกดไปนานจะค่อย ๆ หายจากหัวรายการ
    /// - ผลของการกดซ้ำเพิ่มแบบรากที่สอง กดเยอะแค่ไหนก็ไม่ผูกขาดหัวรายการ
    /// - แนวโทน (กลาง/หวาน/ร้อน) ที่กดบ่อยถูกยกขึ้นทั้งโทน ส่วนโทนที่ไม่เคยกดถูกกดลง (คนที่ไม่เคยด่าจะไม่เห็นคำด่าท่วมหน้าแรก)
    /// - หัวข้อที่เพิ่งคุยกับคนนี้ภายใน 3 วันถูกดันลง เพราะคุยซ้ำแล้วเพื่อนเบื่อ
    /// </summary>
    public static class TalkDeck
    {
        const double DecayPerWeek = 0.85;
        const int MaxRecords = 300;

        public static List<TalkOption> Build(GameState state, Student s, List<SocialCatalog.TalkTopic> heartTopics, int salt)
        {
            var options = new List<TalkOption>();
            foreach (var t in SocialCatalog.RegularTopics) options.Add(new TalkOption { Id = t.Id, Tone = TalkTone.Neutral, Topic = t });
            foreach (var t in SocialCatalog.SpecificTopics) options.Add(new TalkOption { Id = t.Id, Tone = TalkTone.Neutral, Topic = t });
            if (heartTopics != null)
                foreach (var t in heartTopics) options.Add(new TalkOption { Id = t.Id, Tone = TalkTone.Sweet, Topic = t });
            foreach (var n in HostilityCatalog.NegativeTalks) options.Add(new TalkOption { Id = "neg:" + n.Id, Tone = TalkTone.Hot, Neg = n });

            int turn = state?.clock?.Turn ?? 0;
            var uses = state?.social?.topicUses ?? new List<TopicUse>();
            var byId = new Dictionary<string, double>();
            var toneEff = new double[3];
            foreach (var u in uses)
            {
                if (u == null || string.IsNullOrEmpty(u.id)) continue;
                double eff = Effective(u, turn);
                byId[u.id] = eff;
                if (u.tone >= 0 && u.tone < 3) toneEff[u.tone] += eff;
            }
            double toneTotal = toneEff.Sum();

            // หัวข้อที่เพิ่งคุยกับคนนี้ (ภายใน 3 วัน)
            var recent = new HashSet<string>();
            var rel = s != null ? PeopleSystem.FindStudentRelation(state, s.id) : null;
            if (rel?.memories != null)
                foreach (var m in rel.memories)
                    if (m.kind == "talk" && turn - m.turn <= 3 && !string.IsNullOrEmpty(m.topicId)) recent.Add(m.topicId);

            var rng = new Random(unchecked((state?.seed ?? 1) * 31 + turn * 193 + (s?.id ?? 0) * 17 + salt * 997));
            var keyed = new List<(TalkOption o, double key)>(options.Count);
            foreach (var o in options)
            {
                double w = o.Tone == TalkTone.Hot ? 0.55 : o.Tone == TalkTone.Sweet ? 1.1 : 1.0;
                if (toneTotal > 0.5) w *= 0.6 + 1.6 * (toneEff[(int)o.Tone] / toneTotal);
                if (byId.TryGetValue(o.Id, out var eff)) w *= 1.0 + 3.5 * Math.Sqrt(Math.Min(eff, 9.0));
                if (recent.Contains(o.Id)) w *= 0.35;
                double u = Math.Max(1e-9, rng.NextDouble());
                keyed.Add((o, Math.Pow(u, 1.0 / w)));   // Efraimidis–Spirakis: สุ่มเรียงแบบถ่วงน้ำหนัก
            }
            return keyed.OrderByDescending(k => k.key).Select(k => k.o).ToList();
        }

        /// <summary>จำว่าผู้เล่นเลือกคุยหัวข้อนี้ (เรียกหลังคุยสำเร็จ)</summary>
        public static void RecordUse(GameState state, TalkOption o)
        {
            if (state?.social == null || o == null) return;
            var list = state.social.topicUses ?? (state.social.topicUses = new List<TopicUse>());
            int turn = state.clock?.Turn ?? 0;
            var u = list.FirstOrDefault(x => x != null && x.id == o.Id);
            if (u == null)
            {
                u = new TopicUse { id = o.Id, tone = (int)o.Tone };
                list.Add(u);
            }
            u.weight = (float)(Effective(u, turn) + 1.0);
            u.lastTurn = turn;
            if (list.Count > MaxRecords)
            {
                list.Sort((a, b) => Effective(b, turn).CompareTo(Effective(a, turn)));
                list.RemoveRange(MaxRecords, list.Count - MaxRecords);
            }
        }

        static double Effective(TopicUse u, int turn) =>
            u.weight * Math.Pow(DecayPerWeek, Math.Max(0, turn - u.lastTurn) / 3.0);

        public static bool Matches(TalkOption o, string q)
        {
            if (string.IsNullOrEmpty(q)) return true;
            if (o.Label.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (o.Topic != null)
                return (o.Topic.Th ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0
                    || (o.Topic.En ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
            return o.Neg != null && o.Neg.CategoryLabel.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0;
        }
    }
}
