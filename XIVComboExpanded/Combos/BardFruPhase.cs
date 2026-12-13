using System;

using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.ClientState.Objects.Enums;
using Dalamud.Game.DutyState;

namespace XIVComboExpandedestPlugin.Combos;

/// <summary>Only queried by Radiant Voice. Never writes the user's preset.</summary>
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

    internal static bool IsActive()
    {
        if (Service.ClientState.TerritoryType != Fru || ended || !Service.Condition[ConditionFlag.InCombat])
            return false;

        var now = Environment.TickCount64;
        if (now < nextCheck)
            return active;

        nextCheck = now + 100;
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
                    usurperDead = actor.IsDead;
                    enter |= !usurperDead && actor.IsTargetable;
                    break;
                case OracleP4:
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

    private static void TerritoryChanged(uint territory) => Reset(false);

    private static void EndPull(IDutyStateEventArgs args) => Reset(true);

    private static void NewPull(IDutyStateEventArgs args) => Reset(false);

    private static void Reset(bool block)
    {
        active = false;
        ended = block;
        nextCheck = 0;
    }
}
