using SimpleClickIt.Mechanics;

namespace SimpleClickIt.Clicking;

/// <summary>Low life, energy shield or mana, and monsters nearby. These only pause what does not bypass them.</summary>
internal readonly record struct SoftPause(string? Vitals, string? Monsters)
{
    public string? Reason => Vitals ?? Monsters;

    public string? For(MechanicEntry entry) => (entry.BypassVitals ? null : Vitals) ?? (entry.BypassMonsters ? null : Monsters);
}

/// <summary>What pauses clicking by itself: being dead, the grace period, sprinting, using a skill, low life, energy shield or mana, monsters nearby, a ritual, a locked chest on screen, or a mouse button that is held down.</summary>
internal sealed class LazyBlocker(GameController gameController, SimpleClickItSettings settings)
{
    private const int RefreshMs = 50;
    private const string GraceBuff = "grace_period";

    /// <summary>What the game calls picking something up, opening it, or using it.</summary>
    public const string InteractionSkill = "Interaction";

    private string? _reason;
    private long _checkedAt = long.MinValue / 2;

    /// <summary>What some entries can bypass, as of the last <see cref="GetReason"/>.</summary>
    public SoftPause Soft { get; private set; }

    /// <summary>What pauses everything, or null.</summary>
    public string? GetReason()
    {
        long now = Environment.TickCount64;
        if (now - _checkedAt >= RefreshMs)
        {
            _checkedAt = now;
            try
            {
                _reason = FindDeath() ?? FindGracePeriod() ?? FindSprint() ?? FindSkill() ?? FindRitual() ?? FindLockedChest();
                Soft = new SoftPause(FindLowVital(), FindMonsters());
            }
            catch (Exception)
            {
                _reason = "Surroundings are unreadable";
            }
        }

        return HeldButton() ?? _reason;
    }

    private string? HeldButton()
    {
        if (settings.DisableLazyModeLeftClickHeld.Value && Input.IsKeyDown(Keys.LButton))
            return "Left mouse button held";
        return settings.DisableLazyModeRightClickHeld.Value && Input.IsKeyDown(Keys.RButton) ? "Right mouse button held" : null;
    }

    private string? FindDeath() => gameController.Player.IsDead ? "Dead" : null;

    /// <summary>A click would end the grace period after entering an area.</summary>
    private string? FindGracePeriod()
        => gameController.Player.Stats?.GetValueOrDefault(GameStat.InGracePeriod) is > 0
            || gameController.Player.TryGetComponent(out Buffs buffs) && buffs.HasBuff(GraceBuff) ? "Grace period" : null;

    /// <summary>Hardly anything can be picked up while sprinting.</summary>
    private string? FindSprint() => gameController.Player.Stats?.GetValueOrDefault(GameStat.IsSprinting) is > 0 ? "Sprinting" : null;

    /// <summary>Goes by what the character is doing now. ActorSkill.IsUsing can stay true long after the skill was used, as with Toxic Growth.</summary>
    private string? FindSkill()
    {
        if (!settings.DisableLazyModeSkillInUse.Value || !gameController.Player.TryGetComponent(out Actor actor) || !actor.Action.HasFlag(ActionFlags.UsingAbility))
            return null;
        return actor.CurrentAction?.Skill?.Name is { } name && IsPlayerSkill(name) ? $"Using {name}" : null;
    }

    /// <summary>The game also lists dodge rolling, walking and interacting as skills. A dodge roll counts as one here too, but lazy mode's own clicks cause the other two, so those would make it pause itself.</summary>
    internal static bool IsPlayerSkill(string name) => !string.IsNullOrWhiteSpace(name) && name is not ("Move" or InteractionSkill);

    private string? FindLowVital()
    {
        (int lifePercent, int life) = (settings.LazyModeLifePercent.Value, settings.LazyModeLifeFlat.Value);
        (int shieldPercent, int shield) = (settings.LazyModeEnergyShieldPercent.Value, settings.LazyModeEnergyShieldFlat.Value);
        (int manaPercent, int mana) = (settings.LazyModeManaPercent.Value, settings.LazyModeManaFlat.Value);
        if (lifePercent + life + shieldPercent + shield + manaPercent + mana == 0)
            return null;
        if (!gameController.Player.TryGetComponent(out Life vitals))
            return "Life is unreadable";
        return Check("Life", vitals.CurHP, vitals.MaxHP, lifePercent, life)
            ?? Check("Energy Shield", vitals.CurES, vitals.MaxES, shieldPercent, shield)
            ?? Check("Mana", vitals.CurMana, vitals.MaxMana, manaPercent, mana);

        static string? Check(string name, int current, int max, int percent, int flat)
            => VitalLimit.IsLow(current, max, percent, flat) ? $"{name} is low: {current}/{max}" : null;
    }

    private string? FindMonsters()
    {
        (MonsterRarity Rarity, int Count, int Distance)[] rules =
        [
            (MonsterRarity.White, settings.LazyModeNormalMonsterBlockCount, settings.LazyModeNormalMonsterBlockDistance),
            (MonsterRarity.Magic, settings.LazyModeMagicMonsterBlockCount, settings.LazyModeMagicMonsterBlockDistance),
            (MonsterRarity.Rare, settings.LazyModeRareMonsterBlockCount, settings.LazyModeRareMonsterBlockDistance),
            (MonsterRarity.Unique, settings.LazyModeUniqueMonsterBlockCount, settings.LazyModeUniqueMonsterBlockDistance)
        ];
        if (Array.TrueForAll(rules, rule => rule.Count <= 0))
            return null;

        int[] found = new int[rules.Length];
        foreach (Entity monster in gameController.EntityListWrapper.ValidEntitiesByType[EntityType.Monster])
        {
            int i = Array.FindIndex(rules, rule => rule.Rarity == monster.Rarity);
            if (i < 0 || rules[i].Count <= 0 || monster.DistancePlayer > rules[i].Distance || !monster.IsHostile || !monster.IsAlive || monster.IsHidden
                || monster.Stats?.GetValueOrDefault(GameStat.MonsterInsideMonolith) is > 0)
                continue;
            if (++found[i] >= rules[i].Count)
                return $"{found[i]} {(rules[i].Rarity == MonsterRarity.White ? "Normal" : rules[i].Rarity)} monsters within {rules[i].Distance}";
        }

        return null;
    }

    /// <summary>These hold the player inside of the circle while a ritual is going on.</summary>
    private string? FindRitual()
    {
        foreach (Entity entity in gameController.EntityListWrapper.OnlyValidEntities)
        {
            if (entity.Path?.Contains("RitualBlocker", StringComparison.Ordinal) == true)
                return "Ritual in progress";
        }
        return null;
    }

    private string? FindLockedChest()
    {
        RectangleF window = new(0, 0, gameController.Window.GetWindowRectangleTimeCache.Width, gameController.Window.GetWindowRectangleTimeCache.Height);
        foreach (LabelOnGround label in gameController.IngameState.IngameUi.ItemsOnGroundLabelsVisible)
        {
            if (label.ItemOnGround is { Type: EntityType.Chest } chest && chest.TryGetComponent(out Chest state) && state is { IsLocked: true, IsStrongbox: false }
                && chest.Path?.Contains("strongbox", StringComparison.OrdinalIgnoreCase) != true
                && label.Label is { IsVisible: true } element && element.GetClientRect().Intersects(window))
                return $"Locked chest: {chest.RenderName}";
        }

        return null;
    }
}
