using System;

using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.ClientState.Objects.Types;
using Dalamud.Game.DutyState;

namespace XIVComboExpandedestPlugin.Combos;

/// <summary>Shares boss discovery between Radiant Voice and Burst Shot in FRU.</summary>
internal static class BardFruPhase
{
    private const uint Fru = 1238;
    private const uint Fatebreaker = 0x459B;
    private const uint UsurperP4 = 0x45A9;
    private const uint OracleP4 = 0x45AB;
    private const uint Pandora = 0x45AF;
    private static bool active;
    private static bool ended;
    private static long nextCheck;
    private static int usurperIndex = -1;
    private static int oracleIndex = -1;

    internal static void Initialize()
    {
        Reset(false);
        Service.ClientState.TerritoryChanged += TerritoryChanged;
        Service.DutyState.DutyWiped += EndPull;
        Service.DutyState.DutyCompleted += EndPull;
        Service.DutyState.DutyRecommenced += NewPull;
        Service.DutyState.DutyStarted += NewPull;
    }

    internal static void Dispose()
    {
        Service.ClientState.TerritoryChanged -= TerritoryChanged;
        Service.DutyState.DutyWiped -= EndPull;
        Service.DutyState.DutyCompleted -= EndPull;
        Service.DutyState.DutyRecommenced -= NewPull;
        Service.DutyState.DutyStarted -= NewPull;
        Reset(false);
    }

    // Phase membership survives Crystallize Time. The AoE decision must not.
    internal static bool BothBossesAvailable()
        => IsActive() && CanDamage(usurperIndex, UsurperP4) && CanDamage(oracleIndex, OracleP4);

    internal static bool IsActive()
    {
        if (Service.ClientState.TerritoryType != Fru || ended || !Service.Condition[ConditionFlag.InCombat])
            return false;

        var now = Environment.TickCount64;
        if (now < nextCheck)
            return active;

        nextCheck = now + 100;
        usurperIndex = oracleIndex = -1;
        bool enter = false, usurperDead = false, oracleDead = false;
        foreach (var actor in Service.ObjectTable.CharacterManagerObjects)
        {
            if (actor.ObjectKind != ObjectKind.BattleNpc)
                continue;

            switch (actor.BaseId)
            {
                case Fatebreaker when actor.IsTargetable && !actor.IsDead:
                    active = false;
                    return false;
                case Pandora:
                    Reset(true);
                    return false;
                case UsurperP4:
                    usurperIndex = actor.ObjectIndex;
                    usurperDead = actor.IsDead;
                    enter |= !usurperDead && actor.IsTargetable;
                    break;
                case OracleP4:
                    oracleIndex = actor.ObjectIndex;
                    oracleDead = actor.IsDead;
                    enter |= !oracleDead && actor.IsTargetable;
                    break;
            }
        }

        // Keep the phase during Crystallize Time even if both actors disappear.
        if (usurperDead && oracleDead)
            Reset(true);
        else if (enter)
            active = true;
        return active;
    }

    // Cache only slot numbers. Recheck identity, targetability and raw HP on every decision,
    // even inside the 100 ms window, so a 1 HP lock immediately restores single target.
    private static bool CanDamage(int index, uint expectedBaseId)
        => index >= 0 && Service.ObjectTable[index] is IBattleChara boss
            && boss.ObjectKind == ObjectKind.BattleNpc && boss.BaseId == expectedBaseId
            && boss.IsTargetable && !boss.IsDead && boss.CurrentHp > 1;

    private static void TerritoryChanged(uint territory) => Reset(false);

    private static void EndPull(IDutyStateEventArgs args) => Reset(true);

    private static void NewPull(IDutyStateEventArgs args) => Reset(false);

    private static void Reset(bool block)
    {
        active = false;
        ended = block;
        nextCheck = 0;
        usurperIndex = oracleIndex = -1;
    }
}
