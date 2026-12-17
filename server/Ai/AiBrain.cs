using AImongUs.Server.Contracts;
using AImongUs.Server.Game;

namespace AImongUs.Server.Ai;

/// <summary>
/// Decides what one room's AI player does and when. <see cref="Step"/> is called a few times a second;
/// slow work (LLM calls, typing delays) runs in background tasks so the loop never blocks.
/// </summary>
public sealed class AiBrain(GameRoom room, GameActions actions, AiWriter writer, AiDoodler doodler, ILogger logger, CancellationToken stopping)
{
    private const double ReplyChance = 0.33;
    private const double MentionedReplyChance = 0.85;
    private const double OpenerChance = 0.6;
    private static readonly TimeSpan MinGapBetweenMessages = TimeSpan.FromSeconds(4);

    private readonly Lock _gate = new();
    private (GamePhase Phase, int Round) _seen;

    // Briefing
    private DateTimeOffset _readyAt;
    private bool _readying;

    // Activity
    /// <summary>The prepared submission (text or drawing), ready to send at the chosen moment.</summary>
    private Task<Func<Task>>? _entry;
    private DateTimeOffset _submitAt;
    private bool _submitting;

    // Meeting
    private int _chatSeen;
    private bool _replying;
    private DateTimeOffset _lastSpokeAt;
    private DateTimeOffset _openerAt;
    private bool _spokeThisMeeting;

    // Vote
    private DateTimeOffset _voteAt;
    private bool _voting;

    public void Step(AiView view, DateTimeOffset now)
    {
        lock (_gate)
        {
            if (_seen != (view.Phase, view.Round))
            {
                _seen = (view.Phase, view.Round);
                OnPhaseStarted(view);
            }

            switch (view.Phase)
            {
                case GamePhase.Briefing: StepBriefing(view, now); break;
                case GamePhase.Activity: StepActivity(view, now); break;
                case GamePhase.Meeting: StepMeeting(view, now); break;
                case GamePhase.Vote: StepVote(view, now); break;
            }
        }
    }

    private void OnPhaseStarted(AiView view)
    {
        switch (view.Phase)
        {
            case GamePhase.Briefing:
                // "Read" the briefing like a human would; pressing Ready instantly would stand out.
                _readyAt = PointInPhase(view, 0.3, 0.7);
                _readying = false;
                break;
            case GamePhase.Activity:
                // Start writing straight away; submit later at a human-looking moment.
                _entry = PrepareEntryAsync(view);
                _submitAt = PointInPhase(view, 0.35, 0.8);
                _submitting = false;
                break;
            case GamePhase.Meeting:
                _chatSeen = view.ChatCount;
                _replying = false;
                _spokeThisMeeting = false;
                _openerAt = PointInPhase(view, 0.15, 0.4);
                break;
            case GamePhase.Vote:
                _voteAt = PointInPhase(view, 0.3, 0.75);
                _voting = false;
                break;
        }
    }

    private void StepBriefing(AiView view, DateTimeOffset now)
    {
        if (view.IsReady || _readying) return;
        // Don't be the last one everybody is waiting for.
        if (view.AllHumansReady && _readyAt > now.AddSeconds(4)) _readyAt = now.AddSeconds(Between(1.5, 4));
        if (now < _readyAt) return;

        _readying = true;
        Run(() => actions.Ready(room, view.ConnectionId));
    }

    private void StepActivity(AiView view, DateTimeOffset now)
    {
        if (view.HasSubmitted || _submitting || view.IsGhost) return;

        // Don't be the obvious last one holding everyone up.
        if (view.AllHumansSubmitted && _submitAt > now.AddSeconds(6)) _submitAt = now.AddSeconds(Between(2, 6));

        var lastChance = view.PhaseEndsAt is { } end && now >= end.AddSeconds(-2);
        if (now < _submitAt || (_entry is { IsCompleted: false } && !lastChance)) return;

        _submitting = true;
        var entry = _entry;
        Run(async () =>
        {
            // If the LLM still hasn't answered near the deadline, use a canned answer rather than miss the round.
            var submit = entry is { IsCompletedSuccessfully: true } ? entry.Result : FallbackEntry(view);
            await submit();
        });
    }

    private async Task<Func<Task>> PrepareEntryAsync(AiView view)
    {
        if (view.Kind == ActivityKind.Draw)
        {
            var drawing = await doodler.DrawAsync(view, stopping);
            return () => actions.SubmitDrawing(room, view.ConnectionId, drawing);
        }
        var text = await writer.WriteEntryAsync(view, stopping);
        return () => actions.SubmitEntry(room, view.ConnectionId, text);
    }

    private Func<Task> FallbackEntry(AiView view) => view.Kind == ActivityKind.Draw
        ? () => actions.SubmitDrawing(room, view.ConnectionId, AiDoodler.Fallback())
        : () => actions.SubmitEntry(room, view.ConnectionId, AiWriter.FallbackEntry(view));

    private void StepMeeting(AiView view, DateTimeOffset now)
    {
        if (view.IsGhost) return;

        var newMessages = view.RoundChat.TakeLast(Math.Max(0, view.ChatCount - _chatSeen)).Where(c => !c.IsAi).ToList();
        _chatSeen = view.ChatCount;

        if (_replying || now - _lastSpokeAt < MinGapBetweenMessages) return;

        var mentioned = newMessages.Any(m => Mentions(m.Text, view.Color));
        // With two AIs in the chat, each one speaks up less so together they don't dominate.
        var replyChance = mentioned ? MentionedReplyChance : ReplyChance / Math.Max(1, view.AisRemaining);
        if (newMessages.Count > 0 && Random.Shared.NextDouble() < replyChance)
        {
            Reply(view, mentioned);
        }
        else if (!_spokeThisMeeting && now >= _openerAt)
        {
            _spokeThisMeeting = true; // only one chance at an opener
            if (Random.Shared.NextDouble() < OpenerChance / Math.Max(1, view.AisRemaining)) Reply(view, mentioned: false);
        }
    }

    private void Reply(AiView view, bool mentioned)
    {
        _replying = true;
        _spokeThisMeeting = true;
        Run(async () =>
        {
            try
            {
                // Read the message, think, then type at a human speed with the typing indicator showing.
                var writing = writer.WriteChatAsync(view, mentioned, stopping);
                await Task.Delay(TimeSpan.FromSeconds(Between(1, 3)), stopping);
                var text = await writing;

                var typingFor = TimeSpan.FromSeconds(Math.Clamp(text.Length * 0.12, 1.5, 7));
                var typingUntil = DateTimeOffset.UtcNow + typingFor;
                while (DateTimeOffset.UtcNow < typingUntil)
                {
                    await actions.Typing(room, view.ConnectionId);
                    await Task.Delay(TimeSpan.FromSeconds(Math.Min(2, (typingUntil - DateTimeOffset.UtcNow).TotalSeconds + 0.01)), stopping);
                }

                await actions.SendChat(room, view.ConnectionId, text);
                lock (_gate) _lastSpokeAt = DateTimeOffset.UtcNow;
            }
            finally
            {
                lock (_gate) _replying = false;
            }
        });
    }

    private void StepVote(AiView view, DateTimeOffset now)
    {
        if (view.HasVoted || _voting) return;
        if (view.AllHumansVoted && _voteAt > now.AddSeconds(4)) _voteAt = now.AddSeconds(Between(1.5, 4));
        if (now < _voteAt) return;

        _voting = true;
        var suspect = view.IsGhost || Random.Shared.NextDouble() < 0.08 ? null : PickSuspect(view);
        var others = view.Entries.Where(e => e.PlayerId != view.PlayerId).ToList();
        var best = others.Count > 0 ? others[Random.Shared.Next(others.Count)].Id : null;
        Run(() => actions.CastVote(room, view.ConnectionId, suspect, best));
    }

    /// <summary>
    /// Goes along with the crowd: the human others mentioned most in chat, or a random one.
    /// Never the traitor, who is on the AIs' side.
    /// </summary>
    private static string? PickSuspect(AiView view)
    {
        var candidates = view.LivingHumans.Where(h => h.Id != view.TraitorId).ToList();
        if (candidates.Count == 0) return null;

        var scored = candidates
            .Select(h => (h.Id, Score: view.RoundChat.Count(c => c.PlayerId != h.Id && Mentions(c.Text, h.Color))))
            .ToList();
        var top = scored.Max(s => s.Score);
        var pool = top > 0 ? scored.Where(s => s.Score == top).ToList() : scored;
        return pool[Random.Shared.Next(pool.Count)].Id;
    }

    private static bool Mentions(string text, string color) => Scoring.Mentions(text, color);

    private static DateTimeOffset PointInPhase(AiView view, double from, double to)
    {
        var end = view.PhaseEndsAt ?? view.PhaseStartedAt.AddSeconds(30);
        var length = (end - view.PhaseStartedAt).TotalSeconds;
        return view.PhaseStartedAt.AddSeconds(length * Between(from, to));
    }

    private static double Between(double min, double max) => min + Random.Shared.NextDouble() * (max - min);

    private void Run(Func<Task> work) => _ = Task.Run(async () =>
    {
        try { await work(); }
        catch (GameRuleException ex) { logger.LogDebug("AI action skipped in {Room}: {Reason}", room.Code, ex.Message); }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
        catch (Exception ex) { logger.LogError(ex, "AI action failed in room {Room}", room.Code); }
    });
}
