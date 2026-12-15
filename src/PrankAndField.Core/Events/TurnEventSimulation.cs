namespace PrankAndField.Core.Events;

public enum TurnPhase
{
    Announce,   // "READY" card
    Active,     // the player's single turn in progress
    Result,     // total on screen
    Finished,
}

/// <summary>
/// Shared turn logic for the scored Hyper Sports events (skeet, archery): every athlete plays <see cref="Tries"/>
/// turns (one in the skeet, three in the archery), in order, and the mark is the best total. Subclasses
/// implement the turn itself.
/// </summary>
public abstract class TurnEventSimulation : EventSimulation
{
    private readonly double?[] _scores = new double?[2];
    private int _turnIndex;
    private double _phaseTimer;
    private double _turnTime;
    private readonly bool[] _forfeit = new bool[2];

    protected TurnEventSimulation(EventKind kind, int round, IReadOnlyList<Athlete> athletes, Rng rng)
        : base(kind, round, athletes, rng)
    {
        if (athletes.Count == 0) throw new ArgumentException("A turn event needs at least one athlete.", nameof(athletes));
        Phase = TurnPhase.Announce;
        _phaseTimer = 1.6;
        CurrentAthlete = Athletes[0];
        CurrentAthlete.ResetForEvent(StartX);
    }

    public TurnPhase Phase { get; private set; }
    public Athlete CurrentAthlete { get; private set; }

    protected abstract double StartX { get; }

    /// <summary>Turns every athlete plays; the best one is the mark.</summary>
    protected virtual int Tries => 1;
    public int TriesPerAthlete => Tries;

    /// <summary>1-based number of the turn being played by the current athlete.</summary>
    public int CurrentTry => Math.Min(_turnIndex / Athletes.Count, Tries - 1) + 1;

    /// <summary>True while the current athlete's turn is being played: the HUD shows its running score, not the best so far.</summary>
    public bool TurnInProgress => Phase is TurnPhase.Active or TurnPhase.Result;

    /// <summary>Total of the turn that has just ended (shown during <see cref="TurnPhase.Result"/>).</summary>
    public double LastTurnScore { get; private set; }

    /// <summary>Seconds a turn may last before it is closed with the points scored so far (safety net).</summary>
    protected virtual double TurnTimeout => 120;

    /// <summary>Total of a player whose turn is over, or null while it has not played.</summary>
    public override double? MarkFor(int playerIndex) => _scores[playerIndex];

    protected override void TickCore(double dt, ButtonEdges p1, ButtonEdges p2)
    {
        switch (Phase)
        {
            case TurnPhase.Announce:
                _phaseTimer -= dt;
                if (_phaseTimer <= 0)
                {
                    Phase = TurnPhase.Active;
                    _turnTime = 0;
                    BeginTurn(CurrentAthlete);
                }
                break;

            case TurnPhase.Active:
                _turnTime += dt;
                TickTurn(dt, CurrentAthlete, InputFor(CurrentAthlete, p1, p2));
                if (Phase == TurnPhase.Active && _turnTime > TurnTimeout) CompleteTurn(RunningScore);
                break;

            case TurnPhase.Result:
                TickAfterTurn(dt, CurrentAthlete);
                _phaseTimer -= dt;
                if (_phaseTimer <= 0) NextTurn();
                break;
        }
    }

    /// <summary>Points scored so far in the turn in progress.</summary>
    public abstract double RunningScore { get; }

    private void NextTurn()
    {
        do _turnIndex++;
        while (_turnIndex < Athletes.Count * Tries && _forfeit[Athletes[_turnIndex % Athletes.Count].PlayerIndex]);
        if (_turnIndex >= Athletes.Count * Tries)
        {
            Phase = TurnPhase.Finished;
            IsFinished = true;
            return;
        }
        CurrentAthlete = Athletes[_turnIndex % Athletes.Count];
        CurrentAthlete.ResetForEvent(StartX);
        Phase = TurnPhase.Announce;
        _phaseTimer = 1.4;
        ShowAngle = false;
    }

    /// <summary>Closes the current turn with its total and shows it.</summary>
    protected void CompleteTurn(double score, double resultSeconds = 2.6)
    {
        double snapped = Rules.Snap(Math.Max(0, score));
        LastTurnScore = snapped;
        int p = CurrentAthlete.PlayerIndex;
        if (_scores[p] is not double best || snapped > best) _scores[p] = snapped;
        Phase = TurnPhase.Result;
        _phaseTimer = resultSeconds;
        ShowBanner(BannerKind.Mark, snapped, CurrentAthlete.PlayerIndex, resultSeconds);
        if (Rules.Qualifies(Kind, Round, snapped)) Cue(AudioCue.SfxCrowd);
        AnnounceMark(snapped);
        CurrentAthlete.Pose = Rules.Qualifies(Kind, Round, snapped) ? Pose.Celebrate : Pose.Idle;
        OnTurnCompleted(CurrentAthlete, snapped);
    }

    /// <summary>
    /// Gives up the turns the current athlete has left: nobody is at the controls, so the game does not sit
    /// through them (the turn in progress still ends normally).
    /// </summary>
    protected void ForfeitRemainingTries() => _forfeit[CurrentAthlete.PlayerIndex] = true;

    protected abstract void BeginTurn(Athlete a);
    protected abstract void TickTurn(double dt, Athlete a, ButtonEdges e);
    protected virtual void TickAfterTurn(double dt, Athlete a) { }
    protected virtual void OnTurnCompleted(Athlete a, double score) { }

    public override void AddChecksum(ref StateHash h)
    {
        base.AddChecksum(ref h);
        h.Add((int)Phase);
        h.Add(_turnIndex);
        h.Add(_phaseTimer);
        h.Add(_turnTime);
        h.Add(_scores[0]);
        h.Add(_scores[1]);
        h.Add(LastTurnScore);
        h.Add(_forfeit[0]);
        h.Add(_forfeit[1]);
    }

    /// <summary>Pays bonus points without an animal: banner, fanfare and the announcer.</summary>
    protected void AwardPlainBonus(int playerIndex, long points)
    {
        BonusPoints[playerIndex] += points;
        ShowBanner(BannerKind.Bonus, points, playerIndex, 1.6);
        Cue(AudioCue.SfxBonus);
        Cue(AudioCue.VoiceBonus);
    }
}
