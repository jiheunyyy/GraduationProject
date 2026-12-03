using System;
using System.Threading;
using UnityEngine;

namespace ArHunt.Core
{
    public enum InputOutcome
    {
        Accepted,
        Rejected,
        Cancelled,
    }

    /// <summary>
    /// What became of an input, as a code. Core holds no screen text: a screen words the code from its text asset,
    /// and the result's Message is the trace a developer reads in the log and on the debug overlay.
    /// </summary>
    public enum InputReason
    {
        /// <summary>Nothing to tell beyond the outcome (also every input whose result no screen shows).</summary>
        None,

        // Any input.
        /// <summary>The round takes no input now: it has not started, or it is over.</summary>
        NotTaken,

        /// <summary>Taken only while the hunt itself runs.</summary>
        NotPlaying,
        InvalidPosition,
        Cancelled,

        // A scare that did nothing.
        Surfaced,
        Exhausted,
        Startled,
        TooFar,

        // An obstacle.
        ObstacleRegistered,
        ObstacleOutsideBoard,
        ObstacleLimit,
        ObstacleNearHole,
        ObstacleOccupied,
        ObstacleIsolating,

        // A sensor. The result's Number is the sensor's number when one was placed, and the limit when there are too many.
        SensorDetecting,
        SensorWaiting,
        SensorOutsideBoard,
        SensorLimit,
        SensorOccupied,
    }

    public readonly struct HuntInputResult
    {
        public readonly HuntInput Input;
        public readonly InputOutcome Outcome;

        /// <summary>The developer's trace of what happened. Never screen text: a screen words Reason instead.</summary>
        public readonly string Message;
        public readonly InputReason Reason;

        /// <summary>The number Reason speaks of, when it has one (see InputReason).</summary>
        public readonly int Number;
        public long RequestId => Input.RequestId;
        public bool Accepted => Outcome == InputOutcome.Accepted;

        public HuntInputResult(
            HuntInput input,
            InputOutcome outcome,
            string message,
            InputReason reason = InputReason.None,
            int number = 0
        )
        {
            Input = input;
            Outcome = outcome;
            Message = message;
            Reason = reason;
            Number = number;
        }
    }

    // Shared by forwarded input copies; a request completes at most once, including queue cancellation.
    internal sealed class InputResponse
    {
        static long nextId;
        public readonly long Id = Interlocked.Increment(ref nextId);
        Action<HuntInputResult> callback;

        public InputResponse(Action<HuntInputResult> callback)
        {
            this.callback = callback;
        }

        public void Complete(HuntInputResult result)
        {
            var handler = Interlocked.Exchange(ref callback, null);
            if (handler == null)
                return;
            try
            {
                handler(result);
            }
            catch (Exception error)
            {
                Debug.LogException(error);
            }
        }
    }
}
