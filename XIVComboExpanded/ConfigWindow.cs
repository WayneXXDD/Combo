using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;

using XIVComboExpandedestPlugin.Attributes;

namespace XIVComboExpandedestPlugin
{
    /// <summary>
    /// Plugin configuration window.
    /// </summary>
    internal class ConfigWindow : Window
    {
        private readonly Dictionary<string, List<(CustomComboPreset Preset, CustomComboInfoAttribute Info)>> groupedPresets;
        private readonly Vector4 shadedColor = new(0.68f, 0.68f, 0.68f, 1.0f);

        /// <summary>
        /// Initializes a new instance of the <see cref="ConfigWindow"/> class.
        /// </summary>
        public ConfigWindow()
            : base("Custom Combo Setup")
        {
            this.RespectCloseHotkey = true;

            this.groupedPresets = GetOrderedPresets()
                .OrderBy(entry => entry.Info.JobName)
                .ThenBy(entry => entry.Order)
                .GroupBy(entry => entry.Info.JobName, entry => (entry.Preset, entry.Info))
                .ToDictionary(group => group.Key, group => group.ToList());

            this.SizeCondition = ImGuiCond.FirstUseEver;
            this.Size = new Vector2(740, 490);
        }

        /// <inheritdoc/>
        public override void Draw()
        {
            ImGui.Text("This window allows you to enable and disable custom combos to your liking.");
            ImGui.Text("For features that replace buttons with cooldowns, it is recommended you either make use of a cooldown bar, or a cooldown tracking plugin like Job Bars or DelvCD.");

            var showSecrets = Service.Configuration.EnableSecretCombos;
            if (ImGui.Checkbox("Daemitus's Secrets", ref showSecrets))
            {
                Service.Configuration.EnableSecretCombos = showSecrets;
                Service.Configuration.Save();
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.TextUnformatted("The secrets of the creator (as well as some silly stuff I don't want to clog the list).");
                ImGui.EndTooltip();
            }

            var hideChildren = Service.Configuration.HideChildren;
            if (ImGui.Checkbox("Hide children of disabled combos and features", ref hideChildren))
            {
                Service.Configuration.HideChildren = hideChildren;
                Service.Configuration.Save();
            }

            float offset = (float)Service.Configuration.MeleeOffset;

            var inputChangedeth = false;
            inputChangedeth |= ImGui.InputFloat("Melee Distance Offset", ref offset);

            if (inputChangedeth)
            {
                Service.Configuration.MeleeOffset = (double)offset;
                Service.Configuration.Save();
            }

            if (ImGui.IsItemHovered())
            {
                ImGui.BeginTooltip();
                ImGui.TextUnformatted("Offset of melee check distance for features that use it. For those who don't want to immediately use their ranged attack if the boss walks slightly out of range.");
                ImGui.EndTooltip();
            }

            ImGui.BeginChild("scrolling", new Vector2(0, -1), true);

            ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(0, 5));

            var i = 1;

            foreach (var jobName in this.groupedPresets.Keys)
            {
                if (ImGui.CollapsingHeader(jobName))
                {
                    foreach (var (preset, info) in this.groupedPresets[jobName])
                    {
                        var enabled = Service.Configuration.IsEnabled(preset);
                        var secret = Service.Configuration.IsSecret(preset);
                        var conflicts = Service.Configuration.GetConflicts(preset);
                        var parent = Service.Configuration.GetParent(preset);

                        if (secret && !showSecrets)
                            continue;

                        if (parent != null)
                        {
                            if (!Service.Configuration.EnabledActions.Contains(parent.Value))
                            {
                                if (Service.Configuration.EnabledActions.Contains(preset)) Service.Configuration.EnabledActions.Remove(preset);
                                if (hideChildren) continue;
                            }

                            ImGui.Indent();
                        }

                        if (parent?.GetAttribute<ParentComboAttribute>() != null)
                            ImGui.Indent();

                        ImGui.PushItemWidth(200);

                        if (ImGui.Checkbox(info.FancyName, ref enabled))
                        {
                            if (enabled)
                            {
                                Service.Configuration.EnabledActions.Add(preset);
                                foreach (var conflict in conflicts)
                                {
                                    Service.Configuration.EnabledActions.Remove(conflict);
                                }
                            }
                            else
                            {
                                Service.Configuration.EnabledActions.Remove(preset);
                            }

                            Service.IconReplacer.UpdateEnabledActionIDs();
                            Service.Configuration.Save();
                        }

                        if (secret)
                        {
                            ImGui.SameLine();
                            ImGui.Text("  ");
                            ImGui.SameLine();
                            ImGui.PushFont(UiBuilder.IconFont);
                            ImGui.PushStyleColor(ImGuiCol.Text, ImGuiColors.HealerGreen);
                            ImGui.Text(FontAwesomeIcon.Star.ToIconString());
                            ImGui.PopStyleColor();
                            ImGui.PopFont();

                            if (ImGui.IsItemHovered())
                            {
                                ImGui.BeginTooltip();
                                ImGui.TextUnformatted("Secret");
                                ImGui.EndTooltip();
                            }
                        }

                        ImGui.PopItemWidth();

                        var description = $"#{i}: {info.Description}";

                        ImGui.TextWrapped(description);
                        ImGui.Spacing();

                        if (conflicts.Length > 0)
                        {
                            var conflictText = conflicts.Select(preset =>
                            {
                                var info = preset.GetAttribute<CustomComboInfoAttribute>();
                                return $"\n - {info?.FancyName ?? preset.ToString()}";
                            }).Aggregate((t1, t2) => $"{t1}{t2}");

                            ImGui.TextColored(this.shadedColor, $"Conflicts with: {conflictText}");
                            ImGui.Spacing();
                        }

                        if (preset == CustomComboPreset.BardStraightShotUpgradeFeature && enabled)
                        {
                            var twinTargets = Service.Configuration.BardFruTwinTargets;
                            ImGui.Indent();
                            if (ImGui.Checkbox("FRU P4 雙王切換多體##BardFruTwinTargets", ref twinTargets))
                            {
                                Service.Configuration.BardFruTwinTargets = twinTargets;
                                Service.Configuration.Save();
                            }

                            ImGui.TextWrapped("雙王皆可選取且 HP 都大於 1 時使用 Ladonsbite。Hawk's Eye 時使用 Shadowbite。Barrage 優先使用單體 Refulgent Arrow。");
                            ImGui.Unindent();
                        }

                        if (enabled)
                            DrawBeastmasterOptions(preset);

                        if (preset == CustomComboPreset.DancerDanceComboCompatibility && enabled)
                            DrawDanceActionIds();

                        if (preset == CustomComboPreset.ReaperRegressFeature && enabled)
                        {
                            var delay = Service.Configuration.RegressDelay;

                            ImGui.Indent();
                            var inputChanged = false;
                            inputChanged |= ImGui.InputFloat("Regress Delay", ref delay);
                            ImGui.Unindent();

                            if (inputChanged)
                            {
                                Service.Configuration.RegressDelay = delay;
                                Service.Configuration.Save();
                            }

                            ImGui.Spacing();
                        }

                        if (enabled && preset is CustomComboPreset.AstrologianLucidReminderFeature
                            or CustomComboPreset.RedMageLucidReminderFeature
                            or CustomComboPreset.SageLucidReminderFeature
                            or CustomComboPreset.ScholarLucidReminderFeature
                            or CustomComboPreset.SummonerLucidReminderFeature
                            or CustomComboPreset.WhiteMageLucidReminderFeature)
                        {
                            int lucidThreshold = (int)Service.Configuration.LucidMPThreshold;
                            var lucidOffset = (float)Service.Configuration.LucidCooldownOffset;

                            ImGui.Indent();
                            var inputChanged = false;
                            inputChanged |= ImGui.InputInt("MP Threshold", ref lucidThreshold, 0);
                            inputChanged |= ImGui.InputFloat("Cooldown Remaining Offset", ref lucidOffset);
                            ImGui.Unindent();

                            if (inputChanged)
                            {
                                lucidThreshold = Math.Clamp(lucidThreshold, 0, 10000);
                                lucidOffset = Math.Clamp(lucidOffset, 0, 100);
                                Service.Configuration.LucidMPThreshold = (uint)lucidThreshold;
                                Service.Configuration.LucidCooldownOffset = (double)lucidOffset;
                                Service.Configuration.Save();
                            }

                            ImGui.Spacing();
                        }

                        if (parent != null)
                            ImGui.Unindent();

                        if (parent?.GetAttribute<ParentComboAttribute>() != null)
                            ImGui.Unindent();

                        i++;
                    }
                }
                else
                {
                    i += this.groupedPresets[jobName].Count;
                }
            }

            ImGui.PopStyleVar();

            ImGui.EndChild();
        }

        private static IEnumerable<(CustomComboPreset Preset, CustomComboInfoAttribute Info, int Order)> GetOrderedPresets()
        {
            foreach (var preset in Enum.GetValues<CustomComboPreset>())
            {
                if (preset.GetAttribute<CustomComboInfoAttribute>() is { } info && preset.GetAttribute<OrderedEnumAttribute>() is { } ordering)
                    yield return (preset, info, ordering.Order);
            }
        }

        private static void DrawDanceActionIds()
        {
            var ids = Service.Configuration.DancerDanceCompatActionIDs;
            uint[]? updated = null;

            void DrawActionId(string label, int index)
            {
                var input = (int)Math.Min(ids[index], int.MaxValue);
                if (!ImGui.InputInt(label, ref input, 0) || input < 0)
                    return;

                updated ??= (uint[])ids.Clone();
                updated[index] = (uint)input;
            }

            ImGui.Indent();
            DrawActionId("Emboite (Red) ActionID", 0);
            DrawActionId("Entrechat (Blue) ActionID", 1);
            DrawActionId("Jete (Green) ActionID", 2);
            DrawActionId("Pirouette (Yellow) ActionID", 3);
            ImGui.Unindent();

            if (updated != null)
            {
                Service.Configuration.DancerDanceCompatActionIDs = updated;
                Service.IconReplacer.UpdateEnabledActionIDs();
                Service.Configuration.Save();
            }

            ImGui.Spacing();
        }

        private static void DrawBeastmasterOptions(CustomComboPreset preset)
        {
            var config = Service.Configuration;
            var changed = false;
            switch (preset)
            {
                case CustomComboPreset.BeastmasterSimpleMode:
                    var cycle = config.BeastmasterCycleBeasts;
                    changed = ImGui.Checkbox("Cycle beasts with Parting Blow##BST", ref cycle);
                    if (changed)
                        config.BeastmasterCycleBeasts = cycle;
                    break;

                case CustomComboPreset.BeastmasterInstinctualCombo:
                    var instinctualTP = Math.Clamp(config.BeastmasterInstinctualTP, 100, 250);
                    changed = ImGui.SliderInt("Minimum player and beast TP##BSTInstinctual", ref instinctualTP, 100, 250);
                    if (changed)
                        config.BeastmasterInstinctualTP = instinctualTP;
                    break;

                case CustomComboPreset.BeastmasterIntentionalCombo:
                    var intentionalTP = Math.Clamp(config.BeastmasterIntentionalTP, 100, 250);
                    var finisher = config.BeastmasterInfinitiveCombo;
                    changed = ImGui.SliderInt("Minimum player and beast TP##BSTIntentional", ref intentionalTP, 100, 250);
                    changed |= ImGui.Checkbox("Perform Infinitive combo setup##BST", ref finisher);
                    if (changed)
                    {
                        config.BeastmasterIntentionalTP = intentionalTP;
                        config.BeastmasterInfinitiveCombo = finisher;
                    }

                    break;

                case CustomComboPreset.BeastmasterBorrowFeature:
                    var currentHorn = config.BeastmasterBorrowCurrentHornOnly;
                    changed = ImGui.Checkbox("Only replace for the horn that borrowed##BST", ref currentHorn);
                    if (changed)
                        config.BeastmasterBorrowCurrentHornOnly = currentHorn;
                    break;
            }

            if (changed)
                config.Save();
        }
    }
}
