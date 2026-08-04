using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Server;

namespace DancesMod;

public class DancesModSystem : ModSystem
{
    private const string ChannelName = "dancesmod";
    private const string DefaultHotkeyDance = "cheer";

    private static Dictionary<string, DanceDefinition> Dances = new(StringComparer.OrdinalIgnoreCase);

    private ICoreClientAPI clientApi;
    private IClientNetworkChannel clientChannel;
    private ICoreServerAPI serverApi;
    private IServerNetworkChannel serverChannel;

    public static IReadOnlyDictionary<string, DanceDefinition> GetDances() => Dances;

    public static void SetDanceState(EntityPlayer player, string code, bool active)
    {
        var tree = player.WatchedAttributes.GetOrAddTreeAttribute("dances");
        tree.SetBool(code, active);
        player.WatchedAttributes.MarkPathDirty("dances");
    }

    public static void StopAllDances(EntityPlayer player)
    {
        var tree = player.WatchedAttributes.GetOrAddTreeAttribute("dances");
        foreach (var code in Dances.Keys)
        {
            tree.SetBool(code, false);
        }
        player.WatchedAttributes.MarkPathDirty("dances");
    }

    public override void Start(ICoreAPI api)
    {
        base.Start(api);
        api.RegisterEntityBehaviorClass("dances", typeof(BehaviorDances));
        api.Event.OnEntitySpawn += OnEntitySpawn;
    }

    public override void AssetsLoaded(ICoreAPI api)
    {
        base.AssetsLoaded(api);
        if (api.Side != EnumAppSide.Server && api.Side != EnumAppSide.Client) return;

        var loaded = new Dictionary<string, DanceDefinition>(StringComparer.OrdinalIgnoreCase);
        var files = api.Assets.GetMany<List<DanceDefinition>>(api.Logger, "config/dances/");
        foreach (var (location, list) in files)
        {
            if (list == null) continue;
            foreach (var dance in list)
            {
                if (string.IsNullOrEmpty(dance.Code) || string.IsNullOrEmpty(dance.Animation))
                {
                    api.Logger.Warning("[dancesmod] Skipping invalid dance entry in {0}", location);
                    continue;
                }

                loaded[dance.Code] = dance;
            }
        }

        Dances = loaded;
        api.Logger.Notification("[dancesmod] Loaded {0} dance(s): {1}", Dances.Count, string.Join(", ", Dances.Keys));
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        base.StartClientSide(api);
        clientApi = api;

        clientChannel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<DancePacket>();

        api.Input.RegisterHotKey("dancesmod-quickdance", Lang.Get("dancesmod:hotkey-quickdance"), GlKeys.K, HotkeyType.CharacterControls, shiftPressed: true);
        api.Input.SetHotKeyHandler("dancesmod-quickdance", _ =>
        {
            SendToggleDance(DefaultHotkeyDance);
            return true;
        });
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        base.StartServerSide(api);
        serverApi = api;

        serverChannel = api.Network.RegisterChannel(ChannelName)
            .RegisterMessageType<DancePacket>()
            .SetMessageHandler<DancePacket>(OnDancePacket);

        var cmd = api.ChatCommands
            .GetOrCreate("dance")
            .RequiresPrivilege(Privilege.chat)
            .WithDescription(Lang.Get("dancesmod:cmd-description"));

        cmd.BeginSubCommand("play")
            .RequiresPlayer()
            .WithArgs(api.ChatCommands.Parsers.Word("code"))
            .HandleWith(HandlePlayCommand)
            .EndSubCommand();

        cmd.BeginSubCommand("list")
            .HandleWith(HandleListCommand)
            .EndSubCommand();

        cmd.BeginSubCommand("stop")
            .RequiresPlayer()
            .HandleWith(HandleStopCommand)
            .EndSubCommand();
    }

    private void SendToggleDance(string code)
    {
        if (clientApi?.World.Player?.Entity?.MountedOn != null)
        {
            clientApi.TriggerIngameError(this, "dance-mounted", Lang.Get("dancesmod:cmd-mounted"));
            return;
        }

        clientChannel?.SendPacket(new DancePacket { Code = code });
    }

    private void OnDancePacket(IServerPlayer fromPlayer, DancePacket packet)
    {
        if (fromPlayer.Entity is not EntityPlayer player) return;

        if (packet.ForceStop)
        {
            StopAllDances(player);
            return;
        }

        if (!Dances.ContainsKey(packet.Code)) return;
        if (player.MountedOn != null) return;

        var tree = player.WatchedAttributes.GetOrAddTreeAttribute("dances");
        var isActive = tree.GetBool(packet.Code);

        foreach (var code in Dances.Keys)
        {
            tree.SetBool(code, false);
        }

        if (!isActive)
        {
            tree.SetBool(packet.Code, true);
        }

        player.WatchedAttributes.MarkPathDirty("dances");
    }

    private void OnEntitySpawn(Entity entity)
    {
        if (entity is not EntityPlayer) return;
        if (entity.GetBehavior<BehaviorDances>() != null) return;

        var behavior = new BehaviorDances(entity);
        entity.AddBehavior(behavior);
        behavior.Initialize(entity.Properties, null);
    }

    private TextCommandResult HandlePlayCommand(TextCommandCallingArgs args)
    {
        if (args.Caller.Entity is not EntityPlayer player)
        {
            return TextCommandResult.Error(Lang.Get("dancesmod:cmd-only-players"));
        }

        if (player.MountedOn != null)
        {
            return TextCommandResult.Error(Lang.Get("dancesmod:cmd-mounted"));
        }

        var key = ((string)args[0]).ToLowerInvariant();
        if (!Dances.TryGetValue(key, out var dance))
        {
            return TextCommandResult.Error(Lang.Get("dancesmod:cmd-not-found", key));
        }

        var tree = player.WatchedAttributes.GetOrAddTreeAttribute("dances");
        var isActive = tree.GetBool(dance.Code);
        foreach (var code in Dances.Keys)
        {
            tree.SetBool(code, false);
        }

        if (!isActive)
        {
            tree.SetBool(dance.Code, true);
        }

        player.WatchedAttributes.MarkPathDirty("dances");

        var displayName = dance.DisplayName ?? dance.Code;
        return TextCommandResult.Success(isActive
            ? Lang.Get("dancesmod:cmd-dance-stopped", displayName)
            : Lang.Get("dancesmod:cmd-dance-started", displayName));
    }

    private TextCommandResult HandleListCommand(TextCommandCallingArgs args)
    {
        var list = string.Join(", ", Dances.Values.Select(d => $"{d.Code} ({d.DisplayName ?? d.Code})"));
        return TextCommandResult.Success(Lang.Get("dancesmod:cmd-available-dances", list));
    }

    private TextCommandResult HandleStopCommand(TextCommandCallingArgs args)
    {
        if (args.Caller.Entity is not EntityPlayer player)
        {
            return TextCommandResult.Error(Lang.Get("dancesmod:cmd-only-players"));
        }

        StopAllDances(player);
        return TextCommandResult.Success(Lang.Get("dancesmod:cmd-all-stopped"));
    }
}
