using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AbilitySounds.Game;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace AbilitySounds.Windows;

internal sealed class MainWindow : Window
{
    private const string AddPopup = "Add ability##popup";
    private const string AudioFilter = "Audio files{.mp4,.m4a,.mp3,.wav,.MP4,.M4A,.MP3,.WAV}";

    private const int Columns = 4;

    private readonly Plugin plugin;
    private Job? selected;
    private string search = string.Empty;

    public MainWindow(Plugin plugin) : base("Ability Sounds###AbilitySoundsMain")
    {
        this.plugin = plugin;
        Size = new Vector2(880, 520);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints
        {
            MinimumSize = new Vector2(760, 360),
            MaximumSize = new Vector2(float.MaxValue, float.MaxValue),
        };
    }

    public override void Draw()
    {
        if (plugin.Library.Error is { } error)
        {
            ImGui.TextColored(new Vector4(1f, 0.4f, 0.4f, 1f), "Problem:");
            ImGui.TextWrapped(error);
            if (ImGui.SmallButton("Dismiss")) plugin.Library.Error = null;
            ImGui.Separator();
        }

        if (selected == null) DrawJobGrid();
        else DrawJobPage(selected);
    }

    private void DrawJobGrid()
    {
        if (ImGui.Button("Settings")) plugin.OpenSettings();

        Heading("Select a job from below to choose sounds for its abilities.");
        Heading("Regular Jobs");
        DrawJobTable("##regular", plugin.Catalog.Jobs.Where(j => j.Group != JobGroup.Limited).ToList());

        var limited = plugin.Catalog.Jobs.Where(j => j.Group == JobGroup.Limited).ToList();
        if (limited.Count == 0) return;

        ImGui.Spacing();
        Heading("Limited Jobs");
        DrawJobTable("##limited", limited);
    }

    private static void Heading(string text)
    {
        var width = ImGui.CalcTextSize(text).X;
        var indent = Math.Max(0, (ImGui.GetContentRegionAvail().X - width) / 2);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + indent);
        ImGui.TextUnformatted(text);

        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        ImGui.GetWindowDrawList().AddLine(
            new Vector2(min.X, max.Y), max, ImGui.GetColorU32(ImGuiCol.Text));
    }

    private void DrawJobTable(string tableId, List<Job> jobs)
    {
        if (!ImGui.BeginTable(tableId, Columns, ImGuiTableFlags.SizingStretchSame))
            return;

        // Width of the widest icon + name (across all jobs, so every column and both tables line up).
        var widestLabel = plugin.Catalog.Jobs.Select(j => ImGui.CalcTextSize(JobLabel(j)).X).DefaultIfEmpty(0).Max();
        var contentWidth = (40 * ImGuiHelpers.GlobalScale) + widestLabel;

        foreach (var job in jobs)
        {
            ImGui.TableNextColumn();
            DrawJobCell(job, contentWidth);
        }

        ImGui.EndTable();
    }

    private void DrawJobCell(Job job, float contentWidth)
    {
        using var id = ImRaii.PushId((int)job.Id);
        var iconSize = 32 * ImGuiHelpers.GlobalScale;

        // Center the icon + name in the column, and size the clickable row (and so its hover highlight)
        // to just that block. The icon is drawn from the cursor, not the selectable's rect, because that
        // rect reaches past the cell's left edge and was clipping the icons in the first column.
        var available = ImGui.GetContentRegionAvail().X;
        var width = Math.Min(contentWidth, available);
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ((available - width) / 2));
        var min = ImGui.GetCursorScreenPos();

        if (ImGui.Selectable("##job", false, ImGuiSelectableFlags.None, new Vector2(width, iconSize)))
        {
            selected = job;
            search = string.Empty;
        }

        // Paint the icon and name on top of the clickable row.
        var draw = ImGui.GetWindowDrawList();
        draw.AddImage(GameIcon.Handle(job.IconId), min, min + new Vector2(iconSize, iconSize));

        var label = JobLabel(job);
        var textPos = min + new Vector2(
            iconSize + (8 * ImGuiHelpers.GlobalScale),
            (iconSize - ImGui.GetTextLineHeight()) / 2);
        draw.AddText(textPos, ImGui.GetColorU32(ImGuiCol.Text), label);
    }

    private static string JobLabel(Job job) => $"{job.Name} - {job.Abbreviation}";

    private void DrawJobPage(Job job)
    {
        if (ImGui.Button("< Back"))
        {
            selected = null;
            return;
        }

        ImGui.SameLine();
        if (ImGui.Button("Settings")) plugin.OpenSettings();

        GameIcon.Draw(job.IconId, 32 * ImGuiHelpers.GlobalScale);
        ImGui.SameLine();
        ImGui.TextUnformatted(job.Name);

        if (ImGui.Button("Add ability"))
        {
            search = string.Empty;
            ImGui.OpenPopup(AddPopup);
        }

        DrawAddPopup(job);

        if (Plugin.ClientState.IsPvP)
            ImGui.TextDisabled("You are in a PvP area, so all sounds are off.");
        else if (!plugin.Config.EnableSound)
            ImGui.TextDisabled("Sound is switched off in Settings.");

        ImGui.Separator();

        var entries = plugin.Config.Abilities.Where(a => a.JobId == job.Id).ToList();
        if (entries.Count == 0)
            ImGui.TextDisabled("No abilities added yet.");

        foreach (var entry in entries)
            DrawEntry(entry);
    }

    private void DrawAddPopup(Job job)
    {
        ImGui.SetNextWindowSize(new Vector2(360, 420) * ImGuiHelpers.GlobalScale);
        if (!ImGui.BeginPopup(AddPopup))
            return;

        if (ImGui.IsWindowAppearing()) ImGui.SetKeyboardFocusHere();
        ImGui.SetNextItemWidth(-1);
        ImGui.InputTextWithHint("##search", "Search abilities", ref search, 64);

        if (ImGui.BeginChild("##list"))
        {
            var iconSize = 28 * ImGuiHelpers.GlobalScale;
            var matches = plugin.Catalog.AbilitiesFor(job)
                .Where(a => a.Name.Contains(search, StringComparison.CurrentCultureIgnoreCase));

            foreach (var ability in matches)
            {
                using var id = ImRaii.PushId((int)ability.Id);
                var added = plugin.Config.Abilities.Any(a => a.JobId == job.Id && a.ActionId == ability.Id);

                GameIcon.Draw(ability.IconId, iconSize);
                ImGui.SameLine();

                var label = ability.Level > 0 ? $"{ability.Name}  (Lv {ability.Level})" : ability.Name;
                using (ImRaii.Disabled(added))
                {
                    if (ImGui.Selectable(label, false, ImGuiSelectableFlags.None, new Vector2(0, iconSize)))
                    {
                        plugin.Config.Abilities.Add(new AbilityEntry { JobId = job.Id, ActionId = ability.Id });
                        plugin.SaveConfig();
                        ImGui.CloseCurrentPopup();
                    }
                }

                if (ImGui.IsItemHovered()) ImGui.SetTooltip($"Action #{ability.Id}");
            }
        }

        ImGui.EndChild();
        ImGui.EndPopup();
    }

    private void DrawEntry(AbilityEntry entry)
    {
        using var id = ImRaii.PushId(entry.Id.ToString());
        var action = plugin.Catalog.FindAction(entry.ActionId);
        var name = action?.Name.ExtractText() ?? $"Unknown action #{entry.ActionId}";

        if (action is { } row)
        {
            GameIcon.Draw(row.Icon, 36 * ImGuiHelpers.GlobalScale);
            ImGui.SameLine();
        }

        ImGui.TextUnformatted(name);

        var enabled = entry.Enabled;
        if (ImGui.Checkbox("Enabled", ref enabled))
        {
            entry.Enabled = enabled;
            plugin.SaveConfig();
        }

        ImGui.SameLine();
        if (ImGui.Button("Remove"))
        {
            plugin.Library.Delete(entry.NormalFile);
            plugin.Library.Delete(entry.CritFile);
            plugin.Config.Abilities.Remove(entry);
            plugin.SaveConfig();
            return;
        }

        DrawSoundRow(entry, false);
        DrawSoundRow(entry, true);

        var volume = entry.Volume;
        ImGui.SetNextItemWidth(220 * ImGuiHelpers.GlobalScale);
        if (ImGui.SliderInt("Volume", ref volume, 0, 200, "%d%%"))
            entry.Volume = Math.Clamp(volume, 0, 200);
        if (ImGui.IsItemDeactivatedAfterEdit())
            plugin.SaveConfig();

        ImGui.Separator();
    }

    private void DrawSoundRow(AbilityEntry entry, bool crit)
    {
        using var id = ImRaii.PushId(crit ? "crit" : "normal");
        var file = crit ? entry.CritFile : entry.NormalFile;
        var originalName = crit ? entry.CritName : entry.NormalName;

        ImGui.TextUnformatted(crit ? "Critical hit (optional):" : "Normal sound:");
        ImGui.SameLine();
        ImGui.TextDisabled(originalName ?? (crit ? "none - uses the normal sound" : "none"));

        if (ImGui.Button("Import..."))
        {
            var entryId = entry.Id;
            plugin.FileDialog.OpenFileDialog("Choose a sound file", AudioFilter, (ok, path) =>
            {
                if (ok) plugin.Library.Import(entryId, crit, path);
            });
        }

        var sound = plugin.Library.Get(file);
        ImGui.SameLine();
        using (ImRaii.Disabled(sound == null || !plugin.SoundAllowed))
        {
            if (ImGui.Button("Test") && sound != null)
                plugin.Player.Play(sound, entry.Volume / 100f);
        }

        if (file != null)
        {
            ImGui.SameLine();
            if (ImGui.Button("Clear"))
            {
                plugin.Library.Delete(file);
                if (crit) (entry.CritFile, entry.CritName) = (null, null);
                else (entry.NormalFile, entry.NormalName) = (null, null);
                plugin.SaveConfig();
            }
        }
    }
}
