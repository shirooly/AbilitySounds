using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;

namespace AbilitySounds.Windows;

internal static class GameIcon
{
    public static ImTextureID Handle(uint iconId)
        => Plugin.Textures.GetFromGameIcon(new GameIconLookup(iconId)).GetWrapOrEmpty().Handle;

    public static void Draw(uint iconId, float size) => ImGui.Image(Handle(iconId), new Vector2(size, size));
}
