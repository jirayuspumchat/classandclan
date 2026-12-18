using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;

namespace ClassAndClan.Game
{
    // Keep just the localized summary when the social simulation forgets an event.
    [Serializable]
    public struct YearbookMemory
    {
        public int student, week, day, id;
        public string key;
        public string[] args;

        public string Describe(GameState state) => GameText.Feed(state,
            new FeedEntry { key = key, args = args ?? Array.Empty<string>() });
    }

    public static class YearbookSystem
    {
        public sealed class Photo
        {
            public CharacterData portrait;
            public int grade, week, height, weight;
            public bool latest;
        }

        // Build fresh portraits only for the open album. Never change a cached live
        // portrait or borrow today's clothes to fill gaps in an older save.
        public static List<Photo> Photos(GameState state, Student s)
        {
            bool me = s.id == state.player.studentId;
            var photos = new List<Photo>();
            var history = s.growth?.history;
            if (history != null)
            {
                foreach (var f in history.OrderBy(x => x.grade))
                {
                    CharacterData portrait;
                    if (me)
                    {
                        var saved = state.player.yearLooks?.Find(x => x != null && x.grade == f.grade);
                        if (saved?.looks == null) continue;
                        portrait = saved.Portrait(state.character.gender);
                    }
                    else portrait = PeopleSystem.BuildStudentAppearance(state, s, f);
                    portrait.body = new BodyMeasurements
                    {
                        heightCm = f.heightCm, shoulders = f.shoulders, fullness = f.fullness, maturity = f.maturity
                    };
                    photos.Add(new Photo
                    {
                        grade = f.grade, week = f.week, portrait = portrait,
                        height = (int)Math.Round(f.heightCm), weight = (int)Math.Round(f.weightKg)
                    });
                }
            }

            var current = me ? PlayerYearLook.Capture(state.character).Portrait(state.character.gender)
                : PeopleSystem.BuildStudentAppearance(state, s);
            current.grade = Math.Min(GameCatalog.Grades, s.grade);
            var body = s.growth?.current;
            if (body != null && body.heightCm > 0)
                current.body = new BodyMeasurements
                {
                    heightCm = body.heightCm, shoulders = body.shoulders,
                    fullness = body.fullness, maturity = body.maturity
                };
            else current.body = null;
            photos.Add(new Photo
            {
                grade = current.grade, portrait = current, latest = true,
                height = current.HeightCm, weight = current.WeightKg
            });
            return photos;
        }

        static YearbookMemory Summary(int student, SocialMemory m) => new YearbookMemory
        {
            student = student, week = m.week, day = m.day, id = m.id, key = m.summaryKey, args = m.summaryArgs
        };

        internal static void Archive(GameState state, Relation rel, SocialMemory memory)
        {
            if (rel.student < 0 || string.IsNullOrEmpty(memory?.summaryKey)) return;
            state.yearbookArchive ??= new List<YearbookMemory>();
            state.yearbookArchive.Add(Summary(rel.student, memory));
        }

        public static List<YearbookMemory> Memories(GameState state, Student s)
        {
            var items = new List<YearbookMemory>();
            bool Include(int id) => id >= 0 && id < state.world.students.Count &&
                id != state.player.studentId && (s.id == state.player.studentId || s.id == id);
            if (state.yearbookArchive != null)
                foreach (var m in state.yearbookArchive)
                    if (Include(m.student)) items.Add(m);
            foreach (var r in state.relations)
            {
                if (r?.memories == null || !Include(r.student)) continue;
                foreach (var m in r.memories)
                    if (!string.IsNullOrEmpty(m?.summaryKey)) items.Add(Summary(r.student, m));
            }
            return items.OrderByDescending(x => x.week).ThenByDescending(x => x.day)
                .ThenByDescending(x => x.id).ToList();
        }

        // The same week can be M.1 for the player and M.4 for a senior.
        public static int GradeAt(Student student, int week)
        {
            var history = student.growth?.history;
            if (history == null || history.Count == 0) return 0;
            for (int i = history.Count - 1; i >= 0; i--)
                if (history[i].week <= week) return history[i].grade;
            // A migrated save may still hold memories from before its first photo.
            int Year(int w) => Math.Max(0, w - 1) / (2 * GameCatalog.TermWeeks);
            return Math.Max(1, history[0].grade + Year(week) - Year(history[0].week));
        }
    }
}
