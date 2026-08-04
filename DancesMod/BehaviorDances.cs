using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;

namespace DancesMod;

public class BehaviorDances : EntityBehavior
{
    ICoreAPI api;

    public BehaviorDances(Entity entity) : base(entity) { }

    public override string PropertyName() => "dances";

    public override void Initialize(EntityProperties properties, JsonObject attributes)
    {
        base.Initialize(properties, attributes);
        api = entity.Api;

        if (api.Side == EnumAppSide.Server && entity is EntityPlayer player)
        {
            DancesModSystem.StopAllDances(player);
            entity.WatchedAttributes.RegisterModifiedListener("mountedOn", OnMountChanged);
        }

        if (api.Side != EnumAppSide.Client) return;

        entity.WatchedAttributes.RegisterModifiedListener("dances", SyncAnimations);
    }

    void OnMountChanged()
    {
        if (entity is not EntityPlayer player) return;
        if (!entity.WatchedAttributes.HasAttribute("mountedOn")) return;
        DancesModSystem.StopAllDances(player);
    }

    void SyncAnimations()
    {
        var tree = entity.WatchedAttributes.GetTreeAttribute("dances");
        var tpManager = (entity as EntityPlayer)?.TpAnimManager;

        foreach (var (code, dance) in DancesModSystem.GetDances())
        {
            bool shouldPlay = tree?.GetBool(code) ?? false;
            bool isPlaying = (tpManager ?? entity.AnimManager)?.IsAnimationActive(dance.Animation) ?? false;

            if (shouldPlay && !isPlaying)
                StartAnimation(dance);
            else if (!shouldPlay && isPlaying)
                entity.AnimManager?.StopAnimation(dance.Animation);
        }
    }

    void StartAnimation(DanceDefinition dance)
    {
        if (entity.Properties.Client?.AnimationsByMetaCode == null) return;
        if (!entity.Properties.Client.AnimationsByMetaCode.TryGetValue(dance.Animation, out var meta)) return;
        var clone = meta.Clone();
        clone.ClientSide = true;
        clone.EaseInSpeed = 999f;
        entity.AnimManager?.StartAnimation(clone);
    }

    public override void OnGameTick(float deltaTime)
    {
        if (api.Side != EnumAppSide.Server) return;
        if (entity is not EntityPlayer player) return;

        var controls = player.ServerControls;
        if (controls == null) return;
        bool moving = player.Swimming || controls.TriesToMove || controls.Jump || controls.Sneak || controls.LeftMouseDown;
        if (!moving) return;

        var tree = player.WatchedAttributes.GetTreeAttribute("dances");
        if (tree == null) return;

        bool anyChanged = false;
        foreach (var (code, dance) in DancesModSystem.GetDances())
        {
            if (!dance.StopOnMovement || !tree.GetBool(code)) continue;
            tree.SetBool(code, false);
            anyChanged = true;
        }

        if (anyChanged)
            player.WatchedAttributes.MarkPathDirty("dances");
    }

    public override void OnEntityReceiveDamage(DamageSource damageSource, ref float damage)
    {
        base.OnEntityReceiveDamage(damageSource, ref damage);

        if (api.Side != EnumAppSide.Server) return;
        if (damageSource.Type == EnumDamageType.Heal) return;
        if (entity is not EntityPlayer player) return;

        var tree = player.WatchedAttributes.GetTreeAttribute("dances");
        if (tree == null) return;

        bool anyChanged = false;
        foreach (var (code, dance) in DancesModSystem.GetDances())
        {
            if (!dance.StopOnDamage || !tree.GetBool(code)) continue;
            tree.SetBool(code, false);
            anyChanged = true;
        }

        if (anyChanged)
            player.WatchedAttributes.MarkPathDirty("dances");
    }

    public override void OnEntityDeath(DamageSource damageSource)
    {
        base.OnEntityDeath(damageSource);

        if (api.Side != EnumAppSide.Server) return;
        if (entity is not EntityPlayer player) return;
        DancesModSystem.StopAllDances(player);
    }
}
