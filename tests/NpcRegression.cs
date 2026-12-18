using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ClassAndClan.Game;
using ClassAndClan.Creation;
using ClassAndClan.Localization;

// Isolate the main menu's keyboard dependency when compiling outside the Editor.
namespace UnityEngine.InputSystem
{
    public class Keyboard
    {
        public static Keyboard current;
        public Keyboard escapeKey;
        public bool wasPressedThisFrame;
    }
}

class NpcRegression {
    const BindingFlags Flags = BindingFlags.Static | BindingFlags.NonPublic;
    static void Check(bool ok,string name) { if(!ok) throw new Exception(name); Console.WriteLine("PASS "+name); }
    static void Main() {
        typeof(Loc).GetField("s_current",Flags).SetValue(null,"th");
        var tables=(Dictionary<string,Dictionary<string,string>>)typeof(Loc).GetField("s_tables",Flags).GetValue(null);
        tables["th"]=FlatJson.Parse(System.IO.File.ReadAllText("unity/Assets/Resources/Localization/th/game.json"));
        TestRelationships();
        TestCliques();
        TestBrain();
        TestSchool();
    }

    static void TestRelationships() {
        var x=new GameState{placed=true};
        x.world.rooms.Add(new Room{firstStudent=0,studentCount=3,grade=1});
        foreach(int r in new[]{0,1,-1,0,1,0}) x.world.students.Add(new Student{room=r,grade=r<0?7:1,id=x.world.students.Count,lifeInit=1,nickTh="NPC"});
        var a=x.world.students[3]; var b=x.world.students[5];
        var rel=new Relation{student=3,known=true,mindInit=true,npcHappiness=80};
        x.relations.Add(rel);
        var peers=SocialSystem.ActiveClassmates(x);
        Check(peers.SequenceEqual(new[]{a,b}),"noncontiguous classroom");
        var update=typeof(HostilitySystem).GetMethod("ProcessNpcDepressionAndHateDecay",Flags);
        void Tick(int turn) => update.Invoke(null,new object[]{x,turn,peers});
        a.bulliedCount=b.bulliedCount=3; a.mood=b.mood=70;
        rel.severeBullyHits=2;rel.npcPain=70;
        Tick(1); Check(a.depressed && b.depressed,"trigger with and without relation");
        Tick(5); Check(!a.depressed && b.depressed,"single recovery evaluation");
        for(int i=6;i<17;i++) Tick(i);
        Check(!a.depressed && !b.depressed && a.problemSince==-1 && x.social.gossipPool.Count==2,"no repeated trigger or gossip");
        a.bulliedCount+=3; Tick(17); Check(a.depressed,"fresh incidents trigger again");
        x.relations.Add(new Relation{student=5,known=true});
        void Add(int id)=>x.social.activityInviteOffers.Add(new NpcInvite{kind="activity",studentId=id,activityId="checkers",turn=10});
        int Send(int turn,int slots,params int[] used)=>NpcInviteSystem.DeliverActivityOffers(x,new HashSet<int>(used),turn,slots);
        Add(3);Add(5);Add(2);
        Check(Send(10,0)==0 && x.social.activityInviteOffers.Count==2,"full queue, inactive discarded");
        Check(Send(11,1,3)==1 && x.social.pendingInvites[0].studentId==5,"sender conflict");
        Check(Send(12,2)==1 && a.lastInviteTurn==12 && Send(12,2)==0,"delayed once");
        Add(3);Add(5);Check(Send(10,2)==2,"both slots usable");
        Add(3); Check(Send(13,1)==0 && x.social.activityInviteOffers.Count==0,"expired");
        Add(3);rel.hate=100;
        Check(Send(10,1)==0 && x.social.activityInviteOffers.Count==0,"hostile sender cancels");
        Check(!typeof(SocialState).GetField("activityInviteOffers").IsNotSerialized,"offers included in saves");
        Check(SocialSystem.ActiveNpcRooms(x)[0].SequenceEqual(peers),"shared room index");
        b.study=40; b.stress=75; b.personalGoal=new NpcGoal{kind=NpcGoalKind.Study,roomId=0,target=49,deadline=8,nextActionTurn=1};
        x.clock.day=1;NpcGoalSystem.OnTurnAdvance(x);
        Check(b.study==41,"stress slows study without player stress");
        b.doing="phone";b.stress=20;b.feeling="fun_with_gang";b.feelingTurn=1;
        Check(NpcLifeSystem.NarrativeOf(x,b).Contains("กลุ่มเพื่อน") && NpcLifeSystem.GoalText(x,b).Contains("คะแนน"),"feeling and goal");
    }

    static void TestCliques() {
        var y=new GameState{placed=true};
        y.world.rooms.Add(new Room{grade=2}); y.world.students.Add(new Student{id=0,room=0,grade=2,cliqueId=1});
        y.world.students.Add(new Student{id=1,room=-1,grade=7});
        y.social.playerPrimaryCliqueId=1;y.social.playerSecondaryCliqueIds.Add(2);
        foreach(int id in new[]{1,2}) {
            y.social.cliques.Add(new CliqueRecord{id=id,leaderId=1,memberIds=new List<int>{0,1}});
            Check(CliqueSystem.FindClique(y,id)!=null,"index growth "+id);
        }
        CliqueSystem.OnNewAcademicYear(y,1,2,new Random(1));
        Check(y.social.cliques.Count==0 && y.social.playerPrimaryCliqueId==-1 && y.social.playerSecondaryCliqueIds.Count==0 && CliqueSystem.FindClique(y,1)==null,"dissolve last primary and secondary");
    }

    static void TestBrain()
    {
        var state = new GameState { placed = true, seed = 91 };
        state.world.rooms.Add(new Room { id = 0, grade = 1 });
        state.world.students.Add(new Student { id = 0, grade = 1, room = 0 });
        var a = new Student { id = 1, grade = 1, room = 0, study = 50, traits = new[] { "diligent" },
            brain = new NpcBrain(), personalGoal = new NpcGoal { roomId = 0 } };
        var b = new Student { id = 2, grade = 1, room = 0, traits = new[] { "quiet" },
            personalGoal = new NpcGoal { roomId = 0, nextActionTurn = 100 } };
        state.world.students.AddRange(new[] { a, b });
        var peers = SocialSystem.ActiveClassmates(state);
        void Plan(int turn)
        {
            a.personalGoal = new NpcGoal { roomId = 0 };
            NpcBrainSystem.Plan(state, a, peers, turn);
        }
        void Tick(int turn)
        {
            state.clock.week = 1 + turn / 3;
            state.clock.day = turn % 3;
            NpcGoalSystem.OnTurnAdvance(state);
        }
        Plan(0);
        Check(a.personalGoal.kind == NpcGoalKind.Study && a.brain.aspiration == NpcGoalKind.Study, "academic ambition");
        a.personalGoal.deadline = 8;
        a.personalGoal.nextActionTurn = 1;
        a.stress = 90;
        Tick(1);
        Check(a.study == 50 && a.personalGoal.kind == NpcGoalKind.Rest && a.brain.aspiration == NpcGoalKind.Study, "crisis replaces first step and preserves aspiration");
        Tick(3);
        Check(a.stress == 78 && a.brain.lastAction == NpcGoalKind.Rest, "rest reduces stress");
        a.stress = 20;
        a.problem = "lonely";
        Plan(4);
        Check(a.personalGoal.kind == NpcGoalKind.Friendship, "loneliness changes priority");
        a.problem = "bullied";
        a.lastBulliedBy = b.id;
        Check(NpcBrainSystem.Unsafe(a, b.id, null), "avoid recent aggressor");
        a.problem = "fight";
        a.problemArg = b.id;
        a.problemSince = 5;
        var edge = CliqueSystem.GetOrCreateEdge(state, a.id, b.id);
        edge.bond = 9;
        edge.tension = 54;
        Tick(5);
        Check(a.personalGoal.kind == NpcGoalKind.Reconcile, "fight replans");
        b.stress = 90;
        Tick(7);
        Check(edge.tension == 54 && a.personalGoal.steps == 0, "wait for stressed peer");
        b.stress = 20;
        Tick(8);
        Check(edge.tension == 36 && edge.bond == 9, "de-escalation before rebuilding");
        Tick(10);
        Check(a.problem == "" && a.brain.openness > 0 && a.brain.peerExpectation > 0, "reconciliation and learning");
        a.cliqueId = b.cliqueId = 1;
        var group = new CliqueRecord { id = 1, memberIds = new List<int> { 1, 2 }, cohesion = 40 };
        state.social.cliques.Add(group);
        a.traits = new[] { "leader" };
        a.study = 96;
        edge.tension = 0;
        Tick(61);
        Check(a.brain.aspiration == NpcGoalKind.Leadership && a.personalGoal.kind == NpcGoalKind.Leadership, "term review");
        Tick(63);
        Tick(65);
        Tick(67);
        Check(a.brain.initiative == 1 && group.cohesion == 42, "group project changes cohesion");
        var rel = new Relation { student = a.id, known = true, memories = new List<SocialMemory>() };
        rel.memories.Add(new SocialMemory { turn = 67, sentiment = -80 });
        NpcBrainSystem.ObservePlayer(a, rel, 67);
        int bias = NpcBrainSystem.InvitationBias(a);
        NpcBrainSystem.ObserveReply(a, false);
        Check(bias < 0 && NpcBrainSystem.InvitationBias(a) < bias, "negative experience affects invites");
        NpcBrainSystem.ObservePlayer(a, rel, 99);
        Check(a.brain.playerExpectation == 0, "old impressions fade");
        for (int i = 0; i < 30; i++) NpcBrainSystem.Learn(a, new NpcGoal { kind = NpcGoalKind.Study }, false, 100);
        Check(a.brain.discipline == -8 && a.brain.studyConfidence == -12, "bounded learning");
        Check(NpcBrainSystem.ThinkInterval(state, a, rel) == 2, "classmate thinking interval");
        rel.starred = true;
        Check(NpcBrainSystem.ThinkInterval(state, a, rel) == 1, "starred thinking interval");
    }

    static void TestSchool() {
        CurriculumCatalog.LoadFromText(System.IO.File.ReadAllText("unity/Assets/Resources/Data/Curriculum/curriculum_units.txt"));
        ClubCatalog.LoadFromText(System.IO.File.ReadAllText("unity/Assets/Resources/Data/Clubs/clubs.txt"));
        ClubCatalog.LoadTranslationFromText("th","");
        var legacy=new GameState{placed=true};
        legacy.social.hostilityV2=true;
        legacy.world.students.Add(new Student{id=0,room=0,grade=1});
        var recovered=new Student{id=1,room=0,grade=1,bulliedCount=3,mood=80};
        legacy.world.students.Add(recovered);
        HostilitySystem.EnsureMigrated(legacy);
        recovered.bulliedCount++;
        HostilitySystem.EnsureMigrated(legacy);
        Check(recovered.bulliedAtRecovery==3,"legacy baseline once");
        var w=WorldGenerator.Generate(CharacterData.CreateDefault(),12345);
        WorldGenerator.Place(w,1);
        Check(w.world.students.Count==3600 && SocialSystem.ActiveClassmates(w).Count==39,"generated school");
        Check(w.world.reserveStudents.GroupBy(s=>s.reserveKind).Count(g=>g.Count()==30)==4,"four reserve categories");
        SocialSystem.OnTurnAdvance(w,new Random(42));
        Check(w.world.students.All(s=>s.id==w.player.studentId || s.lifeInit==1),"school life");
        var simulation = new Random(2026);
        for (int turn = 1; turn <= 12; turn++)
        {
            w.clock.Next();
            SocialSystem.OnTurnAdvance(w, simulation);
        }
        var active = w.world.students.Where(s => s.id != w.player.studentId).ToList();
        Check(active.All(s => s.brain != null && s.brain.aspiration != NpcGoalKind.None), "whole school aspirations");
        Check(active.Any(s => s.brain.discipline > 0) && active.Any(s => s.brain.openness > 0), "school learns from completed plans");
        Check(active.All(s => s.personalGoal.partnerId < 0 ||
            w.world.students[s.personalGoal.partnerId].room == s.room), "all plan partners remain local");
        for(int i=1;i<=5;i++){
            var knownBefore=w.relations.Where(r=>r.known && r.student>=0).Select(r=>r.student).ToList();
            typeof(GradePromotionSystem).GetMethod("ExecuteGradeMove",Flags).Invoke(null,new object[]{w,i,i+1,1,CurriculumCatalog.DefaultTrackForRoom(i+1,1)});
            var mates=SocialSystem.ActiveClassmates(w);
            Check(mates.Count==w.MyRoom.studentCount-1 && mates.All(s=>s.grade==i+1 && s.room==w.Me.room),"grade "+(i+1));
            Check(mates.Count(s=>!knownBefore.Contains(s.id) && PeopleSystem.FindStudentRelation(w,s.id).known)==
                Math.Min(GameCatalog.KnownAtStart,mates.Count(s=>!knownBefore.Contains(s.id))),"new introductions "+i);
            Check(w.world.students.Any(s=>s.grade==1 && s.bullyArchetype>0),"incoming cohort "+i);
            w.clock.week+=40;
            SocialSystem.OnTurnAdvance(w,new Random(100+i));
        }
        var friend = w.relations.First(r => r.student >= 0 && r.known);
        int previousTotal = w.social.totalMemoriesCreated;
        SocialSystem.RecordMemory(w, friend, "gift", "test", "", 20, 20, -1, 50, 14, true,
            "game.soc.mem.gift", "s:" + friend.student);
        Check(w.social.totalMemoriesCreated == previousTotal + 1, "memory counter");
        int summaries=0;
        foreach (var r in w.relations)
            if(r.memories!=null)
                foreach(var m in r.memories)
                    if(!string.IsNullOrEmpty(m.summaryKey))
                    {
                        var text = GameText.Feed(w,new FeedEntry{key=m.summaryKey,args=m.summaryArgs});
                        if (m.summaryKey == "game.soc.mem.gift")
                            Check(text.Contains(GameText.Nick(w.world.students[r.student])), "memory names the recipient");
                        summaries++;
                    }
        Check(summaries>0,"memory summaries format");
        var transfer=WorldGenerator.ActivateReserveStudent(w,w.MyRoom.id,"exchange");
        Check(transfer!=null && transfer.lifeInit==1 && SocialSystem.ActiveClassmates(w).Contains(transfer) && transfer.trackId==w.Me.trackId,"transfer");
    }
}
