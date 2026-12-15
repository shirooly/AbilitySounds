using System;
using AbilitySounds.Audio;
using AbilitySounds.Game;
using AbilitySounds.Windows;
using Dalamud.Game.Command;
using Dalamud.Interface.ImGuiFileDialog;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace AbilitySounds;

public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/abilitysounds";

    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;
    [PluginService] internal static ITextureProvider Textures { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IObjectTable Objects { get; private set; } = null!;
    [PluginService] internal static IGameInteropProvider Interop { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    internal Configuration Config { get; }
    internal JobCatalog Catalog { get; }
    internal SoundPlayer Player { get; }
    internal SoundLibrary Library { get; }
    internal FileDialogManager FileDialog { get; } = new();

    private readonly WindowSystem windows = new("AbilitySounds");
    private readonly MainWindow mainWindow;
    private readonly SettingsWindow settingsWindow;
    private readonly ActionWatcher watcher;

    public Plugin()
    {
        Config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Catalog = new JobCatalog(Data);
        Player = new SoundPlayer(Log) { MasterVolume = Config.MasterVolume / 100f };
        Library = new SoundLibrary(this);

        mainWindow = new MainWindow(this);
        settingsWindow = new SettingsWindow(this);
        windows.AddWindow(mainWindow);
        windows.AddWindow(settingsWindow);

        watcher = new ActionWatcher(this);

        Commands.AddHandler(Command, new CommandInfo((_, args) =>
        {
            if (args.Trim().Equals("settings", StringComparison.OrdinalIgnoreCase)) OpenSettings();
            else mainWindow.Toggle();
        })
        { HelpMessage = "Open Ability Sounds. '/abilitysounds settings' opens the settings." });

        PluginInterface.UiBuilder.Draw += Draw;
        PluginInterface.UiBuilder.OpenMainUi += OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        ClientState.TerritoryChanged += OnTerritoryChanged;
    }

    internal bool SoundAllowed => Config.EnableSound && !ClientState.IsPvP;

    internal void OpenMain() => mainWindow.IsOpen = true;

    internal void OpenSettings() => settingsWindow.IsOpen = true;

    internal void SaveConfig()
    {
        PluginInterface.SavePluginConfig(Config);
        watcher.Rebuild();
    }

    private void Draw()
    {
        Library.ApplyFinishedImports();
        windows.Draw();
        FileDialog.Draw();
    }

    private void OnTerritoryChanged(uint territory) => Player.StopAll();

    public void Dispose()
    {
        ClientState.TerritoryChanged -= OnTerritoryChanged;
        PluginInterface.UiBuilder.Draw -= Draw;
        PluginInterface.UiBuilder.OpenMainUi -= OpenMain;
        PluginInterface.UiBuilder.OpenConfigUi -= OpenSettings;
        Commands.RemoveHandler(Command);
        watcher.Dispose();
        windows.RemoveAllWindows();
        Player.Dispose();
    }
}
