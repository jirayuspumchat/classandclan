using System;
using System.Collections.Generic;
using System.Linq;
using ClassAndClan.Creation;
using ClassAndClan.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static ClassAndClan.Creation.Ui;
using Face = ClassAndClan.Creation.ChibiEmotion;

namespace ClassAndClan.Game
{
    public enum SceneTone { Talk, Friend, Heart, Joy, Conflict, Sad, Mystery }

    internal static class InteractionSceneTheme
    {
        static readonly System.Random VisualRandom = new System.Random();
        static readonly string[,] Colors = {
            { "#DEF1FF", "#E5EDFF" }, { "#D8F7E8", "#DDF8F3" }, { "#FFE0EB", "#FCE4F5" },
            { "#FFF0C7", "#FFF5D9" }, { "#FFE0D6", "#FFDCDC" }, { "#DFE7F3", "#E1E5F5" },
            { "#EAE0FF", "#F0E6FA" }
        };
        public static SceneTone EventTone(string id) => id switch {
            "secret_overheard" or "dilemma_exam_cheat_whisper" => SceneTone.Mystery,
            "react_friend_drifting" or "react_burnout_checkin" or "npc_crisis_reachout"
                or "dilemma_night_before_due" or "hos_depression_support" => SceneTone.Sad,
            "react_gratitude_return" => SceneTone.Joy,
            "react_debt_confront" or "react_gossip_confront" or "react_teacher_warning"
                or "clique_war_flashpoint" or "clique_leader_coup" or "clique_loyalty_test" => SceneTone.Conflict,
            _ when id.StartsWith("hos_") || id.StartsWith("arc_clique_split") => SceneTone.Conflict,
            _ => SceneTone.Friend
        };

        public static int Variant() => VisualRandom.Next(2);
        public static Color ColorFor(SceneTone tone, int variant) => ChibiView.Hex(Colors[(int)tone, variant]);
        public static SceneTone For(Face face, SceneTone initial) => face switch {
            Face.Angry or Face.Annoyed => SceneTone.Conflict,
            Face.Sad or Face.Crying => SceneTone.Sad,
            Face.Excited or Face.Confident => SceneTone.Joy,
            Face.Happy => initial == SceneTone.Heart ? initial : SceneTone.Friend,
            Face.Shy => SceneTone.Heart,
            Face.Surprised => SceneTone.Mystery,
            _ => initial
        };
    }

    internal static class InteractionReactionResolver
    {
        // The instigator can enjoy a player loss even when their relationship gets worse.
        public static Face? SpeakerForResult(string resultKey) => resultKey switch
        {
            "game.soc.ev.hos_toxic_provoke.res.roast_back.fail" => Face.Smug,
            "game.soc.ev.hos_toxic_provoke.res.roast_back" => Face.Nervous,
            "game.soc.ev.hos_toxic_provoke.res.report_toxic" => Face.Angry,
            "game.soc.ev.hos_toxic_provoke.res.endure_silent" => Face.Smug,
            "game.soc.ev.hos_toxic_provoke.res.endure_saved" => Face.Annoyed,
            _ => null
        };

        public static (Face impulse, Face resting) Resolve(Student student, Teacher teacher, int score,
            Face mood, Face? scripted, bool declined)
        {
            if (scripted.HasValue) return (scripted.Value, scripted.Value);
            bool Has(string trait) => student?.traits?.Contains(trait) == true;
            if (score < 0)
            {
                if (Has("hot_headed") || teacher?.temper == "strict") return (Face.Surprised, Face.Angry);
                if (Has("sensitive_feelings") && (declined || score <= -4)) return (Face.Sad, Face.Crying);
                if (Has("shy")) return (Face.Nervous, Face.Sad);
                if (Has("calm") || Has("steady")) return (Face.Thinking, Face.Neutral);
                if (declined && Has("cheerful")) return (Face.Surprised, Face.Happy);
                if (declined && Has("show_off")) return (Face.Annoyed, Face.Smug);
                return (score <= -4 ? Face.Angry : Face.Annoyed, Face.Sad);
            }
            if (score > 0)
                return (Has("shy") ? Face.Shy : score >= 4 || Has("cheerful") ? Face.Excited : Face.Happy, Face.Happy);
            return (Face.Thinking, mood);
        }
    }

    internal sealed class InteractionSceneView : VisualElement
    {
        readonly GameState state;
        readonly SceneTone theme;
        readonly int variant = InteractionSceneTheme.Variant();
        readonly Label caption;
        IVisualElementScheduledItem speechEnd, settle;
        readonly List<Actor> cast = new List<Actor>();
        sealed class Actor
        {
            public Student student;
            public Teacher teacher;
            public ChibiView view;
            public int? before;
            public string Name => student != null ? GameText.Nick(student) : GameText.TeacherName(teacher);
            public int? Total(GameState game)
            {
                var r = student != null ? PeopleSystem.FindStudentRelation(game, student.id)
                    : PeopleSystem.FindTeacherRelation(game, teacher.id);
                return r == null ? null : r.close + r.trust + r.respect - r.hate;
            }
        }
        public InteractionSceneView(GameState game, SceneTone initial, Label label)
        {
            state = game;
            theme = initial;
            caption = label;
            pickingMode = PickingMode.Ignore;
            AddToClassList("vn-stage");
            style.backgroundColor = InteractionSceneTheme.ColorFor(initial, variant);
            style.height = 240;
            style.maxHeight = 240;
        }

        // The card is sized by its content, so the stage needs a pixel height of its own
        // (a percentage of an auto-height parent would collapse it).
        public void FitTo(VisualElement frame)
        {
            if (frame == null) return;
            void Apply()
            {
                float h = frame.layout.height;
                if (h > 0f) style.height = Mathf.Min(240f, Mathf.Round(h * .29f));
            }
            Apply();
            EventCallback<GeometryChangedEvent> onResize = _ => Apply();
            frame.RegisterCallback(onResize);
            RegisterCallback<DetachFromPanelEvent>(_ => frame.UnregisterCallback(onResize));
        }

        public void Populate(IEnumerable<Student> students, Teacher teacher, bool teacherFirst)
        {
            foreach (var student in students)
                cast.Add(new Actor { student = student });
            if (teacher != null) cast.Insert(teacherFirst ? 0 : cast.Count, new Actor { teacher = teacher });
            caption.text = cast[0].Name;
            var order = new List<Actor>(cast);
            int front = cast.Count > 4 ? (cast.Count + 1) / 2 : cast.Count;
            int back = cast.Count - front;
            if (front >= 4 && back == 0) style.maxHeight = 166;
            else if (front == 3 && back == 0) style.maxHeight = 194;
            order.RemoveAt(0);
            order.Insert(back + (front - 1) / 2, cast[0]);
            VisualElement row = null;
            for (int i = 0; i < order.Count; i++)
            {
                if (i == 0 || i == back)
                {
                    Add(row = Box("vn-row"));
                    if (back > 0 && i == back) row.AddToClassList("vn-front");
                }
                var a = order[i];
                a.before = a.Total(state);
                var view = a.view = new ChibiView {
                    ScenePortrait = true, Animate = true,
                    Data = a.student != null ? PeopleSystem.AppearanceOf(state, a.student) : PeopleSystem.AppearanceOf(state, a.teacher)
                };
                if (theme == SceneTone.Conflict) view.SetEmotion(Face.Annoyed, true);
                else if (theme == SceneTone.Sad) view.SetEmotion(Face.Nervous, true);
                view.style.width = Length.Percent(100f / (i < back ? back : front));
                view.style.height = Length.Percent(a == cast[0] ? 98 : 89);
                view.style.overflow = Overflow.Hidden;
                if (front >= 3 && a != cast[0])
                    view.style.scale = new Scale(new Vector3(.9f, .9f, 1f));
                row.Add(view);
                Tween.Run(view, .25f, t => t, t => view.style.translate =
                    new Translate(0, 26 * (1-t) * (1-t) - 5 * Mathf.Sin(Mathf.PI * t)));
            }
        }

        public void Begin(Face expression, int index = 0)
        {
            if (index < cast.Count) cast[index].view.SetEmotion(expression, instant: true);
        }

        /// <summary>สีหน้าของคนพูดหลังปฏิกิริยาจบ ป้ายอารมณ์บนการ์ดต้องบอกตรงกัน</summary>
        public Face Resting { get; private set; }

        public void React(int tone, List<(int who, string dim, int delta)> effects = null,
            Face? scripted = null, bool declined = false, Student speaker = null)
        {
            var lead = cast.Find(a => speaker != null && a.student == speaker) ?? cast[0];
            caption.text = lead.Name;
            speechEnd?.Pause();
            lead.view.Talking = !declined;
            speechEnd = lead.view.schedule.Execute(() => lead.view.Talking = false).StartingIn(420);
            foreach (var a in cast)
            {
                if (a != lead) a.view.Talking = false;
                int? after = a.Total(state);
                int score = (after - a.before) ?? 0;
                if (a.student != null && effects != null)
                {
                    var own = effects.Where(e => e.who == a.student.id).ToList();
                    if (own.Count > 0) score = own.Sum(e => e.dim is "hate" or "fatigue" or "pain" or "stress" ? -e.delta : e.delta);
                }
                var mood = a.student != null ? PeopleSystem.EmotionOf(state, a.student) : PeopleSystem.EmotionOf(state, a.teacher);
                var (impulse, resting) = InteractionReactionResolver.Resolve(a.student, a.teacher,
                    score == 0 ? tone : score, mood, a == lead ? scripted : null, declined);
                a.view.style.height = Length.Percent(a == lead ? 98 : 89);
                if (cast.Count >= 3) a.view.style.scale = new Scale(a == lead ? Vector3.one : new Vector3(.9f, .9f, 1));
                a.before = after;
                a.view.SetEmotion(resting);
                a.view.PlayReaction(impulse, 1.35f);
                if (a == lead)
                {
                    Resting = resting;
                    var target = InteractionSceneTheme.For(resting, theme);
                    style.backgroundColor = InteractionSceneTheme.ColorFor(InteractionSceneTheme.For(impulse, target), variant);
                    settle?.Pause();
                    settle = schedule.Execute(() => style.backgroundColor =
                        InteractionSceneTheme.ColorFor(target, variant)).StartingIn(1350);
                }
                if (impulse == Face.Excited || impulse == Face.Shy)
                {
                    var spark = Icon(impulse == Face.Shy ? LineIconKind.Heart : LineIconKind.Star, "vn-spark");
                    a.view.Add(spark);
                    Tween.Run(spark, 1.2f, t => t, t => {
                        spark.style.translate = new Translate(0, 14 - 24*t);
                        spark.style.opacity = Mathf.Clamp01((1-t)*4);
                    }, spark.RemoveFromHierarchy);
                }
            }
        }
    }

    internal static class InteractionDialog
    {
        public static void BindContinue(VisualElement card, VisualElement button, Action finish)
        {
            bool closed = false;
            void Continue()
            {
                if (closed || button.panel == null) return;
                closed = true;
                finish();
            }
            Tap(button, Continue);
            card.AddToClassList("soc-result-scrim");
            card.userData = (Action)Continue;
        }

        public static Student StudentAt(GameState state, int id) =>
            id >= 0 && id < state.world.students.Count && id != state.player.studentId ? state.world.students[id] : null;

        public static InteractionSceneView Mount(VisualElement card, GameState state, Student student,
            SceneTone tone = SceneTone.Talk, Student other = null, Teacher teacher = null, bool teacherFirst = false,
            IEnumerable<Student> additional = null)
        {
            var students = new[] { student, other }.Concat(additional ?? Array.Empty<Student>()).Where(s => s != null).Distinct().ToList();
            if (students.Count == 0 && teacher == null) return null;
            card.AddToClassList("vn-card");
            // Height follows the content; only cap it so long content scrolls inside the card.
            bool inSheet = card.ClassListContains("in-sheet");
            if (!inSheet) card.style.maxHeight = Length.Percent(90);
            var label = Text("", "vn-speaker", "bold");
            var stage = new InteractionSceneView(state, tone, label);
            int index = card.childCount > 0 ? 1 : 0;
            card.Insert(index, stage);
            card.Insert(index + 1, label);
            card.Q(className: "soc-page-av")?.RemoveFromHierarchy();
            stage.Populate(students, teacher, teacherFirst);
            stage.FitTo(inSheet ? card.parent?.parent : card.parent);
            return stage;
        }
    }
}
