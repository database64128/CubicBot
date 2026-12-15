using CubicBot.Telegram.Stats;

namespace CubicBot.Telegram.Storage;

public sealed class UserRecord : ChatCounters
{
    // Zero denotes the user's personal record; Telegram group IDs are nonzero.
    public long GroupId { get; set; }
    public long UserId { get; set; }
    public List<PronounEntry> Pronouns { get; set; } = [];

    public long ApologiesSent { get; set; }
    public long ApologiesReceived { get; set; }
    public long ChantsUsed { get; set; }
    public long DrinksTaken { get; set; }
    public long DrankByOthers { get; set; }
    public long MesUsed { get; set; }
    public long ThankYousSent { get; set; }
    public long ThankYousReceived { get; set; }
    public long ThanksSaid { get; set; }
    public long VaccinationShotsReceived { get; set; }
    public long MealsCooked { get; set; }
    public long CookedByOthers { get; set; }
    public long PersonsThrown { get; set; }
    public long ThrownByOthers { get; set; }
    public long PersonsCaught { get; set; }
    public long CaughtByOthers { get; set; }
    public long ForceUsed { get; set; }
    public long ForcedByOthers { get; set; }
    public long TouchesGiven { get; set; }
    public long TouchesReceived { get; set; }
    public long SexReceived { get; set; }
    public long FoodEaten { get; set; }
    public long EatenByOthers { get; set; }
    public long ArrestsReceived { get; set; }
    public long VerdictsReceived { get; set; }
    public long OverthrowAttemptsReceived { get; set; }
    public long OkaysSaid { get; set; }
    public long OkaysReceived { get; set; }
    public long AssignmentsCreated { get; set; }
    public long AssignmentsReceived { get; set; }
    public long UnassignInitiated { get; set; }
    public long UnassignReceived { get; set; }
    public long SystemctlCommandsUsed { get; set; }

    public IEnumerable<PronounEntry> ListedPronouns => Pronouns.Where(x => x.Kind == PronounKind.Listed).OrderBy(x => x.Position);

    public bool HasPronouns(Pronouns value) => Pronouns.Any(x => x.Kind == PronounKind.Listed && x.Matches(value));

    public void AddPronouns(Pronouns value)
    {
        var position = Pronouns.Where(x => x.Kind == PronounKind.Listed).Select(x => x.Position).DefaultIfEmpty(-1).Max() + 1;
        Pronouns.Add(PronounEntry.Create(GroupId, UserId, PronounKind.Listed, position, value));
    }

    public bool RemovePronouns(Pronouns value)
    {
        var entry = ListedPronouns.FirstOrDefault(x => x.Matches(value));
        return entry is not null && Pronouns.Remove(entry);
    }

    public Pronouns? GetPronouns(PronounKind kind)
    {
        if (kind == PronounKind.Listed)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Use ListedPronouns for listed pronouns.");

        return Pronouns.SingleOrDefault(x => x.Kind == kind)?.Value;
    }

    public void SetPronouns(PronounKind kind, Pronouns? value)
    {
        if (kind == PronounKind.Listed)
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Use AddPronouns or RemovePronouns for listed pronouns.");

        var entry = Pronouns.SingleOrDefault(x => x.Kind == kind);
        if (value is null)
        {
            if (entry is not null)
                Pronouns.Remove(entry);
        }
        else if (entry is null)
            Pronouns.Add(PronounEntry.Create(GroupId, UserId, kind, 0, value));
        else
            entry.Value = value;
    }
}
