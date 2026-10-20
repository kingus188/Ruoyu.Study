namespace Ruoyu.Study.PortalAuthBff.Shared.Sessions.Cleanup;

/// <summary>Only confirmed commits contribute counts. Earlier commits survive a later failure.</summary>
public sealed class PortalCleanupResult
{
    public PortalCleanupOutcome Outcome { get; internal set; }
    public int Candidates { get; internal set; }
    public int Skipped { get; internal set; }
    public int HandoffsDeleted { get; internal set; }
    public int CompletionsCleared { get; internal set; }
    public int ContextsDeleted { get; internal set; }
    public int SlotsDeleted { get; internal set; }
    public int RootsDeleted { get; internal set; }
    public int RefreshesCleared { get; internal set; }
    public int MarkersDeleted { get; internal set; }
    public int RowsChanged => HandoffsDeleted + CompletionsCleared + ContextsDeleted + SlotsDeleted + RootsDeleted + RefreshesCleared + MarkersDeleted;
    internal void Add(PortalCleanupResult value)
    {
        Candidates += value.Candidates; HandoffsDeleted += value.HandoffsDeleted; CompletionsCleared += value.CompletionsCleared;
        ContextsDeleted += value.ContextsDeleted; SlotsDeleted += value.SlotsDeleted; RootsDeleted += value.RootsDeleted;
        RefreshesCleared += value.RefreshesCleared; MarkersDeleted += value.MarkersDeleted;
    }
    public override string ToString() => nameof(PortalCleanupResult);
}
