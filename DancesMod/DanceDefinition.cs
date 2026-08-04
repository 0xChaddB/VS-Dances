namespace DancesMod;

public class DanceDefinition
{
    public string Code { get; set; }
    public string DisplayName { get; set; }
    public string Animation { get; set; }
    public bool StopOnMovement { get; set; } = true;
    public bool StopOnDamage { get; set; } = true;
}
