namespace CubicBot.Telegram.Stats;

public sealed class StatsDispatch : IDispatch
{
    private readonly List<IStatsCollector> _collectors = [];

    public StatsDispatch(StatsOptions options)
    {
        if (options.EnableGrass)
        {
            var grass = new Grass();
            _collectors.Add(grass);
        }

        if (options.EnableMessageCounter)
        {
            var messageCounter = new MessageCounter();
            _collectors.Add(messageCounter);
        }

        if (options.EnableTwoTripleThree)
        {
            var twoTripleThree = new TwoTripleThree();
            _collectors.Add(twoTripleThree);
        }

        if (options.EnableParenthesisEnclosure)
        {
            var parenthesisEnclosure = new ParenthesisEnclosure();
            _collectors.Add(parenthesisEnclosure);
        }
    }

    public Task HandleAsync(MessageContext messageContext, CancellationToken cancellationToken = default)
    {
        var tasks = _collectors.Select(collector => collector.CollectAsync(messageContext, cancellationToken));
        return Task.WhenAll(tasks);
    }
}
