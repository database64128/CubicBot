using CubicBot.Telegram.Stats;
using System.ComponentModel.DataAnnotations.Schema;

namespace CubicBot.Telegram.Storage;

public sealed class PronounEntry
{
    public long GroupId { get; set; }
    public long UserId { get; set; }
    public PronounKind Kind { get; set; }
    public int Position { get; set; }
    public string Subject { get; set; } = "";
    public string Object { get; set; } = "";
    public string PossessiveDeterminer { get; set; } = "";
    public string PossessivePronoun { get; set; } = "";
    public string Reflexive { get; set; } = "";

    [NotMapped]
    public Pronouns Value
    {
        get => new(Subject, Object, PossessiveDeterminer, PossessivePronoun, Reflexive);
        set
        {
            Subject = value.Subject;
            Object = value.Object;
            PossessiveDeterminer = value.PossessiveDeterminer;
            PossessivePronoun = value.PossessivePronoun;
            Reflexive = value.Reflexive;
        }
    }

    public bool Matches(Pronouns value) =>
        Subject == value.Subject &&
        Object == value.Object &&
        PossessiveDeterminer == value.PossessiveDeterminer &&
        PossessivePronoun == value.PossessivePronoun &&
        Reflexive == value.Reflexive;

    public static PronounEntry Create(long groupId, long userId, PronounKind kind, int position, Pronouns value) => new()
    {
        GroupId = groupId,
        UserId = userId,
        Kind = kind,
        Position = position,
        Value = value,
    };
}
