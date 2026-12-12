namespace CubicBot.Telegram.Storage;

public abstract class ChatCounters
{
    public long MessagesProcessed { get; set; }
    public long CommandsHandled { get; set; }
    public long VaccinationShotsAdministered { get; set; }
    public long DicesThrown { get; set; }
    public long DartsThrown { get; set; }
    public long BasketballsThrown { get; set; }
    public long SoccerGoals { get; set; }
    public long SlotMachineRolled { get; set; }
    public long PinsKnocked { get; set; }
    public long SexInitiated { get; set; }
    public long CopCallsMade { get; set; }
    public long ArrestsMade { get; set; }
    public long VerdictsGiven { get; set; }
    public long OverthrowAttempts { get; set; }
    public long AmbulancesCalled { get; set; }
    public long FiresReported { get; set; }
    public long InterrogationsInitiated { get; set; }
    public long InterrogatedByOthers { get; set; }
    public long GrassGrown { get; set; }
    public bool EnsureParenthesisEnclosure { get; set; }
    public long ParenthesesUnenclosed { get; set; }
    public long TwoTripleThreesUsed { get; set; }
}
