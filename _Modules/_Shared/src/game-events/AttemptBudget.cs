namespace DesktopNeon.Choices
{
    // One observed goal with a caller-supplied upper bound on verified
    // progress per action. A necessary condition only. It cannot establish
    // availability, guarantee completion, remove an option or authorise input.
    internal struct AttemptBudget
    {
        internal readonly long? Minimum, Spare;
        internal readonly bool? TooFew;

        internal AttemptBudget(long? missing, int? maximumGain, int? turns)
        {
            Minimum = null;
            Spare = null;
            TooFew = null;
            if (!(missing >= 0)) return;
            if (missing == 0) Minimum = 0;
            else if (maximumGain > 0) Minimum = 1 + (missing.Value - 1) / maximumGain.Value;
            if (!Minimum.HasValue || !(turns >= 0)) return;
            TooFew = turns.Value < Minimum.Value;
            Spare = TooFew.Value ? 0 : turns.Value - Minimum.Value;
        }
    }
}
