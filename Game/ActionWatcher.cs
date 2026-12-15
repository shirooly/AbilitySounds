using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AbilitySounds.Core;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AbilitySounds.Game;

internal sealed unsafe class ActionWatcher : IDisposable
{
    private sealed record Trigger(uint JobId, uint ParentJobId, int Volume, string? Normal, string? Crit);

    private readonly Plugin plugin;
    private readonly Hook<ActionEffectHandler.Delegates.Receive> hook;
    private readonly RepeatFilter repeats = new();

    private volatile Dictionary<uint, Trigger[]> triggers = new();

    public ActionWatcher(Plugin plugin)
    {
        this.plugin = plugin;
        Rebuild();
        hook = Plugin.Interop.HookFromAddress<ActionEffectHandler.Delegates.Receive>(
            (nint)ActionEffectHandler.MemberFunctionPointers.Receive, Detour);
        hook.Enable();
    }

    public void Rebuild()
    {
        triggers = plugin.Config.Abilities
            .Where(a => a.Enabled && (a.NormalFile != null || a.CritFile != null))
            .GroupBy(a => a.ActionId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(a => new Trigger(
                    a.JobId,
                    plugin.Catalog.Find(a.JobId)?.ParentId ?? a.JobId,
                    a.Volume,
                    a.NormalFile,
                    a.CritFile)).ToArray());
    }

    private void Detour(
        uint casterEntityId,
        Character* casterPtr,
        Vector3* targetPos,
        ActionEffectHandler.Header* header,
        ActionEffectHandler.TargetEffects* effects,
        GameObjectId* targetEntityIds)
    {
        hook.Original(casterEntityId, casterPtr, targetPos, header, effects, targetEntityIds);

        try
        {
            Handle(casterEntityId, casterPtr, header, effects);
        }
        catch (Exception e)
        {
            Plugin.Log.Error(e, "Failed to handle an action");
        }
    }

    private void Handle(
        uint casterId,
        Character* caster,
        ActionEffectHandler.Header* header,
        ActionEffectHandler.TargetEffects* effects)
    {
        if (caster == null || header == null || (ActionType)header->ActionType != ActionType.Action)
            return;

        var actionId = header->ActionId;
        if (!triggers.TryGetValue(actionId, out var candidates) || !plugin.SoundAllowed)
            return;

        var me = Plugin.Objects.LocalPlayer;
        if (me == null)
            return;

        var isPlayer = caster->GameObject.ObjectKind == ObjectKind.Pc;
        var userId = isPlayer ? casterId : caster->GameObject.OwnerId;
        var user = Plugin.Objects.SearchByEntityId(userId);
        if (user is not Dalamud.Game.ClientState.Objects.SubKinds.IPlayerCharacter player)
            return;

        var isMe = userId == me.EntityId;
        var config = plugin.Config;
        if (!AudienceRule.Allows(config.EnableSound, Plugin.ClientState.IsPvP, isMe,
                config.PlayForMe, config.PlayForOthers))
            return;

        var job = player.ClassJob.RowId;
        var trigger = Array.Find(candidates, t => t.JobId == job || t.ParentJobId == job);
        if (trigger == null || !repeats.ShouldPlay(userId, actionId, Environment.TickCount64))
            return;

        var file = trigger.Crit != null && WasCritical(header, effects) ? trigger.Crit : trigger.Normal;
        if (plugin.Library.Get(file) is { } sound)
            plugin.Player.Play(sound, trigger.Volume / 100f);
    }

    private static bool WasCritical(
        ActionEffectHandler.Header* header, ActionEffectHandler.TargetEffects* effects)
    {
        if (effects == null)
            return false;

        var samples = new List<EffectSample>();
        for (var target = 0; target < header->NumTargets; target++)
        {
            foreach (var effect in effects[target].Effects)
                samples.Add(new EffectSample(effect.Type, effect.Param0, effect.Param1));
        }

        return CritCheck.IsCritical(samples);
    }

    public void Dispose() => hook.Dispose();
}
