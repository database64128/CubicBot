using System.Text.Json;

namespace CubicBot.Telegram.Legacy;

public static class JsonMigration
{
    public static async Task MigrateAsync(string jsonPath, string databasePath, CancellationToken cancellationToken = default)
    {
        await using var input = File.OpenRead(jsonPath);
        var data = await JsonSerializer.DeserializeAsync(input, DataJsonSerializerContext.Default.Data, cancellationToken)
            ?? throw new InvalidDataException("The JSON data document is null.");
        Validate(data);
        data.UpdateDataVersion();
        if (data.Groups.ContainsKey(0))
            throw new InvalidDataException("Group ID 0 is reserved for personal data and cannot be imported.");

        var destination = Path.GetFullPath(databasePath);
        if (File.Exists(destination))
            throw new IOException($"Database already exists: {destination}");
        var temporary = destination + ".import-" + Guid.NewGuid().ToString("N");
        await using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
        try
        {
            // Keep pooling disabled and rollback journal mode on the temporary import file so File.Move can atomically publish a single file.
            await using (var db = BotDatabase.CreateForPath(temporary, pooling: false))
            {
                await DatabaseStorage.InitializeSchemaAsync(db, enableWal: false, cancellationToken);
                foreach (var (groupId, group) in data.Groups)
                {
                    var record = new GroupRecord { Id = groupId };
                    CopyChatCounters(group, record);
                    db.Groups.Add(record);
                    foreach (var (userId, user) in group.Members)
                        AddUser(db, groupId, userId, user);
                }
                foreach (var (userId, user) in data.Users)
                    AddUser(db, 0, userId, user);
                await db.SaveChangesAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporary, destination);
        }
        finally
        {
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static void AddUser(BotDatabase db, long groupId, long userId, UserData user)
    {
        var record = new UserRecord { GroupId = groupId, UserId = userId };
        CopyChatCounters(user, record);
        CopyUserCounters(user, record);
        db.Users.Add(record);
        for (var i = 0; i < user.PronounList.Count; i++)
            db.Pronouns.Add(PronounEntry.Create(groupId, userId, PronounKind.Listed, i, user.PronounList[i]));
        if (user.DefaultPronouns is not null)
            db.Pronouns.Add(PronounEntry.Create(groupId, userId, PronounKind.Default, 0, user.DefaultPronouns));
        if (user.PreferredPronouns is not null)
            db.Pronouns.Add(PronounEntry.Create(groupId, userId, PronounKind.Preferred, 0, user.PreferredPronouns));
    }

    private static void CopyChatCounters(ChatData source, ChatCounters target)
    {
        target.MessagesProcessed = checked((long)source.MessagesProcessed);
        target.CommandsHandled = checked((long)source.CommandsHandled);
        target.VaccinationShotsAdministered = checked((long)source.VaccinationShotsAdministered);
        target.DicesThrown = checked((long)source.DicesThrown);
        target.DartsThrown = checked((long)source.DartsThrown);
        target.BasketballsThrown = checked((long)source.BasketballsThrown);
        target.SoccerGoals = checked((long)source.SoccerGoals);
        target.SlotMachineRolled = checked((long)source.SlotMachineRolled);
        target.PinsKnocked = checked((long)source.PinsKnocked);
        target.SexInitiated = checked((long)source.SexInitiated);
        target.CopCallsMade = checked((long)source.CopCallsMade);
        target.ArrestsMade = checked((long)source.ArrestsMade);
        target.VerdictsGiven = checked((long)source.VerdictsGiven);
        target.OverthrowAttempts = checked((long)source.OverthrowAttempts);
        target.AmbulancesCalled = checked((long)source.AmbulancesCalled);
        target.FiresReported = checked((long)source.FiresReported);
        target.InterrogationsInitiated = checked((long)source.InterrogationsInitiated);
        target.InterrogatedByOthers = checked((long)source.InterrogatedByOthers);
        target.GrassGrown = checked((long)source.GrassGrown);
        target.EnsureParenthesisEnclosure = source.EnsureParenthesisEnclosure;
        target.ParenthesesUnenclosed = checked((long)source.ParenthesesUnenclosed);
        target.TwoTripleThreesUsed = checked((long)source.TwoTripleThreesUsed);
    }

    private static void CopyUserCounters(UserData source, UserRecord target)
    {
        target.ApologiesSent = checked((long)source.ApologiesSent);
        target.ApologiesReceived = checked((long)source.ApologiesReceived);
        target.ChantsUsed = checked((long)source.ChantsUsed);
        target.DrinksTaken = checked((long)source.DrinksTaken);
        target.DrankByOthers = checked((long)source.DrankByOthers);
        target.MesUsed = checked((long)source.MesUsed);
        target.ThankYousSent = checked((long)source.ThankYousSent);
        target.ThankYousReceived = checked((long)source.ThankYousReceived);
        target.ThanksSaid = checked((long)source.ThanksSaid);
        target.VaccinationShotsReceived = checked((long)source.VaccinationShotsReceived);
        target.MealsCooked = checked((long)source.MealsCooked);
        target.CookedByOthers = checked((long)source.CookedByOthers);
        target.PersonsThrown = checked((long)source.PersonsThrown);
        target.ThrownByOthers = checked((long)source.ThrownByOthers);
        target.PersonsCaught = checked((long)source.PersonsCaught);
        target.CaughtByOthers = checked((long)source.CaughtByOthers);
        target.ForceUsed = checked((long)source.ForceUsed);
        target.ForcedByOthers = checked((long)source.ForcedByOthers);
        target.TouchesGiven = checked((long)source.TouchesGiven);
        target.TouchesReceived = checked((long)source.TouchesReceived);
        target.SexReceived = checked((long)source.SexReceived);
        target.FoodEaten = checked((long)source.FoodEaten);
        target.EatenByOthers = checked((long)source.EatenByOthers);
        target.ArrestsReceived = checked((long)source.ArrestsReceived);
        target.VerdictsReceived = checked((long)source.VerdictsReceived);
        target.OverthrowAttemptsReceived = checked((long)source.OverthrowAttemptsReceived);
        target.OkaysSaid = checked((long)source.OkaysSaid);
        target.OkaysReceived = checked((long)source.OkaysReceived);
        target.AssignmentsCreated = checked((long)source.AssignmentsCreated);
        target.AssignmentsReceived = checked((long)source.AssignmentsReceived);
        target.UnassignInitiated = checked((long)source.UnassignInitiated);
        target.UnassignReceived = checked((long)source.UnassignReceived);
        target.SystemctlCommandsUsed = checked((long)source.SystemctlCommandsUsed);
    }

    private static void Validate(Data data)
    {
        if (data.Users is null || data.Groups is null)
            throw new InvalidDataException("The JSON users and groups must not be null.");
        foreach (var user in data.Users.Values)
            ValidateUser(user);
        foreach (var group in data.Groups.Values)
        {
            if (group is null || group.Members is null)
                throw new InvalidDataException("JSON groups and their members must not be null.");
            foreach (var user in group.Members.Values)
                ValidateUser(user);
        }
    }

    private static void ValidateUser(UserData? user)
    {
        if (user is null || user.PronounList is null || user.PronounList.Any(pronouns => pronouns is null))
            throw new InvalidDataException("JSON users and their pronoun lists must not be null.");
    }
}
