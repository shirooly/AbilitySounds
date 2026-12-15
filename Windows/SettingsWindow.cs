using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;

namespace AbilitySounds.Windows;

internal sealed class SettingsWindow : Window
{
    private readonly Plugin plugin;

    public SettingsWindow(Plugin plugin)
        : base("Ability Sounds - Settings###AbilitySoundsSettings", ImGuiWindowFlags.AlwaysAutoResize)
    {
        this.plugin = plugin;
    }

    public override void Draw()
    {
        var config = plugin.Config;

        var enabled = config.EnableSound;
        if (ImGui.Checkbox("Enable Sound", ref enabled))
        {
            config.EnableSound = enabled;
            if (!enabled) plugin.Player.StopAll();
            plugin.SaveConfig();
        }

        using (ImRaii.Disabled(!config.EnableSound))
        {
            ImGui.Indent();

            var forMe = config.PlayForMe;
            if (ImGui.Checkbox("Play Sound for me", ref forMe))
            {
                config.PlayForMe = forMe;
                plugin.SaveConfig();
            }

            var forOthers = config.PlayForOthers;
            if (ImGui.Checkbox("Play Sound for everyone else", ref forOthers))
            {
                config.PlayForOthers = forOthers;
                plugin.SaveConfig();
            }

            ImGui.Unindent();
        }

        ImGui.Separator();

        var master = config.MasterVolume;
        ImGui.SetNextItemWidth(220);
        if (ImGui.SliderInt("Master volume", ref master, 0, 100, "%d%%"))
        {
            config.MasterVolume = System.Math.Clamp(master, 0, 100);
            plugin.Player.MasterVolume = config.MasterVolume / 100f;
        }

        if (ImGui.IsItemDeactivatedAfterEdit())
            plugin.SaveConfig();

        ImGui.Dummy(new Vector2(0, 4));
        ImGui.TextDisabled("Nothing plays in PvP areas.");
    }
}
