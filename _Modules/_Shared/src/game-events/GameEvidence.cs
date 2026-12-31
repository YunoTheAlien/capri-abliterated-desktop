using System;

namespace DesktopNeon.Choices
{
    // One observation per action. The host binds a reader to one source and
    // session. Adapters own their ids and decide which facts a player can see.
    // No model, commands, transcripts or persistence at this boundary.
    internal sealed class GameEvidence
    {
        internal enum Response { Unknown, Accepted, Refused }
        internal enum Result { Unknown, Unchanged, Changed, Expected }
        internal sealed class Receipt
        {
            // An observer identifies who saw these facts. A change during a
            // command does not establish who caused it in a shared world.
            internal readonly long Session, Sequence;
            internal readonly Response Reply;
            internal readonly int Observer, Action, Subject, Metric, Before, After;
            internal readonly Result Outcome;

            internal Receipt(long world, Response reply, long sequence, int observer, int action, int subject, int metric,
                int before, int after, Result outcome)
            {
                Session = world;
                Reply = reply;
                Sequence = sequence;
                Observer = observer;
                Action = action;
                Subject = subject;
                Metric = metric;
                Before = before;
                After = after;
                Outcome = outcome;
            }
        }

        // A game can report several committed effects during one held input.
        // Keep those separate from changes simply noticed by an observer.
        // Request identifies the active input, not the sole cause of a change.
        internal sealed class Effect
        {
            internal readonly long Session, Sequence, Request;
            internal readonly int Actor, Action, Kind, Item, Amount;

            internal Effect(long world, long number, long request, int actor, int action, int kind, int item, int amount)
            {
                Session = world;
                Sequence = number;
                Request = request;
                Actor = actor;
                Action = action;
                Kind = kind;
                Item = item;
                Amount = amount;
            }
        }

        private struct Accepted
        {
            internal long Request;
            internal int Actor, Action;
        }
        private readonly Accepted[] history = new Accepted[32];
        private long session, sequence, effectSequence;

        // Predeclare the next increase. Match the target and actor in the adapter.
        // A personal effect and a visible gain must agree. Never join events
        // from different readers by numeric ID.
        private sealed class Gain
        {
            internal long Request;
            internal int Actor, Action, Kind, Subject, Metric, Amount, Start, Last, Reported;
            internal bool Accepted;
        }
        private Gain gain;

        internal bool ExpectGain(int action, int kind, int subject, int metric, int amount)
        {
            if (gain != null || Latest == null || action <= 0 || kind <= 0 || amount <= 0 ||
                Latest.Subject != subject || Latest.Metric != metric || Latest.After < 0 ||
                Latest.After > int.MaxValue - amount || sequence == long.MaxValue)
            {
                gain = null;
                return false;
            }
            gain = new Gain { Request = sequence + 1, Actor = Latest.Observer, Action = action,
                Kind = kind, Subject = subject, Metric = metric, Amount = amount,
                Start = Latest.After, Last = Latest.After };
            return true;
        }

        // Read only after a follow-up view and draining the local effect
        // stream. A confirmed gain is a fact about the player and item.
        // It does not prove which part of a movement caused the transfer.
        internal Result FinishGain()
        {
            Gain check = gain;
            gain = null;
            if (check == null || sequence <= check.Request) return Result.Unknown;
            if (check.Reported == 0 && check.Last == check.Start) return Result.Unchanged;
            return check.Accepted && check.Reported == check.Amount && check.Last - check.Start == check.Amount ?
                Result.Expected : Result.Unknown;
        }

        // Only a direct report by the authority for this actor can use this
        // path. Never reconstruct one from a frame or an inventory delta.
        internal Effect Confirm(long world, long number, long request, int actor, int kind, int item, int amount,
            bool matchingTarget = false)
        {
            if (world != session || world <= 0 || number <= effectSequence) return null;
            bool continuous = number == effectSequence + 1;
            effectSequence = number;
            Accepted seen = request > 0 ? history[request % history.Length] : default(Accepted);
            if (!continuous || request <= 0 || request > sequence || actor <= 0 || kind <= 0 || item <= 0 ||
                amount <= 0 || seen.Request != request || seen.Actor != actor)
            {
                gain = null;
                return null;
            }
            if (gain != null && item == gain.Subject)
            {
                if (!matchingTarget || request != gain.Request || actor != gain.Actor || kind != gain.Kind ||
                    amount > gain.Amount - gain.Reported) gain = null;
                else gain.Reported += amount;
            }
            return new Effect(world, number, request, actor, seen.Action, kind, item, amount);
        }
        internal Receipt Latest { get; private set; }

        // A new reader on profile change. Within it never reuse a world token,
        // even when opening the very same save again.
        internal long Open()
        {
            Latest = null;
            gain = null;
            sequence = effectSequence = 0;
            Array.Clear(history, 0, history.Length);
            return checked(++session);
        }

        // Serial callbacks only. A duplicate cannot create another result.
        // A gap consumes the new number but cannot vouch for what happened.
        internal bool Observe(long world, long number, int observer, int action, int subject, int metric,
            int? before, int? after, int? expected, Response reply = Response.Unknown, bool followUp = false)
        {
            if (world != session || world <= 0 || number <= sequence) return false;
            bool paired = number == sequence + 1 && observer > 0 && action > 0;
            if (!paired) Array.Clear(history, 0, history.Length);
            history[number % history.Length] = paired && reply == Response.Accepted ?
                new Accepted { Request = number, Actor = observer, Action = action } : default(Accepted);
            bool complete = paired && subject > 0 && metric > 0 && before.HasValue && after.HasValue;
            if (gain != null)
            {
                bool first = number == gain.Request;
                if (!complete || observer != gain.Actor || subject != gain.Subject || metric != gain.Metric ||
                    number - gain.Request >= history.Length || before != gain.Last ||
                    after < before || after > gain.Start + gain.Amount ||
                    (first ? action != gain.Action || reply == Response.Unknown : !followUp || reply == Response.Refused))
                    gain = null;
                else
                {
                    if (first) gain.Accepted = reply == Response.Accepted;
                    gain.Last = after.Value;
                }
            }
            sequence = number;
            Latest = null;
            if (!complete) return false;
            Result outcome = before == after ? Result.Unchanged : reply == Response.Accepted && after == expected ? Result.Expected : Result.Changed;
            Latest = new Receipt(world, reply, number, observer, action, subject, metric, before.Value, after.Value, outcome);
            return true;
        }
    }
}
