namespace RMPCS.Core;

// A monotonic stamp rejects an old result even if a user switches away and then back.
public sealed class UpdateOfferScope
{
    public bool IncludePreview { get; private set; }
    public long Stamp { get; private set; }
    public bool SetChannel(bool includePreview)
    {
        if (IncludePreview == includePreview) return false;
        IncludePreview = includePreview;
        Stamp++;
        return true;
    }

    public bool Accepts(long stamp, ReleaseOffer? offer = null) =>
        Stamp == stamp && (offer?.Preview != true || IncludePreview);
}
