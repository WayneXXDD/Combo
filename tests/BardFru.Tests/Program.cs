using XIVComboExpandedestPlugin.Combos;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.DutyState;
using Clock = XIVComboExpandedestPlugin.Combos.Environment;

var table = Service.ObjectTable;
var duty = Service.DutyState;
var client = Service.ClientState;
int checks = 0;
void Check(bool ok, string label) { if (!ok) throw new Exception(label); ++checks; }
void Frame(bool expected, params Actor[] actors)
{
    Clock.TickCount64 += 101;
    table.Actors = actors;
    Check(BardFruPhase.IsActive() == expected, "frame " + checks);
}
Actor ice = new(0x45A9), oracle = new(0x45AB), p5 = new(0x45AF);
BardFruPhase.Initialize();
Frame(false, ice);
Check(table.Scans == 0, "outside FRU");
client.Zone(1238);
duty.Start();
Frame(false, new Actor(0x459B));
Frame(false, new Actor(0x459F));
Frame(false, new Actor(0x45A7), ice with { IsTargetable=false });
Frame(false, ice with { ObjectKind=ObjectKind.Player });
Frame(true, ice);
Frame(true, oracle, ice);
Frame(true, ice with { IsTargetable=false }, oracle with { IsTargetable=false });
Frame(true);
Frame(true, oracle);
Frame(true, ice with { IsDead=true }, oracle);
Frame(false, ice with { IsDead=true }, oracle with { IsDead=true });
Frame(false, p5);
duty.Wipe();
Frame(false, ice);
duty.Restart();
Frame(false, new Actor(0x459B));
Frame(true, oracle);
Frame(false, p5, ice);
Frame(false, ice);
Frame(false);
duty.Wipe();
duty.Restart();
Frame(true, ice);
duty.Wipe();
Check(!BardFruPhase.IsActive(), "wipe clears cached result immediately");
duty.Restart();
Frame(false, new Actor(0x459B));
Frame(false, new Actor(0x45A7));
Frame(true, ice);
Service.Condition.Combat = false;
Check(!BardFruPhase.IsActive(), "out of combat");
Service.Condition.Combat = true;
client.Zone(1);
client.Zone(1238);
Frame(false);
Frame(true, ice);
duty.Complete();
Frame(false, ice);
duty.Start();
table.Scans = 0;
table.Actors = Enumerable.Repeat(new Actor(0x45A7), 200).ToArray();
for(int i=0;i<1000;i++) { ++Clock.TickCount64; for(int j=0;j<10;j++) Check(!BardFruPhase.IsActive(), "P3"); }
Check(table.Scans == 10, "10 scans per simulated second");
client.Zone(2);
for(int i=0;i<10000;i++) { ++Clock.TickCount64; Check(!BardFruPhase.IsActive(), "other zone"); }
Check(table.Scans == 10, "no scans elsewhere");
BardFruPhase.Dispose();
Check(client.Clear && duty.Clear, "handlers removed");
Console.WriteLine($"Bard FRU: {checks} assertions passed");

namespace Dalamud.Game.ClientState.Conditions { public enum ConditionFlag { InCombat } }
namespace Dalamud.Game.ClientState.Objects.Enums { public enum ObjectKind { BattleNpc, Player } }
namespace Dalamud.Game.DutyState { public record IDutyStateEventArgs; }
namespace XIVComboExpandedestPlugin.Combos
{
    static class Environment { internal static long TickCount64; }
    record Actor(uint BaseId, bool IsTargetable=true, bool IsDead=false, ObjectKind ObjectKind=ObjectKind.BattleNpc);
    class Table
    {
        public Actor[] Actors = [];
        public int Scans;
        public Actor[] CharacterManagerObjects { get { Scans++; return Actors; } }
    }
    class Client
    {
        public uint TerritoryType;
        public event Action<uint>? TerritoryChanged;
        public void Zone(uint id) { TerritoryType = id; TerritoryChanged?.Invoke(id); }
        public bool Clear => TerritoryChanged == null;
    }
    class Duty
    {
        public event Action<IDutyStateEventArgs>? DutyStarted, DutyCompleted, DutyWiped, DutyRecommenced;
        public void Start() => DutyStarted?.Invoke(new());
        public void Complete() => DutyCompleted?.Invoke(new());
        public void Wipe() => DutyWiped?.Invoke(new());
        public void Restart() => DutyRecommenced?.Invoke(new());
        public bool Clear => DutyStarted==null && DutyCompleted==null && DutyWiped==null && DutyRecommenced==null;
    }
    class Conditions { public bool Combat = true; public bool this[ConditionFlag flag] => Combat; }
    static class Service
    {
        public static Table ObjectTable = new();
        public static Client ClientState = new();
        public static Duty DutyState = new();
        public static Conditions Condition = new();
    }
}
